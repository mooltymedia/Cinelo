#ifndef AppVersion
  #error AppVersion is required
#endif
#ifndef SourceDir
  #error SourceDir is required
#endif

[Setup]
AppId={{6C4B8E0A-3D52-4F0B-9A7E-51C1E7D2A9F4}
AppName=MooltyMovie
AppVersion={#AppVersion}
AppVerName=MooltyMovie {#AppVersion}
AppPublisher=MooltyMedia
AppPublisherURL=https://github.com/mooltymedia/MooltyMovie
AppSupportURL=https://github.com/mooltymedia/MooltyMovie
AppUpdatesURL=https://github.com/mooltymedia/MooltyMovie/releases/latest
AppMutex=MooltyMedia.MooltyMovie,MooltyMedia.Cinelo
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\MooltyMedia\MooltyMovie
DisableProgramGroupPage=yes
DisableDirPage=no
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputBaseFilename=MooltyMovie-{#AppVersion}-setup
SetupIconFile=..\src\MooltyMovie\Assets\mooltymovie.ico
UninstallDisplayIcon={app}\MooltyMovie.exe
UninstallDisplayName=MooltyMovie
WizardStyle=modern dynamic
ShowLanguageDialog=no
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"

[Messages]
english.UninstalledAll=%1 was removed. Your duels and your ranking are kept in AppData\Local\MooltyMedia.
french.UninstalledAll=%1 a été désinstallé. Tes duels et ton classement sont gardés dans AppData\Local\MooltyMedia.
spanish.UninstalledAll=%1 se ha desinstalado. Tus duelos y tu clasificación se conservan en AppData\Local\MooltyMedia.
brazilianportuguese.UninstalledAll=%1 foi desinstalado. Seus duelos e sua classificação ficam guardados em AppData\Local\MooltyMedia.
german.UninstalledAll=%1 wurde deinstalliert. Deine Duelle und deine Rangliste bleiben in AppData\Local\MooltyMedia erhalten.
italian.UninstalledAll=%1 è stato disinstallato. I tuoi duelli e la tua classifica restano in AppData\Local\MooltyMedia.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
Type: files; Name: "{app}\Cinelo.exe"
Type: files; Name: "{autoprograms}\Cinelo.lnk"
Type: files; Name: "{autodesktop}\Cinelo.lnk"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion
Source: "config.json"; DestDir: "{app}"; Flags: onlyifdoesntexist

[Icons]
Name: "{autoprograms}\MooltyMovie"; Filename: "{app}\MooltyMovie.exe"
Name: "{autodesktop}\MooltyMovie"; Filename: "{app}\MooltyMovie.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\MooltyMovie.exe"; Description: "{cm:LaunchProgram,MooltyMovie}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\MooltyMovie.exe"; Flags: nowait runasoriginaluser skipifnotsilent; Check: MustRelaunch

[Code]
function MustRelaunch: Boolean;
begin
  Result := ExpandConstant('{param:RELAUNCH|0}') = '1';
end;
