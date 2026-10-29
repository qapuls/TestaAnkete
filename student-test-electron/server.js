"use strict";

const crypto = require("node:crypto");
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const { promisify } = require("node:util");
const { DatabaseSync } = require("node:sqlite");
const argon2 = require("argon2");
const ExcelJS = require("exceljs");
const express = require("express");
const { authenticator } = require("otplib");
const QRCode = require("qrcode");

const scrypt = promisify(crypto.scrypt);
const app = express();
const port = Number(process.env.PORT || 3000);
const dataDirectory = path.resolve(process.env.DATA_DIRECTORY || path.join(__dirname, "data"));
const databasePath = path.join(dataDirectory, "student-test.sqlite");
const encryptionKeyPath = path.join(dataDirectory, "app-encryption.key");
const sessionCookie = "student_test_session";
const csrfCookie = "student_test_csrf";
const sessionDurationMs = 8 * 60 * 60 * 1000;
const attemptDurationMinutes = 60;
const roles = new Set(["system_admin", "test_admin", "instructor", "student"]);

fs.mkdirSync(dataDirectory, { recursive: true });
let encryptionKey;
if (process.env.APP_ENCRYPTION_KEY) {
  encryptionKey = Buffer.from(process.env.APP_ENCRYPTION_KEY, "base64");
  if (encryptionKey.length !== 32) {
    throw new Error("APP_ENCRYPTION_KEY must be a base64-encoded 32-byte key.");
  }
} else if (fs.existsSync(encryptionKeyPath)) {
  encryptionKey = fs.readFileSync(encryptionKeyPath);
  if (encryptionKey.length !== 32) {
    throw new Error("The stored application encryption key is invalid; restore its matching 32-byte key backup.");
  }
} else {
  encryptionKey = crypto.randomBytes(32);
  fs.writeFileSync(encryptionKeyPath, encryptionKey, { mode: 0o600, flag: "wx" });
}
const db = new DatabaseSync(databasePath);
db.exec(`
  PRAGMA journal_mode = WAL;
  PRAGMA foreign_keys = ON;
  CREATE TABLE IF NOT EXISTS users (
    id INTEGER PRIMARY KEY,
    email TEXT NOT NULL UNIQUE COLLATE NOCASE,
    first_name TEXT NOT NULL,
    last_name TEXT NOT NULL,
    student_id TEXT,
    role TEXT NOT NULL CHECK (role IN ('system_admin', 'test_admin', 'instructor', 'student')),
    password_hash TEXT NOT NULL,
    failed_logins INTEGER NOT NULL DEFAULT 0,
    locked_until INTEGER,
    mfa_secret TEXT,
    mfa_enabled INTEGER NOT NULL DEFAULT 0,
    active INTEGER NOT NULL DEFAULT 1,
    deactivated_at TEXT,
    created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
  );
  CREATE TABLE IF NOT EXISTS tests (
    id INTEGER PRIMARY KEY,
    title TEXT NOT NULL,
    duration_minutes INTEGER NOT NULL DEFAULT 60,
    active INTEGER NOT NULL DEFAULT 1,
    created_by INTEGER NOT NULL REFERENCES users(id),
    created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
  );
  CREATE TABLE IF NOT EXISTS questions (
    id INTEGER PRIMARY KEY,
    test_id INTEGER NOT NULL REFERENCES tests(id),
    position INTEGER NOT NULL,
    prompt TEXT NOT NULL,
    options_json TEXT NOT NULL,
    correct_index INTEGER NOT NULL,
    UNIQUE(test_id, position)
  );
  CREATE TABLE IF NOT EXISTS attempts (
    id TEXT PRIMARY KEY,
    user_id INTEGER NOT NULL REFERENCES users(id),
    test_id INTEGER NOT NULL REFERENCES tests(id),
    status TEXT NOT NULL CHECK (status IN ('in_progress', 'submitted', 'expired')),
    snapshot_json TEXT NOT NULL,
    started_at TEXT NOT NULL,
    submitted_at TEXT,
    score INTEGER,
    UNIQUE(user_id, test_id, status)
  );
  CREATE UNIQUE INDEX IF NOT EXISTS one_active_attempt_per_student
    ON attempts(user_id) WHERE status = 'in_progress';
  CREATE TABLE IF NOT EXISTS attempt_answers (
    attempt_id TEXT NOT NULL REFERENCES attempts(id),
    question_position INTEGER NOT NULL,
    selected_index INTEGER,
    PRIMARY KEY(attempt_id, question_position)
  );
  CREATE TABLE IF NOT EXISTS sessions (
    token_hash TEXT PRIMARY KEY,
    user_id INTEGER NOT NULL REFERENCES users(id),
    csrf_hash TEXT NOT NULL,
    qr_test_id INTEGER REFERENCES tests(id),
    qr_expires_at INTEGER,
    expires_at INTEGER NOT NULL
  );
  CREATE TABLE IF NOT EXISTS qr_tokens (
    token_hash TEXT PRIMARY KEY,
    test_id INTEGER NOT NULL REFERENCES tests(id),
    created_by INTEGER NOT NULL REFERENCES users(id),
    expires_at INTEGER NOT NULL,
    used_at TEXT
  );
  CREATE TABLE IF NOT EXISTS login_attempts (
    email TEXT PRIMARY KEY COLLATE NOCASE,
    attempts INTEGER NOT NULL DEFAULT 0,
    locked_until INTEGER
  );
  CREATE TABLE IF NOT EXISTS audit_events (
    id INTEGER PRIMARY KEY,
    user_id INTEGER REFERENCES users(id),
    event_type TEXT NOT NULL,
    details TEXT NOT NULL DEFAULT '{}',
    ip_address TEXT NOT NULL DEFAULT '',
    created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
  );
  CREATE INDEX IF NOT EXISTS attempts_user_created ON attempts(user_id, started_at);
  CREATE INDEX IF NOT EXISTS audit_created ON audit_events(created_at);
`);

function hashToken(value) {
  return crypto.createHash("sha256").update(value).digest("hex");
}

function encryptSecret(value) {
  const nonce = crypto.randomBytes(12);
  const cipher = crypto.createCipheriv("aes-256-gcm", encryptionKey, nonce);
  const ciphertext = Buffer.concat([cipher.update(value, "utf8"), cipher.final()]);
  return Buffer.concat([nonce, cipher.getAuthTag(), ciphertext]).toString("base64");
}

function decryptSecret(value) {
  const encrypted = Buffer.from(value, "base64");
  if (encrypted.length < 29) throw new Error("Stored MFA secret is invalid.");
  const decipher = crypto.createDecipheriv("aes-256-gcm", encryptionKey, encrypted.subarray(0, 12));
  decipher.setAuthTag(encrypted.subarray(12, 28));
  return Buffer.concat([decipher.update(encrypted.subarray(28)), decipher.final()]).toString("utf8");
}

function rollbackIfOpen() {
  if (db.isTransaction) db.exec("ROLLBACK");
}

function audit(type, userId, details = {}, request) {
  db.prepare(`
    INSERT INTO audit_events(user_id, event_type, details, ip_address)
    VALUES (?, ?, ?, ?)
  `).run(userId || null, type, JSON.stringify(details), request?.ip || "");
}

function recordLoginFailure(email, user, request) {
  const current = db.prepare("SELECT attempts FROM login_attempts WHERE email = ?").get(email);
  const attempts = (current?.attempts || 0) + 1;
  const lockedUntil = attempts >= 5 ? Date.now() + 15 * 60 * 1000 : null;
  db.prepare(`
    INSERT INTO login_attempts(email, attempts, locked_until) VALUES (?, ?, ?)
    ON CONFLICT(email) DO UPDATE SET attempts = excluded.attempts, locked_until = excluded.locked_until
  `).run(email, attempts, lockedUntil);
  if (user) {
    db.prepare("UPDATE users SET failed_logins = ?, locked_until = ? WHERE id = ?")
      .run(attempts, lockedUntil, user.id);
  }
  audit("login_failed", user?.id, { email }, request);
  return attempts >= 5;
}

function cookieMap(request) {
  return Object.fromEntries((request.headers.cookie || "").split(";")
    .map(part => part.trim())
    .filter(Boolean)
    .map(part => {
      const separator = part.indexOf("=");
      return [part.slice(0, separator), decodeURIComponent(part.slice(separator + 1))];
    }));
}

function setCookie(response, name, value, options = {}) {
  const attributes = [
    `${name}=${encodeURIComponent(value)}`,
    "Path=/",
    "SameSite=Lax"
  ];
  if (options.httpOnly) attributes.push("HttpOnly");
  if (options.maxAge !== undefined) attributes.push(`Max-Age=${options.maxAge}`);
  if (process.env.NODE_ENV === "production") attributes.push("Secure");
  response.append("Set-Cookie", attributes.join("; "));
}

function publicUser(user) {
  return {
    id: user.id,
    email: user.email,
    firstName: user.first_name,
    lastName: user.last_name,
    studentId: user.student_id,
    role: user.role,
    mfaEnabled: Boolean(user.mfa_enabled)
  };
}

function authenticate(request, response, next) {
  const cookies = cookieMap(request);
  const token = cookies[sessionCookie];
  if (!token) {
    return response.status(401).json({ error: "Please sign in to continue." });
  }
  const session = db.prepare(`
    SELECT s.*, u.id, u.email, u.first_name, u.last_name, u.student_id, u.role,
           u.mfa_enabled, u.active
    FROM sessions s JOIN users u ON u.id = s.user_id
    WHERE s.token_hash = ? AND s.expires_at > ?
  `).get(hashToken(token), Date.now());
  if (!session || !session.active) {
    return response.status(401).json({ error: "Your session has expired. Please sign in again." });
  }
  request.session = session;
  request.user = session;
  next();
}

function requireCsrf(request, response, next) {
  const cookies = cookieMap(request);
  const supplied = request.get("x-csrf-token");
  if (!supplied || supplied !== cookies[csrfCookie] ||
      hashToken(supplied) !== request.session.csrf_hash) {
    return response.status(403).json({ error: "Request verification failed. Refresh and try again." });
  }
  next();
}

function requireRoles(...allowedRoles) {
  return (request, response, next) => {
    if (!allowedRoles.includes(request.user.role)) {
      return response.status(403).json({ error: "You do not have permission to do that." });
    }
    next();
  };
}

function safeQuestions(questions) {
  return questions.map(({ position, prompt, options }) => ({ position, prompt, options }));
}

function validateQuestions(questions) {
  if (!Array.isArray(questions) || questions.length < 1 || questions.length > 200) {
    throw new Error("A test must contain between 1 and 200 questions.");
  }
  return questions.map((question, index) => {
    const prompt = String(question.prompt || "").trim();
    const options = Array.isArray(question.options)
      ? question.options.map(option => String(option || "").trim())
      : [];
    const correctIndex = Number(question.correctIndex);
    if (!prompt || prompt.length > 2000 || options.length !== 3 ||
        options.some(option => !option || option.length > 500) ||
        !Number.isInteger(correctIndex) || correctIndex < 0 || correctIndex > 2) {
      throw new Error(`Question ${index + 1} must have text, exactly three options, and a valid correct answer.`);
    }
    return { prompt, options, correctIndex };
  });
}

function passwordIsValid(password) {
  return typeof password === "string" && password.length >= 12 &&
    /[A-Z]/.test(password) && /[a-z]/.test(password) &&
    /\d/.test(password) && /[^A-Za-z0-9]/.test(password);
}

function createSession(user, response, qrTestId = null, qrExpiresAt = null) {
  const token = crypto.randomBytes(32).toString("base64url");
  const csrf = crypto.randomBytes(32).toString("base64url");
  const expiresAt = Date.now() + sessionDurationMs;
  db.prepare(`
    INSERT INTO sessions(token_hash, user_id, csrf_hash, qr_test_id, qr_expires_at, expires_at)
    VALUES (?, ?, ?, ?, ?, ?)
  `).run(hashToken(token), user.id, hashToken(csrf), qrTestId, qrExpiresAt, expiresAt);
  setCookie(response, sessionCookie, token, { httpOnly: true, maxAge: sessionDurationMs / 1000 });
  setCookie(response, csrfCookie, csrf, { maxAge: sessionDurationMs / 1000 });
  response.json({ user: publicUser(user), csrfToken: csrf });
}

function cleanExpiredData() {
  const now = Date.now();
  db.prepare("DELETE FROM sessions WHERE expires_at < ?").run(now);
  db.prepare("DELETE FROM qr_tokens WHERE expires_at < ? OR used_at IS NOT NULL").run(now);
  db.prepare("DELETE FROM login_attempts WHERE locked_until IS NOT NULL AND locked_until < ? AND attempts = 0")
    .run(now);
  db.prepare(`
    DELETE FROM audit_events
    WHERE (event_type IN ('login_failed', 'login_succeeded', 'login_blocked', 'logout')
        AND created_at < datetime('now', '-12 months'))
       OR (event_type NOT IN ('login_failed', 'login_succeeded', 'login_blocked', 'logout',
                              'security_incident')
        AND created_at < datetime('now', '-24 months'))
       OR (event_type = 'security_incident' AND created_at < datetime('now', '-5 years'))
  `).run();
}

function runRetentionCleanup() {
  cleanExpiredData();
  const cutoff = new Date(Date.now() - 12 * 30 * 24 * 60 * 60 * 1000).toISOString();
  const inactive = db.prepare(`
    SELECT id FROM users WHERE active = 0 AND deactivated_at IS NOT NULL AND deactivated_at < ?
      AND email NOT LIKE 'deleted-%@invalid.local'
  `).all(cutoff);
  const anonymize = db.prepare(`
    UPDATE users SET email = ?, first_name = 'Anonymized', last_name = 'User',
      student_id = NULL, password_hash = ?, mfa_secret = NULL, mfa_enabled = 0
    WHERE id = ?
  `);
  inactive.forEach(user => anonymize.run(
    `deleted-${user.id}@invalid.local`, crypto.randomBytes(32).toString("hex"), user.id
  ));

  const oldAttempts = db.prepare(`
    SELECT id FROM attempts WHERE status != 'in_progress'
      AND submitted_at < datetime('now', '-5 years')
  `).all();
  const deleteAnswers = db.prepare("DELETE FROM attempt_answers WHERE attempt_id = ?");
  const deleteAttempt = db.prepare("DELETE FROM attempts WHERE id = ?");
  oldAttempts.forEach(attempt => {
    deleteAnswers.run(attempt.id);
    deleteAttempt.run(attempt.id);
  });
  if (inactive.length || oldAttempts.length) {
    audit("retention_cleanup", null, {
      anonymizedUsers: inactive.length,
      deletedResults: oldAttempts.length
    });
  }
  return { anonymizedUsers: inactive.length, deletedResults: oldAttempts.length };
}

async function seedInitialData() {
  if (db.prepare("SELECT COUNT(*) AS count FROM users").get().count !== 0) return;

  const email = String(process.env.ADMIN_EMAIL || "admin@localhost").trim().toLowerCase();
  let password = process.env.ADMIN_PASSWORD;
  if (!password) {
    password = `${crypto.randomBytes(18).toString("base64url")}!A1`;
    console.warn(`Initial system administrator: ${email}`);
    console.warn(`One-time initial password: ${password}`);
    console.warn("Change this password after signing in. The generated password is not stored in source files.");
  }
  if (!passwordIsValid(password)) {
    throw new Error("ADMIN_PASSWORD must be at least 12 characters with uppercase, lowercase, a number, and a symbol.");
  }
  const passwordHash = await argon2.hash(password, { type: argon2.argon2id });
  const result = db.prepare(`
    INSERT INTO users(email, first_name, last_name, role, password_hash)
    VALUES (?, 'System', 'Administrator', 'system_admin', ?)
  `).run(email, passwordHash);
  const adminId = Number(result.lastInsertRowid);
  const demo = db.prepare("INSERT INTO tests(title, duration_minutes, created_by) VALUES (?, ?, ?)")
    .run("General Knowledge Practice", 60, adminId);
  const testId = Number(demo.lastInsertRowid);
  const questions = [
    { prompt: "Which planet is known as the Red Planet?", options: ["Venus", "Mars", "Jupiter"], correctIndex: 1 },
    { prompt: "What is the result of 8 × 7?", options: ["54", "56", "64"], correctIndex: 1 },
    { prompt: "Which gas do plants absorb from the atmosphere?", options: ["Oxygen", "Nitrogen", "Carbon dioxide"], correctIndex: 2 },
    { prompt: "Which is the largest ocean on Earth?", options: ["Atlantic Ocean", "Indian Ocean", "Pacific Ocean"], correctIndex: 2 },
    { prompt: "Which of these is a prime number?", options: ["21", "23", "27"], correctIndex: 1 }
  ];
  const insertQuestion = db.prepare(`
    INSERT INTO questions(test_id, position, prompt, options_json, correct_index)
    VALUES (?, ?, ?, ?, ?)
  `);
  questions.forEach((question, index) => insertQuestion.run(
    testId, index, question.prompt, JSON.stringify(question.options), question.correctIndex
  ));
  audit("bootstrap_admin_created", adminId, { email });
}

app.disable("x-powered-by");
app.set("trust proxy", process.env.NODE_ENV === "production" ? 1 : false);
app.use(express.json({ limit: "3mb" }));
app.use("/api", (_request, response, next) => {
  response.set("Cache-Control", "no-store");
  next();
});
app.use((request, response, next) => {
  if (process.env.NODE_ENV === "production" && !request.secure) {
    return response.status(400).send("HTTPS is required.");
  }
  response.set({
    "Content-Security-Policy": "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'",
    "X-Content-Type-Options": "nosniff",
    "Referrer-Policy": "no-referrer",
    "X-Frame-Options": "DENY",
    "Permissions-Policy": "camera=(), microphone=(), geolocation=()"
  });
  if (process.env.NODE_ENV === "production") {
    response.set("Strict-Transport-Security", "max-age=31536000; includeSubDomains");
  }
  next();
});
app.use(express.static(path.join(__dirname, "public"), {
  index: false,
  dotfiles: "deny",
  setHeaders(response, filePath) {
    if (![".html", ".css", ".js"].includes(path.extname(filePath))) {
      response.setHeader("Content-Disposition", "attachment");
    }
  }
}));

app.get("/", (request, response) => response.sendFile(path.join(__dirname, "web.html")));
app.get("/health", (request, response) => response.json({ status: "ok" }));

app.get("/api/session", (request, response) => {
  const token = cookieMap(request)[sessionCookie];
  if (!token) return response.json({ user: null });
  const session = db.prepare(`
    SELECT s.*, u.id, u.email, u.first_name, u.last_name, u.student_id, u.role,
           u.mfa_enabled, u.active
    FROM sessions s JOIN users u ON u.id = s.user_id
    WHERE s.token_hash = ? AND s.expires_at > ?
  `).get(hashToken(token), Date.now());
  if (!session || !session.active) return response.json({ user: null });
  response.json({
    user: publicUser(session),
    csrfToken: cookieMap(request)[csrfCookie]
  });
});

app.post("/api/login", async (request, response, next) => {
  try {
    const email = String(request.body.email || "").trim().toLowerCase();
    const password = String(request.body.password || "");
    let attempt = db.prepare("SELECT attempts, locked_until FROM login_attempts WHERE email = ?").get(email);
    if (attempt?.locked_until > Date.now()) {
      audit("login_blocked", null, { email }, request);
      return response.status(429).json({ error: "Too many failed sign-in attempts. Try again in 15 minutes." });
    }
    if (attempt?.locked_until) {
      db.prepare("UPDATE login_attempts SET attempts = 0, locked_until = NULL WHERE email = ?").run(email);
      attempt = { attempts: 0, locked_until: null };
    }
    const user = db.prepare("SELECT * FROM users WHERE email = ? AND active = 1").get(email);
    const passwordValid = user ? await argon2.verify(user.password_hash, password) : false;
    if (!user || !passwordValid || (user.locked_until && user.locked_until > Date.now())) {
      recordLoginFailure(email, user, request);
      return response.status(401).json({ error: "Email or password is incorrect." });
    }
    if (user.mfa_enabled) {
      const otp = String(request.body.otp || "").replace(/\s/g, "");
      if (!otp || !authenticator.verify({ token: otp, secret: decryptSecret(user.mfa_secret) })) {
        if (recordLoginFailure(email, user, request)) {
          return response.status(429).json({ error: "Too many failed sign-in attempts. Try again in 15 minutes." });
        }
        return response.status(401).json({
          error: "Enter the current authenticator code.",
          code: "MFA_REQUIRED"
        });
      }
    }
    db.prepare("DELETE FROM login_attempts WHERE email = ?").run(email);
    db.prepare("UPDATE users SET failed_logins = 0, locked_until = NULL WHERE id = ?").run(user.id);
    audit("login_succeeded", user.id, {}, request);
    createSession(user, response);
  } catch (error) {
    next(error);
  }
});

app.post("/api/logout", authenticate, requireCsrf, (request, response) => {
  db.prepare("DELETE FROM sessions WHERE token_hash = ?").run(hashToken(cookieMap(request)[sessionCookie]));
  audit("logout", request.user.id, {}, request);
  setCookie(response, sessionCookie, "", { httpOnly: true, maxAge: 0 });
  setCookie(response, csrfCookie, "", { maxAge: 0 });
  response.json({ ok: true });
});

app.use("/api", (request, response, next) => {
  if (request.path === "/login" || request.path === "/session" || request.path === "/health") {
    return next();
  }
  authenticate(request, response, () => {
    if (["POST", "PUT", "PATCH", "DELETE"].includes(request.method)) {
      return requireCsrf(request, response, next);
    }
    next();
  });
});

app.get("/api/me", (request, response) => response.json({ user: publicUser(request.user) }));

app.post("/api/password", async (request, response, next) => {
  try {
    const currentPassword = String(request.body.currentPassword || "");
    const newPassword = String(request.body.newPassword || "");
    const user = db.prepare("SELECT * FROM users WHERE id = ?").get(request.user.id);
    if (!await argon2.verify(user.password_hash, currentPassword)) {
      return response.status(400).json({ error: "Current password is incorrect." });
    }
    if (!passwordIsValid(newPassword)) {
      return response.status(400).json({
        error: "Use at least 12 characters, including uppercase, lowercase, a number, and a symbol."
      });
    }
    const passwordHash = await argon2.hash(newPassword, { type: argon2.argon2id });
    db.prepare("UPDATE users SET password_hash = ?, locked_until = NULL WHERE id = ?")
      .run(passwordHash, user.id);
    db.prepare("DELETE FROM sessions WHERE user_id = ? AND token_hash != ?")
      .run(user.id, hashToken(cookieMap(request)[sessionCookie]));
    audit("password_changed", user.id, {}, request);
    response.json({ ok: true });
  } catch (error) {
    next(error);
  }
});

app.post("/api/mfa/setup", requireRoles("system_admin", "test_admin"), (request, response) => {
  const secret = authenticator.generateSecret();
  db.prepare("UPDATE users SET mfa_secret = ?, mfa_enabled = 0 WHERE id = ?")
    .run(encryptSecret(secret), request.user.id);
  const label = encodeURIComponent(`${request.user.email} (Student Test)`);
  const uri = `otpauth://totp/${label}?secret=${secret}&issuer=Student%20Test`;
  audit("mfa_setup_started", request.user.id, {}, request);
  QRCode.toDataURL(uri).then(qrDataUrl => {
    response.json({ secret, qrDataUrl, otpauthUrl: uri });
  }).catch(error => {
    console.error(error);
    response.status(500).json({ error: "Could not generate an authenticator setup QR code." });
  });
});

app.post("/api/mfa/enable", requireRoles("system_admin", "test_admin"), (request, response) => {
  const user = db.prepare("SELECT mfa_secret FROM users WHERE id = ?").get(request.user.id);
  if (!user.mfa_secret || !authenticator.verify({
    token: String(request.body.otp || "").replace(/\s/g, ""),
    secret: decryptSecret(user.mfa_secret)
  })) {
    return response.status(400).json({ error: "The authenticator code is invalid." });
  }
  db.prepare("UPDATE users SET mfa_enabled = 1 WHERE id = ?").run(request.user.id);
  audit("mfa_enabled", request.user.id, {}, request);
  response.json({ ok: true });
});

app.get("/api/tests", (request, response) => {
  const tests = db.prepare(`
    SELECT t.id, t.title, t.duration_minutes, COUNT(q.id) AS question_count,
           EXISTS(SELECT 1 FROM attempts a WHERE a.test_id = t.id
             AND a.user_id = ? AND a.status IN ('submitted', 'expired')) AS already_completed
    FROM tests t LEFT JOIN questions q ON q.test_id = t.id
    WHERE t.active = 1 GROUP BY t.id ORDER BY t.id
  `).all(request.user.id);
  response.json({ tests });
});

app.get("/api/admin/tests/template.xlsx", requireRoles("system_admin", "test_admin"), async (request, response, next) => {
  try {
    const workbook = new ExcelJS.Workbook();
    const sheet = workbook.addWorksheet("Questions");
    sheet.addRow(["Question", "Option A", "Option B", "Option C", "Correct Answer"]);
    sheet.addRow(["Example question?", "First answer", "Second answer", "Third answer", "B"]);
    sheet.getRow(1).font = { bold: true };
    response.type("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    response.attachment("student-test-template.xlsx");
    response.send(await workbook.xlsx.writeBuffer());
  } catch (error) {
    next(error);
  }
});

app.post("/api/qr/claim", (request, response) => {
  if (request.user.role !== "student") {
    return response.status(403).json({ error: "Only student accounts can use a test access QR code." });
  }
  const rawToken = String(request.body.token || "");
  const tokenHash = hashToken(rawToken);
  const qr = db.prepare(`
    SELECT * FROM qr_tokens WHERE token_hash = ? AND used_at IS NULL AND expires_at > ?
  `).get(tokenHash, Date.now());
  if (!qr) {
    audit("qr_claim_failed", request.user.id, {}, request);
    return response.status(400).json({ error: "This QR code is invalid, expired, or already used." });
  }
  db.prepare("UPDATE qr_tokens SET used_at = CURRENT_TIMESTAMP WHERE token_hash = ? AND used_at IS NULL")
    .run(tokenHash);
  db.prepare("UPDATE sessions SET qr_test_id = ?, qr_expires_at = ? WHERE token_hash = ?")
    .run(qr.test_id, qr.expires_at, hashToken(cookieMap(request)[sessionCookie]));
  audit("qr_claimed", request.user.id, { testId: qr.test_id }, request);
  response.json({ ok: true, testId: qr.test_id });
});

app.post("/api/attempts", (request, response) => {
  if (request.user.role !== "student") {
    return response.status(403).json({ error: "Only student accounts can start a test." });
  }
  const testId = Number(request.body.testId);
  const test = db.prepare("SELECT * FROM tests WHERE id = ? AND active = 1").get(testId);
  if (!test) return response.status(404).json({ error: "Test not found." });
  if (request.session.qr_test_id !== test.id || request.session.qr_expires_at <= Date.now()) {
    return response.status(403).json({ error: "Scan a valid access QR code for this test before starting." });
  }
  const completed = db.prepare(`
    SELECT 1 FROM attempts WHERE user_id = ? AND test_id = ? AND status IN ('submitted', 'expired')
  `).get(request.user.id, test.id);
  if (completed) return response.status(409).json({ error: "You have already completed this test." });
  if (db.prepare("SELECT 1 FROM attempts WHERE user_id = ? AND status = 'in_progress'").get(request.user.id)) {
    return response.status(409).json({ error: "You already have an active test. Finish it before starting another." });
  }
  const questions = db.prepare(`
    SELECT position, prompt, options_json, correct_index FROM questions
    WHERE test_id = ? ORDER BY position
  `).all(test.id).map(question => ({
    position: question.position,
    prompt: question.prompt,
    options: JSON.parse(question.options_json),
    correctIndex: question.correct_index
  }));
  const attemptId = crypto.randomUUID();
  const startedAt = new Date().toISOString();
  const answers = db.prepare("INSERT INTO attempt_answers(attempt_id, question_position) VALUES (?, ?)");
  try {
    db.exec("BEGIN IMMEDIATE");
    db.prepare(`
      INSERT INTO attempts(id, user_id, test_id, status, snapshot_json, started_at)
      VALUES (?, ?, ?, 'in_progress', ?, ?)
    `).run(attemptId, request.user.id, test.id, JSON.stringify(questions), startedAt);
    questions.forEach(question => answers.run(attemptId, question.position));
    db.prepare("UPDATE sessions SET qr_test_id = NULL, qr_expires_at = NULL WHERE token_hash = ?")
      .run(hashToken(cookieMap(request)[sessionCookie]));
    db.exec("COMMIT");
  } catch (error) {
    db.exec("ROLLBACK");
    if (error.code === "SQLITE_CONSTRAINT_UNIQUE") {
      return response.status(409).json({ error: "An active test session already exists." });
    }
    throw error;
  }
  audit("test_started", request.user.id, { testId, attemptId }, request);
  response.status(201).json({
    attempt: {
      id: attemptId,
      testTitle: test.title,
      durationMinutes: test.duration_minutes,
      startedAt,
      questions: safeQuestions(questions),
      answers: questions.map(question => ({ position: question.position, selectedIndex: null }))
    }
  });
});

app.get("/api/attempts/active", (request, response) => {
  const attempt = db.prepare(`
    SELECT * FROM attempts WHERE user_id = ? AND status = 'in_progress'
  `).get(request.user.id);
  if (!attempt) return response.json({ attempt: null });
  const questions = JSON.parse(attempt.snapshot_json);
  const deadline = new Date(attempt.started_at).getTime() +
    Number(db.prepare("SELECT duration_minutes FROM tests WHERE id = ?").get(attempt.test_id)?.duration_minutes || attemptDurationMinutes) * 60000;
  const answers = db.prepare(`
    SELECT question_position AS position, selected_index AS selectedIndex
    FROM attempt_answers WHERE attempt_id = ? ORDER BY question_position
  `).all(attempt.id);
  if (Date.now() >= deadline) {
    submitAttempt(attempt, answers, true, request);
    return response.json({ attempt: null, expired: true });
  }
  response.json({
    attempt: {
      id: attempt.id,
      testTitle: db.prepare("SELECT title FROM tests WHERE id = ?").get(attempt.test_id).title,
      deadline,
      questions: safeQuestions(questions),
      answers
    }
  });
});

app.put("/api/attempts/:id/answers/:position", (request, response) => {
  const attempt = db.prepare(`
    SELECT a.*, t.duration_minutes FROM attempts a JOIN tests t ON t.id = a.test_id
    WHERE a.id = ? AND a.user_id = ? AND a.status = 'in_progress'
  `).get(request.params.id, request.user.id);
  if (!attempt) return response.status(404).json({ error: "Active test session not found." });
  const deadline = new Date(attempt.started_at).getTime() + attempt.duration_minutes * 60000;
  if (Date.now() >= deadline) {
    const answers = db.prepare(`
      SELECT question_position AS position, selected_index AS selectedIndex
      FROM attempt_answers WHERE attempt_id = ? ORDER BY question_position
    `).all(attempt.id);
    submitAttempt(attempt, answers, true, request);
    return response.status(410).json({ error: "Time is up. Your saved answers were submitted." });
  }
  const position = Number(request.params.position);
  const selectedIndex = request.body.selectedIndex === null ? null : Number(request.body.selectedIndex);
  const questions = JSON.parse(attempt.snapshot_json);
  const question = questions.find(item => item.position === position);
  if (!question || (selectedIndex !== null &&
      (!Number.isInteger(selectedIndex) || selectedIndex < 0 || selectedIndex >= question.options.length))) {
    return response.status(400).json({ error: "Invalid question or answer." });
  }
  db.prepare(`
    UPDATE attempt_answers SET selected_index = ? WHERE attempt_id = ? AND question_position = ?
  `).run(selectedIndex, attempt.id, position);
  response.json({ ok: true });
});

function submitAttempt(attempt, answers, expired, request) {
  const questions = JSON.parse(attempt.snapshot_json);
  const score = questions.reduce((sum, question) => {
    const answer = answers.find(item => item.position === question.position);
    return sum + (answer?.selectedIndex === question.correctIndex ? 1 : 0);
  }, 0);
  db.prepare(`
    UPDATE attempts SET status = ?, submitted_at = ?, score = ? WHERE id = ? AND status = 'in_progress'
  `).run(expired ? "expired" : "submitted", new Date().toISOString(), score, attempt.id);
  audit(expired ? "test_expired" : "test_submitted", attempt.user_id, {
    testId: attempt.test_id,
    attemptId: attempt.id,
    score
  }, request);
}

app.post("/api/attempts/:id/submit", (request, response) => {
  const attempt = db.prepare(`
    SELECT a.*, t.duration_minutes FROM attempts a JOIN tests t ON t.id = a.test_id
    WHERE a.id = ? AND a.user_id = ? AND a.status = 'in_progress'
  `).get(request.params.id, request.user.id);
  if (!attempt) return response.status(404).json({ error: "Active test session not found." });
  const answers = db.prepare(`
    SELECT question_position AS position, selected_index AS selectedIndex
    FROM attempt_answers WHERE attempt_id = ? ORDER BY question_position
  `).all(attempt.id);
  const deadline = new Date(attempt.started_at).getTime() + attempt.duration_minutes * 60000;
  submitAttempt(attempt, answers, Date.now() >= deadline, request);
  response.json({ result: resultForAttempt(attempt.id, request.user.id) });
});

function resultForAttempt(attemptId, userId) {
  const attempt = db.prepare(`
    SELECT a.*, t.title FROM attempts a JOIN tests t ON t.id = a.test_id
    WHERE a.id = ? AND a.user_id = ?
  `).get(attemptId, userId);
  if (!attempt || attempt.status === "in_progress") return null;
  const questions = JSON.parse(attempt.snapshot_json);
  const answers = db.prepare(`
    SELECT question_position AS position, selected_index AS selectedIndex
    FROM attempt_answers WHERE attempt_id = ? ORDER BY question_position
  `).all(attemptId);
  return {
    id: attempt.id,
    title: attempt.title,
    score: attempt.score,
    total: questions.length,
    startedAt: attempt.started_at,
    submittedAt: attempt.submitted_at,
    status: attempt.status,
    questions: questions.map(question => {
      const answer = answers.find(item => item.position === question.position);
      return {
        ...question,
        selectedIndex: answer?.selectedIndex ?? null,
        isCorrect: answer?.selectedIndex === question.correctIndex
      };
    })
  };
}

app.get("/api/results", (request, response) => {
  if (request.user.role === "student") {
    const attempts = db.prepare(`
      SELECT id FROM attempts WHERE user_id = ? AND status != 'in_progress'
      ORDER BY submitted_at DESC
    `).all(request.user.id);
    return response.json({ results: attempts.map(attempt => resultForAttempt(attempt.id, request.user.id)) });
  }
  if (!["system_admin", "test_admin", "instructor"].includes(request.user.role)) {
    return response.status(403).json({ error: "You do not have permission to view results." });
  }
  const filter = String(request.query.search || "").trim();
  const rows = db.prepare(`
    SELECT a.id, a.user_id FROM attempts a JOIN users u ON u.id = a.user_id
    WHERE a.status != 'in_progress' AND (? = '' OR
      u.email LIKE ? OR u.first_name LIKE ? OR u.last_name LIKE ? OR CAST(a.test_id AS TEXT) = ?)
    ORDER BY a.submitted_at DESC LIMIT 1000
  `).all(filter, `%${filter}%`, `%${filter}%`, `%${filter}%`, filter);
  const results = rows.map(row => {
    const result = resultForAttempt(row.id, row.user_id);
    const user = db.prepare("SELECT email, first_name, last_name, student_id FROM users WHERE id = ?")
      .get(row.user_id);
    return { ...result, student: user };
  });
  response.json({ results });
});

app.get("/api/results/export.csv", requireRoles("system_admin", "test_admin", "instructor"), (request, response) => {
  const results = db.prepare(`
    SELECT u.email, u.first_name, u.last_name, u.student_id, t.title,
           a.score, a.started_at, a.submitted_at, a.status
    FROM attempts a JOIN users u ON u.id = a.user_id JOIN tests t ON t.id = a.test_id
    WHERE a.status != 'in_progress' ORDER BY a.submitted_at DESC
  `).all();
  const quote = value => {
    const text = String(value ?? "");
    const safeText = /^[\u0000-\u0020\uFEFF]*[=+\-@]/.test(text) ? `'${text}` : text;
    return `"${safeText.replace(/"/g, '""')}"`;
  };
  const rows = [
    ["Email", "First name", "Last name", "Student ID", "Test", "Score", "Started at", "Submitted at", "Status"],
    ...results.map(row => [
      row.email, row.first_name, row.last_name, row.student_id, row.title,
      row.score, row.started_at, row.submitted_at, row.status
    ])
  ];
  response.type("text/csv").attachment("test-results.csv")
    .send("\uFEFF" + rows.map(row => row.map(quote).join(",")).join("\r\n"));
});

app.get("/api/results/export.xlsx", requireRoles("system_admin", "test_admin", "instructor"), async (request, response, next) => {
  try {
    const workbook = new ExcelJS.Workbook();
    const sheet = workbook.addWorksheet("Results");
    sheet.addRow(["Email", "First name", "Last name", "Student ID", "Test", "Score", "Started at", "Submitted at", "Status"]);
    db.prepare(`
      SELECT u.email, u.first_name, u.last_name, u.student_id, t.title,
             a.score, a.started_at, a.submitted_at, a.status
      FROM attempts a JOIN users u ON u.id = a.user_id JOIN tests t ON t.id = a.test_id
      WHERE a.status != 'in_progress' ORDER BY a.submitted_at DESC
    `).all().forEach(row => sheet.addRow([
      row.email, row.first_name, row.last_name, row.student_id, row.title,
      row.score, row.started_at, row.submitted_at, row.status
    ]));
    response.type("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    response.attachment("test-results.xlsx");
    response.send(await workbook.xlsx.writeBuffer());
  } catch (error) {
    next(error);
  }
});

app.get("/api/admin/users", requireRoles("system_admin"), (request, response) => {
  const users = db.prepare(`
    SELECT id, email, first_name, last_name, student_id, role, active, mfa_enabled, created_at
    FROM users ORDER BY id DESC
  `).all();
  response.json({ users });
});

app.post("/api/admin/users", requireRoles("system_admin"), async (request, response, next) => {
  try {
    const { email, firstName, lastName, studentId, role, password } = request.body;
    if (!String(email || "").includes("@") || !String(firstName || "").trim() ||
        !String(lastName || "").trim() || !roles.has(role) || !passwordIsValid(password)) {
      return response.status(400).json({
        error: "Enter a valid email, first and last name, role, and a password meeting the security requirements."
      });
    }
    const passwordHash = await argon2.hash(password, { type: argon2.argon2id });
    const result = db.prepare(`
      INSERT INTO users(email, first_name, last_name, student_id, role, password_hash)
      VALUES (?, ?, ?, ?, ?, ?)
    `).run(
      String(email).trim().toLowerCase(), String(firstName).trim(), String(lastName).trim(),
      String(studentId || "").trim() || null, role, passwordHash
    );
    const userId = Number(result.lastInsertRowid);
    audit("user_created", request.user.id, { userId, role }, request);
    response.status(201).json({ id: userId });
  } catch (error) {
    if (error.code === "SQLITE_CONSTRAINT_UNIQUE") {
      return response.status(409).json({ error: "An account with that email already exists." });
    }
    next(error);
  }
});

app.patch("/api/admin/users/:id/password", requireRoles("system_admin"), async (request, response, next) => {
  try {
    const userId = Number(request.params.id);
    const password = String(request.body.password || "");
    if (!passwordIsValid(password)) {
      return response.status(400).json({
        error: "Use at least 12 characters, including uppercase, lowercase, a number, and a symbol."
      });
    }
    const passwordHash = await argon2.hash(password, { type: argon2.argon2id });
    const result = db.prepare(`
      UPDATE users SET password_hash = ?, failed_logins = 0, locked_until = NULL
      WHERE id = ?
    `).run(passwordHash, userId);
    if (!result.changes) return response.status(404).json({ error: "User not found." });
    db.prepare("DELETE FROM login_attempts WHERE email = (SELECT email FROM users WHERE id = ?)")
      .run(userId);
    db.prepare("DELETE FROM sessions WHERE user_id = ?").run(userId);
    audit("user_password_reset", request.user.id, { userId }, request);
    response.json({ ok: true });
  } catch (error) {
    next(error);
  }
});

app.patch("/api/admin/users/:id/active", requireRoles("system_admin"), (request, response) => {
  const userId = Number(request.params.id);
  if (userId === request.user.id) {
    return response.status(400).json({ error: "You cannot deactivate your own account." });
  }
  const active = request.body.active ? 1 : 0;
  const result = db.prepare("UPDATE users SET active = ?, deactivated_at = ? WHERE id = ?")
    .run(active, active ? null : new Date().toISOString(), userId);
  if (!result.changes) return response.status(404).json({ error: "User not found." });
  if (!active) {
    db.prepare("DELETE FROM sessions WHERE user_id = ?").run(userId);
    const attempts = db.prepare(`
      SELECT a.*, t.duration_minutes FROM attempts a JOIN tests t ON t.id = a.test_id
      WHERE a.user_id = ? AND a.status = 'in_progress'
    `).all(userId);
    attempts.forEach(attempt => {
      const answers = db.prepare(`
        SELECT question_position AS position, selected_index AS selectedIndex
        FROM attempt_answers WHERE attempt_id = ?
      `).all(attempt.id);
      submitAttempt(attempt, answers, true, request);
    });
  }
  audit(active ? "user_activated" : "user_deactivated", request.user.id, { userId }, request);
  response.json({ ok: true });
});

app.get("/api/admin/tests", requireRoles("system_admin", "test_admin"), (request, response) => {
  const tests = db.prepare("SELECT * FROM tests ORDER BY id DESC").all().map(test => ({
    ...test,
    questions: db.prepare(`
      SELECT position, prompt, options_json, correct_index FROM questions
      WHERE test_id = ? ORDER BY position
    `).all(test.id).map(question => ({
      prompt: question.prompt,
      options: JSON.parse(question.options_json),
      correctIndex: question.correct_index
    }))
  }));
  response.json({ tests });
});

app.post("/api/admin/tests", requireRoles("system_admin", "test_admin"), async (request, response, next) => {
  try {
    const title = String(request.body.title || "").trim();
    const duration = Number(request.body.durationMinutes || 60);
    const questions = validateQuestions(request.body.questions);
    if (!title || title.length > 200 || !Number.isInteger(duration) || duration < 1 || duration > 480) {
      return response.status(400).json({ error: "Enter a test title and a duration between 1 and 480 minutes." });
    }
    db.exec("BEGIN IMMEDIATE");
    const result = db.prepare(`
      INSERT INTO tests(title, duration_minutes, created_by) VALUES (?, ?, ?)
    `).run(title, duration, request.user.id);
    const testId = Number(result.lastInsertRowid);
    const insert = db.prepare(`
      INSERT INTO questions(test_id, position, prompt, options_json, correct_index)
      VALUES (?, ?, ?, ?, ?)
    `);
    questions.forEach((question, index) => insert.run(
      testId, index, question.prompt, JSON.stringify(question.options), question.correctIndex
    ));
    db.exec("COMMIT");
    audit("test_created", request.user.id, { testId, questionCount: questions.length }, request);
    response.status(201).json({ id: testId });
  } catch (error) {
    rollbackIfOpen();
    if (error instanceof Error && !error.code) {
      return response.status(400).json({ error: error.message });
    }
    next(error);
  }
});

app.put("/api/admin/tests/:id", requireRoles("system_admin", "test_admin"), (request, response, next) => {
  try {
    const testId = Number(request.params.id);
    const title = String(request.body.title || "").trim();
    const duration = Number(request.body.durationMinutes || 60);
    const questions = validateQuestions(request.body.questions);
    if (!title || title.length > 200 || !Number.isInteger(duration) || duration < 1 || duration > 480) {
      return response.status(400).json({ error: "Enter a test title and a duration between 1 and 480 minutes." });
    }
    if (db.prepare("SELECT 1 FROM attempts WHERE test_id = ? AND status = 'in_progress'").get(testId)) {
      return response.status(409).json({ error: "This test cannot be edited while a student is taking it." });
    }
    db.exec("BEGIN IMMEDIATE");
    const result = db.prepare("UPDATE tests SET title = ?, duration_minutes = ? WHERE id = ?")
      .run(title, duration, testId);
    if (!result.changes) {
      db.exec("ROLLBACK");
      return response.status(404).json({ error: "Test not found." });
    }
    db.prepare("DELETE FROM questions WHERE test_id = ?").run(testId);
    const insert = db.prepare(`
      INSERT INTO questions(test_id, position, prompt, options_json, correct_index)
      VALUES (?, ?, ?, ?, ?)
    `);
    questions.forEach((question, index) => insert.run(
      testId, index, question.prompt, JSON.stringify(question.options), question.correctIndex
    ));
    db.exec("COMMIT");
    audit("test_updated", request.user.id, { testId }, request);
    response.json({ ok: true });
  } catch (error) {
    rollbackIfOpen();
    if (error instanceof Error && !error.code) {
      return response.status(400).json({ error: error.message });
    }
    next(error);
  }
});

app.delete("/api/admin/tests/:id", requireRoles("system_admin", "test_admin"), (request, response) => {
  const testId = Number(request.params.id);
  const result = db.prepare("UPDATE tests SET active = 0 WHERE id = ? AND active = 1").run(testId);
  if (!result.changes) return response.status(404).json({ error: "Active test not found." });
  audit("test_archived", request.user.id, { testId }, request);
  response.json({ ok: true });
});

app.patch("/api/admin/tests/:id/active", requireRoles("system_admin", "test_admin"), (request, response) => {
  const testId = Number(request.params.id);
  const active = request.body.active ? 1 : 0;
  const result = db.prepare("UPDATE tests SET active = ? WHERE id = ?").run(active, testId);
  if (!result.changes) return response.status(404).json({ error: "Test not found." });
  audit(active ? "test_activated" : "test_archived", request.user.id, { testId }, request);
  response.json({ ok: true });
});

app.post("/api/admin/tests/import", requireRoles("system_admin", "test_admin"), async (request, response, next) => {
  try {
    const { title, durationMinutes, spreadsheetBase64 } = request.body;
    if (typeof spreadsheetBase64 !== "string" || spreadsheetBase64.length > 2_800_000) {
      return response.status(400).json({ error: "Choose an Excel file smaller than 2 MB." });
    }
    const spreadsheet = Buffer.from(spreadsheetBase64, "base64");
    if (spreadsheet.length > 2 * 1024 * 1024) {
      return response.status(400).json({ error: "Choose an Excel file smaller than 2 MB." });
    }
    const workbook = new ExcelJS.Workbook();
    await workbook.xlsx.load(spreadsheet);
    const sheet = workbook.worksheets[0];
    if (!sheet) return response.status(400).json({ error: "The Excel file has no worksheet." });
    if (sheet.rowCount > 201 || sheet.columnCount > 5) {
      return response.status(400).json({ error: "The Excel sheet may contain at most 200 questions and five columns." });
    }
    const header = sheet.getRow(1).values.slice(1).map(value =>
      String(value || "").trim().toLowerCase()
    );
    const requiredHeaders = ["question", "option a", "option b", "option c", "correct answer"];
    if (requiredHeaders.some(name => !header.includes(name))) {
      return response.status(400).json({
        error: "The first row must contain: Question, Option A, Option B, Option C, Correct Answer."
      });
    }
    const indexes = Object.fromEntries(requiredHeaders.map(name => [name, header.indexOf(name) + 1]));
    const rows = [];
    for (let rowNumber = 2; rowNumber <= sheet.rowCount; rowNumber++) {
      const row = sheet.getRow(rowNumber);
      if (row.values.slice(1).every(value => value === null || value === undefined || value === "")) continue;
      rows.push({
        prompt: row.getCell(indexes.question).text,
        optionA: row.getCell(indexes["option a"]).text,
        optionB: row.getCell(indexes["option b"]).text,
        optionC: row.getCell(indexes["option c"]).text,
        correctAnswer: row.getCell(indexes["correct answer"]).text
      });
    }
    const normalized = rows.map(row => ({
      prompt: row.prompt,
      options: [row.optionA, row.optionB, row.optionC],
      correctIndex: ["A", "B", "C"].indexOf(String(row.correctAnswer || "").trim().toUpperCase())
    }));
    const questions = validateQuestions(normalized);
    const name = String(title || "").trim();
    const duration = Number(durationMinutes || 60);
    if (!name || !Number.isInteger(duration) || duration < 1 || duration > 480) {
      return response.status(400).json({ error: "Enter a test title and a duration between 1 and 480 minutes." });
    }
    db.exec("BEGIN IMMEDIATE");
    const result = db.prepare("INSERT INTO tests(title, duration_minutes, created_by) VALUES (?, ?, ?)")
      .run(name, duration, request.user.id);
    const testId = Number(result.lastInsertRowid);
    const insert = db.prepare(`
      INSERT INTO questions(test_id, position, prompt, options_json, correct_index)
      VALUES (?, ?, ?, ?, ?)
    `);
    questions.forEach((question, index) => insert.run(
      testId, index, question.prompt, JSON.stringify(question.options), question.correctIndex
    ));
    db.exec("COMMIT");
    audit("test_imported", request.user.id, { testId, questionCount: questions.length }, request);
    response.status(201).json({ id: testId });
  } catch (error) {
    rollbackIfOpen();
    if (error instanceof Error && !error.code) {
      return response.status(400).json({ error: error.message });
    }
    next(error);
  }
});

app.post("/api/admin/tests/:id/qr", requireRoles("system_admin", "test_admin"), async (request, response, next) => {
  try {
    const testId = Number(request.params.id);
    const test = db.prepare("SELECT id FROM tests WHERE id = ? AND active = 1").get(testId);
    if (!test) return response.status(404).json({ error: "Active test not found." });
    const lifetimeMinutes = Number(request.body.lifetimeMinutes || 30);
    if (!Number.isInteger(lifetimeMinutes) || lifetimeMinutes < 1 || lifetimeMinutes > 1440) {
      return response.status(400).json({ error: "QR code lifetime must be between 1 minute and 24 hours." });
    }
    if (process.env.NODE_ENV === "production" && !process.env.PUBLIC_BASE_URL) {
      return response.status(500).json({ error: "Set PUBLIC_BASE_URL to the HTTPS site address before creating QR codes." });
    }
    const token = crypto.randomBytes(32).toString("base64url");
    const expiresAt = Date.now() + lifetimeMinutes * 60000;
    db.prepare("INSERT INTO qr_tokens(token_hash, test_id, created_by, expires_at) VALUES (?, ?, ?, ?)")
      .run(hashToken(token), testId, request.user.id, expiresAt);
    const baseUrl = String(process.env.PUBLIC_BASE_URL || `${request.protocol}://${request.get("host")}`)
      .replace(/\/+$/, "");
    const url = `${baseUrl}/?qr=${encodeURIComponent(token)}`;
    const qrDataUrl = await QRCode.toDataURL(url, { errorCorrectionLevel: "M", margin: 2, width: 280 });
    audit("qr_created", request.user.id, { testId, expiresAt }, request);
    response.status(201).json({ url, qrDataUrl, expiresAt });
  } catch (error) {
    next(error);
  }
});

app.get("/api/admin/audit", requireRoles("system_admin"), (request, response) => {
  const events = db.prepare(`
    SELECT a.id, u.email, a.event_type, a.details, a.ip_address, a.created_at
    FROM audit_events a LEFT JOIN users u ON u.id = a.user_id
    ORDER BY a.id DESC LIMIT 500
  `).all().map(event => ({ ...event, details: JSON.parse(event.details) }));
  response.json({ events });
});

app.post("/api/admin/retention/run", requireRoles("system_admin"), (request, response) => {
  const result = runRetentionCleanup();
  audit("retention_cleanup_requested", request.user.id, result, request);
  response.json(result);
});

app.get("/api/admin/backup", requireRoles("system_admin"), async (request, response, next) => {
  try {
    const filename = `student-test-backup-${new Date().toISOString().replace(/[:.]/g, "-")}.sqlite`;
    const destination = path.join(os.tmpdir(), filename);
    await db.backup(destination);
    audit("database_backup_created", request.user.id, { filename }, request);
    response.download(destination, filename, error => {
      fs.unlink(destination, unlinkError => {
        if (unlinkError && unlinkError.code !== "ENOENT") {
          console.error("Could not remove temporary backup:", unlinkError);
        }
      });
      if (error) console.error("Backup download failed:", error);
    });
  } catch (error) {
    next(error);
  }
});

app.get("/api/admin/backup/encryption-key", requireRoles("system_admin"), (request, response) => {
  audit("database_encryption_key_exported", request.user.id, {}, request);
  response.type("application/octet-stream")
    .attachment("app-encryption.key")
    .send(encryptionKey);
});

app.get("/api/me/export", (request, response) => {
  const attempts = db.prepare(`
    SELECT id FROM attempts WHERE user_id = ? AND status != 'in_progress' ORDER BY submitted_at
  `).all(request.user.id).map(attempt => resultForAttempt(attempt.id, request.user.id));
  audit("data_exported", request.user.id, {}, request);
  response.json({
    user: {
      email: request.user.email,
      firstName: request.user.first_name,
      lastName: request.user.last_name,
      studentId: request.user.student_id
    },
    results: attempts
  });
});

app.use((error, request, response, _next) => {
  console.error(error);
  if (response.headersSent) return;
  response.status(500).json({ error: "An unexpected server error occurred." });
});

async function start() {
  await seedInitialData();
  if (process.env.NODE_ENV === "production" &&
      (!process.env.PUBLIC_BASE_URL || !process.env.PUBLIC_BASE_URL.startsWith("https://"))) {
    throw new Error("Production requires PUBLIC_BASE_URL to use https://.");
  }
  runRetentionCleanup();
  setInterval(runRetentionCleanup, 24 * 60 * 60 * 1000).unref();
  app.listen(port, process.env.NODE_ENV === "production" ? "127.0.0.1" : "0.0.0.0", () => {
    console.log(`Student Test is available at http://localhost:${port}`);
    if (process.env.NODE_ENV !== "production") {
      console.log("Development mode uses HTTP. Do not expose it to the public internet.");
    }
  });
}

start().catch(error => {
  console.error("Could not start Student Test:", error);
  process.exitCode = 1;
});
