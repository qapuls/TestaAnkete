# Generates the application logo (PNG), the multi-size Windows icon (.ico) and the installer artwork (.bmp).
# Run with Windows PowerShell 5.1:  powershell -ExecutionPolicy Bypass -File tools\make-assets.ps1
param([string]$Root = (Split-Path -Parent $PSScriptRoot))

Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

$navy  = [System.Drawing.Color]::FromArgb(255, 11, 27, 63)
$navy2 = [System.Drawing.Color]::FromArgb(255, 19, 46, 107)
$blue  = [System.Drawing.Color]::FromArgb(255, 37, 99, 235)
$sky   = [System.Drawing.Color]::FromArgb(255, 96, 165, 250)
$white = [System.Drawing.Color]::White

function New-RoundedPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

# Logo: rounded blue tile with a document and a check mark.
function Draw-Logo([System.Drawing.Graphics]$g, [single]$s, [single]$ox = 0, [single]$oy = 0) {
    $g.SmoothingMode = 'AntiAlias'
    $tile = New-RoundedPath ($ox + $s * 0.02) ($oy + $s * 0.02) ($s * 0.96) ($s * 0.96) ($s * 0.22)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF($ox, $oy)), (New-Object System.Drawing.PointF(($ox + $s), ($oy + $s))), $blue, $navy2)
    $g.FillPath($brush, $tile)

    # Paper sheet
    $paper = New-RoundedPath ($ox + $s * 0.27) ($oy + $s * 0.20) ($s * 0.46) ($s * 0.60) ($s * 0.06)
    $g.FillPath((New-Object System.Drawing.SolidBrush($white)), $paper)
    # Lines on the sheet
    $lineBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 191, 210, 254))
    foreach ($i in 0..1) {
        $ly = $oy + $s * (0.30 + 0.09 * $i)
        $g.FillRectangle($lineBrush, ($ox + $s * 0.35), $ly, ($s * 0.30), [Math]::Max(1, $s * 0.035))
    }
    # Check badge
    $cx = $ox + $s * 0.66; $cy = $oy + $s * 0.68; $cr = $s * 0.17
    $g.FillEllipse((New-Object System.Drawing.SolidBrush($navy)), ($cx - $cr - $s * 0.025), ($cy - $cr - $s * 0.025), (($cr + $s * 0.025) * 2), (($cr + $s * 0.025) * 2))
    $g.FillEllipse((New-Object System.Drawing.SolidBrush($sky)), ($cx - $cr), ($cy - $cr), ($cr * 2), ($cr * 2))
    $pen = New-Object System.Drawing.Pen($white, [Math]::Max(1.5, $s * 0.045))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $pts = @(
        (New-Object System.Drawing.PointF(($cx - $cr * 0.45), ($cy + $cr * 0.02))),
        (New-Object System.Drawing.PointF(($cx - $cr * 0.10), ($cy + $cr * 0.38))),
        (New-Object System.Drawing.PointF(($cx + $cr * 0.50), ($cy - $cr * 0.35))))
    $g.DrawLines($pen, $pts)
}

function New-LogoBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Transparent)
    Draw-Logo $g $size
    $g.Dispose()
    return $bmp
}

$assets = Join-Path $Root 'src\ExamDesk.Desktop\Assets'
$installerArt = Join-Path $Root 'installer\assets'
New-Item -ItemType Directory -Force $assets, $installerArt | Out-Null

# PNG logo used inside the app
$logo = New-LogoBitmap 256
$logo.Save((Join-Path $assets 'logo.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$logo.Dispose()

# Multi-resolution ICO (PNG-compressed entries, supported since Windows Vista)
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = foreach ($s in $sizes) {
    $b = New-LogoBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $b.Dispose()
    , $ms.ToArray()
}
$icoPath = Join-Path $assets 'ExamDesk.ico'
$fs = [System.IO.File]::Create($icoPath)
$w = New-Object System.IO.BinaryWriter($fs)
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $data = $images[$i]
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$data.Length); $w.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($data in $images) { $w.Write($data) }
$w.Close()
Copy-Item $icoPath (Join-Path $installerArt 'ExamDesk.ico') -Force

# Installer side banner (WizardImageFile) in several DPI scales: 164x314 @100% ... 410x797 @250%
$scales = @{ '100' = @(164, 314); '125' = @(192, 386); '150' = @(246, 459); '175' = @(273, 556); '200' = @(328, 628); '250' = @(410, 797) }
foreach ($k in $scales.Keys) {
    $W = $scales[$k][0]; $H = $scales[$k][1]
    $bmp = New-Object System.Drawing.Bitmap($W, $H, [System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)), (New-Object System.Drawing.PointF($W, $H)), $navy, $blue)
    $g.FillRectangle($grad, 0, 0, $W, $H)
    # decorative circles
    $soft = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(28, 255, 255, 255))
    $g.FillEllipse($soft, ($W * 0.35), ($H * 0.62), ($W * 1.1), ($W * 1.1))
    $g.FillEllipse($soft, (-$W * 0.45), (-$W * 0.30), ($W * 0.95), ($W * 0.95))
    $ls = $W * 0.42
    Draw-Logo $g $ls (($W - $ls) / 2) ($H * 0.24)
    $font = New-Object System.Drawing.Font('Segoe UI Semibold', [single]($W * 0.105), [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $fmt = New-Object System.Drawing.StringFormat; $fmt.Alignment = 'Center'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $g.DrawString('ExamDesk', $font, (New-Object System.Drawing.SolidBrush($white)), (New-Object System.Drawing.RectangleF(0, ($H * 0.24 + $ls + $W * 0.08), $W, ($W * 0.2))), $fmt)
    $g.Dispose()
    $bmp.Save((Join-Path $installerArt "wizard-$k.bmp"), [System.Drawing.Imaging.ImageFormat]::Bmp)
    $bmp.Dispose()
}

# Small top-right image (WizardSmallImageFile): 55x55 @100% ... 138x140 @250%
$small = @{ '100' = 55; '125' = 64; '150' = 83; '175' = 92; '200' = 110; '250' = 138 }
foreach ($k in $small.Keys) {
    $S = $small[$k]
    $bmp = New-Object System.Drawing.Bitmap($S, $S, [System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear($white)
    Draw-Logo $g $S
    $g.Dispose()
    $bmp.Save((Join-Path $installerArt "small-$k.bmp"), [System.Drawing.Imaging.ImageFormat]::Bmp)
    $bmp.Dispose()
}
Write-Host "Assets written to $assets and $installerArt"
