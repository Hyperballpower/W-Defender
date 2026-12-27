# Ladering, Ladebildschirm, F5 und Update in der App pruefen.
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
Start-Process out\W-Defender-Setup.exe
Start-Sleep 8
foreach ($i in 1, 2) { [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 3 }
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep -Milliseconds 700; Shot 'balken1'; Start-Sleep -Milliseconds 800; Shot 'balken2'
Start-Sleep 30
Test 'Installer mit Ladering' { Test-Path $exe }
Get-Process Windows11Defender, W-Defender-Setup* -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep 3
(Get-Item $exe).LastWriteTime = (Get-Date).AddDays(-2)
$script:app = Start-Process $exe -PassThru; Start-Sleep -Milliseconds 1800; Shot 'start'; Start-Sleep 25
$script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))
Shot 'dashboard'

Test 'F5 startet den Schnellscan' { $script:window.SetFocus(); [System.Windows.Forms.SendKeys]::SendWait('{F5}'); Start-Sleep 4; Click 'Scan abbrechen'; Start-Sleep 20; (Texts) -match 'abgebrochen|Scan beendet' }
Test 'Kachel auf der Startseite oeffnet Bereich' { Tab 0; Click 'PC-Check'; (Texts) -match 'Laufende Programme' }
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
