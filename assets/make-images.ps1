$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# erzeugt die Bilder für den Installer
function New-Art([int]$w, [int]$h, [string]$file, [bool]$big) {
    $bmp = [System.Drawing.Bitmap]::new($w, $h, [System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.TextRenderingHint = 'AntiAlias'
    $rect = [System.Drawing.Rectangle]::new(0, 0, $w, $h)
    $bg = [System.Drawing.Drawing2D.LinearGradientBrush]::new($rect, [System.Drawing.Color]::FromArgb(43, 70, 153), [System.Drawing.Color]::FromArgb(11, 16, 32), [single]90)
    $g.FillRectangle($bg, $rect)

    if ($big) { $s = $w * 0.5; $y = $h * 0.22 } else { $s = $w * 0.62; $y = ($h - $s * 1.2) / 2 }
    $x = ($w - $s) / 2
    $shield = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new($x + $s * 0.5, $y),
        [System.Drawing.PointF]::new($x + $s, $y + $s * 0.2),
        [System.Drawing.PointF]::new($x + $s * 0.9, $y + $s * 0.8),
        [System.Drawing.PointF]::new($x + $s * 0.5, $y + $s * 1.2),
        [System.Drawing.PointF]::new($x + $s * 0.1, $y + $s * 0.8),
        [System.Drawing.PointF]::new($x, $y + $s * 0.2))
    $g.FillPolygon([System.Drawing.Brushes]::White, $shield)

    $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(34, 168, 102), [single]($s * 0.12))
    $check = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new($x + $s * 0.27, $y + $s * 0.58),
        [System.Drawing.PointF]::new($x + $s * 0.45, $y + $s * 0.76),
        [System.Drawing.PointF]::new($x + $s * 0.75, $y + $s * 0.4))
    $g.DrawLines($pen, $check)

    if ($big) {
        $font = [System.Drawing.Font]::new('Segoe UI', [single]($w * 0.09), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $format = [System.Drawing.StringFormat]::new()
        $format.Alignment = 'Center'
        $g.DrawString("Windows 11`nDefender", $font, [System.Drawing.Brushes]::White, [System.Drawing.RectangleF]::new(0, $h * 0.62, $w, $h * 0.3), $format)
    }

    $g.Dispose()
    $bmp.Save((Join-Path $PSScriptRoot $file), [System.Drawing.Imaging.ImageFormat]::Bmp)
    $bmp.Dispose()
}

New-Art 410 797 'wizard.bmp' $true
New-Art 138 140 'small.bmp' $false
