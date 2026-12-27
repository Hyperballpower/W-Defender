# Prueft das Update in der App. Die Hilfsfunktionen kommen aus dem Gesamttest-Skript.
$start = (Get-Date).ToUniversalTime()
$full = (Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/$env:GITHUB_REPOSITORY/97593d63916f9e82b3ea2eb6d32c2b29b9fb2530/tests/screenshot.ps1").Content
$head = $full.Substring(0, $full.IndexOf("Test 'Installer'"))
$head = $head.Replace('function Find-Dialog {', 'function Find-Dialog { if (-not $script:window) { return $null }')
$foot = $full.Substring($full.IndexOf('$script:report | Set-Content'))
$tests = @'
# warten, bis der Release-Build dieses Stands veroeffentlicht ist
for ($i = 0; $i -lt 60; $i++) {
    $published = (gh release view --json publishedAt -q .publishedAt)
    if (([datetime]$published).ToUniversalTime() -gt $start) { break }
    Start-Sleep 10
}
$exe = "$env:LOCALAPPDATA\Programs\Windows11Defender\Windows11Defender.exe"
Start-Process out\W-Defender-Setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait
(Get-Item $exe).LastWriteTime = (Get-Date).AddDays(-2)
$script:app = Start-Process $exe -PassThru; Start-Sleep 25
$script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))

Test 'Update in der App: laden, pruefen, installieren, neu starten' {
    Tab 6; Click 'Nach Updates suchen'
    for ($i = 0; $i -lt 90 -and -not (Find-Dialog); $i++) { Start-Sleep 1 }
    Shot 'update-frage'; $old = $script:app.Id; $null = Answer 6; Start-Sleep 60; Shot 'update-nachher'
    $new = Get-Process Windows11Defender -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $old } | Select-Object -First 1
    $script:report += "        alte App beendet: $($script:app.HasExited), neuer Prozess: $($null -ne $new), Stand der exe: $((Get-Item $exe).LastWriteTime)"
    $script:app.HasExited -and ($null -ne $new) -and ((Get-Item $exe).LastWriteTime -gt (Get-Date).AddDays(-1))
}
Test 'Kein Absturzprotokoll' { -not (Test-Path "$data\crash.log") }
Get-Process Windows11Defender -ErrorAction SilentlyContinue | Stop-Process -Force

'@
Invoke-Expression ($head + $tests + $foot)
exit 0
