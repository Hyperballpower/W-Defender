# Windows 11 Defender

Zusätzlicher Download-Schutz für Windows 11 (C#/.NET 8, WPF). Ergänzt Microsoft Defender, ersetzt ihn nicht.

## Phase 1
- Überwachung von Downloads, Desktop und Dokumente
- Analyse: SHA-256, Dateiaufbau, Endung, Internet-Herkunft, Herausgeber, EICAR-Testsignatur
- Scan durch Microsoft Defender (MpCmdRun)
- Warnungen, verschlüsselte Quarantäne (AES-GCM, Schlüssel per DPAPI), Ordnerscan, Protokoll

## Noch NICHT umgesetzt
Windows-Dienst, Tray-Symbol, Ransomware-, Web- und Netzwerkschutz, Prozessübersicht, Updates, geplante Scans, Ausnahmen, SQLite, Installer.

## Grenzen
- Schutz nur, solange die App läuft (auch minimiert). Sie blockiert Programmstarts nicht systemweit.
- Der Herausgeber wird angezeigt, die Signatur aber nicht auf Gültigkeit geprüft.
- „Unauffällig“ heißt nicht „garantiert sicher“.

## Bauen
Mit .NET 8 SDK unter Windows:

`dotnet publish src -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o dist`

Zum Testen nur die EICAR-Testdatei (eicar.org) verwenden, niemals echte Malware.
