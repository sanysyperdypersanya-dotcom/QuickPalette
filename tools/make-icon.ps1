# Generates QuickPalette.ico / QuickPalette.png: neon-red rounded frame with two capsule bars on a dark tile.
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

$outDir = Join-Path $PSScriptRoot '..\src\QuickPalette.App\Assets'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function New-RoundedRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Draw-Icon([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = [float]($size / 1024.0)
    $g.ScaleTransform($s, $s)

    # Dark tile with soft red halo bleeding into its edges.
    $tile = New-RoundedRect 24 24 976 976 200
    $tileBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)), (New-Object System.Drawing.PointF(0, 1024)),
        [System.Drawing.Color]::FromArgb(255, 17, 17, 21), [System.Drawing.Color]::FromArgb(255, 8, 8, 11))
    $g.FillPath($tileBrush, $tile)

    $glyphOuter = New-RoundedRect 318 326 388 372 84
    $leftBar = New-RoundedRect 452 442 60 104 30
    $rightBar = New-RoundedRect 570 390 62 218 31
    $red = [System.Drawing.Color]::FromArgb(255, 255, 74, 84)
    $glow = [System.Drawing.Color]::FromArgb(255, 255, 40, 58)

    $oldClip = $g.Clip
    $g.SetClip($tile)
    foreach ($pass in @(@(120, 10), @(78, 18), @(46, 30), @(26, 46))) {
        $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb($pass[1], $glow.R, $glow.G, $glow.B), [float]$pass[0])
        $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
        $g.DrawPath($pen, $glyphOuter)
        $fill = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb([Math]::Min(255, $pass[1] * 2), $glow.R, $glow.G, $glow.B))
        $g.FillPath($fill, $leftBar)
        $g.FillPath($fill, $rightBar)
        $pen.Dispose(); $fill.Dispose()
    }
    $g.Clip = $oldClip

    # Crisp neon shapes.
    $framePen = New-Object System.Drawing.Pen($red, 34)
    $framePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($framePen, $glyphOuter)
    $solid = New-Object System.Drawing.SolidBrush($red)
    $g.FillPath($solid, $leftBar)
    $g.FillPath($solid, $rightBar)
    $framePen.Dispose(); $solid.Dispose(); $tile.Dispose(); $tileBrush.Dispose()
    $glyphOuter.Dispose(); $leftBar.Dispose(); $rightBar.Dispose()
    $g.Dispose()
    return $bmp
}

$png = Draw-Icon 512
$png.Save((Join-Path $outDir 'QuickPalette.png'), [System.Drawing.Imaging.ImageFormat]::Png)

# Multi-frame ICO (PNG-compressed frames, supported since Windows Vista).
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$frames = @()
foreach ($size in $sizes) {
    $b = Draw-Icon $size
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += [pscustomobject]@{ Size = $size; Bytes = $ms.ToArray() }
    $b.Dispose(); $ms.Dispose()
}

$icoPath = Join-Path $outDir 'QuickPalette.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $dim = if ($f.Size -ge 256) { 0 } else { $f.Size }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$f.Bytes.Length); $bw.Write([uint32]$offset)
    $offset += $f.Bytes.Length
}
foreach ($f in $frames) { $bw.Write($f.Bytes) }
$bw.Dispose(); $fs.Dispose()
"saved $icoPath ($((Get-Item $icoPath).Length) bytes) and QuickPalette.png"
