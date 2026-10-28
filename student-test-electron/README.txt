STUDENT TEST - WINDOWS DESKTOP APP

REQUIREMENTS
- Windows 10 or Windows 11
- Node.js LTS installed from https://nodejs.org/
- Internet access during the first dependency install/build

RUN THE APP IN DEVELOPMENT
1. Extract this folder to a location such as Documents\student-test-electron.
2. Open the folder in File Explorer.
3. Click the address bar, type cmd, and press Enter.
4. Run: npm install
5. Run: npm start

BUILD THE WINDOWS INSTALLER
1. In the same Command Prompt window, run: npm run dist
2. Wait for the build to finish.
3. Open the "dist" folder.
4. Run the generated Student Test Setup 1.0.0.exe file.
5. Follow the installer prompts. A Start menu and desktop shortcut will be created.

IMPORTANT
- Do not rename or move individual project files away from one another.
- npm install and the first build require internet access.
- The packaged application runs locally and does not need a browser or server.
- Sample answers are stored in memory only while the app is open.
- No scoring, answer checking, backend, submission, or working timer is included.
- Windows may show a security warning for an unsigned app built locally. Only run installers you built yourself or trust.
