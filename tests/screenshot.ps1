# Startet die App auf dem Build-Rechner, fotografiert jeden Tab und legt die Bilder
# im Pre-Release "testbilder" ab. Ein Pre-Release ersetzt nicht den Download-Link.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { }
New-Item -ItemType Directory shots -Force | Out-Null

function Shot($name) {
    $area = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = New-Object System.Drawing.Bitmap $area.Width, $area.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($area.Location, [System.Drawing.Point]::Empty, $area.Size)
    $bmp.Save("$PWD\shots\$name.png")
    $g.Dispose()
    $bmp.Dispose()
}

function Condition($property, $value) {
    New-Object System.Windows.Automation.PropertyCondition($property, $value)
}

$report = @()
try {
    $app = Start-Process dist\Windows11Defender.exe -PassThru
    Start-Sleep 25
    $report += "Laeuft nach dem Start: $(-not $app.HasExited)"
    Shot 'start'

    $element = [System.Windows.Automation.AutomationElement]
    $window = $element::RootElement.FindFirst('Children', (Condition $element::ProcessIdProperty $app.Id))
    $tabs = $window.FindAll('Descendants', (Condition $element::ControlTypeProperty ([System.Windows.Automation.ControlType]::TabItem)))
    $report += "Gefundene Tabs: $($tabs.Count)"
    for ($i = 0; $i -lt $tabs.Count; $i++) {
        $tabs[$i].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Start-Sleep 3
        Shot "tab$($i + 1)"
    }
    $report += "Laeuft am Ende: $(-not $app.HasExited)"
}
catch {
    $report += "Fehler im Test: $_"
}

$crash = Join-Path $env:LOCALAPPDATA 'Windows11Defender\crash.log'
if (Test-Path $crash) { Copy-Item $crash shots\crash.txt }
$report | Set-Content shots\bericht.txt
if ($app -and -not $app.HasExited) { Stop-Process $app -Force }

$ErrorActionPreference = 'Continue'
gh release delete testbilder --yes --cleanup-tag
gh release create testbilder (Get-ChildItem shots).FullName --prerelease --title "Testbilder" --notes "Automatischer Test"
