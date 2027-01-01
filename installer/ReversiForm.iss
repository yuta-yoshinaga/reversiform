; Built by scripts/build-installer.ps1. Keep this file ASCII.
#ifndef AppVersion
  #error AppVersion must be supplied with /DAppVersion
#endif

#ifndef AppDir
  #define AppDir "..\artifacts\app"
#endif
; Only tests use "no": on a CI machine, closing another program can freeze the machine.
#ifndef CloseApps
  #define CloseApps "yes"
#endif
[Setup]
CloseApplications={#CloseApps}
; Never change this ID: updates find the installed app by it.
AppId={{026E89CF-C5D6-4E92-B186-33AF643270BF}
AppName=ReversiForm
AppVersion={#AppVersion}
AppVerName=ReversiForm {#AppVersion}
UninstallDisplayName=ReversiForm
AppPublisher=Y.Y Magic
AppPublisherURL=https://github.com/yuta-yoshinaga/reversiform
AppSupportURL=https://github.com/yuta-yoshinaga/reversiform
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\ReversiForm
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.14393
SetupIconFile=..\ReversiForm\favicon.ico
UninstallDisplayIcon={app}\ReversiForm.exe
OutputDir=..\artifacts\installer
OutputBaseFilename=ReversiForm-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[InstallDelete]
Type: files; Name: "{app}\ReversiForm.exe.config"

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[Files]
Source: "{#AppDir}\ReversiForm.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppDir}\DOTNET-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppDir}\DOTNET-THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\ReversiForm"; Filename: "{app}\ReversiForm.exe"
Name: "{autodesktop}\ReversiForm"; Filename: "{app}\ReversiForm.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ReversiForm.exe"; Description: "{cm:LaunchProgram,ReversiForm}"; Flags: nowait postinstall skipifsilent; Check: not IsUpdate
Filename: "{app}\ReversiForm.exe"; Flags: nowait; Check: IsUpdate

[Code]
// Released apps start the installer with /UPDATE=1 (Model/ReversiUpdater.cs), so this must keep working.
function IsUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

// Windows may keep the exe locked for a moment after the app has ended, so try for 3 seconds.
function IsAppLocked(AppPath: string): Boolean;
var
  LockFile: TFileStream;
  Retry: Integer;
begin
  Result := True;
  for Retry := 0 to 12 do
  begin
    try
      LockFile := TFileStream.Create(AppPath, fmOpenReadWrite or fmShareExclusive);
      LockFile.Free;
      Result := False;
      Exit;
    except
    end;
    if Retry < 12 then
      Sleep(250);
  end;
end;

// This runs before [InstallDelete], so an update that cannot go on leaves the old version whole.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  AppPath: string;
  Retry: Integer;
begin
  Result := '';
  AppPath := ExpandConstant('{app}\ReversiForm.exe');
  if IsUpdate() and FileExists(AppPath) then
  begin
    for Retry := 1 to 10 do
      if not IsAppLocked(AppPath) then
        Exit;
    Result := 'ReversiForm is still running, so it was not updated. Close it and try again.';
  end;
end;

// An uninstall while the app is open would leave a part of it behind.
function InitializeUninstall(): Boolean;
var
  AppPath: string;
begin
  Result := True;
  AppPath := ExpandConstant('{app}\ReversiForm.exe');
  if not FileExists(AppPath) then
    Exit;
  while IsAppLocked(AppPath) do
    if SuppressibleMsgBox(FmtMessage(SetupMessage(msgUninstallAppRunningError), ['ReversiForm']), mbError, MB_OKCANCEL, IDCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
end;
