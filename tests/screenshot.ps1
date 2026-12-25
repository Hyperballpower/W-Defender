# Baut den Installer und fotografiert seine Seiten. Ergebnis im Pre-Release "testbilder".
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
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
$log = & "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" installer.iss 2>&1
$log | Set-Content shots\bericht.txt

Start-Process out\W-Defender-Setup.exe
Start-Sleep 8
Shot 'setup1'
foreach ($page in 2, 3) { [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 3; Shot "setup$page" }
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 30; Shot 'setup4'

gh release delete testbilder --yes --cleanup-tag
gh release create testbilder (Get-ChildItem shots).FullName --prerelease --title "Testbilder" --notes "Automatischer Test"
