
; ============================================================
; HyTrail Windows Installer
; Inno Setup 7
; Self-contained .NET application
; ============================================================

#define AppName "HyTrail"
#define AppPublisher "HyTrail"
#define AppExe "HyTrail.exe"

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

#define PublishDir "H:\programming\git_and_github\HyTrail\artifacts\publish"

[Setup]
AppId={{B6C1E5B0-5A2B-4C57-9E0B-7A9D3B1F4A11}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}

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

PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

CloseApplications=yes
RestartApplications=no
Uninstallable=yes

; ============================================================
; Languages
; ============================================================

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

; ============================================================
; Installation options
; ============================================================

[Tasks]
Name: "desktopicon"; \
    Description: "Create a desktop shortcut"; \
    GroupDescription: "Shortcuts:"; \
    Flags: unchecked

Name: "autostart"; \
    Description: "Start HyTrail when I sign in to Windows"; \
    GroupDescription: "Options:"

; ============================================================
; Application files
; Bundle all self-contained publish files.
; Exclude debugging symbols.
; ============================================================

[Files]
Source: "{#PublishDir}\*"; \
    DestDir: "{app}"; \
    Excludes: "*.pdb"; \
    Flags: ignoreversion recursesubdirs createallsubdirs

; ============================================================
; Shortcuts
; ============================================================

[Icons]
Name: "{group}\{#AppName}"; \
    Filename: "{app}\{#AppExe}"

Name: "{autodesktop}\{#AppName}"; \
    Filename: "{app}\{#AppExe}"; \
    Tasks: desktopicon

; ============================================================
; Windows startup
; ============================================================

[Registry]
Root: HKCU; \
    Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
    ValueType: string; \
    ValueName: "HyTrail"; \
    ValueData: """{app}\{#AppExe}"" --minimized"; \
    Flags: uninsdeletevalue; \
    Tasks: autostart

; ============================================================
; Launch after installation
; ============================================================

[Run]
Filename: "{app}\{#AppExe}"; \
    Description: "Launch HyTrail"; \
    Flags: nowait postinstall skipifsilent

; ============================================================
; Stop application before uninstall
; ============================================================

[UninstallRun]
Filename: "{sys}\taskkill.exe"; \
    Parameters: "/F /IM {#AppExe}"; \
    Flags: runhidden; \
    RunOnceId: "KillHyTrail"

; ============================================================
; Uninstall cleanup
; User settings in AppData are preserved.
; ============================================================

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
