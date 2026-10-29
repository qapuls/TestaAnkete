# Student Test

Student Test is a locally runnable web application prototype. Its interface supports English, Russian, and Latvian, with the selected language and light/dark theme saved in the browser. It provides accounts and roles, test administration, Excel question import, one-time QR access, timed test sessions, server-side scoring, answer review, result export, audit events, MFA setup for administrators, and SQLite persistence.

This is a functional development MVP, **not a production-ready deployment**. See [production limitations](#production-limitations) before using personal or examination data.

## Run on Windows

Install Node.js 22.13 or later. Open Command Prompt in `student-test-electron` and run:

```text
npm install
npm run web
```

Open [http://localhost:3000](http://localhost:3000). On first start, the application creates a system administrator account and a demonstration test. The one-time administrator password is printed in the server terminal. It is not stored in source code. Sign in, change the password, enable MFA under **Security**, and create student accounts under **Users**.

Stop the server with Ctrl+C. The local database and encryption key are stored in the ignored `student-test-electron/data` directory; do not delete or publish it.

## Use the application

1. Sign in as the system administrator and create individual student accounts. Passwords must be at least 12 characters and include uppercase and lowercase letters, a number, and a symbol.
2. Create a test or import an `.xlsx` workbook using the **Download Excel template** link. The first worksheet must have columns `Question`, `Option A`, `Option B`, `Option C`, and `Correct Answer` (A, B, or C).
3. Use **Create QR** to generate a single-use access code. It expires after 30 minutes. Set `PUBLIC_BASE_URL` when generating a link that must be reachable from another device.
4. The student opens the QR link, signs in, and starts the test. Answers are saved to the server as they are selected. After submission, the server grades the attempt and shows the score and answer review.
5. Administrators and instructors can filter results and export CSV or Excel. The system administrator can manage users, inspect audit events, and download a database backup.

Use the language selector and theme button in the top-right corner to change the interface. Both preferences are stored locally in the current browser.

## Configuration

Environment variables:

- `PORT` — HTTP port (default `3000`).
- `DATA_DIRECTORY` — location for the SQLite database, encryption key, and backups (default `student-test-electron/data`).
- `ADMIN_EMAIL` and `ADMIN_PASSWORD` — optional initial administrator credentials. The password must satisfy the password policy. They are only used when initializing an empty database.
- `APP_ENCRYPTION_KEY` — optional base64-encoded 32-byte key for encrypting MFA secrets. If omitted, a local key is generated in `DATA_DIRECTORY`; preserve it with the database backups.
- `PUBLIC_BASE_URL` — public HTTPS URL used in generated QR codes (for example `https://tests.example.edu`).
- `NODE_ENV=production` — enables secure cookies and HSTS. Use only behind a correctly configured HTTPS reverse proxy.

Example PowerShell setup for a local run (set a private password in your own terminal):

```powershell
$env:ADMIN_EMAIL = "admin@example.edu"
$env:ADMIN_PASSWORD = "Use-A-Unique-Password-123!"
npm run web
```

## Data and security

- Passwords use Argon2id hashes. Login is temporarily locked after five failed attempts. Sessions use random server-side tokens; state-changing requests require a CSRF token.
- Role checks distinguish system administrators, test administrators, instructors/observers, and students. MFA can be enabled for administrator accounts with an authenticator app.
- The application uses parameterized SQL, validates test and answer input on the server, withholds correct answers during the test, enforces one active test per student, saves start/end times, applies time limits, and blocks retakes after submission.
- QR tokens are random, single-use, time-limited, and contain no student details. Student identity still requires sign-in.
- Results are retained for five years; inactive accounts are anonymized after twelve months. Authentication and administrator audit events use separate retention periods.
- Backups are manual downloads in this MVP. Store both the database backup and its matching encryption key in a restricted, separate location. Test restoration before relying on backups.

## Production limitations

Do not expose the development server directly to the internet. Before production use, an institution must:

- deploy on Ubuntu behind Nginx or Apache with a valid TLS certificate, firewalling, HTTPS redirects, secure environment-secret management, and `PUBLIC_BASE_URL` set to the HTTPS origin;
- migrate SQLite to PostgreSQL for concurrent institutional use, then test and demonstrate at least 100 simultaneous students;
- configure independent, scheduled, encrypted backups and verify restore procedures and backup retention;
- integrate the institution's identity provider or an approved account provisioning and recovery process; this MVP has no email verification, password-reset email, or RTU Entra ID integration;
- review privacy notices, lawful basis, access controls, retention, incident response, and GDPR compliance with the institution's data-protection officer;
- perform a security assessment, functional/accessibility checks, cross-browser testing, and load testing.

The local application and its QR workflow use plain HTTP on localhost by default. This is for development/testing only. The existing Electron files are a separate desktop prototype; `npm run web` is the current web application.

## Java CSV utility

`conf.java` is a separate utility that prints CSV questions; it is not connected to the web application. Run it from the repository root with Java 8 or later:

```text
mkdir out
javac -d out conf.java
java -cp out conf
```
