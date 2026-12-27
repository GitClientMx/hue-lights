; Bouw dit script met build.ps1: dat geeft AppVersion en PublishDir mee.
#ifndef AppVersion
  #error Geef /DAppVersion mee, of gebruik build.ps1
#endif
#ifndef PublishDir
  #error Geef /DPublishDir mee, of gebruik build.ps1
#endif

[Setup]
; Verander AppId nooit: hieraan herkent Windows een eerdere installatie.
AppId={{4AF5B31C-D8EB-4512-99F4-E7A4BA5D40FA}
AppName=hue-lights
AppVersion={#AppVersion}
AppPublisher=Martijn Schimmel
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\hue-lights
DisableProgramGroupPage=yes
; Per gebruiker: {autopf} wordt %LOCALAPPDATA%\Programs en er is geen beheerder nodig.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\LICENSE
SetupIconFile=..\src\hue-lights\app.ico
UninstallDisplayIcon={app}\hue-lights.exe
OutputDir=..\out
OutputBaseFilename=hue-lights-setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "nl"; MessagesFile: "compiler:Languages\Dutch.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\hue-lights"; Filename: "{app}\hue-lights.exe"
Name: "{autodesktop}\hue-lights"; Filename: "{app}\hue-lights.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\hue-lights.exe"; Description: "{cm:LaunchProgram,hue-lights}"; Flags: nowait postinstall skipifsilent
