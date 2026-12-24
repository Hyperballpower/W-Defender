$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# macht aus dem PNG in diesem Ordner das App-Icon (app.ico)
$file = Get-ChildItem $PSScriptRoot -Filter *.png | Select-Object -First 1
if (-not $file) { exit 0 }
$source = [System.Drawing.Image]::FromFile($file.FullName)
$sizes = 16, 24, 32, 48, 64, 128, 256
$images = [System.Collections.Generic.List[byte[]]]::new()

foreach ($s in $sizes) {
    # schwarzen Rand abschneiden
    $scaled = [System.Drawing.Bitmap]::new($s, $s)
    $g = [System.Drawing.Graphics]::FromImage($scaled)
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.PixelOffsetMode = 'HighQuality'
    $g.DrawImage($source, [System.Drawing.Rectangle]::new(0, 0, $s, $s), [single]($source.Width * 0.0646), [single]($source.Height * 0.0574), [single]($source.Width * 0.8708), [single]($source.Height * 0.874), [System.Drawing.GraphicsUnit]::Pixel)
    $g.Dispose()

    # abgerundete Ecken, außerhalb durchsichtig
    $bmp = [System.Drawing.Bitmap]::new($s, $s)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $d = [single]($s * 0.46)
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc(0, 0, $d, $d, 180, 90)
    $path.AddArc($s - $d, 0, $d, $d, 270, 90)
    $path.AddArc($s - $d, $s - $d, $d, $d, 0, 90)
    $path.AddArc(0, $s - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $g.FillPath([System.Drawing.TextureBrush]::new($scaled), $path)
    $g.Dispose()

    $stream = [System.IO.MemoryStream]::new()
    $bmp.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $images.Add($stream.ToArray())
}

$out = [System.IO.BinaryWriter]::new([System.IO.File]::Create((Join-Path $PSScriptRoot 'app.ico')))
$out.Write([uint16]0)
$out.Write([uint16]1)
$out.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $out.Write([byte]($sizes[$i] % 256))
    $out.Write([byte]($sizes[$i] % 256))
    $out.Write([byte]0)
    $out.Write([byte]0)
    $out.Write([uint16]1)
    $out.Write([uint16]32)
    $out.Write([uint32]$images[$i].Length)
    $out.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $out.Write($image) }
$out.Close()
