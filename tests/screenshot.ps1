# Baut den Installer, fotografiert ihn und danach die App. Ergebnis im Pre-Release "testbilder".
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { }
New-Item -ItemType Directory shots -Force | Out-Null

function Shot($name) {
    $area = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = New-Object System.Drawing.Bitmap $area.Width, $area.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($area.Location, [System.Drawing.Point]::Empty, $area.Size)
    $bmp.Save("$PWD\shots\$name.png")
    $g.Dispose(); $bmp.Dispose()
}

choco install innosetup -y --no-progress
Remove-Item dist -Recurse -Force
dotnet publish src -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o dist
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" installer.iss 2>&1 | Set-Content shots\bericht.txt

Start-Process out\W-Defender-Setup.exe
Start-Sleep 8
foreach ($i in 1, 2) { [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 3 }
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep -Milliseconds 900; Shot 'setup-lauf'
Start-Sleep 30

$app = Start-Process "$env:LOCALAPPDATA\Programs\Windows11Defender\Windows11Defender.exe" -PassThru
Start-Sleep -Milliseconds 2500; Shot 'start'
Start-Sleep 20
$A = [System.Windows.Automation.AutomationElement]
$window = $A::RootElement.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, $app.Id)))
$tabs = $window.FindAll('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::TabItem)))
for ($i = 0; $i -lt $tabs.Count; $i++) {
    $tabs[$i].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep 3
    Shot "tab$($i + 1)"
}
"Tabs: $($tabs.Count), laeuft: $(-not $app.HasExited)" | Add-Content shots\bericht.txt
$crash = "$env:LOCALAPPDATA\Windows11Defender\crash.log"
if (Test-Path $crash) { Copy-Item $crash shots\crash.txt }

gh release delete testbilder --yes --cleanup-tag
gh release create testbilder (Get-ChildItem shots).FullName --prerelease --title "Testbilder" --notes "Automatischer Test"
