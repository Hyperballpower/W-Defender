#expr Exec('powershell.exe', '-NoProfile -ExecutionPolicy Bypass -File "' + AddBackslash(SourcePath) + 'assets\make-images.ps1"', SourcePath, 1, 0)
#define Build GetEnv('GITHUB_RUN_NUMBER')

[Setup]
; alte Kennung behalten, damit die neue Version die alte ersetzt
AppId=Windows 11 Defender
AppName=W Defender
AppVersion=0.5.{#Build}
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
WizardSizePercent=130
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
de.SetupWindowTitle=W Defender installieren
de.BeveledLabel=W Defender 0.5
de.ClickNext=
de.ButtonNext=&Weiter →
de.ButtonInstall=&Jetzt installieren
de.ButtonFinish=&Los geht's
de.WelcomeLabel1=Schütze deinen PC
de.WelcomeLabel2=W Defender ist in wenigen Sekunden eingerichtet.%n%n✔  Neue Downloads werden sofort geprüft%n✔  Gefährliche Dateien kommen in Quarantäne%n✔  Du wirst vor verdächtigen Programmen gewarnt%n%nMicrosoft Defender bleibt dabei aktiv.
de.WizardSelectTasks=Deine Auswahl
de.SelectTasksDesc=Wie möchtest du W Defender nutzen?
de.SelectTasksLabel2=Beides ist empfohlen. Du kannst es später in den Einstellungen ändern.
de.WizardReady=Alles bereit
de.ReadyLabel1=Ein Klick noch, dann ist dein Schutz aktiv.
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
; ignoreversion: immer ersetzen
Source: "dist\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\W Defender"; Filename: "{app}\Windows11Defender.exe"
Name: "{autodesktop}\W Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: desktop; Check: not WizardSilent
Name: "{userstartup}\Windows 11 Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: autostart; Check: not WizardSilent

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Windows11Defender"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Windows11Defender"; Flags: deletevalue; Tasks: autostart; Check: not WizardSilent

[Run]
Filename: "{app}\Windows11Defender.exe"; Description: "W Defender jetzt starten"; Flags: nowait postinstall skipifsilent

[Code]
// Ladering aus 40 Punkten mit Farbverlauf, Prozentzahl in der Mitte
const
  Dots = 40;
var
  Dot: array of TBitmapImage;
  Percent, Step: TNewStaticText;
  CenterX, CenterY: Integer;

procedure ShowProgress(Done: Integer);
var
  I, Red, Green, Blue: Integer;
begin
  for I := 0 to Dots - 1 do
  begin
    Red := 139 - (105 * I) div Dots;
    Green := 92 + (119 * I) div Dots;
    Blue := 246 - (8 * I) div Dots;
    if I * 100 < Done * Dots then
      Dot[I].BackColor := (Blue shl 16) or (Green shl 8) or Red
    else
      Dot[I].BackColor := $4A3326;
  end;
  Percent.Caption := IntToStr(Done) + ' %';
  Percent.Left := CenterX - Percent.Width div 2;
  Percent.Top := CenterY - Percent.Height div 2;
  if Done < 60 then Step.Caption := 'Programm wird kopiert'
  else if Done < 100 then Step.Caption := 'Verknüpfungen werden angelegt'
  else Step.Caption := #$2714 + '  Schutz eingerichtet';
  Step.Left := CenterX - Step.Width div 2;
end;

procedure InitializeWizard;
var
  I, Radius, Size: Integer;
  X, Y, Old: Extended;
begin
  WizardForm.ProgressGauge.Visible := False;
  WizardForm.StatusLabel.Visible := False;
  WizardForm.FilenameLabel.Visible := False;
  Radius := ScaleY(72);
  Size := ScaleY(9);
  CenterX := WizardForm.ProgressGauge.Left + WizardForm.ProgressGauge.Width div 2;
  CenterY := WizardForm.StatusLabel.Top + Radius + Size;
  SetArrayLength(Dot, Dots);
  X := 0;
  Y := -1;
  for I := 0 to Dots - 1 do
  begin
    Dot[I] := TBitmapImage.Create(WizardForm);
    Dot[I].Parent := WizardForm.InstallingPage;
    Dot[I].SetBounds(CenterX + Round(X * Radius) - Size div 2, CenterY + Round(Y * Radius) - Size div 2, Size, Size);
    Old := X;
    X := X * 0.987688 - Y * 0.156434;
    Y := Old * 0.156434 + Y * 0.987688;
  end;
  Percent := TNewStaticText.Create(WizardForm);
  Percent.Parent := WizardForm.InstallingPage;
  Percent.Font.Size := 24;
  Percent.Font.Style := [fsBold];
  Step := TNewStaticText.Create(WizardForm);
  Step.Parent := WizardForm.InstallingPage;
  Step.Font.Size := 11;
  Step.Top := CenterY + Radius + ScaleY(20);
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
