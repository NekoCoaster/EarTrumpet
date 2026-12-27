#ifndef Payload
  #error Supply the full path to the portable package with /DPayload=...
#endif
#define Product "EarTrumpet Channels"
#define Version GetVersionNumbersString(Payload + "\EarTrumpet.exe")
#define Release Copy(Version, 1, RPos(".", Version) - 1)
#ifdef IsolatedTest
  #define ProductId "EarTrumpetChannelsInstallerTest"
  #define StartupLink "{app}\Test Startup.lnk"
  #define MenuLink "{app}\Test Menu"
#else
  #define ProductId "EarTrumpetChannels"
  #define StartupLink "{userstartup}\EarTrumpet Channels.lnk"
  #define MenuLink "{userprograms}\EarTrumpet Channels"
#endif

[Setup]
AppId={#ProductId}
AppName={#Product}
AppVersion={#Release}
AppPublisher=NekoCoaster
AppPublisherURL=https://github.com/NekoCoaster/EarTrumpet
AppUpdatesURL=https://github.com/NekoCoaster/EarTrumpet/releases
DefaultDirName={localappdata}\Programs\{#Product}
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
DisableDirPage=auto
UsePreviousTasks=no
WizardStyle=modern
MinVersion=10.0
UninstallDisplayIcon={app}\EarTrumpet.exe
SetupIconFile=..\..\EarTrumpet\Assets\Icon-Light.ico
Compression=lzma2
SolidCompression=yes
OutputDir=..\..\Build\Installer
OutputBaseFilename=EarTrumpet-Channels-{#Release}-Setup
VersionInfoVersion={#Version}
VersionInfoProductName={#Product}
CloseApplications=no
#ifndef IsolatedTest
AppMutex=Local\EarTrumpet-0e510f7b-aed2-40b0-ad72-d2d3fdc89a02
#endif

[Tasks]
Name: "startup"; Description: "Start with Windows"; GroupDescription: "Startup:"; Check: DefaultStartup
Name: "startup"; Description: "Start with Windows"; GroupDescription: "Startup:"; Flags: unchecked; Check: not DefaultStartup

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{#MenuLink}"; Filename: "{app}\EarTrumpet.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\EarTrumpet.exe"; WorkingDir: "{app}"; Description: "Launch EarTrumpet Channels"; Flags: postinstall nowait skipifsilent

[Code]
function InitializeSetup: Boolean;
var
  ReleaseNumber: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseNumber) and
            (ReleaseNumber >= 528040);
  if not Result then
    MsgBox('Install .NET Framework 4.8 or later before installing EarTrumpet Channels.', mbError, MB_OK);
end;

function DefaultStartup: Boolean;
begin
  Result := not RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#ProductId}_is1') or
            FileExists(ExpandConstant('{#StartupLink}'));
end;

procedure SetStartup(Enable: Boolean);
var
  Shell, Link: Variant;
  Shortcut, Target, Existing: String;
begin
  Shortcut := ExpandConstant('{#StartupLink}');
  Target := ExpandConstant('{app}\EarTrumpet.exe');
  if not Enable and not FileExists(Shortcut) then Exit;
  Shell := CreateOleObject('WScript.Shell');
  Link := Shell.CreateShortcut(Shortcut);
  Existing := Link.TargetPath;
  if Enable then begin
    if FileExists(Shortcut) and (CompareText(ExtractFileName(Existing), 'EarTrumpet.exe') <> 0) then
      RaiseException('The startup shortcut belongs to another application.');
    Link.TargetPath := Target;
    Link.Arguments := '';
    Link.WorkingDirectory := ExpandConstant('{app}');
    Link.IconLocation := Target + ',0';
    Link.Description := 'Start EarTrumpet Channels with Windows';
    Link.Save;
  end else if CompareText(Existing, Target) = 0 then
    DeleteFile(Shortcut);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    SetStartup(WizardIsTaskSelected('startup'));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    SetStartup(False);
end;
