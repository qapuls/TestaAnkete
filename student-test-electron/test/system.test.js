"use strict";

const assert = require("node:assert/strict");
const { spawn } = require("node:child_process");
const crypto = require("node:crypto");
const fs = require("node:fs/promises");
const net = require("node:net");
const os = require("node:os");
const path = require("node:path");
const { once } = require("node:events");
const { test } = require("node:test");
const ExcelJS = require("exceljs");
const { authenticator } = require("otplib");

const serverPath = path.resolve(__dirname, "..", "server.js");
const administrator = {
  email: "admin@example.test",
  password: "Test-Administrator-2045!"
};
const student = {
  email: "student@example.test",
  password: "Test-Student-2045!"
};

async function availablePort() {
  const server = net.createServer();
  server.listen(0, "127.0.0.1");
  await once(server, "listening");
  const port = server.address().port;
  await new Promise((resolve, reject) => server.close(error => error ? reject(error) : resolve()));
  return port;
}

async function requestJson(baseUrl, session, url, options = {}) {
  const headers = { ...(options.headers || {}) };
  if (session) {
    headers.Cookie = session.cookies;
    if (options.method && options.method !== "GET") headers["X-CSRF-Token"] = session.csrf;
  }
  if (options.body && typeof options.body !== "string") {
    headers["Content-Type"] = "application/json";
    options.body = JSON.stringify(options.body);
  }
  const response = await fetch(`${baseUrl}${url}`, { ...options, headers });
  const body = await response.json();
  return { response, body };
}

async function signIn(baseUrl, credentials, otp) {
  const { response, body } = await requestJson(baseUrl, null, "/api/login", {
    method: "POST",
    body: { ...credentials, ...(otp ? { otp } : {}) }
  });
  const cookies = response.headers.getSetCookie()
    .map(value => value.split(";")[0])
    .join("; ");
  return { response, body, session: { cookies, csrf: body.csrfToken } };
}

test("web system supports authenticated authoring, one-time QR tests, grading and administration", {
  timeout: 60_000
}, async () => {
  const directory = await fs.mkdtemp(path.join(os.tmpdir(), "student-test-system-"));
  const port = await availablePort();
  const baseUrl = `http://127.0.0.1:${port}`;
  const child = spawn(process.execPath, [serverPath], {
    cwd: path.dirname(serverPath),
    env: {
      ...process.env,
      PORT: String(port),
      DATA_DIRECTORY: directory,
      ADMIN_EMAIL: administrator.email,
      ADMIN_PASSWORD: administrator.password
    },
    stdio: ["ignore", "pipe", "pipe"]
  });
  let serverOutput = "";
  child.stdout.on("data", chunk => { serverOutput += chunk.toString(); });
  child.stderr.on("data", chunk => { serverOutput += chunk.toString(); });

  try {
    let healthy = false;
    for (let attempt = 0; attempt < 100; attempt++) {
      if (child.exitCode !== null) {
        assert.fail(`Server exited during startup:\n${serverOutput}`);
      }
      try {
        const response = await fetch(`${baseUrl}/health`);
        healthy = response.ok;
        if (healthy) break;
      } catch {
        await new Promise(resolve => setTimeout(resolve, 100));
      }
    }
    assert.equal(healthy, true, `Server failed to start:\n${serverOutput}`);

    const adminLogin = await signIn(baseUrl, administrator);
    assert.equal(adminLogin.response.status, 200, `${JSON.stringify(adminLogin.body)}\n${serverOutput}`);
    assert.equal(adminLogin.body.user.role, "system_admin");
    const admin = adminLogin.session;

    const forbiddenWithoutCsrf = await requestJson(baseUrl, {
      cookies: admin.cookies,
      csrf: "invalid-token"
    }, "/api/admin/users", {
      method: "POST",
      body: { email: "ignored@example.test" }
    });
    assert.equal(forbiddenWithoutCsrf.response.status, 403);

    const createStudent = await requestJson(baseUrl, admin, "/api/admin/users", {
      method: "POST",
      body: {
        email: student.email,
        firstName: "Sample",
        lastName: "Student",
        studentId: "ST-1001",
        role: "student",
        password: student.password
      }
    });
    assert.equal(createStudent.response.status, 201);

    const workbook = new ExcelJS.Workbook();
    const sheet = workbook.addWorksheet("Questions");
    sheet.addRow(["Question", "Option A", "Option B", "Option C", "Correct Answer"]);
    sheet.addRow(["What is 2 + 2?", "3", "4", "5", "B"]);
    const spreadsheetBase64 = (await workbook.xlsx.writeBuffer()).toString("base64");
    const importTest = await requestJson(baseUrl, admin, "/api/admin/tests/import", {
      method: "POST",
      body: { title: "Imported integration test", durationMinutes: 10, spreadsheetBase64 }
    });
    assert.equal(importTest.response.status, 201);
    const testId = importTest.body.id;

    const qrResult = await requestJson(baseUrl, admin, `/api/admin/tests/${testId}/qr`, {
      method: "POST",
      body: { lifetimeMinutes: 10 }
    });
    assert.equal(qrResult.response.status, 201);
    assert.match(qrResult.body.qrDataUrl, /^data:image\/png;base64,/);

    const studentLogin = await signIn(baseUrl, student);
    assert.equal(studentLogin.response.status, 200);
    const studentSession = studentLogin.session;
    const claimQr = await requestJson(baseUrl, studentSession, "/api/qr/claim", {
      method: "POST",
      body: { token: new URL(qrResult.body.url).searchParams.get("qr") }
    });
    assert.equal(claimQr.response.status, 200);

    const tests = await requestJson(baseUrl, studentSession, "/api/tests");
    assert.equal(tests.response.status, 200);
    assert.equal(tests.body.tests.find(item => item.id === testId).already_completed, 0);

    const startAttempt = await requestJson(baseUrl, studentSession, "/api/attempts", {
      method: "POST",
      body: { testId }
    });
    assert.equal(startAttempt.response.status, 201);
    assert.equal("correctIndex" in startAttempt.body.attempt.questions[0], false);
    assert.equal(startAttempt.body.attempt.questions[0].position, 0);

    const secondQr = await requestJson(baseUrl, admin, `/api/admin/tests/${testId}/qr`, {
      method: "POST",
      body: { lifetimeMinutes: 10 }
    });
    const secondClaim = await requestJson(baseUrl, studentSession, "/api/qr/claim", {
      method: "POST",
      body: { token: new URL(secondQr.body.url).searchParams.get("qr") }
    });
    assert.equal(secondClaim.response.status, 200);
    const concurrentAttempt = await requestJson(baseUrl, studentSession, "/api/attempts", {
      method: "POST",
      body: { testId }
    });
    assert.equal(concurrentAttempt.response.status, 409);

    const saveAnswer = await requestJson(
      baseUrl,
      studentSession,
      `/api/attempts/${startAttempt.body.attempt.id}/answers/0`,
      { method: "PUT", body: { selectedIndex: 1 } }
    );
    assert.equal(saveAnswer.response.status, 200);
    const submit = await requestJson(
      baseUrl,
      studentSession,
      `/api/attempts/${startAttempt.body.attempt.id}/submit`,
      { method: "POST", body: {} }
    );
    assert.equal(submit.response.status, 200);
    assert.equal(submit.body.result.score, 1);
    assert.equal(submit.body.result.total, 1);
    assert.equal(submit.body.result.questions[0].selectedIndex, 1);
    assert.equal(submit.body.result.questions[0].isCorrect, true);

    const immutableAnswer = await requestJson(
      baseUrl,
      studentSession,
      `/api/attempts/${startAttempt.body.attempt.id}/answers/0`,
      { method: "PUT", body: { selectedIndex: 0 } }
    );
    assert.equal(immutableAnswer.response.status, 404);
    const repeatAttempt = await requestJson(baseUrl, studentSession, "/api/attempts", {
      method: "POST",
      body: { testId }
    });
    assert.equal(repeatAttempt.response.status, 409);
    const studentResults = await requestJson(baseUrl, studentSession, "/api/results");
    assert.equal(studentResults.body.results.length, 1);
    assert.equal(studentResults.body.results[0].score, 1);

    const studentForbidden = await requestJson(baseUrl, studentSession, "/api/admin/tests");
    assert.equal(studentForbidden.response.status, 403);
    const resultExport = await fetch(`${baseUrl}/api/results/export.xlsx`, {
      headers: { Cookie: admin.cookies }
    });
    assert.equal(resultExport.status, 200);
    assert.match(resultExport.headers.get("content-type"), /spreadsheetml/);

    const secondTest = await requestJson(baseUrl, admin, "/api/admin/tests", {
      method: "POST",
      body: {
        title: "Second test",
        durationMinutes: 5,
        questions: [{ prompt: "Pick A", options: ["A", "B", "C"], correctIndex: 0 }]
      }
    });
    assert.equal(secondTest.response.status, 201);

    const mfaSetup = await requestJson(baseUrl, admin, "/api/mfa/setup", {
      method: "POST",
      body: {}
    });
    assert.equal(mfaSetup.response.status, 200);
    assert.match(mfaSetup.body.qrDataUrl, /^data:image\/png;base64,/);
    const mfaEnable = await requestJson(baseUrl, admin, "/api/mfa/enable", {
      method: "POST",
      body: { otp: authenticator.generate(mfaSetup.body.secret) }
    });
    assert.equal(mfaEnable.response.status, 200);
    const mfaRequired = await signIn(baseUrl, administrator);
    assert.equal(mfaRequired.response.status, 401);
    assert.equal(mfaRequired.body.code, "MFA_REQUIRED");
    const mfaLogin = await signIn(baseUrl, administrator, authenticator.generate(mfaSetup.body.secret));
    assert.equal(mfaLogin.response.status, 200);
    assert.equal(mfaLogin.body.user.mfaEnabled, true);

    const eventLog = await requestJson(baseUrl, admin, "/api/admin/audit");
    assert.equal(eventLog.response.status, 200);
    assert.ok(eventLog.body.events.some(event => event.event_type === "test_submitted"));
  } finally {
    child.kill();
    await new Promise(resolve => {
      if (child.exitCode !== null) return resolve();
      child.once("exit", resolve);
      setTimeout(resolve, 3000).unref();
    });
    await fs.rm(directory, { recursive: true, force: true });
  }
});
