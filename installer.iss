#expr Exec('powershell.exe', '-NoProfile -ExecutionPolicy Bypass -File "' + AddBackslash(SourcePath) + 'assets\make-images.ps1"', SourcePath, 1, 0)

[Setup]
; alte Kennung behalten, damit die neue Version die alte ersetzt
AppId=Windows 11 Defender
AppName=W Defender
AppVersion=0.6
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
Name: "{autodesktop}\W Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: desktop
; Dateiname bleibt, weil die App den Autostart darunter verwaltet
Name: "{userstartup}\Windows 11 Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: autostart

[Run]
Filename: "{app}\Windows11Defender.exe"; Description: "W Defender jetzt starten"; Flags: nowait postinstall skipifsilent

[Code]
// eigener Ladebalken mit grosser Prozentzahl
var
  Track, Fill: TBitmapImage;
  Percent: TNewStaticText;

procedure InitializeWizard;
begin
  WizardForm.ProgressGauge.Visible := False;
  Percent := TNewStaticText.Create(WizardForm);
  Percent.Parent := WizardForm.InstallingPage;
  Percent.Left := WizardForm.ProgressGauge.Left;
  Percent.Top := WizardForm.ProgressGauge.Top;
  Percent.Font.Size := 26;
  Percent.Font.Style := [fsBold];
  Percent.Caption := '0 %';
  Track := TBitmapImage.Create(WizardForm);
  Track.Parent := WizardForm.InstallingPage;
  Track.SetBounds(WizardForm.ProgressGauge.Left, WizardForm.ProgressGauge.Top + ScaleY(62), WizardForm.ProgressGauge.Width, ScaleY(18));
  Track.BackColor := $4F3126;
  Fill := TBitmapImage.Create(WizardForm);
  Fill.Parent := WizardForm.InstallingPage;
  Fill.SetBounds(Track.Left, Track.Top, 0, Track.Height);
  Fill.BackColor := $F66E3B;
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
var
  Done: Integer;
begin
  Done := CurProgress div ((MaxProgress div 100) + 1);
  Fill.Width := (Track.Width * Done) div 100;
  Percent.Caption := IntToStr(Done) + ' %';
end;
