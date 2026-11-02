#define AppName "Examiq"
#define AppVersion "3.2.0"
#define AppPublisher "Examiq"
#define AppExeName "Examiq.exe"

[Setup]
AppId={{7F56C4DA-4B60-4EAC-9952-679D09F4C8AB}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppVerName=Examiq Demo {#AppVersion}
VersionInfoDescription=Examiq Assessment Studio — Demo Setup
DefaultDirName={localappdata}\Programs\Examiq
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExeName}
SetupIconFile=..\src\StudentTesting.Client\bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\appicon.ico
OutputDir=..\release\Windows-x64
OutputBaseFilename=Examiq-Demo-Setup-x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64os
PrivilegesRequired=lowest
WizardStyle=modern
WizardSizePercent=115
WizardImageFile=assets\wizard-panel.bmp
WizardSmallImageFile=assets\wizard-mark.bmp
WizardImageStretch=yes
WizardImageBackColor=$00442025
WizardBackColor=$00FBF6F6
DisableWelcomePage=no
DisableReadyPage=no
MinVersion=10.0.17763
SetupLogging=yes
Compression=lzma2
SolidCompression=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "latvian"; MessagesFile: "Languages\Latvian.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Messages]
english.WelcomeLabel1=Welcome to Examiq
english.WelcomeLabel2=A calmer space for assessments.%n%nInstall the complete offline demo to explore student, teacher and administrator workspaces.%n%nCreate tests, import Excel questions, share local QR invitations and review results. Your demo data stays on this computer.%n%nMicrosoft sign-in and shared institutional records require a separately configured server.
english.FinishedHeadingLabel=Your workspace is ready
english.FinishedLabel=Examiq Demo is installed.%n%nOpen the app and select a role. No internet connection or account is needed.%n%nStart with Student to take an assessment or Teacher to create your own questions.
latvian.WelcomeLabel1=Laipni lūdzam Examiq
latvian.WelcomeLabel2=Pārdomāta vide zināšanu pārbaudei.%n%nInstalējiet pilno bezsaistes demo un izmēģiniet studenta, pasniedzēja un administratoru darba vidi.%n%nVeidojiet testus, importējiet Excel jautājumus, izveidojiet lokālus QR uzaicinājumus un pārskatiet rezultātus. Demo dati paliek šajā datorā.%n%nMicrosoft pierakstīšanai un kopīgiem iestādes datiem nepieciešams atsevišķi konfigurēts serveris.
latvian.FinishedHeadingLabel=Viss gatavs darbam
latvian.FinishedLabel=Examiq demo ir instalēts.%n%nAtveriet lietotni un izvēlieties lomu. Internets un konts nav nepieciešams.%n%nIzvēlieties Studentu, lai izpildītu testu, vai Pasniedzēju, lai izveidotu savus jautājumus.
russian.WelcomeLabel1=Добро пожаловать в Examiq
russian.WelcomeLabel2=Продуманное пространство для тестирования.%n%nУстановите автономную демоверсию и изучите рабочие пространства студента, преподавателя и администраторов.%n%nСоздавайте тесты, импортируйте вопросы из Excel, выпускайте локальные QR-приглашения и просматривайте результаты. Демоданные сохраняются на этом компьютере.%n%nВход Microsoft и общие данные учреждения требуют отдельно настроенного сервера.
russian.FinishedHeadingLabel=Всё готово к работе
russian.FinishedLabel=Демоверсия Examiq установлена.%n%nОткройте приложение и выберите роль. Интернет и регистрация не требуются.%n%nВыберите «Студент», чтобы пройти тест, или «Преподаватель», чтобы создать свои вопросы.

[CustomMessages]
english.DesktopShortcut=Add an Examiq shortcut to the desktop
russian.DesktopShortcut=Добавить ярлык Examiq на рабочий стол
english.ShortcutGroup=Make it easy to return:
russian.ShortcutGroup=Быстрый доступ:
english.LaunchApp=Open Examiq Demo
russian.LaunchApp=Открыть Examiq Demo
latvian.DesktopShortcut=Izveidot Examiq saīsni darbvirsmā
latvian.ShortcutGroup=Ātrā piekļuve:
latvian.LaunchApp=Atvērt Examiq demo
english.AppLanguageCode=EN
latvian.AppLanguageCode=LV
russian.AppLanguageCode=RU

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopShortcut}"; GroupDescription: "{cm:ShortcutGroup}"; Flags: unchecked

[Files]
Source: "..\src\StudentTesting.Client\bin\Release\net10.0-windows10.0.19041.0\win-x64\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "assets\wizard-panel-lv.bmp"; Flags: dontcopy
Source: "assets\wizard-panel-ru.bmp"; Flags: dontcopy

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\appicon.ico"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\appicon.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchApp}"; Flags: postinstall nowait skipifsilent

[Code]
procedure InitializeWizard;
var
  PanelFile: String;
begin
  WizardForm.Font.Name := 'Segoe UI';
  WizardForm.WelcomeLabel1.Font.Color := $00442025;
  WizardForm.WelcomeLabel1.Font.Size := 22;
  WizardForm.FinishedHeadingLabel.Font.Color := $00442025;
  WizardForm.FinishedHeadingLabel.Font.Size := 22;
  WizardForm.PageNameLabel.Font.Color := $00442025;
  WizardForm.PageNameLabel.Font.Size := 12;
  PanelFile := '';
  if ActiveLanguage = 'latvian' then PanelFile := 'wizard-panel-lv.bmp';
  if ActiveLanguage = 'russian' then PanelFile := 'wizard-panel-ru.bmp';
  if PanelFile <> '' then begin
    ExtractTemporaryFile(PanelFile);
    WizardForm.WizardBitmapImage.Bitmap.LoadFromFile(ExpandConstant('{tmp}\') + PanelFile);
    WizardForm.WizardBitmapImage2.Bitmap.LoadFromFile(ExpandConstant('{tmp}\') + PanelFile);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    SaveStringToFile(ExpandConstant('{app}\initial-language.txt'), CustomMessage('AppLanguageCode'), False);
end;
