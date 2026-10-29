STUDENT TEST - LOCAL WEB APP AND LEGACY DESKTOP APP

REQUIREMENTS
- Windows 10 or Windows 11
- Node.js LTS installed from https://nodejs.org/
- Internet access during the first dependency install/build

RUN THE APP IN DEVELOPMENT
1. Extract this folder to a location such as Documents\student-test-electron.
2. Open the folder in File Explorer.
3. Click the address bar, type cmd, and press Enter.
4. Run: npm install
5. Run the web system: npm run web
6. Open http://localhost:3000 in a browser.

On the first start, the system administrator email and a one-time generated
password are printed in the terminal. Sign in, change the password, enable MFA,
and create student accounts from the administration page.

The Electron desktop prototype is still available with: npm start

BUILD THE WINDOWS INSTALLER
1. In the same Command Prompt window, run: npm run dist
2. Wait for the build to finish.
3. Open the "dist" folder.
4. Run the generated Student Test Setup 1.0.0.exe file.
5. Follow the installer prompts. A Start menu and desktop shortcut will be created.

IMPORTANT
- Do not rename or move individual project files away from one another.
- npm install and the first build require internet access.
- The web system stores its SQLite database and encryption key in the ignored data folder.
- Do not expose the development server to the public internet.
- The sample test can be reviewed, submitted, scored, and restarted.
- The legacy Electron practice app stores answers in memory only and has no account system.
- The web app supports persistent accounts, test scores, Excel import and one-time QR access.
- The web interface is available in English, Russian and Latvian; language and light/dark theme choices are saved in the current browser.
- The web app is a development MVP; production use requires HTTPS reverse-proxy setup,
  PostgreSQL migration, institutional identity integration, load/security testing,
  and scheduled backup/restore procedures.
- Windows may show a security warning for an unsigned app built locally. Only run installers you built yourself or trust.
