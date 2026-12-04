#define MyAppName "DJ RUSSO FX HUB"
#ifndef MyAppVersion
  #define MyAppVersion "0.8.49"
#endif
#define MyAppExeName "DJRussoFXHub.exe"

[Setup]
AppId={{7C67103A-4F3A-4C63-95E4-7DFAF4A81212}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} v{#MyAppVersion}
AppPublisher=DJ RUSSO
DefaultDirName={autopf}\DJ RUSSO FX HUB
DefaultGroupName=DJ RUSSO FX HUB
DisableProgramGroupPage=yes
OutputDir=..\installer-output
OutputBaseFilename=DJ_RUSSO_FX_HUB_Setup_v{#MyAppVersion}_TEST18
SetupIconFile=..\Assets\hub.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=yes
LanguageDetectionMethod=none
UsePreviousLanguage=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\DJ RUSSO FX HUB"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\DJ RUSSO FX HUB"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,DJ RUSSO FX HUB}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\initial-language.txt"
Type: files; Name: "{app}\language-install-id.txt"

[Code]
var
  FreshHubInstall: Boolean;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    FreshHubInstall := not FileExists(ExpandConstant('{app}\{#MyAppExeName}'));
  if (CurStep = ssPostInstall) and FreshHubInstall then
  begin
    { New install identity resets only the language on first launch, even
      when a prior per-user settings file survives an elevated uninstall.
      In-place updates retain the identity and the user's chosen language. }
    if not SaveStringToFile(ExpandConstant('{app}\language-install-id.txt'),
      GetDateTimeString('yyyymmddhhnnss', '-', ':'), False) then
      Log('Could not write FX HUB language install identity.');
  end;
end;
