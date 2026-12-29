; BullBrainDump-Setup.exe - Mini-Setup für BullBrainDump (Inno Setup 6.4 oder neuer), ohne Admin-Rechte.
;
;   Programm:  %LocalAppData%\Programs\BullBrainDump   (und, falls .NET 10 fehlt, der Unterordner dotnet)
;   Daten:     %AppData%\BullBrainDump                 (settings.json)
;              %LocalAppData%\BullBrainDump            (Sicherungen und frühere Stände)
;
; Das Setup enthält die App nicht. laden.ps1 holt beim Installieren die neueste Version von GitHub (BullBrainDump.zip am
; neuesten Release) und, falls sie fehlt, die .NET 10 Desktop Runtime von Microsoft. Das Repository muss dafür öffentlich sein.
; Ein erneuter Start aktualisiert BullBrainDump.
;
; Bauen macht .github/workflows/release.yml bei jedem Release:
;   ISCC.exe /DAppVersion=1.2.3 installer\BullBrainDump-Setup.iss      -> installer\Output\BullBrainDump-Setup.exe

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#define RepoUrl "https://github.com/bullworks-at/BullBrainDump"
; Gleicher Name wie in App.xaml.cs
#define RunningMutex "BullBrainDump-bullworks-at"
; Nie ändern, daran erkennt Windows eine vorhandene Installation
#define Guid "7C1E5B92-3D64-4F0A-A8B7-52E9D06C41BB"

[Setup]
AppId={{{#Guid}}
AppName=BullBrainDump
AppVersion={#AppVersion}
AppVerName=BullBrainDump
VersionInfoVersion={#AppVersion}
AppPublisher=bullworks-at
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}/issues
AppUpdatesURL={#RepoUrl}/releases
; {autopf} ist ohne Admin-Rechte %LocalAppData%\Programs
PrivilegesRequired=lowest
DefaultDirName={autopf}\BullBrainDump
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=BullBrainDump-Setup
SetupIconFile=..\Assets\BullBrainDump.ico
UninstallDisplayIcon={app}\BullBrainDump.exe
UninstallDisplayName=BullBrainDump
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
ChangesAssociations=yes
; Ein offenes BullBrainDump schließt nur der Benutzer selbst (ungespeicherte Karten), siehe AppClosed
CloseApplications=no
RestartApplications=no

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
de.AppTitle=BullBrainDump wird geladen
en.AppTitle=Downloading BullBrainDump
de.AppText=Die neueste Version kommt von GitHub (etwa 1 MB) ...
en.AppText=The latest version comes from GitHub (about 1 MB) ...
de.AppFailed=BullBrainDump konnte nicht von GitHub geladen werden:%n%n%1%n%nBitte die Internetverbindung prüfen und das Setup noch einmal starten.
en.AppFailed=BullBrainDump could not be downloaded from GitHub:%n%n%1%n%nPlease check your internet connection and run the setup again.
de.NetTitle=.NET 10 wird eingerichtet
en.NetTitle=Setting up .NET 10
de.NetText=BullBrainDump braucht die .NET 10 Desktop Runtime. Sie wird einmalig von Microsoft geladen (etwa 90 MB) ...
en.NetText=BullBrainDump needs the .NET 10 Desktop Runtime. It is downloaded once from Microsoft (about 90 MB) ...
de.NetFailed=.NET 10 konnte nicht geladen werden:%n%n%1%n%nBitte die Internetverbindung prüfen und das Setup noch einmal starten.
en.NetFailed=.NET 10 could not be downloaded:%n%n%1%n%nPlease check your internet connection and run the setup again.
de.StillOpen=BullBrainDump ist noch offen. Bitte dort speichern und schließen, dann auf „Wiederholen“ klicken.
en.StillOpen=BullBrainDump is still open. Please save your work, close it and click “Retry”.
de.OpmlTask=.opml-Dateien per Doppelklick mit BullBrainDump öffnen
en.OpmlTask=Open .opml files with BullBrainDump on double-click
de.OpmlGroup=Dateien:
en.OpmlGroup=Files:
de.OpmlType=BullBrainDump-Karte
en.OpmlType=BullBrainDump map
de.RemoveData=Sollen auch die Einstellungen und die automatischen Sicherungen gelöscht werden?%n%n%1%n%2%n%nDeine gespeicherten Karten bleiben in jedem Fall erhalten.
en.RemoveData=Also delete the settings and the automatic backups?%n%n%1%n%2%n%nYour saved maps are kept in any case.

[Tasks]
Name: "opml"; Description: "{cm:OpmlTask}"; GroupDescription: "{cm:OpmlGroup}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "laden.ps1"; Flags: dontcopy
; Von laden.ps1 in PrepareToInstall dorthin entpackt
Source: "{tmp}\app\*"; DestDir: "{app}"; Flags: external ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\BullBrainDump"; Filename: "{app}\BullBrainDump.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\BullBrainDump"; Filename: "{app}\BullBrainDump.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
; Dateityp. „Öffnen mit“ bietet BullBrainDump immer an, der Doppelklick kommt nur mit dem Häkchen dazu.
Root: HKA; Subkey: "Software\Classes\BullBrainDump.opml"; ValueType: string; ValueData: "{cm:OpmlType}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\BullBrainDump.opml\DefaultIcon"; ValueType: string; ValueData: "{app}\BullBrainDump.exe,0"
Root: HKA; Subkey: "Software\Classes\BullBrainDump.opml\shell\open\command"; ValueType: string; ValueData: """{app}\BullBrainDump.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\.opml\OpenWithProgids"; ValueType: string; ValueName: "BullBrainDump.opml"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.opml"; ValueType: string; ValueData: "BullBrainDump.opml"; Flags: uninsdeletevalue; Tasks: opml
; Damit BullBrainDump unter Einstellungen, Apps, Standard-Apps steht
Root: HKA; Subkey: "Software\bullworks-at\BullBrainDump"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\bullworks-at\BullBrainDump\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "BullBrainDump"
Root: HKA; Subkey: "Software\bullworks-at\BullBrainDump\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Mindmaps im OPML-Format"
Root: HKA; Subkey: "Software\bullworks-at\BullBrainDump\Capabilities\FileAssociations"; ValueType: string; ValueName: ".opml"; ValueData: "BullBrainDump.opml"
Root: HKA; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "BullBrainDump"; ValueData: "Software\bullworks-at\BullBrainDump\Capabilities"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\BullBrainDump.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,BullBrainDump}"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
; Von laden.ps1 angelegt, Inno Setup kennt diese Dateien nicht
Type: filesandordirs; Name: "{app}\dotnet"

[Code]
{ Fragt nach, solange BullBrainDump offen ist. False = Abbrechen }
function AppClosed: Boolean;
begin
  Result := True;
  while CheckForMutexes('{#RunningMutex}') do
    if SuppressibleMsgBox(CustomMessage('StillOpen'), mbError, MB_RETRYCANCEL, IDCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
end;

function InitializeSetup: Boolean;
begin
  Result := AppClosed;
end;

function InitializeUninstall: Boolean;
begin
  Result := AppClosed;
end;

{ Ist im angegebenen .NET-Ordner eine Desktop Runtime 10? }
function HasDesktopRuntime(const Root: String): Boolean;
var
  Find: TFindRec;
begin
  Result := FindFirst(Root + '\shared\Microsoft.WindowsDesktop.App\10.*', Find);
  if Result then FindClose(Find);
end;

{ Startet laden.ps1 und zeigt dabei eine Fortschrittsseite. Liefert '' oder die Fehlermeldung. }
function Load(const What, Target, Title, Text: String): String;
var
  Page: TOutputMarqueeProgressWizardPage;
  DoneFile: String;
  Lines: TArrayOfString;
  ResultCode: Integer;
begin
  Result := '';
  DoneFile := ExpandConstant('{tmp}\fertig-') + What + '.txt';
  DeleteFile(DoneFile);
  Page := CreateOutputMarqueeProgressPage(Title, '');
  Page.SetText(Text, '');
  Page.Show;
  try
    if not Exec('powershell.exe', '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\laden.ps1') +
                '" -Was ' + What + ' -Ziel "' + Target + '" -Fertig "' + DoneFile + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      Result := SysErrorMessage(ResultCode)
    else if not LoadStringsFromFile(DoneFile, Lines) then
      Result := 'PowerShell ' + IntToStr(ResultCode)
    else if GetArrayLength(Lines) > 0 then
      Result := Trim(Lines[0]);
  finally
    Page.Hide;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Net: String;
begin
  ExtractTemporaryFile('laden.ps1');
  Result := Load('app', ExpandConstant('{tmp}\app'), CustomMessage('AppTitle'), CustomMessage('AppText'));
  if Result <> '' then
  begin
    Result := FmtMessage(CustomMessage('AppFailed'), [Result]);
    Exit;
  end;

  Net := ExpandConstant('{app}\dotnet');
  if HasDesktopRuntime(ExpandConstant('{commonpf64}\dotnet')) or HasDesktopRuntime(Net) then Exit;
  Result := Load('net', Net, CustomMessage('NetTitle'), CustomMessage('NetText'));
  if Result <> '' then Result := FmtMessage(CustomMessage('NetFailed'), [Result]);
end;

{ Unter „Installierte Apps“ die geladene Version zeigen, nicht die des Setups }
procedure CurStepChanged(CurStep: TSetupStep);
var
  Version: String;
begin
  if (CurStep = ssPostInstall) and GetVersionNumbersString(ExpandConstant('{app}\BullBrainDump.exe'), Version) then
  begin
    if Copy(Version, Length(Version) - 1, 2) = '.0' then Version := Copy(Version, 1, Length(Version) - 2);
    RegWriteStringValue(HKA, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#Guid}' + '}_is1', 'DisplayVersion', Version);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Settings, Backups: String;
begin
  if (CurUninstallStep <> usPostUninstall) or UninstallSilent then Exit;
  Settings := ExpandConstant('{userappdata}\BullBrainDump');
  Backups := ExpandConstant('{localappdata}\BullBrainDump');
  if DirExists(Settings) or DirExists(Backups) then
    if MsgBox(FmtMessage(CustomMessage('RemoveData'), [Settings, Backups]), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    begin
      DelTree(Settings, True, True, True);
      DelTree(Backups, True, True, True);
    end;
end;
