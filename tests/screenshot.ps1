# Fotografiert den Ladeschild im Installer und die Download-Animation in der App.
$full = (Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/$env:GITHUB_REPOSITORY/97593d63916f9e82b3ea2eb6d32c2b29b9fb2530/tests/screenshot.ps1").Content
$head = $full.Substring(0, $full.IndexOf("Test 'Installer'"))
$head = $head.Replace('function Find-Dialog {', 'function Find-Dialog { if (-not $script:window) { return $null }')
$foot = $full.Substring($full.IndexOf('$script:report | Set-Content'))
$tests = @'
$exe = "$env:LOCALAPPDATA\Programs\Windows11Defender\Windows11Defender.exe"
Start-Process out\W-Defender-Setup.exe; Start-Sleep 8
foreach ($i in 1, 2) { [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 3 }
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep -Milliseconds 700; Shot 'balken1'; Start-Sleep -Milliseconds 900; Shot 'balken2'; Start-Sleep 30
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 20
$script:app = Get-Process Windows11Defender -ErrorAction SilentlyContinue | Select-Object -First 1
Test 'Installer und Start' { $null -ne $script:app }
$script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))
Test 'Download-Animation und Update' {
    Tab 6; Click 'Nach Updates suchen'; Shot 'download1'
    for ($i = 0; $i -lt 90 -and -not (Find-Dialog); $i++) { Start-Sleep 1 }
    Shot 'download2'; $old = $script:app.Id; $null = Answer 6; Start-Sleep 45
    $null -ne (Get-Process Windows11Defender -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $old })
}
Test 'Kein Absturzprotokoll' { -not (Test-Path "$data\crash.log") }
Get-Process Windows11Defender -ErrorAction SilentlyContinue | Stop-Process -Force

'@
Invoke-Expression ($head + $tests + $foot)
exit 0
