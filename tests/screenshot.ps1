# F5, Netzwerkansicht, kurzer Pfad und Update in der App pruefen.
$start = (Get-Date).ToUniversalTime()
$full = (Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/$env:GITHUB_REPOSITORY/97593d63916f9e82b3ea2eb6d32c2b29b9fb2530/tests/screenshot.ps1").Content
$head = $full.Substring(0, $full.IndexOf("Test 'Installer'"))
$head = $head.Replace('function Find-Dialog {', 'function Find-Dialog { if (-not $script:window) { return $null }')
$foot = $full.Substring($full.IndexOf('$script:report | Set-Content'))
$tests = @'
for ($i = 0; $i -lt 60; $i++) {
    $published = (gh release view --json publishedAt -q .publishedAt)
    if (([datetime]$published).ToUniversalTime() -gt $start) { break }
    Start-Sleep 10
}
$exe = "$env:LOCALAPPDATA\Programs\Windows11Defender\Windows11Defender.exe"
Start-Process out\W-Defender-Setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait
Test 'Installer' { Test-Path $exe }
(Get-Item $exe).LastWriteTime = (Get-Date).AddDays(-2)
# ein Programm in Downloads, damit der Schnellscan etwas zu pruefen hat
Copy-Item "$env:WINDIR\System32\PING.EXE" "$downloads\beispiel.exe" -Force
$script:app = Start-Process $exe -PassThru; Start-Sleep 25
$script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))

Test 'F5 startet den Schnellscan' { $script:window.SetFocus(); [System.Windows.Forms.SendKeys]::SendWait('{F5}'); Start-Sleep 25; $seen = Texts; $script:report += "        Scan: $(($seen -split ' \| ' | Where-Object { $_ -match 'Scan|Dateien|von' } | Select-Object -Last 2) -join ' / ')"; $seen -match 'Scan beendet|von \d' }
Test 'Netzwerkansicht ohne Idle' { Tab 3; Click 'Wer ist im Internet?'; Start-Sleep 6; $seen = Texts; ($seen -match 'Verbindung') -and ($seen -notmatch '(^|\| )Idle( \||$)') }
Test 'Programmstart-Waechter mit abgekuerztem Pfad' {
    $short = (New-Object -ComObject Scripting.FileSystemObject).GetFolder("$env:LOCALAPPDATA\Temp").ShortPath
    $script:report += "        Pfad: $short"
    Copy-Item "$env:WINDIR\System32\PING.EXE" "$short\probe.exe" -Force
    $null = Start-Process "$short\probe.exe" -ArgumentList '-n', '25', '127.0.0.1' -PassThru -WindowStyle Hidden
    Start-Sleep 18
    (Get-Content "$data\verlauf.log" -Raw) -match 'unsigniertes Programm'
}
Test 'Update in der App' {
    Tab 6; Click 'Nach Updates suchen'
    for ($i = 0; $i -lt 90 -and -not (Find-Dialog); $i++) { Start-Sleep 1 }
    $old = $script:app.Id; $null = Answer 6; Start-Sleep 60
    $new = Get-Process Windows11Defender -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $old } | Select-Object -First 1
    $script:app.HasExited -and ($null -ne $new) -and ((Get-Item $exe).LastWriteTime -gt (Get-Date).AddDays(-1))
}
Test 'Kein Absturzprotokoll' { -not (Test-Path "$data\crash.log") }
Get-Process Windows11Defender -ErrorAction SilentlyContinue | Stop-Process -Force

'@
Invoke-Expression ($head + $tests + $foot)
exit 0
