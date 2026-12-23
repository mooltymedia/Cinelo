#ifndef AppVersion
  #error AppVersion is required
#endif
#ifndef SourceDir
  #error SourceDir is required
#endif

[Setup]
AppId={{6C4B8E0A-3D52-4F0B-9A7E-51C1E7D2A9F4}
AppName=Cinelo
AppVersion={#AppVersion}
AppVerName=Cinelo {#AppVersion}
AppPublisher=MooltyMedia
AppPublisherURL=https://github.com/mooltymedia/Cinelo
AppSupportURL=https://github.com/mooltymedia/Cinelo
AppUpdatesURL=https://github.com/mooltymedia/Cinelo/releases/latest
AppMutex=MooltyMedia.Cinelo
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\MooltyMedia\Cinelo
DisableProgramGroupPage=yes
DisableDirPage=no
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputBaseFilename=Cinelo-{#AppVersion}-setup
SetupIconFile=..\src\Cinelo\Assets\cinelo.ico
UninstallDisplayIcon={app}\Cinelo.exe
UninstallDisplayName=Cinelo
WizardStyle=modern dynamic
ShowLanguageDialog=no
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Messages]
english.UninstalledAll=%1 was removed. Your duels and your ranking are kept in AppData\Local\MooltyMedia\Cinelo.
french.UninstalledAll=%1 a été désinstallé. Tes duels et ton classement sont gardés dans AppData\Local\MooltyMedia\Cinelo.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion
Source: "config.json"; DestDir: "{app}"; Flags: onlyifdoesntexist

[Icons]
Name: "{autoprograms}\Cinelo"; Filename: "{app}\Cinelo.exe"
Name: "{autodesktop}\Cinelo"; Filename: "{app}\Cinelo.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Cinelo.exe"; Description: "{cm:LaunchProgram,Cinelo}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\Cinelo.exe"; Flags: nowait runasoriginaluser skipifnotsilent; Check: MustRelaunch

[Code]
function MustRelaunch: Boolean;
begin
  Result := ExpandConstant('{param:RELAUNCH|0}') = '1';
end;
