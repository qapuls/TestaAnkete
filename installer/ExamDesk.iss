; ExamDesk — Windows 10/11 x64 installer (Inno Setup 6)
; Build:  installer\build-installer.ps1   (publishes the app, then compiles this script)

; Two editions from one script:  ISCC /DEdition=Demo  (default)  or  ISCC /DEdition=Full
#ifndef Edition
  #define Edition "Demo"
#endif
#if Edition == "Full"
  ; the full version keeps the original AppId and folder, so earlier installations are upgraded in place
  #define AppName "ExamDesk"
  #define AppGuid "{{6B1C2E4A-8D2F-4E53-9F6B-3A7C1E5D9B21}"
  #define OutName "ExamDesk-Setup"
  #define AppExe "ExamDesk.exe"
#else
  ; demo for trying everything (incl. the administrator role) without a server
  #define AppName "ExamDesk Demo"
  #define AppGuid "{{2F4B8C1D-6A3E-4F07-B5D2-8E1C9A7F3B64}"
  #define OutName "ExamDeskDemo_Admin-Setup"
  #define AppExe "ExamDeskDemo_Admin.exe"
#endif
#define AppVersion "1.0.0"
#define AppPublisher "ExamDesk"
#define SourceDir "..\publish\ExamDesk-" + Edition

[Setup]
; A fixed AppId per edition lets newer versions upgrade in place; both editions can be installed side by side.
AppId={#AppGuid}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppCopyright=© 2026 {#AppPublisher}
VersionInfoVersion={#AppVersion}.0
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} Setup
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
OutputDir=..\dist
OutputBaseFilename={#OutName}-{#AppVersion}-x64
SetupIconFile=assets\ExamDesk.ico
WizardStyle=modern
WizardSizePercent=110
WizardImageFile=assets\wizard-100.bmp,assets\wizard-125.bmp,assets\wizard-150.bmp,assets\wizard-175.bmp,assets\wizard-200.bmp,assets\wizard-250.bmp
WizardSmallImageFile=assets\small-100.bmp,assets\small-125.bmp,assets\small-150.bmp,assets\small-175.bmp,assets\small-200.bmp,assets\small-250.bmp
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Per-machine install by default; users without admin rights may install for themselves.
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
; Language: detected from Windows, with the selection dialog always shown so it can be changed.
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
CloseApplications=yes
RestartApplications=no
SetupLogging=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "lv"; MessagesFile: "compiler:Default.isl,Latvian.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
en.LaunchApp=Launch {#AppName}
lv.LaunchApp=Palaist {#AppName}
ru.LaunchApp=Запустить {#AppName}
en.DesktopIcon=Create a desktop shortcut
lv.DesktopIcon=Izveidot saīsni darbvirsmā
ru.DesktopIcon=Создать ярлык на рабочем столе
en.Shortcuts=Shortcuts:
lv.Shortcuts=Saīsnes:
ru.Shortcuts=Ярлыки:
en.AppComment=Student testing application
lv.AppComment=Studentu testēšanas programma
ru.AppComment=Программа тестирования студентов

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; GroupDescription: "{cm:Shortcuts}"

[Files]
Source: "{#SourceDir}\*"; Excludes: "\ExamDesk.exe"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; the program file gets the edition's name (ExamDesk.exe / ExamDeskDemo_Admin.exe)
Source: "{#SourceDir}\ExamDesk.exe"; DestDir: "{app}"; DestName: "{#AppExe}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "{cm:AppComment}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "{cm:AppComment}"; Tasks: desktopicon

[Registry]
; QR codes contain examdesk://join/CODE links; opening one starts ExamDesk with the code.
Root: HKA; Subkey: "Software\Classes\examdesk"; ValueType: string; ValueName: ""; ValueData: "URL:ExamDesk access code"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\examdesk"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\examdesk\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"",0"
Root: HKA; Subkey: "Software\Classes\examdesk\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""
; The app uses the installer language on its first start (the user can change it later in Settings).
Root: HKA; Subkey: "Software\ExamDesk"; ValueType: string; ValueName: "InstallLanguage"; ValueData: "{language}"; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
