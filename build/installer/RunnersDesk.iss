; Installer for Windows (docs/specs/2026-12-25-start-tray-installer-design.md). The same file installs and updates.
;
;   build\installer\build.ps1 -Package <unpacked package for Windows> -Out <out-dir>
;
; <package> is the folder make-packages.sh puts into the ZIP, so both hold the same program.

#if Ver < EncodeVer(6, 7, 0)
  #error Inno Setup 6.7 or newer is needed.
#endif
#ifndef Version
  #error Name the version with /DVersion=
#endif
#ifndef Package
  #error Name the folder of the package with /DPackage=
#endif
; A trial installation next to a real one, never for a release: /DTrial=" Trial". Only the program is separate. The data is that
; of the real one, and a newer version changes it: start the trial with --data <folder>.
#ifndef Trial
  #define Trial ""
#endif
#define AppName "RunnersDesk" + Trial
; Windows wants numbers only in the properties of a file: 1.2.0-rc02 becomes 1.2.0.
#define Numbers Pos("-", Version) > 0 ? Copy(Version, 1, Pos("-", Version) - 1) : Version
#define UninstallKey "Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName + "_is1"

[Setup]
; Never change it: by this name the installer finds an older version.
AppId={#AppName}
AppName={#AppName}
AppVersion={#Version}
AppVerName={#AppName} {#Version}
AppPublisher=RunnersDesk
AppPublisherURL=https://runnersdesk.com
VersionInfoVersion={#Numbers}
OutputBaseFilename=RunnersDesk-{#Version}-setup
SetupIconFile=..\..\assets\brand\favicon.ico
UninstallDisplayIcon={app}\RunnersDesk.exe
WizardStyle=modern dynamic
; Without them, Inno Setup shows a box and a disc.
WizardImageFile=..\..\assets\brand\installer-light.png
WizardImageFileDynamicDark=..\..\assets\brand\installer-dark.png
WizardSmallImageFile=..\..\assets\brand\icon-light-512.png
WizardSmallImageFileDynamicDark=..\..\assets\brand\icon-dark-512.png
Compression=lzma2/max
SolidCompression=yes

; "Only for me" needs no administrator, therefore it is the default. The installer asks, but not when it finds an older
; version: that one is updated the way it was installed.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UsePreviousPrivileges=yes

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; The oldest Windows 10 that .NET 10 supports
MinVersion=10.0.14393

DefaultDirName={autopf}\{#AppName}
; Fewer questions: nobody needs another folder, and the data is not there anyway.
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no

; Asks before it ends a running RunnersDesk. Afterwards the last page offers to start it.
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl,texts.en.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl,texts.de.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"

[InstallDelete]
; The names of the web pages change with every version. Without this, the old ones would stay for ever.
Type: filesandordirs; Name: "{app}\wwwroot"; Check: IsClosed

[Dirs]
; Every user of the computer works with the same club. Without the permission, only the user who has created a file could change it.
; Stays when RunnersDesk is removed.
Name: "{commonappdata}\RunnersDesk"; Permissions: users-modify; Flags: uninsneveruninstall; Check: IsAdminInstallMode

[Files]
; First, because Windows refuses to replace a running program: the installation stops then, before any other file has changed.
Source: "{#Package}\app\RunnersDesk.exe"; DestDir: "{app}"; Flags: ignoreversion
; ignoreversion: going back to an older version must not leave newer files between the old ones.
Source: "{#Package}\app\*"; Excludes: "\RunnersDesk.exe"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Package}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Package}\LICENSING.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Package}\LICENSES\*"; DestDir: "{app}\LICENSES"; Flags: ignoreversion recursesubdirs
; Tells the program where the data is, see DataDirectory.SharedMark.
Source: "shared-data"; DestDir: "{app}"; Flags: ignoreversion; Check: IsAdminInstallMode

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\RunnersDesk.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\RunnersDesk.exe"; Tasks: desktopicon

[Run]
; There is an administrator anyway, so RunnersDesk does not have to ask for one later.
Filename: "{app}\RunnersDesk.exe"; Parameters: "--allow-in-firewall"; StatusMsg: "{cm:Firewall}"; Check: IsAdminInstallMode
Filename: "{app}\RunnersDesk.exe"; Description: "{cm:StartNow}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""RunnersDesk"" program=""{app}\RunnersDesk.exe"""; Flags: runhidden; RunOnceId: "Firewall"; Check: IsAdminInstallMode

[Code]
var
  { Version that is on the computer already, empty if there is none. }
  Installed: String;
  { From here on the installer changes the computer. }
  Installing: Boolean;
  { Somebody would rather keep RunnersDesk running than install. }
  Stopped: Boolean;

{ Splits 1.2.0-rc02 into 1.2.0 and rc02. }
procedure SplitVersion(const Version: String; var Numbers: Int64; var Stage: String);
var
  Hyphen: Integer;
begin
  Hyphen := Pos('-', Version);
  if Hyphen = 0 then
    Stage := ''
  else
    Stage := Copy(Version, Hyphen + 1, Length(Version));
  if Hyphen = 0 then
    Hyphen := Length(Version) + 1;
  if not StrToVersion(Copy(Version, 1, Hyphen - 1), Numbers) then
    Numbers := 0;
end;

{ Order of two versions (ADR 0023): alpha01 < beta01 < rc01 < the final one. Above 0 if the first is newer. }
function CompareVersions(const First, Second: String): Integer;
var
  FirstNumbers, SecondNumbers: Int64;
  FirstStage, SecondStage: String;
begin
  SplitVersion(First, FirstNumbers, FirstStage);
  SplitVersion(Second, SecondNumbers, SecondStage);
  Result := ComparePackedVersion(FirstNumbers, SecondNumbers);
  if Result <> 0 then
    exit;
  if FirstStage = SecondStage then
    Result := 0
  else if FirstStage = '' then
    Result := 1
  else if SecondStage = '' then
    Result := -1
  else
    Result := CompareStr(FirstStage, SecondStage);
end;

function InitializeSetup: Boolean;
var
  OtherRoot: Integer;
  Version: String;
begin
  Result := True;
  if IsAdminInstallMode then
    OtherRoot := HKEY_CURRENT_USER
  else
    OtherRoot := HKLM64;
  { Only somebody who names the kind on the command line gets here; otherwise the installer uses the kind it finds. }
  if RegQueryStringValue(OtherRoot, '{#UninstallKey}', 'DisplayVersion', Version) then
  begin
    SuppressibleMsgBox(CustomMessage('OtherKind'), mbError, MB_OK, IDOK);
    Result := False;
    exit;
  end;

  if RegQueryStringValue(HKA, '{#UninstallKey}', 'DisplayVersion', Installed) and (CompareVersions(Installed, '{#Version}') > 0) then
    Result := SuppressibleMsgBox(FmtMessage(CustomMessage('Older'), [Installed, '{#Version}']), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES;
end;

procedure InitializeWizard;
var
  Text: String;
begin
  if Installed = '' then
    Text := FmtMessage(CustomMessage('WelcomeNew'), ['{#Version}'])
  else if Installed = '{#Version}' then
    Text := FmtMessage(CustomMessage('WelcomeSame'), ['{#Version}'])
  else
    Text := FmtMessage(CustomMessage('WelcomeUpdate'), [Installed, '{#Version}']);
  if IsAdminInstallMode then
    Text := Text + #13#10#13#10 + CustomMessage('ForAll')
  else
    Text := Text + #13#10#13#10 + CustomMessage('ForMe');
  WizardForm.WelcomeLabel2.Caption := Text;
end;

{ Windows does not let anybody write into a program that runs. }
function IsRunning: Boolean;
var
  Stream: TFileStream;
begin
  Result := False;
  if not FileExists(ExpandConstant('{app}\RunnersDesk.exe')) then
    exit;
  try
    Stream := TFileStream.Create(ExpandConstant('{app}\RunnersDesk.exe'), fmOpenReadWrite);
    Stream.Free;
  except
    Result := True;
  end;
end;

{ Waits until somebody has quit RunnersDesk. False if they would rather keep it running. }
function WaitUntilClosed: Boolean;
begin
  Result := True;
  while Result and IsRunning do
    Result := SuppressibleMsgBox(CustomMessage('StillRunning'), mbError, MB_RETRYCANCEL, IDCANCEL) = IDRETRY;
end;

{ The folder everybody may change must not lead anywhere else: every user can create it beforehand, also as a link to a folder
  only administrators may change. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Found: TFindRec;
begin
  Result := '';
  if IsAdminInstallMode and FindFirst(ExpandConstant('{commonappdata}\RunnersDesk'), Found) then
  begin
    if Found.Attributes and $400 { FILE_ATTRIBUTE_REPARSE_POINT } <> 0 then
      Result := FmtMessage(CustomMessage('Linked'), [ExpandConstant('{commonappdata}\RunnersDesk')]);
    FindClose(Found);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  Installing := CurStep = ssInstall;
end;

{ Asked right before the first change, after the installer has tried to close RunnersDesk. It can still run: somebody did not want
  to close it, or it belongs to another user who is signed in. Inno Setup also asks earlier, when it looks for programs to close.
  Without a window there is nobody to ask; then the first file stops the installation. }
function IsClosed: Boolean;
begin
  Result := not Installing or WaitUntilClosed;
  if not Result then
  begin
    Stopped := True;
    WizardForm.Close;
  end;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  { They have just said so. }
  if Stopped then
    Confirm := False;
end;

{ Unlike the installer, the uninstaller does not close programs by itself and would leave half of the files. }
function InitializeUninstall: Boolean;
begin
  Result := WaitUntilClosed;
end;
