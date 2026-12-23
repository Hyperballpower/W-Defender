[Setup]
AppName=Windows 11 Defender
AppVersion=0.4
AppMutex=Windows11Defender
DefaultDirName={autopf}\Windows11Defender
PrivilegesRequired=lowest
OutputDir=out
OutputBaseFilename=Windows11Defender-Setup

[Tasks]
Name: desktop; Description: "Desktop-Verknüpfung"
Name: autostart; Description: "Mit Windows starten"

[Files]
Source: "dist\*"; DestDir: "{app}"; Flags: recursesubdirs

[Icons]
Name: "{autoprograms}\Windows 11 Defender"; Filename: "{app}\Windows11Defender.exe"
Name: "{autodesktop}\Windows 11 Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: desktop
Name: "{userstartup}\Windows 11 Defender"; Filename: "{app}\Windows11Defender.exe"; Tasks: autostart

[Run]
Filename: "{app}\Windows11Defender.exe"; Description: "Jetzt starten"; Flags: nowait postinstall skipifsilent
