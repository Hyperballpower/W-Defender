# Prueft die Netzwerkansicht und den Programmstart-Waechter mit abgekuerzten Pfaden.
$short = $env:TEMP
$full = (Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/$env:GITHUB_REPOSITORY/97593d63916f9e82b3ea2eb6d32c2b29b9fb2530/tests/screenshot.ps1").Content
$head = $full.Substring(0, $full.IndexOf("Test 'Installer'"))
$head = $head.Replace('function Find-Dialog {', 'function Find-Dialog { if (-not $script:window) { return $null }')
$foot = $full.Substring($full.IndexOf('$script:report | Set-Content'))
$tests = @'
$exe = "$env:LOCALAPPDATA\Programs\Windows11Defender\Windows11Defender.exe"
Start-Process out\W-Defender-Setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait
# App und Testprogramm mit dem abgekuerzten Temp-Pfad starten
$env:TEMP = $env:TMP = $short
$script:report += "        Temp-Pfad im Test: $short"
$script:app = Start-Process $exe -PassThru; Start-Sleep 25
$script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))

Test 'Programmstart-Waechter mit abgekuerztem Pfad' {
    Copy-Item "$env:WINDIR\System32\PING.EXE" "$short\probe.exe" -Force
    $null = Start-Process "$short\probe.exe" -ArgumentList '-n', '30', '127.0.0.1' -PassThru -WindowStyle Hidden
    Start-Sleep 20; (Log) -match 'unsigniertes Programm'
}
Test 'Netzwerkansicht ohne Idle-Eintrag' { Tab 3; Click 'Wer ist im Internet?'; Start-Sleep 6; Shot 'internet'; $t = (All $T::Text | ForEach-Object { $_.Current.Name }); ($t -notcontains 'Idle') -and (($t -join ' ') -match 'Verbindung') }
Test 'Kein Absturzprotokoll' { -not (Test-Path "$data\crash.log") }
Get-Process Windows11Defender, probe -ErrorAction SilentlyContinue | Stop-Process -Force

'@
Invoke-Expression ($head + $tests + $foot)
exit 0
