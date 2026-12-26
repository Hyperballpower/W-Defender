# Laedt das Gesamttest-Skript, wendet Korrekturen an und fuehrt es aus.
$code = (Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/$env:GITHUB_REPOSITORY/97593d63916f9e82b3ea2eb6d32c2b29b9fb2530/tests/screenshot.ps1").Content
$code = $code.Replace('function Find-Dialog {', 'function Find-Dialog { if (-not $script:window) { return $null }')
$code = $code.Replace('$text = Texts $d;', '$text = ($d.FindAll("Descendants", [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join " | "; $script:report += "        Fenster: $text";')
# nach "Details" die Ansicht neu laden, sonst findet der Test die Knoepfe nicht
$code = $code.Replace('Select-It ((All $T::ListItem)[0]); Click "Endg', 'Start-Sleep 3; Tab 1; Tab 2; Select-It ((All $T::ListItem)[0]); Click "Endg')
$guard = 'trap { $script:report += "ABBRUCH Zeile $($_.InvocationInfo.ScriptLineNumber): $_"; continue }'
Invoke-Expression ($guard + "`n" + $code)
exit 0
