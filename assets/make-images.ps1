$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# erzeugt die Bilder fuer den Installer aus dem Logo in diesem Ordner
$logo = [System.Drawing.Image]::FromFile((Get-ChildItem $PSScriptRoot -Filter *.png | Select-Object -First 1).FullName)
$ae = [string][char]0x00E4; $ue = [string][char]0x00FC; $UU = [string][char]0x00DC

function Color($r, $g, $b, $a = 255) { [System.Drawing.Color]::FromArgb($a, $r, $g, $b) }

function Draw-Logo($g, $x, $y, $size) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $d = [single]($size * 0.46)
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $size - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $size - $d, $y + $size - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $size - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $g.SetClip($path)
    $g.DrawImage($logo, [System.Drawing.Rectangle]::new($x, $y, $size, $size), [single]($logo.Width * 0.0646), [single]($logo.Height * 0.0574), [single]($logo.Width * 0.8708), [single]($logo.Height * 0.874), [System.Drawing.GraphicsUnit]::Pixel)
    $g.ResetClip()
}

function Text($g, $text, $size, $color, $x, $y, $w, [switch]$bold, [switch]$center) {
    $style = if ($bold) { [System.Drawing.FontStyle]::Bold } else { [System.Drawing.FontStyle]::Regular }
    $font = [System.Drawing.Font]::new('Segoe UI', [single]$size, $style, [System.Drawing.GraphicsUnit]::Pixel)
    $format = [System.Drawing.StringFormat]::new()
    if ($center) { $format.Alignment = 'Center' }
    $g.DrawString($text, $font, [System.Drawing.SolidBrush]::new($color), [System.Drawing.RectangleF]::new($x, $y, $w, $size * 3), $format)
}

function New-Canvas($w, $h) {
    $bmp = [System.Drawing.Bitmap]::new($w, $h, [System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $bmp, $g
}

# grosses Bild fuer Willkommens- und Abschlussseite
$bmp, $g = New-Canvas 410 797
$rect = [System.Drawing.Rectangle]::new(0, 0, 410, 797)
$g.FillRectangle([System.Drawing.Drawing2D.LinearGradientBrush]::new($rect, (Color 24 40 92), (Color 6 9 20), [single]90), $rect)
# weiches Leuchten hinter dem Logo
foreach ($i in 1..12) {
    $r = 90 + $i * 14
    $g.FillEllipse([System.Drawing.SolidBrush]::new((Color 30 120 255 9)), 205 - $r, 190 - $r, 2 * $r, 2 * $r)
}
Draw-Logo $g 95 80 220
Text $g 'W Defender' 52 (Color 255 255 255) 0 345 410 -bold -center
Text $g "Zus${ae}tzlicher Schutz f${ue}r deinen PC" 21 (Color 160 176 214) 0 415 410 -center
$y = 490
foreach ($line in "Download-${UU}berwachung", 'Virenscans mit Quarant@ne'.Replace('@', $ae), 'Echtzeit-W@chter'.Replace('@', $ae), 'Link-Pr@fung'.Replace('@', $ue)) {
    $g.FillEllipse([System.Drawing.SolidBrush]::new((Color 34 168 102)), 48, $y + 3, 26, 26)
    $pen = [System.Drawing.Pen]::new((Color 255 255 255), 3)
    $g.DrawLines($pen, [System.Drawing.Point[]]@([System.Drawing.Point]::new(54, $y + 16), [System.Drawing.Point]::new(60, $y + 22), [System.Drawing.Point]::new(69, $y + 11)))
    Text $g $line 22 (Color 232 236 246) 90 $y 310
    $y += 58
}
Text $g 'Erg@nzt Microsoft Defender'.Replace('@', $ae) 17 (Color 110 126 164) 0 745 410 -center
$g.Dispose(); $bmp.Save((Join-Path $PSScriptRoot 'wizard.bmp'), [System.Drawing.Imaging.ImageFormat]::Bmp)

# kleines Bild oben rechts auf den uebrigen Seiten
$bmp, $g = New-Canvas 138 138
$g.Clear((Color 43 43 43))
Draw-Logo $g 0 0 138
$g.Dispose(); $bmp.Save((Join-Path $PSScriptRoot 'small.bmp'), [System.Drawing.Imaging.ImageFormat]::Bmp)
