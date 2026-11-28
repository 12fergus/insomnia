; Inno Setup 6 script for Insomnia. Built by build.ps1:
;   ISCC.exe /DAppVersion=1.0.0 /DPublishDir=..\artifacts\publish\win-x64 installer\Insomnia.iss
; Per-user install: no administrator rights required.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish\win-x64"
#endif

#define AppName "Insomnia"
#define AppExe "Insomnia.exe"

[Setup]
AppId={{B6E5C1A4-2F7D-4E1B-9C3A-8D4F6E2A1B57}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Insomnia
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputBaseFilename=Insomnia-{#AppVersion}-win-x64-setup
SetupIconFile=..\src\Insomnia.App\Resources\insomnia.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Refuse to install/uninstall over a running instance (same mutex the app uses for single-instance).
AppMutex=Local\Insomnia-7E1C2B8A-4F3D-4C9E-9B1A-2D6F8E0A5C31.Mutex
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Created by the app itself when "Launch with Windows" is enabled; removed on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "Insomnia"; ValueType: none; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

; User settings in %APPDATA%\Insomnia are intentionally kept on uninstall.
