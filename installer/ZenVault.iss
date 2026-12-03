#define AppVersion "1.0.0"
[Setup]
AppId={{A466B4B7-CFCE-4772-BE15-378110FEC1BB}
AppName=Zen Password Vault
AppVersion={#AppVersion}
AppPublisher=ZENTROFUSE
AppPublisherURL=https://zentrofuse.com
DefaultDirName={localappdata}\Programs\ZENTROFUSE\ZenPasswordVault
DefaultGroupName=ZENTROFUSE
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist
OutputBaseFilename=ZenPasswordVault-1.0.0-Setup-x64
SetupIconFile=..\src\ZenVault.App\Assets\zentrofuse.ico
UninstallDisplayIcon={app}\ZenPasswordVault.exe
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
UninstallDisplayName=Zen Password Vault 1.0

[Files]
Source: "..\dist\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\USER-GUIDE.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\ZENTROFUSE\Zen Password Vault"; Filename: "{app}\ZenPasswordVault.exe"

[Run]
Filename: "{app}\ZenPasswordVault.exe"; Description: "Open Zen Password Vault"; Flags: nowait postinstall skipifsilent

; Deliberately no UninstallDelete entry: uninstall preserves encrypted user data.
