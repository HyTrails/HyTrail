; HyTrail installer (Inno Setup 6, free: https://jrsoftware.org/isinfo.php)
; Build with:  .\build.ps1        (publishes the app, then runs ISCC on this file)
; The app is published self-contained, so the person installing needs nothing else.

#define AppName "HyTrail"
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#define AppExe "HyTrail.exe"
#define PublishDir "..\artifacts\publish"

[Setup]
AppId={{B6C1E5B0-5A2B-4C57-9E0B-7A9D3B1F4A11}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=HyTrail
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=..\artifacts
OutputBaseFilename=HyTrail-Setup-{#AppVersion}
SetupIconFile=..\src\HyTrail.App\Assets\hytrail.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; Installs per-user by default (no admin prompt); the user can choose "all users" in the dialog.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked
Name: "autostart"; Description: "Start HyTrail when I sign in to Windows"; GroupDescription: "Options:"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HyTrail"; \
  ValueData: """{app}\{#AppExe}"" --minimized"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Make sure the running tray app is closed so its files can be removed.
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM {#AppExe}"; Flags: runhidden; RunOnceId: "KillHyTrail"

[UninstallDelete]
; Settings live in %AppData%\HyTrail and are intentionally kept on uninstall.
Type: filesandordirs; Name: "{app}"
