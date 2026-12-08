#define MyAppName "Bandera Optimize"
#define MyAppVersion "0.1.3"
#define MyAppExeName "BanderaOptimize.exe"

[Setup]
AppId={{A9B3C57D-3D9A-4C67-9B6D-0E3C9D2B5F81}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=MzMiyazaki
DefaultDirName={localappdata}\Programs\BanderaOptimize
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
OutputDir=installer-output
OutputBaseFilename=BanderaOptimize-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}
CloseApplications=yes
RestartApplications=no
SetupLogging=yes

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные ярлыки:"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Запустить {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM BanderaOptimize.exe /F"; Flags: runhidden waituntilterminated; RunOnceId: "StopBanderaOptimize"
