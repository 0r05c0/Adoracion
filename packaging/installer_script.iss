; Inno Setup script for the Windows Adoracion package.

#define AppName "Adoracion"
#define AppPublisher "Matias Orosco"
#define AppURL "https://github.com/0r05c0/experimental-adoracion"
#define AppExeName "Adoracion.App.exe"

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourcePath
  #define SourcePath "..\artifacts\installer"
#endif

[Setup]
AppId={{A4C1E2B7-6F0D-4C8A-9B21-3E5D7A1C4F90}}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
AppUpdatesURL={#AppURL}
DefaultDirName={localappdata}\{#AppName}
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
OutputBaseFilename=Adoracion-Setup-win-x64
PrivilegesRequired=lowest
Compression=lzma
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
SetupIconFile=..\src\Adoracion.App\adoracion-icon.ico

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

; compact is the default type, so the LibVLC engine starts unchecked.
[Types]
Name: "compact"; Description: "Standard installation"
Name: "full"; Description: "Full installation"
Name: "custom"; Description: "Custom installation"; Flags: iscustom

[Components]
Name: "libvlc"; Description: "LibVLC engine"; Types: full

[Files]
Source: "{#SourcePath}\*"; DestDir: "{app}"; Excludes: "libvlc\*"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#SourcePath}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourcePath}\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourcePath}\libvlc\*"; DestDir: "{app}\libvlc"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: libvlc

; AppUserModelID matches WindowsMediaIdentity.AppUserModelId. The media flyout uses it for the app name.
[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; AppUserModelID: "Adoracion.Adoracion"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon; AppUserModelID: "Adoracion.Adoracion"

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
