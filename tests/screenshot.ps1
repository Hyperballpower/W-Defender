# Prueft Dateiauswahl, Meldungen und Wartung. Ergebnis im Pre-Release "testbilder".
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type 'using System; using System.Runtime.InteropServices; public class Win { [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }'
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { }
New-Item -ItemType Directory shots -Force | Out-Null
$downloads = Join-Path $env:USERPROFILE 'Downloads'
$docs = [Environment]::GetFolderPath('MyDocuments')
$skip = Join-Path $docs 'ausnahme'
New-Item -ItemType Directory $downloads, $docs, $skip -Force | Out-Null
$data = Join-Path $env:LOCALAPPDATA 'Windows11Defender'
$A = [System.Windows.Automation.AutomationElement]
$T = [System.Windows.Automation.ControlType]
$script:report = @()
$ss = [string][char]0x00DF; $dots = [string][char]0x2026

function Shot($name) {
    $area = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = New-Object System.Drawing.Bitmap $area.Width, $area.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($area.Location, [System.Drawing.Point]::Empty, $area.Size)
    $bmp.Save("$PWD\shots\$name.png")
    $g.Dispose(); $bmp.Dispose()
}
function Cond($p, $v) { New-Object System.Windows.Automation.PropertyCondition($p, $v) }
function Both($a, $b) { New-Object System.Windows.Automation.AndCondition($a, $b) }
function All($type, $root = $script:window) { $root.FindAll('Descendants', (Cond $A::ControlTypeProperty $type)) }
function Named($type, $name) {
    $e = $script:window.FindFirst('Descendants', (Both (Cond $A::ControlTypeProperty $type) (Cond $A::NameProperty $name)))
    if (-not $e) { throw "Element '$name' nicht gefunden" }
    $e
}
function Click($name) { (Named $T::Button $name).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 3 }
function Select-It($e) { $e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 2 }
function Tab($i) { Select-It ((All $T::TabItem)[$i]) }
function Texts($root = $script:window) { (All $T::Text $root | ForEach-Object { $_.Current.Name }) -join ' | ' }
function Find-Dialog {
    $c = Cond $A::ClassNameProperty '#32770'
    $d = $script:window.FindFirst('Children', $c)
    if (-not $d) { $d = $A::RootElement.FindFirst('Children', (Both $c (Cond $A::ProcessIdProperty $script:app.Id))) }
    $d
}
function Dialog { for ($i = 0; $i -lt 30; $i++) { $d = Find-Dialog; if ($d) { return $d }; Start-Sleep 1 }; throw 'Kein Fenster erschienen' }
function Send($d, $message, $value) { [Win]::PostMessage([IntPtr]$d.Current.NativeWindowHandle, $message, [IntPtr][int]$value, [IntPtr]::Zero) | Out-Null; Start-Sleep 3 }
function Answer($ids) { $d = Dialog; $text = Texts $d; foreach ($id in $ids) { Send $d 0x111 $id }; $text }
function Pick($path, [switch]$folder) {
    $d = Dialog
    [Win]::SetForegroundWindow([IntPtr]$d.Current.NativeWindowHandle) | Out-Null; Start-Sleep 2
    [System.Windows.Forms.SendKeys]::SendWait($path); [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 3
    if ($folder) { Send $d 0x111 1 }
}
function Test($name, [scriptblock]$body) {
    try { if (& $body) { $script:report += "OK      $name" } else { $script:report += "FEHLER  $name"; Shot "fehler$($script:report.Count)" } }
    catch { $script:report += "FEHLER  $name : $_"; Shot "fehler$($script:report.Count)" }
    # offene Fenster schliessen, damit ein Fehler nicht die naechsten Pruefungen blockiert
    for ($i = 0; $i -lt 3; $i++) { $d = Find-Dialog; if ($d) { Send $d 0x10 0 } }
}

Invoke-WebRequest "https://github.com/$env:GITHUB_REPOSITORY/releases/latest/download/W-Defender-Setup.exe" -OutFile setup.exe
Start-Process .\setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait
$script:app = Start-Process "$env:LOCALAPPDATA\Programs\Windows11Defender\Windows11Defender.exe" -PassThru
Start-Sleep 25
$script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))

Test 'Datei pruefen (saubere Datei)' { Set-Content "$downloads\sauber.txt" 'x'; Tab 1; Click "Datei $dots"; Pick "$downloads\sauber.txt"; (Answer 2, 1) -match 'Keine Auff' }
Test 'Ordner pruefen' { Tab 1; Click "Ordner $dots"; Pick $skip -folder; Start-Sleep 5; (Texts) -match 'Scan beendet|Keine passenden' }
Test 'Ausnahme: Ordner wird nicht geprueft' {
    Tab 6; Click "Ordner ausschlie${ss}en $dots"; Pick $skip -folder; $null = Answer 6
    $f = "$skip\test.com"
    [IO.File]::WriteAllText($f, 'X5O!P%@AP[4\PZX54(P^)7CC)7}$' + 'EICAR-STANDARD-ANTIVIRUS-' + 'TEST-FILE!$H+H*')
    Tab 1; Click "Ordner $dots"; Pick $skip -folder; Start-Sleep 5
    (Test-Path $f) -and ((Get-Content "$data\ausnahmen.txt" -Raw) -match 'ausnahme')
}
Test 'USB ohne Stick' { Tab 1; Click 'USB-Laufwerke'; $t = Answer 2, 1; $script:report += "        Meldung: $t"; $t -match 'Kein USB' }
Test 'Grosse Downloads' { Tab 6; Click "Gro${ss}e Downloads"; (Answer 2, 1) -match 'sauber.txt' }
Test 'Bericht speichern' { Tab 6; Click 'Bericht speichern'; Pick "$docs\bericht-test.txt"; (Get-Content "$docs\bericht-test.txt" -Raw) -match 'Dateien' }
Test 'Update-Pruefung' { Tab 5; Click 'Nach Update suchen'; Start-Sleep 5; $t = Answer 7, 2; $script:report += "        Meldung: $t"; $t -match 'Version' }
Test 'VirusTotal zeigt nur Pruefsumme' { Tab 5; Click 'Datei bei VirusTotal nachschlagen'; Pick "$downloads\sauber.txt"; (Answer 7) -match 'SHA-256' }
Test 'Quarantaene-Details' {
    [IO.File]::WriteAllText("$downloads\foto.jpg.exe", 'MZ test'); $null = Answer 6
    Tab 2; Select-It ((All $T::ListItem)[0]); Click 'Details'; (Answer 2, 1) -match 'SHA-256'
}
Test 'Kein Absturzprotokoll' { -not (Test-Path "$data\crash.log") -and -not $script:app.HasExited }
if (-not $script:app.HasExited) { Stop-Process $script:app -Force }

$script:report | Set-Content shots\bericht.txt -Encoding UTF8
$ErrorActionPreference = 'Continue'
gh release delete testbilder --yes --cleanup-tag
gh release create testbilder (Get-ChildItem shots).FullName --prerelease --title "Testbilder" --notes "Automatischer Test"
