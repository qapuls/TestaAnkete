# Examiq

## Demo 3.2

The latest Windows demo uses a new vector identity and violet/graphite theme, direct role selection, EN/LV/RU interface localization and a three-language installer. Regression fixes and verification scope are documented in [the 3.2 review](docs/RELEASE-3.2.md). The installer remains at `release/Windows-x64/Examiq-Demo-Setup-x64.exe`.

## Assessment Studio 3.1 demo

The Windows demo now includes a manual question editor, four question formats, random question samples, shuffled variants, independent assessment duplication and saved previews. Demo Teachers can author tests. New assessments start empty rather than copying sample questions. See [the Studio workflow and architecture](docs/ASSESSMENT-STUDIO.md) for capabilities and the explicit demo/server boundary.

The current installer is in `release/Windows-x64/Examiq-Demo-Setup-x64.exe`. Rebuild it with `tools/build-windows.ps1` using .NET 10 with MAUI Windows and Inno Setup 6.

Examiq is a native .NET MAUI application for Windows and Android, backed by an optional ASP.NET Core API and PostgreSQL for institutional use. There is no browser-based user interface. **Try Demo works immediately without a server or internet connection.**

## What is implemented

- Four local demo roles: system administrator, test administrator, teacher/observer, and student. Ready-made accounts and tests are installed on first launch.
- A three-step onboarding flow: a clean welcome screen, one-tap demo role selection, then a workspace whose navigation is limited to the signed-in role.
- English, Latvian and Russian UI. The first launch follows the device language when it is Latvian or Russian; later language choices are saved locally and can be changed on Welcome or in Settings.
- Demo workspace persistence in a local SQLite database. Demo accounts, password hashes, tests, imported questions, QR invitations, active attempts, answer drafts and results survive closing and reopening the app. The System Administrator can restore the original sample workspace from Settings.
- Light and dark themes selected only in Examiq Settings; the app does not inherit the Windows or Android theme.
- Native Windows navigation/sidebar, responsive Android layout, branded Examiq icon, custom in-app confirmation and QR dialogs, and local notification banners.
- Windows and Android MAUI client, with sign-in, timed attempts, saved answer drafts, submission, automatic scoring and answer review.
- Server API with local JWT sign-in, BCrypt password hashes, role checks, throttling and a 15-minute lock after five failed password attempts.
- Microsoft Entra ID sign-in using the device-code flow. The API validates Microsoft identity tokens against the configured single tenant, maps exactly one assigned app role, and provisions or securely links the student/staff account on first sign-in.
- Local accounts are created by a system administrator; authenticated users can change passwords after providing the current password. Microsoft password recovery and MFA are managed by the institution.
- Test creation/editing/deactivation, `.xlsx` question import, configurable attempt limits, one active attempt per student, server-side time limits, and immutable submissions.
- Time-limited one-use QR tokens. QR images contain only the random invitation token; a student must sign in before redeeming it.
- Staff result filtering and CSV/Excel export.
- Ubuntu/Docker/Nginx deployment starter, HTTPS proxy configuration, and database migrations.

Demo data is local to this installation and is not synchronized to other devices or users. Demo sign-in is only a way to explore application roles; do not enter real personal or institution data.

Production Mode requires a real institutional API address. Examiq does not ship with or simulate a server. A tenant can use local accounts; Microsoft Entra ID is an optional institution-configured sign-in provider. Administrator MFA requires an Entra Conditional Access policy when Entra is enabled.

The backend is a deployment starter, not a production-certified service. Forgotten local passwords cannot yet be recovered; automated email verification, scheduled retention/anonymization, encrypted backup automation, 100-user load/security testing, and full GDPR operations require deployment and verification.

## Demo accounts

On the welcome screen select **Try Demo**, then choose one of the ready-made roles. No email or password is required to open a sample account:

- **Student** — take assigned tests and review submitted answers.
- **Teacher / Observer** — inspect and export student results.
- **Test Administrator** — create tests, import Excel questions and issue QR invitations.
- **System Administrator** — explore all demo administration features and create local demo users.

An optional **Create a local demo student** path registers another student on this device. Demo passwords are PBKDF2-hashed. Demo users and content are stored in the app's local SQLite database and remain available after restart. **Settings → Reset demo data** restores the original sample accounts and tests.

## Microsoft 365 / Entra ID setup

The server accepts Entra ID tokens only when both `Authentication__Entra__TenantId` and `Authentication__Entra__ClientId` are configured. The client asks for those public IDs; it never asks for or stores a Microsoft password or client secret.

1. In the institution's Microsoft Entra tenant, register a **single-tenant public client** application and enable the device-code public-client flow.
2. Add the delegated Microsoft Graph `User.Read` permission and grant the institution's required consent.
3. Define and assign exactly one application role to each allowed account/group. Role values must be `SystemAdministrator`, `TestAdministrator`, `Teacher`, or `Student`. Require assignment to the enterprise application so unassigned users and guests cannot self-register.
4. Configure the API with the tenant GUID and this public client application's client-ID GUID. For example, set `Authentication__Entra__TenantId` and `Authentication__Entra__ClientId` in the API environment; do not put secrets in `appsettings.json`.
5. In the client, connect to the HTTPS API, enter the same tenant/client IDs, follow the device-code prompt in a browser, and approve sign-in.
6. Apply administrator MFA with the tenant's Conditional Access policy for the assigned administrator roles.

The API verifies the token signature, Microsoft issuer, tenant, audience, expiry and signing algorithm before provisioning/linking an account. Existing local accounts are linked only if the verified institutional email and assigned role match. No Microsoft tenant credentials are included in this repository, so live sign-in must be configured by the institution.

## Main database tables

`Users` holds local password hashes or Entra tenant/object identifiers and the assigned role. `Quizzes` and `Questions` hold test settings and the imported answer key. `QuizInvites` stores only the SHA-256 hash of each one-use token and its expiry/redemption fields. `Attempts` and `AttemptAnswers` preserve submissions and question snapshots. `AuditEvents` records authentication, invitation, test and administrator events. EF Core migrations create and update the schema.

## Excel question format

Import an `.xlsx` workbook with a worksheet named `Questions`. Row 1 is a header; each subsequent row contains:

| A | B | C | D | E | F |
|---|---|---|---|---|---|
| Question | Option A | Option B | Option C | Option D | Correct option (`A`-`D`) |

Imports replace the question set for the selected test. The API accepts up to 200 questions per test and 10 MB per file. The offline demo uses the same columns and validates the workbook locally.

## Try the app without a server

1. Start Examiq and select **Try Demo**, then choose **Test Administrator** or **System Administrator**.
2. Create a test, import a workbook, and issue a one-use QR code.
3. Switch roles and choose **Student**. Paste the invitation code, or scan the QR code on Android, then start the test.
4. Submit the test to see the score and answer-by-answer review. Switch to **Teacher / observer** to filter and export demo results.

The demo is deliberately not a substitute for real authentication. Its sample accounts and test records are stored only in Examiq's local application data and never sync to an institution.

## API configuration

The API requires:

- `ConnectionStrings__Database` or `DATABASE_URL`: PostgreSQL connection string.
- `Authentication__SigningKey` or `JWT_SIGNING_KEY`: at least 32 UTF-8 bytes of random key material.
- `Authentication__Entra__TenantId` and `Authentication__Entra__ClientId`: optional Microsoft Entra tenant and public client IDs; set both to enable Office sign-in.
- `BOOTSTRAP_ADMIN_EMAIL` and `BOOTSTRAP_ADMIN_PASSWORD`: optional together; when set, an initial system administrator is created if the email is not already present. The password must have at least 12 characters with uppercase, lowercase, a digit, and a symbol.

Never commit production credentials or the `.env` file.

## Build the applications

Install the .NET 10 SDK. To build the API and Windows client:

```powershell
dotnet build src\StudentTesting.Api\StudentTesting.Api.csproj
dotnet build src\StudentTesting.Client\StudentTesting.Client.csproj -f net10.0-windows10.0.19041.0
```

To publish the self-contained Windows app and create an installer:

```powershell
dotnet publish src\StudentTesting.Client\StudentTesting.Client.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained true -p:TargetFrameworks=net10.0-windows10.0.19041.0 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" installer\StudentTesting.iss
```

The installer is written to `artifacts\Examiq-Setup-x64.exe`. It includes the application icon, lets the user choose the install folder, creates a Start-menu entry and offers a desktop shortcut. Settings and local demo data are kept outside the installation directory, so an application upgrade does not replace them. The installer does not install or host a backend. On first launch select **Try Demo** to use Examiq offline.

For Android APK builds, install JDK 17, Android Studio and the Android SDK (platform API 36 or later), accept the Android SDK licenses, and install the .NET MAUI workloads:

```powershell
dotnet workload install maui-windows maui-android
dotnet publish src\StudentTesting.Client\StudentTesting.Client.csproj -c Release -f net10.0-android -p:AndroidPackageFormat=apk
```

For local API execution, provide the database and JWT settings in the process environment. EF Core migrations are applied at startup. For a test to be available, an authenticated test administrator must create it, import questions, and issue a QR invitation; a student redeems the code after signing in.

## Ubuntu deployment outline

1. Install Docker Engine and Docker Compose on an Ubuntu Server LTS host.
2. Obtain a trusted TLS certificate for the server DNS name.
3. Place `fullchain.pem` and `privkey.pem` in `deploy/certificates/`.
4. Copy `.env.example` to `.env`, then replace every placeholder with unique, strong secrets. Use a generated JWT key of at least 32 random bytes; do not use the example values.
5. Start with `docker compose up -d --build` and verify `https://<server>/health`.
6. Restrict SSH and database access; PostgreSQL is only reachable on the private Docker network.

The supplied Nginx configuration redirects HTTP to HTTPS. Production rollout still requires certificate renewal, monitoring, scheduled encrypted backups, restore drills, and retention jobs.
