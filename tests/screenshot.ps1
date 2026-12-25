# Startet die App auf dem Build-Rechner, fotografiert jeden Tab, testet die Erkennung mit
# der harmlosen EICAR-Datei und legt alles im Pre-Release "testbilder" ab.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { }
New-Item -ItemType Directory shots -Force | Out-Null
$downloads = Join-Path $env:USERPROFILE 'Downloads'
New-Item -ItemType Directory $downloads -Force | Out-Null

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

    $element = [System.Windows.Automation.AutomationElement]
    $window = $element::RootElement.FindFirst('Children', (Condition $element::ProcessIdProperty $app.Id))
    $tabs = $window.FindAll('Descendants', (Condition $element::ControlTypeProperty ([System.Windows.Automation.ControlType]::TabItem)))
    $report += "Gefundene Tabs: $($tabs.Count)"
    for ($i = 0; $i -lt $tabs.Count; $i++) {
        $tabs[$i].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Start-Sleep 3
        Shot "tab$($i + 1)"
    }

    # EICAR: offizielle, harmlose Testdatei fuer Virenscanner
    $file = Join-Path $downloads 'eicar-test.com'
    [IO.File]::WriteAllText($file, 'X5O!P%@AP[4\PZX54(P^)7CC)7}$' + 'EICAR-STANDARD-ANTIVIRUS-' + 'TEST-FILE!$H+H*')
    Start-Sleep 30
    Shot 'eicar'
    $quarantine = Join-Path $env:LOCALAPPDATA 'Windows11Defender\Quarantine'
    $report += "Testdatei aus Downloads entfernt: $(-not (Test-Path $file))"
    $report += "Quarantaene-Eintraege: $(@(Get-ChildItem $quarantine -Filter *.json -ErrorAction SilentlyContinue).Count)"
    $report += "Defender-Echtzeitschutz aus: $((Get-MpPreference).DisableRealtimeMonitoring)"
    $report += "Laeuft am Ende: $(-not $app.HasExited)"
}
catch {
    $report += "Fehler im Test: $_"
}

$data = Join-Path $env:LOCALAPPDATA 'Windows11Defender'
if (Test-Path "$data\crash.log") { Copy-Item "$data\crash.log" shots\crash.txt }
if (Test-Path "$data\verlauf.log") { Copy-Item "$data\verlauf.log" shots\verlauf.txt }
$report | Set-Content shots\bericht.txt
if ($app -and -not $app.HasExited) { Stop-Process $app -Force }

$ErrorActionPreference = 'Continue'
gh release delete testbilder --yes --cleanup-tag
gh release create testbilder (Get-ChildItem shots).FullName --prerelease --title "Testbilder" --notes "Automatischer Test"
