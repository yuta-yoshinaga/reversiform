; Built by scripts/build-installer.ps1. Keep this file ASCII.
#ifndef AppVersion
  #error AppVersion must be supplied with /DAppVersion
#endif

[Setup]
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
SetupIconFile=..\ReversiForm\favicon.ico
UninstallDisplayIcon={app}\ReversiForm.exe
OutputDir=..\artifacts\installer
OutputBaseFilename=ReversiForm-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"

[Files]
Source: "..\artifacts\app\ReversiForm.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\artifacts\app\ReversiForm.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\ReversiForm"; Filename: "{app}\ReversiForm.exe"
Name: "{autodesktop}\ReversiForm"; Filename: "{app}\ReversiForm.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ReversiForm.exe"; Description: "{cm:LaunchProgram,ReversiForm}"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net461, 0);
  if not Result then
    // This standard message is already translated.
    SuppressibleMsgBox(FmtMessage(SetupMessage(msgWinVersionTooLowError), ['.NET Framework', '4.6.1']), mbCriticalError, MB_OK, IDOK);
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
