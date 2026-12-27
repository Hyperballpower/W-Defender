#expr Exec('powershell.exe', '-NoProfile -ExecutionPolicy Bypass -File "' + AddBackslash(SourcePath) + 'assets\make-images.ps1"', SourcePath, 1, 0)

[Setup]
; alte Kennung behalten, damit die neue Version die alte ersetzt
AppId=Windows 11 Defender
AppName=W Defender
AppVersion=0.7
AppMutex=Windows11Defender
MinVersion=10.0
DefaultDirName={autopf}\Windows11Defender
PrivilegesRequired=lowest
OutputDir=out
OutputBaseFilename=W-Defender-Setup
#if Ver >= EncodeVer(6,6,0)
WizardStyle=modern dark
#else
WizardStyle=modern
#endif
WizardSizePercent=125
WizardImageFile=assets\wizard.bmp
WizardSmallImageFile=assets\small.bmp
#if FileExists(AddBackslash(SourcePath) + "assets/app.ico")
SetupIconFile=assets\app.ico
#endif
DisableWelcomePage=no
DisableProgramGroupPage=yes
DisableDirPage=yes
UninstallDisplayName=W Defender
UninstallDisplayIcon={app}\Windows11Defender.exe

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Messages]
de.ClickNext=
de.WelcomeLabel1=Willkommen bei W Defender
de.WelcomeLabel2=In wenigen Sekunden ist dein zusätzlicher Schutz eingerichtet.%n%nMicrosoft Defender bleibt aktiv und sollte eingeschaltet bleiben.%n%nKlicke auf „Weiter“, um zu beginnen.
de.WizardSelectTasks=Deine Auswahl
de.SelectTasksDesc=Wie möchtest du W Defender nutzen?
de.SelectTasksLabel2=Wähle die gewünschten Optionen aus.
de.WizardReady=Alles bereit
de.ReadyLabel1=W Defender kann jetzt installiert werden.
de.WizardInstalling=Installation läuft
de.InstallingLabel=Dein Schutz wird eingerichtet …
de.FinishedHeadingLabel=Fertig, du bist startklar!
de.FinishedLabel=W Defender wurde installiert. Das Schild-Symbol neben der Uhr zeigt, dass die App läuft.

[Tasks]
Name: desktop; Description: "Verknüpfung auf dem Desktop erstellen"
Name: autostart; Description: "Beim Anmelden automatisch starten (empfohlen)"

[InstallDelete]
Type: files; Name: "{autoprograms}\Windows 11 Defender.lnk"
Type: files; Name: "{autodesktop}\Windows 11 Defender.lnk"

[Files]
; ignoreversion: alle Builds haben dieselbe Dateiversion, sonst würde nichts ersetzt
Source: "dist\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\W Defender"; Filename: "{app}\Windows11Defender.exe"
; bei stillen Updates nichts neu anlegen, was der Nutzer abgeschaltet hat
Name: "{autodesktop}\W Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: desktop; Check: not WizardSilent
; Dateiname bleibt, weil die App den Autostart darunter verwaltet
Name: "{userstartup}\Windows 11 Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: autostart; Check: not WizardSilent

[Registry]
; Autostart-Eintrag der App bei der Deinstallation entfernen
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Windows11Defender"; Flags: uninsdeletevalue
; keinen doppelten Autostart anlegen
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Windows11Defender"; Flags: deletevalue; Tasks: autostart; Check: not WizardSilent

[Run]
Filename: "{app}\Windows11Defender.exe"; Description: "W Defender jetzt starten"; Flags: nowait postinstall skipifsilent

[Code]
// Ladebalken aus Bloecken mit Farbverlauf, Prozentzahl und Schritten
const
  Blocks = 24;
var
  Bar: array of TBitmapImage;
  Steps: array of TNewStaticText;
  Percent: TNewStaticText;

function StepText(I: Integer): String;
begin
  case I of
    0: Result := 'Programm kopieren';
    1: Result := 'Verknüpfungen anlegen';
  else
    Result := 'Schutz einrichten';
  end;
end;

procedure ShowProgress(Done: Integer);
var
  I, Red, Green, Blue: Integer;
begin
  Percent.Caption := IntToStr(Done) + ' %';
  for I := 0 to Blocks - 1 do
  begin
    Red := 59 - (25 * I) div Blocks;
    Green := 110 + (101 * I) div Blocks;
    Blue := 246 - (8 * I) div Blocks;
    if I * 100 < Done * Blocks then
      Bar[I].BackColor := (Blue shl 16) or (Green shl 8) or Red
    else
      Bar[I].BackColor := $4F3126;
  end;
  for I := 0 to 2 do
    if Done >= 60 + 20 * I then
      Steps[I].Caption := #$2714 + '  ' + StepText(I)
    else
      Steps[I].Caption := #$25CB + '  ' + StepText(I);
end;

procedure InitializeWizard;
var
  I, Left, Top, Width: Integer;
begin
  WizardForm.ProgressGauge.Visible := False;
  WizardForm.StatusLabel.Visible := False;
  WizardForm.FilenameLabel.Visible := False;
  Left := WizardForm.ProgressGauge.Left;
  Top := WizardForm.StatusLabel.Top;
  Percent := TNewStaticText.Create(WizardForm);
  Percent.Parent := WizardForm.InstallingPage;
  Percent.Left := Left;
  Percent.Top := Top;
  Percent.Font.Size := 30;
  Percent.Font.Style := [fsBold];
  Width := WizardForm.ProgressGauge.Width div Blocks;
  SetArrayLength(Bar, Blocks);
  for I := 0 to Blocks - 1 do
  begin
    Bar[I] := TBitmapImage.Create(WizardForm);
    Bar[I].Parent := WizardForm.InstallingPage;
    Bar[I].SetBounds(Left + I * Width, Top + ScaleY(64), Width - ScaleX(3), ScaleY(22));
  end;
  SetArrayLength(Steps, 3);
  for I := 0 to 2 do
  begin
    Steps[I] := TNewStaticText.Create(WizardForm);
    Steps[I].Parent := WizardForm.InstallingPage;
    Steps[I].Left := Left;
    Steps[I].Top := Top + ScaleY(106 + 28 * I);
    Steps[I].Font.Size := 11;
  end;
  ShowProgress(0);
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
begin
  ShowProgress(CurProgress div ((MaxProgress div 100) + 1));
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    ShowProgress(100);
end;
