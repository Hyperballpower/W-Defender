# Installiert den veroeffentlichten Installer, bedient die App und prueft jede Funktion.
# Ergebnis und Bilder landen im Pre-Release "testbilder".
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type 'using System; using System.Runtime.InteropServices; public class Win { [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); }'
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { }
New-Item -ItemType Directory shots -Force | Out-Null
# lange Schreibweise wie auf normalen PCs (der Testrechner nutzt sonst RUNNER~1)
$env:TEMP = $env:TMP = Join-Path $env:USERPROFILE 'AppData\Local\Temp'
$downloads = Join-Path $env:USERPROFILE 'Downloads'
$docs = [Environment]::GetFolderPath('MyDocuments')
New-Item -ItemType Directory $downloads, $docs -Force | Out-Null
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if (-not (Test-Path $run)) { New-Item $run -Force | Out-Null }
$data = Join-Path $env:LOCALAPPDATA 'Windows11Defender'
$A = [System.Windows.Automation.AutomationElement]
$T = [System.Windows.Automation.ControlType]
$script:report = @()
$u = [string][char]0x00FC
$o = [string][char]0x00F6

function Shot($name) {
    $area = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = New-Object System.Drawing.Bitmap $area.Width, $area.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($area.Location, [System.Drawing.Point]::Empty, $area.Size)
    $bmp.Save("$PWD\shots\$name.png")
    $g.Dispose(); $bmp.Dispose()
}
function Cond($p, $v) { New-Object System.Windows.Automation.PropertyCondition($p, $v) }
function All($type, $root = $script:window) { $root.FindAll('Descendants', (Cond $A::ControlTypeProperty $type)) }
function Named($type, $name) {
    $c = New-Object System.Windows.Automation.AndCondition((Cond $A::ControlTypeProperty $type), (Cond $A::NameProperty $name))
    $e = $script:window.FindFirst('Descendants', $c)
    if (-not $e) { throw "Element '$name' nicht gefunden" }
    $e
}
function Click($name) { (Named $T::Button $name).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 2 }
function Select-It($e) { $e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 2 }
function Tab($i) { Select-It ((All $T::TabItem)[$i]) }
function Texts { (All $T::Text | ForEach-Object { $_.Current.Name }) -join ' | ' }
function Log { if (Test-Path "$data\verlauf.log") { Get-Content "$data\verlauf.log" -Raw } else { '' } }
function Count-Quarantine { @(Get-ChildItem "$data\Quarantine" -Filter *.json -ErrorAction SilentlyContinue).Count }
function Dialog {
    $c = Cond $A::ClassNameProperty '#32770'
    $d = $script:window.FindFirst('Children', $c)
    if (-not $d) { $d = $A::RootElement.FindFirst('Children', (New-Object System.Windows.Automation.AndCondition($c, (Cond $A::ProcessIdProperty $script:app.Id)))) }
    $d
}
# wartet auf ein Meldungsfenster und drueckt den Knopf (6 = Ja, 2 oder 1 = OK)
function Answer($ids, $seconds = 40) {
    for ($i = 0; $i -lt $seconds; $i++) {
        $d = Dialog
        if ($d) {
            $handle = [IntPtr]$d.Current.NativeWindowHandle
            foreach ($id in $ids) { [Win]::PostMessage($handle, 0x111, [IntPtr][int]$id, [IntPtr]::Zero) | Out-Null; Start-Sleep 2 }
            return $true
        }
        Start-Sleep 1
    }
    return $false
}
function Test($name, [scriptblock]$body) {
    try { if (& $body) { $script:report += "OK      $name" } else { $script:report += "FEHLER  $name"; Shot "fehler$($script:report.Count)" } }
    catch { $script:report += "FEHLER  $name : $_"; Shot "fehler$($script:report.Count)" }
}

Test 'Installer laeuft durch' {
    Invoke-WebRequest "https://github.com/$env:GITHUB_REPOSITORY/releases/latest/download/W-Defender-Setup.exe" -OutFile setup.exe
    $p = Start-Process .\setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/TASKS=desktop' -PassThru -Wait
    $script:exe = Join-Path $env:LOCALAPPDATA 'Programs\Windows11Defender\Windows11Defender.exe'
    ($p.ExitCode -eq 0) -and (Test-Path $script:exe)
}
Test 'Desktop-Verknuepfung vorhanden' { Test-Path (Join-Path ([Environment]::GetFolderPath('Desktop')) 'W Defender.lnk') }
Test 'App startet' {
    $script:app = Start-Process $script:exe -PassThru
    Start-Sleep 25
    $script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))
    (All $T::TabItem).Count -eq 7
}
Test 'Zweiter Start oeffnet keine zweite App' { $p = Start-Process $script:exe -PassThru; Start-Sleep 8; $p.HasExited }
Test 'EICAR im Download-Ordner wird isoliert' {
    $script:eicar = Join-Path $downloads 'eicar-test.com'
    [IO.File]::WriteAllText($script:eicar, 'X5O!P%@AP[4\PZX54(P^)7CC)7}$' + 'EICAR-STANDARD-ANTIVIRUS-' + 'TEST-FILE!$H+H*')
    $closed = Answer '2', '1'
    $closed -and -not (Test-Path $script:eicar) -and (Count-Quarantine) -eq 1
}
Test 'Wiederherstellen aus der Quarantaene' {
    Tab 2; Select-It ((All $T::ListItem)[0]); Click 'Wiederherstellen'; $null = Answer '6'
    Start-Sleep 8
    (Test-Path $script:eicar) -and (Count-Quarantine) -eq 0
}
Test 'Doppelte Endung: Warnung und Isolieren' {
    $script:fake = Join-Path $downloads 'rechnung.pdf.exe'
    [IO.File]::WriteAllText($script:fake, 'MZ test')
    (Answer '6') -and -not (Test-Path $script:fake) -and (Count-Quarantine) -eq 1
}
Test 'Endgueltig loeschen' { Tab 2; Select-It ((All $T::ListItem)[0]); Click "Endg${u}ltig l${o}schen"; $null = Answer '6'; (Count-Quarantine) -eq 0 }
Test 'Scan Downloads' { Tab 1; Click 'Downloads'; Start-Sleep 15; (Texts) -match 'Scan beendet|Keine passenden' }
Test 'Schnellscan starten und abbrechen' { Tab 1; Click 'Schnellscan'; Start-Sleep 3; Click 'Scan abbrechen'; Start-Sleep 20; (Texts) -match 'abgebrochen|Scan beendet' }
Test 'Link-Pruefung warnt' {
    Tab 4
    (All $T::Edit)[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('http://roblox-gratis.example.com')
    Click "Link pr${u}fen"; Shot 'link'; (Texts) -match 'Vorsicht'
}
Test 'Passwort-Generator' {
    $box = (All $T::Edit)[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $old = $box.Current.Value; Click 'Neues Passwort'
    ($box.Current.Value.Length -eq 18) -and ($box.Current.Value -ne $old)
}
Test 'Prozessliste' { Tab 5; Click "Prozesse pr${u}fen"; Start-Sleep 20; Shot 'prozesse'; (All $T::ListItem).Count -gt 5 }
Test 'Netzwerkverbindungen' { Tab 3; Click 'Netzwerkverbindungen'; Start-Sleep 5; (Log) -match 'Netzwerk:' }
Test 'Autostart-Waechter meldet neue Datei' {
    $f = Join-Path ([Environment]::GetFolderPath('Startup')) 'probe.txt'
    Set-Content $f 'x'; Start-Sleep 12; Remove-Item $f
    (Log) -match 'neuer Autostart-Eintrag'
}
Test 'Autostart-Eintrag in Registry entfernen' {
    New-ItemProperty $run -Name 'Probe' -Value 'C:\probe.exe' -Force | Out-Null
    (Answer '6') -and -not (Get-ItemProperty $run -Name 'Probe' -ErrorAction SilentlyContinue)
}
Test 'Programmstart-Waechter meldet Programm aus Temp' {
    Copy-Item "$env:WINDIR\System32\PING.EXE" "$env:TEMP\probe.exe" -Force
    $p = Start-Process "$env:TEMP\probe.exe" -ArgumentList '-n', '25', '127.0.0.1' -PassThru -WindowStyle Hidden
    Start-Sleep 18
    (Log) -match 'unsigniertes Programm'
}
Test 'Einstellung wird gespeichert' {
    Tab 6; Shot 'einstellungen'
    (Named $T::CheckBox 'Animationen').SetFocus()
    [System.Windows.Forms.SendKeys]::SendWait(' ')
    Start-Sleep 2
    (Get-Content "$data\einstellungen.json" -Raw) -match '"Animations":false'
}
Test 'Ransomware-Warnung bei 150 Dateien' {
    New-Item -ItemType Directory "$docs\probe" -Force | Out-Null
    1..150 | ForEach-Object { Set-Content "$docs\probe\$_.txt" 'x' }
    (Answer '2', '1') -and ((Log) -match 'WARNUNG')
}
Test 'Kein Absturzprotokoll' { -not (Test-Path "$data\crash.log") -and -not $script:app.HasExited }

if (Test-Path "$data\crash.log") { Copy-Item "$data\crash.log" shots\crash.txt }
if (Test-Path "$data\verlauf.log") { Copy-Item "$data\verlauf.log" shots\verlauf.txt }
$script:report | Set-Content shots\bericht.txt
if ($script:app -and -not $script:app.HasExited) { Stop-Process $script:app -Force }

$ErrorActionPreference = 'Continue'
gh release delete testbilder --yes --cleanup-tag
gh release create testbilder (Get-ChildItem shots).FullName --prerelease --title "Testbilder" --notes "Automatischer Test"
