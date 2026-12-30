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
de.InstallingLabel=Dein Schutzschild wird aufgeladen …
de.FinishedHeadingLabel=Fertig, du bist startklar!
de.FinishedLabel=W Defender wurde installiert. Das Schild-Symbol neben der Uhr zeigt, dass die App läuft.

[Tasks]
Name: desktop; Description: "Verknüpfung auf dem Desktop erstellen"
Name: autostart; Description: "Beim Anmelden automatisch starten (empfohlen)"

[InstallDelete]
Type: files; Name: "{autoprograms}\Windows 11 Defender.lnk"
Type: files; Name: "{autodesktop}\Windows 11 Defender.lnk"

[Files]
; Einzelbilder des Ladeschilds, werden nicht installiert
Source: "assets\frames\*.bmp"; Flags: dontcopy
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
// Ladeschild: je 2 Prozent ein Einzelbild mit steigender Welle
var
  Picture: TBitmapImage;
  Step: TNewStaticText;
  Shown, CenterX: Integer;

procedure ShowProgress(Done: Integer);
var
  Frame: Integer;
begin
  Frame := Done div 2;
  if Frame > 50 then Frame := 50;
  if Frame = Shown then exit;
  Shown := Frame;
  Picture.Bitmap.LoadFromFile(ExpandConstant('{tmp}\f') + IntToStr(Frame) + '.bmp');
  if Done < 60 then Step.Caption := 'Programm wird kopiert'
  else if Done < 100 then Step.Caption := 'Verknüpfungen werden angelegt'
  else Step.Caption := #$2714 + '  Schutzschild aktiv';
  Step.Left := CenterX - Step.Width div 2;
end;

procedure InitializeWizard;
begin
  ExtractTemporaryFiles('*.bmp');
  WizardForm.ProgressGauge.Visible := False;
  WizardForm.StatusLabel.Visible := False;
  WizardForm.FilenameLabel.Visible := False;
  CenterX := WizardForm.ProgressGauge.Left + WizardForm.ProgressGauge.Width div 2;
  Picture := TBitmapImage.Create(WizardForm);
  Picture.Parent := WizardForm.InstallingPage;
  Picture.Stretch := True;
  Picture.SetBounds(CenterX - ScaleY(84), WizardForm.StatusLabel.Top, ScaleY(168), ScaleY(192));
  Step := TNewStaticText.Create(WizardForm);
  Step.Parent := WizardForm.InstallingPage;
  Step.Font.Size := 11;
  Step.Top := Picture.Top + Picture.Height + ScaleY(8);
  Shown := -1;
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
