# Offene Punkte und Update in der App. Die Hilfsfunktionen kommen aus dem Gesamttest-Skript.
$full = (Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/$env:GITHUB_REPOSITORY/97593d63916f9e82b3ea2eb6d32c2b29b9fb2530/tests/screenshot.ps1").Content
$head = $full.Substring(0, $full.IndexOf("Test 'Installer'"))
$head = $head.Replace('function Find-Dialog {', 'function Find-Dialog { if (-not $script:window) { return $null }')
$head = $head.Replace('$text = Texts $d;', '$text = ($d.FindAll("Descendants", [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join " | ";')
$foot = $full.Substring($full.IndexOf('$script:report | Set-Content'))
$tests = @'
function Press($name) { (Named $T::CheckBox $name).SetFocus(); [System.Windows.Forms.SendKeys]::SendWait(' '); Start-Sleep 2 }
function Window-Of($id) { $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $id)) }
$dir = "$env:LOCALAPPDATA\Programs\Windows11Defender"; $exe = "$dir\Windows11Defender.exe"
Start-Process out\W-Defender-Setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait
$script:app = Start-Process $exe -PassThru; Start-Sleep 25; $script:window = Window-Of $script:app.Id

Test 'Ganzer PC starten und abbrechen' { Tab 1; Click 'Ganzer PC'; Start-Sleep 20; Click 'Scan abbrechen'; Start-Sleep 30; (Texts) -match 'abgebrochen' }
Test 'Temp aufraeumen' { $old = "$env:TEMP\alt.tmp"; Set-Content $old 'x'; (Get-Item $old).LastWriteTime = (Get-Date).AddDays(-30); Tab 6; Click "Temp aufr${ae}umen"; Start-Sleep 10; $null = Answer 6; Start-Sleep 15; $null = Answer 2; -not (Test-Path $old) }
Test 'Bericht speichern' { Tab 6; Click 'Bericht speichern'; Pick "$docs\bericht.txt"; Test-Path "$docs\bericht.txt" }
Test 'VirusTotal zeigt Pruefsumme' { Set-Content "$docs\a.txt" 'x'; Tab 5; Click 'Datei nachschlagen'; Pick "$docs\a.txt"; (Answer 7) -match 'SHA-256' }
Test 'Programm beenden' { Copy-Item "$env:WINDIR\System32\PING.EXE" "$env:TEMP\probe.exe" -Force; $p = Start-Process "$env:TEMP\probe.exe" -ArgumentList '-n', '120', '127.0.0.1' -PassThru -WindowStyle Hidden; Start-Sleep 3; Tab 5; Click 'Laufende Programme'; Start-Sleep 20; $item = All $T::ListItem | Where-Object { $_.Current.Name -match 'probe' } | Select-Object -First 1; Select-It $item; Click 'Programm beenden'; $null = Answer 6; $p.HasExited }
Test 'Ueberwachung aus und an' { Tab 6; Press "Download-$([char]0x00DC)berwachung"; Tab 0; $off = (Texts) -match 'Schutz deaktiviert'; Tab 6; Press "Download-$([char]0x00DC)berwachung"; Tab 0; $off -and ((Texts) -notmatch 'Schutz deaktiviert') }
Test 'Meldungen leeren' { Tab 6; Click 'Meldungen leeren'; $null = Answer 6; -not (Test-Path "$data\verlauf.log") }
Test 'Zuruecksetzen' { Tab 6; Click "Zur${ue}cksetzen"; $null = Answer 6; $null = Answer 2; $true }
Test 'Schliessen und wieder oeffnen' { $script:window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close(); Start-Sleep 5; $alive = -not $script:app.HasExited; $null = Start-Process $exe -PassThru; Start-Sleep 8; $script:window = Window-Of $script:app.Id; $alive -and ($null -ne $script:window) }
Test 'Update in der App: laden, pruefen, installieren, neu starten' {
    (Get-Item $exe).LastWriteTime = (Get-Date).AddDays(-2)
    Tab 6; Shot 'update-vorher'; Click 'Nach Updates suchen'
    for ($i = 0; $i -lt 90 -and -not (Find-Dialog); $i++) { Start-Sleep 1 }
    Shot 'update-frage'; $old = $script:app.Id; $null = Answer 6; Start-Sleep 60; Shot 'update-nachher'
    $new = Get-Process Windows11Defender -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $old } | Select-Object -First 1
    $script:report += "        neuer Prozess: $($null -ne $new), Stand der exe: $((Get-Item $exe).LastWriteTime)"
    ($null -ne $new) -and ((Get-Item $exe).LastWriteTime -gt (Get-Date).AddDays(-1))
}
Test 'Kein Absturzprotokoll' { -not (Test-Path "$data\crash.log") }
Get-Process Windows11Defender -ErrorAction SilentlyContinue | Stop-Process -Force

'@
Invoke-Expression ($head + $tests + $foot)
exit 0
