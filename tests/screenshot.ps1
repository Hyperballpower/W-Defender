# Baut und installiert die App und prueft alle Funktionen. Ergebnis im Pre-Release "testbilder".
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type 'using System; using System.Runtime.InteropServices; public class Win { [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }'
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { }
New-Item -ItemType Directory shots -Force | Out-Null
choco install innosetup -y --no-progress
Remove-Item dist -Recurse -Force
dotnet publish src -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o dist
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" installer.iss | Out-Null
$ErrorActionPreference = 'Stop'

$env:TEMP = $env:TMP = Join-Path $env:USERPROFILE 'AppData\Local\Temp'
$downloads = Join-Path $env:USERPROFILE 'Downloads'
$docs = [Environment]::GetFolderPath('MyDocuments')
$skip = Join-Path $docs 'ordner'
New-Item -ItemType Directory $downloads, $skip -Force | Out-Null
$data = Join-Path $env:LOCALAPPDATA 'Windows11Defender'
$A = [System.Windows.Automation.AutomationElement]
$T = [System.Windows.Automation.ControlType]
$script:report = @()
$ae = [string][char]0x00E4; $ss = [string][char]0x00DF; $ue = [string][char]0x00FC; $oe = [string][char]0x00F6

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
function Log { if (Test-Path "$data\verlauf.log") { Get-Content "$data\verlauf.log" -Raw } else { '' } }
function Count-Q { @(Get-ChildItem "$data\Quarantine" -Filter *.json -ErrorAction SilentlyContinue).Count }
function Find-Dialog {
    $c = Cond $A::ClassNameProperty '#32770'
    $d = $script:window.FindFirst('Children', $c)
    if (-not $d) { $d = $A::RootElement.FindFirst('Children', (Both $c (Cond $A::ProcessIdProperty $script:app.Id))) }
    $d
}
function Dialog { for ($i = 0; $i -lt 40; $i++) { $d = Find-Dialog; if ($d) { return $d }; Start-Sleep 1 }; throw 'Kein Fenster erschienen' }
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
    for ($i = 0; $i -lt 3; $i++) { $d = Find-Dialog; if ($d) { Send $d 0x10 0 } }
}

Test 'Installer' { Start-Process out\W-Defender-Setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait; $script:dir = "$env:LOCALAPPDATA\Programs\Windows11Defender"; Test-Path "$script:dir\Windows11Defender.exe" }
Test 'App startet' {
    $script:app = Start-Process "$script:dir\Windows11Defender.exe" -PassThru; Start-Sleep 25
    $script:window = $A::RootElement.FindFirst('Children', (Cond $A::ProcessIdProperty $script:app.Id))
    (All $T::TabItem).Count -eq 7
}
for ($i = 0; $i -lt 7; $i++) { Tab $i; Shot "tab$($i + 1)" }
Test 'Einstellungen nach unten scrollen' {
    $s = $script:window.FindFirst('Descendants', (Cond $A::IsScrollPatternAvailableProperty $true))
    $s.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, 100); Start-Sleep 2; Shot 'einstellungen-unten'; $true
}
Test 'Testvirus (EICAR) wird eingesperrt' {
    $script:eicar = "$downloads\eicar.com"
    [IO.File]::WriteAllText($script:eicar, 'X5O!P%@AP[4\PZX54(P^)7CC)7}$' + 'EICAR-STANDARD-ANTIVIRUS-' + 'TEST-FILE!$H+H*')
    $null = Answer 2, 1; -not (Test-Path $script:eicar) -and (Count-Q) -eq 1
}
Test 'Wiederherstellen' { Tab 2; Shot 'quarantaene-karte'; Select-It ((All $T::ListItem)[0]); Click 'Wiederherstellen'; $null = Answer 6; Start-Sleep 5; (Test-Path $script:eicar) -and (Count-Q) -eq 0 }
Test 'Getarnte Datei warnt und laesst sich loeschen' {
    [IO.File]::WriteAllText("$downloads\foto.jpg.exe", 'MZ test'); $null = Answer 6
    Tab 2; Select-It ((All $T::ListItem)[0]); Click 'Details'; $t = Answer 2, 1
    Select-It ((All $T::ListItem)[0]); Click "Endg${ue}ltig l${oe}schen"; $null = Answer 6
    ($t -match 'SHA-256') -and (Count-Q) -eq 0
}
Test 'Kachel Downloads' { Tab 1; Click 'Downloads'; Start-Sleep 15; (Texts) -match 'Scan beendet|Keine passenden' }
Test 'Kachel Schnellscan und Abbrechen' { Tab 1; Click 'Schnellscan'; Click 'Scan abbrechen'; Start-Sleep 20; (Texts) -match 'abgebrochen|Scan beendet' }
Test 'Kachel Eine Datei' { Set-Content "$downloads\sauber.txt" 'x'; Tab 1; Click 'Eine Datei'; Pick "$downloads\sauber.txt"; (Answer 2, 1) -match 'Keine Auff' }
Test 'Kachel Ordner' { Tab 1; Click "Ordner ausw${ae}hlen"; Pick $skip -folder; Start-Sleep 5; (Texts) -match 'Scan beendet|Keine passenden' }
Test 'Kachel USB ohne Stick' { Tab 1; Click 'USB-Stick'; (Answer 2, 1) -match 'Kein USB' }
Test 'Wer ist im Internet' { Tab 3; Click 'Wer ist im Internet?'; Start-Sleep 6; Shot 'internet'; (Texts) -match 'Verbindung' }
Test 'Was startet mit Windows' { Tab 3; Click 'Was startet mit Windows?'; Start-Sleep 3; Shot 'autostart'; (Texts) -match 'Konto|Benutzer' }
Test 'Link-Pruefung' { Tab 4; (All $T::Edit)[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('http://roblox-gratis.example.com'); Click "Link pr${ue}fen"; (Texts) -match 'Vorsicht' }
Test 'Passwort' { $box = (All $T::Edit)[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern); $old = $box.Current.Value; Click 'Neues Passwort'; $box.Current.Value -ne $old }
Test 'Laufende Programme' { Tab 5; Click 'Laufende Programme'; Start-Sleep 20; (All $T::ListItem).Count -gt 5 }
Test 'Update suchen' { Tab 5; Click 'Update suchen'; Start-Sleep 5; (Answer 7, 2) -match 'Version' }
Test 'Grosse Downloads' { Tab 6; Click "Gro${ss}e Downloads"; (Answer 2, 1) -match 'sauber' }
Test 'Autostart-Waechter' { $f = Join-Path ([Environment]::GetFolderPath('Startup')) 'probe.txt'; Set-Content $f 'x'; Start-Sleep 12; Remove-Item $f; (Log) -match 'neuer Autostart-Eintrag' }
Test 'Programmstart-Waechter' { Copy-Item "$env:WINDIR\System32\PING.EXE" "$env:TEMP\probe.exe" -Force; $null = Start-Process "$env:TEMP\probe.exe" -ArgumentList '-n', '25', '127.0.0.1' -PassThru -WindowStyle Hidden; Start-Sleep 18; (Log) -match 'unsigniertes Programm' }
Test 'Ransomware-Warnung' { New-Item -ItemType Directory "$docs\probe" -Force | Out-Null; 1..150 | ForEach-Object { Set-Content "$docs\probe\$_.txt" 'x' }; $null = Answer 2, 1; (Log) -match 'WARNUNG' }
Test 'Kein Absturz' { -not (Test-Path "$data\crash.log") -and -not $script:app.HasExited }
if (Test-Path "$data\crash.log") { Copy-Item "$data\crash.log" shots\crash.txt }
if ($script:app -and -not $script:app.HasExited) { Stop-Process $script:app -Force; Start-Sleep 3 }
Test 'Deinstallation' { Start-Process "$script:dir\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES' -Wait; Start-Sleep 10; -not (Test-Path "$script:dir\Windows11Defender.exe") }

$script:report | Set-Content shots\bericht.txt -Encoding UTF8
$ErrorActionPreference = 'Continue'
gh release delete testbilder --yes --cleanup-tag
gh release create testbilder (Get-ChildItem shots).FullName --prerelease --title "Testbilder" --notes "Automatischer Test"
