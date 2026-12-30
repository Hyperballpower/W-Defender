$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# erzeugt die Bilder fuer den Installer aus dem Logo in diesem Ordner
$logo = [System.Drawing.Image]::FromFile((Get-ChildItem $PSScriptRoot -Filter *.png | Select-Object -First 1).FullName)
$ae = [string][char]0x00E4; $ue = [string][char]0x00FC; $UU = [string][char]0x00DC

function Color($r, $g, $b, $a = 255) { [System.Drawing.Color]::FromArgb($a, $r, $g, $b) }
function Brush($color) { [System.Drawing.SolidBrush]::new($color) }

function Round-Path($x, $y, $w, $h, $d) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $path
}

function Draw-Logo($g, $x, $y, $size) {
    $g.SetClip((Round-Path $x $y $size $size ([int]($size * 0.46))))
    $g.DrawImage($logo, [System.Drawing.Rectangle]::new($x, $y, $size, $size), [single]($logo.Width * 0.0646), [single]($logo.Height * 0.0574), [single]($logo.Width * 0.8708), [single]($logo.Height * 0.874), [System.Drawing.GraphicsUnit]::Pixel)
    $g.ResetClip()
}

function Text($g, $text, $size, $color, $x, $y, $w, [switch]$bold, [switch]$center) {
    $style = if ($bold) { [System.Drawing.FontStyle]::Bold } else { [System.Drawing.FontStyle]::Regular }
    $font = [System.Drawing.Font]::new('Segoe UI', [single]$size, $style, [System.Drawing.GraphicsUnit]::Pixel)
    $format = [System.Drawing.StringFormat]::new()
    if ($center) { $format.Alignment = 'Center' }
    $g.DrawString($text, $font, (Brush $color), [System.Drawing.RectangleF]::new($x, $y, $w, $size * 3), $format)
}

function New-Canvas($w, $h) {
    $bmp = [System.Drawing.Bitmap]::new($w, $h, [System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $bmp, $g
}

function Glow($g, $cx, $cy, $color, $steps, $start, $grow) {
    foreach ($i in 1..$steps) {
        $r = $start + $i * $grow
        $g.FillEllipse((Brush $color), $cx - $r, $cy - $r, 2 * $r, 2 * $r)
    }
}

# grosses Bild fuer Willkommens- und Abschlussseite
$bmp, $g = New-Canvas 410 797
$rect = [System.Drawing.Rectangle]::new(0, 0, 410, 797)
$g.FillRectangle([System.Drawing.Drawing2D.LinearGradientBrush]::new($rect, (Color 19 30 74), (Color 6 8 18), [single]100), $rect)
Glow $g 205 200 (Color 45 120 255 8) 12 90 13
Glow $g 420 640 (Color 139 92 246 7) 10 30 18
Glow $g 0 780 (Color 34 211 238 6) 10 30 18
foreach ($ring in @(@(140, 60, 250), @(170, 140, 40), @(200, 250, 70))) {
    $r = $ring[0]
    $g.DrawEllipse([System.Drawing.Pen]::new((Color 90 120 200 60), 1), 205 - $r, 200 - $r, 2 * $r, 2 * $r)
    $g.DrawArc([System.Drawing.Pen]::new((Color 34 211 238), 3), 205 - $r, 200 - $r, 2 * $r, 2 * $r, $ring[1], $ring[2] % 90 + 20)
}
Draw-Logo $g 100 95 210
Text $g 'W Defender' 52 (Color 255 255 255) 0 390 410 -bold -center
Text $g "Zus${ae}tzlicher Schutz f${ue}r deinen PC" 20 (Color 160 176 214) 0 458 410 -center
$y = 512
foreach ($line in "Download-${UU}berwachung", 'Virenscans mit Quarant@ne'.Replace('@', $ae), 'Echtzeit-W@chter'.Replace('@', $ae), 'Link- und PC-Check') {
    $g.FillPath((Brush (Color 255 255 255 18)), (Round-Path 34 $y 342 46 22))
    $g.FillEllipse((Brush (Color 34 168 102)), 48, $y + 10, 26, 26)
    $g.DrawLines([System.Drawing.Pen]::new((Color 255 255 255), 3), [System.Drawing.Point[]]@([System.Drawing.Point]::new(54, $y + 23), [System.Drawing.Point]::new(60, $y + 29), [System.Drawing.Point]::new(69, $y + 18)))
    Text $g $line 21 (Color 232 236 246) 92 ($y + 9) 290
    $y += 56
}
$version = if ($env:GITHUB_RUN_NUMBER) { "Version 0.5.$env:GITHUB_RUN_NUMBER" } else { 'Version 0.5' }
Text $g $version 17 (Color 110 126 164) 0 757 410 -center
$g.Dispose(); $bmp.Save((Join-Path $PSScriptRoot 'wizard.bmp'), [System.Drawing.Imaging.ImageFormat]::Bmp)

# kleines Bild oben rechts auf den uebrigen Seiten
$bmp, $g = New-Canvas 138 138
$g.Clear((Color 43 43 43))
Draw-Logo $g 0 0 138
$g.Dispose(); $bmp.Save((Join-Path $PSScriptRoot 'small.bmp'), [System.Drawing.Imaging.ImageFormat]::Bmp)

# 51 Einzelbilder: ein Schild fuellt sich mit Wellen (eines je 2 Prozent)
$frames = Join-Path $PSScriptRoot 'frames'
New-Item -ItemType Directory $frames -Force | Out-Null
$shield = [System.Drawing.Drawing2D.GraphicsPath]::new()
$shield.AddLine(140, 14, 260, 59)
$shield.AddBezier(260, 59, 260, 184, 210, 254, 140, 299)
$shield.AddBezier(140, 299, 70, 254, 20, 184, 20, 59)
$shield.CloseFigure()
foreach ($i in 0..50) {
    $bmp, $g = New-Canvas 280 320
    $g.Clear((Color 43 43 43))
    $g.FillPath((Brush (Color 24 32 58)), $shield)
    $g.SetClip($shield)
    $top = 310 - $i * 6.1
    foreach ($layer in @(@(2.2, 12, (Color 34 211 238 150)), @(0, 9, (Color 59 110 246 245)))) {
        $points = [System.Collections.Generic.List[System.Drawing.PointF]]::new()
        for ($x = 0; $x -le 280; $x += 7) { $points.Add([System.Drawing.PointF]::new($x, $top + $layer[1] * [Math]::Sin($x / 24 + $i * 0.8 + $layer[0]))) }
        $points.Add([System.Drawing.PointF]::new(280, 330))
        $points.Add([System.Drawing.PointF]::new(0, 330))
        $g.FillPolygon((Brush $layer[2]), $points.ToArray())
    }
    # Luftblasen in der Fluessigkeit
    foreach ($b in 1..7) {
        $by = $top + 24 + (($b * 53 + 300 - $i * 9) % 200)
        $g.FillEllipse((Brush (Color 255 255 255 90)), 40 + ($b * 67) % 200, $by, 5 + $b % 3 * 3, 5 + $b % 3 * 3)
    }
    $g.ResetClip()
    $edge = if ($i -eq 50) { Color 52 211 153 } else { Color 143 180 255 }
    $g.DrawPath([System.Drawing.Pen]::new($edge, 7), $shield)
    if ($i -eq 50) {
        $pen = [System.Drawing.Pen]::new((Color 255 255 255), 18)
        $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
        $g.DrawLines($pen, [System.Drawing.Point[]]@([System.Drawing.Point]::new(90, 158), [System.Drawing.Point]::new(126, 194), [System.Drawing.Point]::new(194, 118)))
    } else {
        Text $g "$($i * 2) %" 52 (Color 255 255 255) 0 112 280 -bold -center
    }
    $g.Dispose(); $bmp.Save((Join-Path $frames "f$i.bmp"), [System.Drawing.Imaging.ImageFormat]::Bmp)
    $bmp.Dispose()
}
