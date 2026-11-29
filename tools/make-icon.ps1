# OCA simgesini üretir (assets\oca.ico ve assets\oca.png): mavi-mor degrade kare, üstte ada, altta dock.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot
$assets = Join-Path $root 'assets'
New-Item -ItemType Directory $assets -Force | Out-Null

function RoundRect([System.Drawing.Graphics]$g, [System.Drawing.Brush]$b, [single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [Math]::Min($r * 2, [Math]::Min($w, $h))
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); $g.FillPath($b, $p); $p.Dispose()
}

function Draw([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'
    $m = [single]($s * 0.04)
    $rect = New-Object System.Drawing.RectangleF $m, $m, ($s - 2 * $m), ($s - 2 * $m)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 0x35, 0x63, 0xF2)), ([System.Drawing.Color]::FromArgb(255, 0xB4, 0x8B, 0xFF)), 45.0
    RoundRect $g $grad $m $m ($s - 2 * $m) ($s - 2 * $m) ($s * 0.24)
    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(245, 255, 255, 255))
    $soft = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(150, 255, 255, 255))
    # üst ada (orta uzun), iki yan ada (kısa) ve alt dock
    $ph = [single]($s * 0.12)
    RoundRect $g $white ($s * 0.30) ($s * 0.18) ($s * 0.40) $ph ($ph / 2)
    RoundRect $g $soft ($s * 0.12) ($s * 0.18) ($s * 0.13) $ph ($ph / 2)
    RoundRect $g $soft ($s * 0.75) ($s * 0.18) ($s * 0.13) $ph ($ph / 2)
    RoundRect $g $white ($s * 0.24) ($s * 0.70) ($s * 0.52) ($s * 0.14) ($s * 0.07)
    $g.Dispose()
    return $bmp
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = @()
foreach ($s in $sizes) { $b = Draw $s; $ms = New-Object IO.MemoryStream; $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $pngs += , $ms.ToArray(); if ($s -eq 256) { $b.Save((Join-Path $assets 'oca.png'), [System.Drawing.Imaging.ImageFormat]::Png) }; $b.Dispose() }

# ICO: başlık + dizin + PNG verileri
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s }))); $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush(); [IO.File]::WriteAllBytes((Join-Path $assets 'oca.ico'), $out.ToArray())
"Simge: $(Join-Path $assets 'oca.ico')"
