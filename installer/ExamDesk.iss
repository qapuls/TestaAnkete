; ExamDesk — Windows 10/11 x64 installer (Inno Setup 6)
; Build:  installer\build-installer.ps1   (publishes the app, then compiles this script)

#define AppName "ExamDesk"
#define AppVersion "1.0.0"
#define AppPublisher "ExamDesk"
#define AppExe "ExamDesk.exe"
#define SourceDir "..\publish\ExamDesk"

[Setup]
; A fixed AppId lets newer versions upgrade the existing installation in place.
AppId={{6B1C2E4A-8D2F-4E53-9F6B-3A7C1E5D9B21}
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
OutputBaseFilename=ExamDesk-Setup-{#AppVersion}-x64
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
en.LaunchApp=Launch ExamDesk
lv.LaunchApp=Palaist ExamDesk
ru.LaunchApp=Запустить ExamDesk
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
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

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
