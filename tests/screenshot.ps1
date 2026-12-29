# Fotografiert Installer, Ladebildschirm und App-Seiten.
$full = (Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/$env:GITHUB_REPOSITORY/97593d63916f9e82b3ea2eb6d32c2b29b9fb2530/tests/screenshot.ps1").Content
$head = $full.Substring(0, $full.IndexOf("Test 'Installer'"))
$head = $head.Replace('function Find-Dialog {', 'function Find-Dialog { if (-not $script:window) { return $null }')
$foot = $full.Substring($full.IndexOf('$script:report | Set-Content'))
$tests = @'
$exe = "$env:LOCALAPPDATA\Programs\Windows11Defender\Windows11Defender.exe"
Start-Process out\W-Defender-Setup.exe; Start-Sleep 8; Shot 'inst1'
foreach ($i in 1, 2) { [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 3 }
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 30; Shot 'inst4'
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep -Milliseconds 1700; Shot 'splash'; Start-Sleep 20
$script:app = Get-Process Windows11Defender -ErrorAction SilentlyContinue | Select-Object -First 1
Test 'Installer und Start' { $null -ne $script:app }
$script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))
Shot 'dash'
Test 'Seiten oeffnen' { Tab 1; Shot 'scan'; Tab 6; Start-Sleep 2; Shot 'einst'; Tab 0; (All $T::TabItem).Count -eq 7 }
Test 'Kein Absturzprotokoll' { -not (Test-Path "$data\crash.log") }
Get-Process Windows11Defender -ErrorAction SilentlyContinue | Stop-Process -Force

'@
Invoke-Expression ($head + $tests + $foot)
exit 0
