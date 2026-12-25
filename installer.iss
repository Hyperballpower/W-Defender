#expr Exec('powershell.exe', '-NoProfile -ExecutionPolicy Bypass -File "' + AddBackslash(SourcePath) + 'assets\make-images.ps1"', SourcePath, 1, 0)

[Setup]
; alte Kennung behalten, damit die neue Version die alte ersetzt
AppId=Windows 11 Defender
AppName=W Defender
AppVersion=0.5
AppMutex=Windows11Defender
MinVersion=10.0
DefaultDirName={autopf}\Windows11Defender
PrivilegesRequired=lowest
OutputDir=out
OutputBaseFilename=Windows11Defender-Setup
#if Ver >= EncodeVer(6,6,0)
WizardStyle=modern dark
#else
WizardStyle=modern
#endif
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
de.WelcomeLabel1=Willkommen bei W Defender
de.WelcomeLabel2=Zusätzlicher Schutz für deinen PC:%n%n• Überwachung neuer Downloads%n• Virenscans mit Quarantäne%n• Prozess- und Autostart-Übersicht%n%nMicrosoft Defender bleibt aktiv und sollte eingeschaltet bleiben.
de.FinishedHeadingLabel=Alles bereit!

[Tasks]
Name: desktop; Description: "Verknüpfung auf dem Desktop erstellen"
Name: autostart; Description: "Beim Anmelden automatisch starten (empfohlen für dauerhaften Schutz)"

[InstallDelete]
Type: files; Name: "{autoprograms}\Windows 11 Defender.lnk"
Type: files; Name: "{autodesktop}\Windows 11 Defender.lnk"

[Files]
Source: "dist\*"; DestDir: "{app}"; Flags: recursesubdirs

[Icons]
Name: "{autoprograms}\W Defender"; Filename: "{app}\Windows11Defender.exe"
Name: "{autodesktop}\W Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: desktop
; Dateiname bleibt, weil die App den Autostart darunter verwaltet
Name: "{userstartup}\Windows 11 Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: autostart

[Run]
Filename: "{app}\Windows11Defender.exe"; Description: "W Defender jetzt starten"; Flags: nowait postinstall skipifsilent
