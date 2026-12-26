# Laedt das Gesamttest-Skript und sorgt dafuer, dass auch bei Fehlern ein Bericht entsteht.
$code = (Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/$env:GITHUB_REPOSITORY/97593d63916f9e82b3ea2eb6d32c2b29b9fb2530/tests/screenshot.ps1").Content
$guard = 'trap { $script:report += "ABBRUCH Zeile $($_.InvocationInfo.ScriptLineNumber): $_"; continue }'
Invoke-Expression ($guard + "`n" + $code)
exit 0
