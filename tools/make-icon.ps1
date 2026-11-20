# Generates QuaziNote's original icon set (PNG sizes + multi-size .ico).
# Run with Windows PowerShell 5.1 (System.Drawing is built in there):
#   powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\make-icon.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root 'src\QuaziNote\Assets'
$out = Join-Path $root 'build\icons'
New-Item -ItemType Directory -Force -Path $assets, $out | Out-Null

$sizes = @(16, 20, 24, 32, 40, 48, 64, 96, 128, 256)
$master = 1024

function New-Master() {
    $bmp = New-Object System.Drawing.Bitmap $master, $master
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $u = $master / 64.0   # design unit: the icon is authored on a 64x64 grid
    function U([double]$v) { [float]($v * $u) }

    # --- Rounded gradient body -------------------------------------------------
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = U 14
    $x = U 3; $y = U 3; $w = U 58; $h = U 58
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc(($x + $w - $d), $y, $d, $d, 270, 90)
    $path.AddArc(($x + $w - $d), ($y + $h - $d), $d, $d, 0, 90)
    $path.AddArc($x, ($y + $h - $d), $d, $d, 90, 90)
    $path.CloseFigure()

    $rect = New-Object System.Drawing.RectangleF([float]$x, [float]$y, [float]$w, [float]$h)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 22, 168, 140),
        [System.Drawing.Color]::FromArgb(255, 8, 74, 88),
        [System.Drawing.Drawing2D.LinearGradientMode]::DiagonalTLBR)
    $g.FillPath($brush, $path)

    # Soft top highlight for depth.
    $g.SetClip($path)
    $hl = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(70, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(0, 255, 255, 255),
        [System.Drawing.Drawing2D.LinearGradientMode]::Vertical)
    $g.FillRectangle($hl, $rect)
    $g.ResetClip()

    # --- Page sheet ------------------------------------------------------------
    $page = New-Object System.Drawing.Drawing2D.GraphicsPath
    $px = U 14; $py = U 12; $pw = U 30; $ph = U 40; $fold = U 9; $pr = U 3
    $pd = $pr * 2
    $page.AddArc($px, $py, $pd, $pd, 180, 90)
    $page.AddLine(($px + $pw - $fold), $py, ($px + $pw), ($py + $fold))
    $page.AddLine(($px + $pw), ($py + $ph - $pr), ($px + $pw), ($py + $ph))
    $page.AddArc($px, ($py + $ph - $pd), $pd, $pd, 90, 90)
    $page.AddArc(($px + $pw - $pd), ($py + $ph - $pd), $pd, $pd, 0, 0)
    $page.CloseFigure()
    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 248, 250, 251))
    $g.FillPath($white, $page)

    # Folded corner.
    $corner = New-Object System.Drawing.Drawing2D.GraphicsPath
    $corner.AddLine(($px + $pw - $fold), $py, ($px + $pw - $fold), ($py + $fold))
    $corner.AddLine(($px + $pw - $fold), ($py + $fold), ($px + $pw), ($py + $fold))
    $corner.CloseFigure()
    $foldBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 206, 226, 224))
    $g.FillPath($foldBrush, $corner)

    # --- Text lines on the page -------------------------------------------------
    $linePen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 90, 116, 128)), (U 2.4)
    $linePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $linePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $lx0 = $px + (U 4); $lx1 = $px + $pw - (U 4)
    $ly = $py + (U 10)
    foreach ($width in @(1.0, 1.0, 0.62)) {
        $ex = $lx0 + (($lx1 - $lx0) * $width)
        $g.DrawLine($linePen, [float]$lx0, [float]$ly, [float]$ex, [float]$ly)
        $ly = $ly + (U 7)
    }

    # --- Amber "Q" seal (the Quazi mark) ---------------------------------------
    $cx = U 45; $cy = U 44; $rad = U 11
    $seal = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 245, 166, 35))
    $g.FillEllipse($seal, [float]($cx - $rad), [float]($cy - $rad), [float]($rad * 2), [float]($rad * 2))
    $hole = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 22, 168, 140))
    $g.FillEllipse($hole, [float]($cx - $rad + (U 3.4)), [float]($cy - $rad + (U 3.4)), [float](($rad - (U 3.4)) * 2), [float](($rad - (U 3.4)) * 2))
    $tailPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 245, 166, 35)), (U 4)
    $tailPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $tailPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($tailPen, [float]($cx + (U 4)), [float]($cy + (U 4)), [float]($cx + (U 12)), [float]($cy + (U 12)))

    $g.Dispose()
    return $bmp
}

$masterBmp = New-Master
$masterBmp.Save((Join-Path $out 'quazinote-1024.png'), [System.Drawing.Imaging.ImageFormat]::Png)

$pngFiles = @()
foreach ($size in $sizes) {
    $small = New-Object System.Drawing.Bitmap $size, $size
    $gs = [System.Drawing.Graphics]::FromImage($small)
    $gs.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $gs.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $gs.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $gs.Clear([System.Drawing.Color]::Transparent)
    $gs.DrawImage($masterBmp, 0, 0, $size, $size)
    $gs.Dispose()
    $file = Join-Path $out ("quazinote-{0}.png" -f $size)
    $small.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
    $small.Dispose()
    $pngFiles += $file
    "png: $file"
}

# --- Assemble the .ico (PNG-compressed entries, Vista+ compatible) --------------
function Write-Int16le($writer, [int]$v) {
    $writer.Write([byte[]]@([byte]($v -band 0xFF), [byte](($v -shr 8) -band 0xFF)))
}
function Write-Int32le($writer, [int]$v) {
    $writer.Write([byte[]]@([byte]($v -band 0xFF), [byte](($v -shr 8) -band 0xFF), [byte](($v -shr 16) -band 0xFF), [byte](($v -shr 24) -band 0xFF)))
}

$icoPath = Join-Path $assets 'quazinote.ico'
$fs = [System.IO.File]::Open($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter $fs
Write-Int16le $bw 0           # reserved
Write-Int16le $bw 1           # type: icon
Write-Int16le $bw $sizes.Count
$offset = 6 + (16 * $sizes.Count)
foreach ($size in $sizes) {
    $bytes = [System.IO.File]::ReadAllBytes((Join-Path $out ("quazinote-{0}.png" -f $size)))
    $dim = if ($size -ge 256) { 0 } else { $size }
    $bw.Write([byte]$dim)     # width  (0 = 256)
    $bw.Write([byte]$dim)     # height (0 = 256)
    $bw.Write([byte]0)        # palette
    $bw.Write([byte]0)        # reserved
    Write-Int16le $bw 1        # planes
    Write-Int16le $bw 32       # bpp
    Write-Int32le $bw $bytes.Length
    Write-Int32le $bw $offset
    $offset += $bytes.Length
}
foreach ($size in $sizes) {
    $bytes = [System.IO.File]::ReadAllBytes((Join-Path $out ("quazinote-{0}.png" -f $size)))
    $bw.Write($bytes)
}
$bw.Dispose(); $fs.Dispose()
"ico: $icoPath ($((Get-Item $icoPath).Length) bytes)"

# Also keep a 256px PNG for the About box and the installer.
Copy-Item (Join-Path $out 'quazinote-256.png') (Join-Path $assets 'quazinote.png') -Force
"png: $(Join-Path $assets 'quazinote.png')"
