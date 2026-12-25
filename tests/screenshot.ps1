# Zweite Testrunde: alle uebrigen Funktionen. Ergebnis im Pre-Release "testbilder".
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type 'using System; using System.Runtime.InteropServices; public class Win { [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); }'
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { }
New-Item -ItemType Directory shots -Force | Out-Null
$env:TEMP = $env:TMP = Join-Path $env:USERPROFILE 'AppData\Local\Temp'
$downloads = Join-Path $env:USERPROFILE 'Downloads'
$docs = [Environment]::GetFolderPath('MyDocuments')
$skip = Join-Path $docs 'ausnahme'
New-Item -ItemType Directory $downloads, $docs, $skip -Force | Out-Null
$data = Join-Path $env:LOCALAPPDATA 'Windows11Defender'
$A = [System.Windows.Automation.AutomationElement]
$T = [System.Windows.Automation.ControlType]
$script:report = @()
$ae = [string][char]0x00E4; $ue = [string][char]0x00FC; $UU = [string][char]0x00DC; $ss = [string][char]0x00DF; $dots = [string][char]0x2026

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
function Press($name) { (Named $T::CheckBox $name).SetFocus(); [System.Windows.Forms.SendKeys]::SendWait(' '); Start-Sleep 2 }
function Select-It($e) { $e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 2 }
function Tab($i) { Select-It ((All $T::TabItem)[$i]) }
function Texts($root = $script:window) { (All $T::Text $root | ForEach-Object { $_.Current.Name }) -join ' | ' }
function Log { if (Test-Path "$data\verlauf.log") { Get-Content "$data\verlauf.log" -Raw } else { '' } }
function Dialog($seconds = 30) {
    $c = Cond $A::ClassNameProperty '#32770'
    for ($i = 0; $i -lt $seconds; $i++) {
        $d = $script:window.FindFirst('Children', $c)
        if (-not $d) { $d = $A::RootElement.FindFirst('Children', (Both $c (Cond $A::ProcessIdProperty $script:app.Id))) }
        if ($d) { return $d }
        Start-Sleep 1
    }
    throw 'Kein Fenster erschienen'
}
function Push-Button($d, $id) { [Win]::PostMessage([IntPtr]$d.Current.NativeWindowHandle, 0x111, [IntPtr][int]$id, [IntPtr]::Zero) | Out-Null; Start-Sleep 3 }
# liest den Text eines Meldungsfensters und drueckt den Knopf (6 Ja, 7 Nein, 2 oder 1 OK)
function Answer($ids) { $d = Dialog; $text = Texts $d; foreach ($id in $ids) { Push-Button $d $id }; $text }
function Pick($path, [switch]$folder) {
    $d = Dialog; $d.SetFocus(); Start-Sleep 2
    [System.Windows.Forms.SendKeys]::SendWait($path); [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 3
    if ($folder) { Push-Button $d 1 }
}
function Test($name, [scriptblock]$body) {
    try { if (& $body) { $script:report += "OK      $name" } else { $script:report += "FEHLER  $name"; Shot "fehler$($script:report.Count)" } }
    catch { $script:report += "FEHLER  $name : $_"; Shot "fehler$($script:report.Count)" }
}
function Start-App {
    $script:app = Start-Process $script:exe -PassThru
    Start-Sleep 25
    $script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))
}

Invoke-WebRequest "https://github.com/$env:GITHUB_REPOSITORY/releases/latest/download/W-Defender-Setup.exe" -OutFile setup.exe
Start-Process .\setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait
$dir = Join-Path $env:LOCALAPPDATA 'Programs\Windows11Defender'
$script:exe = "$dir\Windows11Defender.exe"
Start-App

Test 'Datei pruefen (saubere Datei)' { Set-Content "$downloads\sauber.txt" 'x'; Tab 1; Click "Datei $dots"; Pick "$downloads\sauber.txt"; (Answer 2, 1) -match 'Keine Auff' }
Test 'Ordner pruefen' { Tab 1; Click "Ordner $dots"; Pick $skip -folder; Start-Sleep 5; (Texts) -match 'Scan beendet|Keine passenden' }
Test 'Ausnahme: Ordner wird nicht geprueft' {
    Tab 6; Click "Ordner ausschlie${ss}en $dots"; Pick $skip -folder; $null = Answer 6
    $f = "$skip\test.com"
    [IO.File]::WriteAllText($f, 'X5O!P%@AP[4\PZX54(P^)7CC)7}$' + 'EICAR-STANDARD-ANTIVIRUS-' + 'TEST-FILE!$H+H*')
    Tab 1; Click "Ordner $dots"; Pick $skip -folder; Start-Sleep 5
    (Test-Path $f) -and ((Get-Content "$data\ausnahmen.txt" -Raw) -match 'ausnahme')
}
Test 'Vollscan starten und abbrechen' { Tab 1; Click "Vollst${ae}ndig (C:)"; Start-Sleep 20; Click 'Scan abbrechen'; Start-Sleep 30; (Texts) -match 'abgebrochen' }
Test 'USB ohne Stick' { Tab 1; Click 'USB-Laufwerke'; (Answer 2, 1) -match 'Kein USB' }
Test 'Systemcheck' { Tab 6; Click 'Systemcheck'; (Texts) -match 'Firewall privat' }
Test 'Temp aufraeumen' {
    $old = "$env:TEMP\alt-test.tmp"; Set-Content $old 'x'; (Get-Item $old).LastWriteTime = (Get-Date).AddDays(-30)
    Tab 6; Click "Temp aufr${ae}umen"; Start-Sleep 10; $null = Answer 6; Start-Sleep 15; $null = Answer 2, 1
    -not (Test-Path $old)
}
Test 'Grosse Downloads' { Tab 6; Click "Gro${ss}e Downloads"; (Answer 2, 1) -match 'sauber.txt' }
Test 'Bericht speichern' { Tab 6; Click 'Bericht speichern'; Pick "$docs\bericht-test.txt"; (Get-Content "$docs\bericht-test.txt" -Raw) -match 'Dateien' }
Test 'Update-Pruefung' { Tab 5; Click 'Nach Update suchen'; Start-Sleep 5; $text = Answer 7, 2; $script:report += "        Meldung: $text"; $text -match 'Version' }
Test 'VirusTotal zeigt nur Pruefsumme' { Tab 5; Click 'Datei bei VirusTotal nachschlagen'; Pick "$downloads\sauber.txt"; (Answer 7) -match 'SHA-256' }
Test 'Prozess beenden' {
    Copy-Item "$env:WINDIR\System32\PING.EXE" "$env:TEMP\probe.exe" -Force
    $p = Start-Process "$env:TEMP\probe.exe" -ArgumentList '-n', '120', '127.0.0.1' -PassThru -WindowStyle Hidden
    Start-Sleep 2; Tab 5; Click "Prozesse pr${ue}fen"; Start-Sleep 20
    $item = All $T::ListItem | Where-Object { $_.Current.Name -match 'probe' } | Select-Object -First 1
    Select-It $item; Click 'Prozess beenden'; $null = Answer 6; $p.HasExited
}
Test 'Autostart anzeigen' { Tab 3; Click "Autostart pr${ue}fen"; (Log) -match 'Autostart:' }
Test 'Quarantaene-Details' {
    [IO.File]::WriteAllText("$downloads\foto.jpg.exe", 'MZ test'); $null = Answer 6
    Tab 2; Select-It ((All $T::ListItem)[0]); Click 'Details'; (Answer 2, 1) -match 'SHA-256'
}
Test 'Ueberwachung aus und wieder an' {
    Tab 6; Press "Download-${UU}berwachung"; Tab 0; $off = (Texts) -match 'Schutz deaktiviert'
    Tab 6; Press "Download-${UU}berwachung"; Tab 0; $off -and ((Texts) -notmatch 'Schutz deaktiviert')
}
Test 'Anzeigegroessen' { Tab 6; Click "Gro${ss}"; Shot 'gross'; Click 'Klein'; Click 'Normal'; -not $script:app.HasExited }
Test 'Taeglicher Scan einschalten' { Tab 6; Press "T${ae}glicher Schnellscan (solange die App l${ae}uft)"; Test-Path "$data\tagesscan.txt" }
Test 'Schliessen laesst die App weiterlaufen, Neustart zeigt sie' {
    $script:window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close(); Start-Sleep 5
    $alive = -not $script:app.HasExited
    $null = Start-Process $script:exe -PassThru; Start-Sleep 8
    $shown = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))
    $alive -and ($null -ne $shown)
}
Test 'Kein Absturzprotokoll' { -not (Test-Path "$data\crash.log") }
if (Test-Path "$data\crash.log") { Copy-Item "$data\crash.log" shots\crash.txt }
if (-not $script:app.HasExited) { Stop-Process $script:app -Force; Start-Sleep 3 }
Test 'Deinstallation' { Start-Process "$dir\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait; Start-Sleep 10; -not (Test-Path $script:exe) }

$script:report | Set-Content shots\bericht.txt -Encoding UTF8
$ErrorActionPreference = 'Continue'
gh release delete testbilder --yes --cleanup-tag
gh release create testbilder (Get-ChildItem shots).FullName --prerelease --title "Testbilder" --notes "Automatischer Test"
