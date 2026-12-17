; PCS5 — PlayStation 2 Emulator (PS5 Console OS)
; Professional Windows Installer Script (Inno Setup 6)

#define MyAppName "PCS5"
#define MyAppFullName "PCS5 — Emulador de PlayStation 2"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "PCS5 Project"
#define MyAppExeName "PCS5.exe"

[Setup]
AppId={{8D4F2E1A-9C3B-4A7E-B61F-5E0A1C2D3F45}
AppName={#MyAppFullName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppFullName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\dist
OutputBaseFilename=PCS5-Setup
SetupIconFile=..\windows-app-shell\pcs5.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppFullName}
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern dynamic
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
Name: "{app}\Games"
Name: "{app}\data"
Name: "{app}\data\bios"
Name: "{app}\data\covers"
Name: "{app}\data\snaps"
Name: "{app}\data\sstates"
Name: "{app}\data\videos"
Name: "{app}\data\media"
Name: "{app}\data\logs"
Name: "{app}\data\libretro\system\pcsx2\memcards"

[Files]
Source: "staging\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
