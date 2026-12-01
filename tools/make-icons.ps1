# Generates the app icons from the logo kit's "small cut" mark, in ink (#0F1C2A).
#   - Windows app.ico: 16,20,24,32,40,48,64,256 px. 16-32 px are drawn pixel-fitted (not downscaled)
#     with a soft light halo so the dark mark still reads on a dark taskbar.
#   - macOS AppIcon-1024.png: ink mark on a Paper-coloured rounded tile (macOS expects a tile).
# Writes to src\Assets, avalonia\src\Assets and avalonia\mac. Run with Windows PowerShell 5.1:
#   powershell -ExecutionPolicy Bypass -File tools\make-icons.ps1 [-Preview <folder>]
param([string]$Preview)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$root = Split-Path $PSScriptRoot -Parent

$Ink   = [Windows.Media.Color]::FromRgb(0x0F, 0x1C, 0x2A)
$Halo  = [Windows.Media.Color]::FromArgb(150, 255, 255, 255)
$Paper = [Windows.Media.Color]::FromRgb(0xFB, 0xF7, 0xF0)
$PaperEdge = [Windows.Media.Color]::FromRgb(0xE3, 0xD9, 0xC9)

# Kit "small cut" mark on a 256 grid (pill 248x168, dot r36, bars 30x80): logo-kit/symbol-small-ink.svg
$KitPath = 'M88,44 H168 A84,84 0 0 1 252,128 A84,84 0 0 1 168,212 H88 A84,84 0 0 1 4,128 A84,84 0 0 1 88,44 Z ' +
           'M52,128 A36,36 0 1 1 124,128 A36,36 0 1 1 52,128 Z ' +
           'M135,88 H149 A8,8 0 0 1 157,96 V160 A8,8 0 0 1 149,168 H135 A8,8 0 0 1 127,160 V96 A8,8 0 0 1 135,88 Z ' +
           'M187,88 H201 A8,8 0 0 1 209,96 V160 A8,8 0 0 1 201,168 H187 A8,8 0 0 1 179,160 V96 A8,8 0 0 1 187,88 Z'

function New-Geo([string]$d) {
    $g = [Windows.Media.Geometry]::Parse("F0 $d")   # F0 = even-odd, so the dot and bars are cut out
    $g.Freeze(); $g
}

# Pixel-fitted mark for tiny sizes: every edge lands on a whole pixel.
function Get-SmallGeo([int]$n) {
    # Use the full width at 16-24 px: the pill's round ends leave the corners empty anyway.
    $pad = if ($n -le 24) { 0 } else { [int][Math]::Round($n * 0.03) }
    $w = $n - 2 * $pad
    $ratio = if ($n -le 20) { 0.62 } else { 0.66 }   # a little flatter at 16/20 px so both bars fit
    $h = [int][Math]::Round($w * $ratio); if ((($n - $h) % 2) -ne 0) { $h++ }
    $x0 = $pad; $y0 = ($n - $h) / 2; $r = $h / 2
    $dotD = [Math]::Max(3, [int][Math]::Round($h * 0.40)); if ((($h - $dotD) % 2) -ne 0) { $dotD-- }
    $dotR = $dotD / 2; $dcx = $x0 + $r; $dcy = $y0 + $r
    $bw = [Math]::Max(2, [int][Math]::Round($h * 0.17))
    $gap = [Math]::Max(1, [int][Math]::Round($bw * 0.75))
    $bh = [int][Math]::Round($h * 0.48); if ((($h - $bh) % 2) -ne 0) { $bh++ }
    $bx = [int][Math]::Round(($x0 + $w - $r) - (2 * $bw + $gap) / 2)
    # keep at least 1 px of ink between the dot and the first bar
    $minBx = [int][Math]::Ceiling($dcx + $dotR + [Math]::Max(1, [Math]::Round($h * 0.08)))
    if ($bx -lt $minBx) { $bx = $minBx }
    $by = $y0 + ($h - $bh) / 2
    $br = [Math]::Min(1.0, $bw / 3)
    $pill = "M$($x0+$r),$y0 H$($x0+$w-$r) A$r,$r 0 0 1 $($x0+$w-$r),$($y0+$h) H$($x0+$r) A$r,$r 0 0 1 $($x0+$r),$y0 Z "
    $dot  = "M$($dcx-$dotR),$dcy A$dotR,$dotR 0 1 1 $($dcx+$dotR),$dcy A$dotR,$dotR 0 1 1 $($dcx-$dotR),$dcy Z "
    $bars = ''
    foreach ($bxi in @($bx, ($bx + $bw + $gap))) {
        $bars += "M$($bxi+$br),$by H$($bxi+$bw-$br) A$br,$br 0 0 1 $($bxi+$bw),$($by+$br) V$($by+$bh-$br) A$br,$br 0 0 1 $($bxi+$bw-$br),$($by+$bh) H$($bxi+$br) A$br,$br 0 0 1 $bxi,$($by+$bh-$br) V$($by+$br) A$br,$br 0 0 1 $($bxi+$br),$by Z "
    }
    New-Geo ($pill + $dot + $bars)
}

function Get-ScaledKitGeo([int]$n, [double]$fill) {
    $g = (New-Geo $KitPath).Clone()
    $s = $n * $fill / 256; $off = $n * (1 - $fill) / 2
    $tg = [Windows.Media.TransformGroup]::new()
    $tg.Children.Add(([Windows.Media.ScaleTransform]::new($s, $s)))
    $tg.Children.Add(([Windows.Media.TranslateTransform]::new($off, $off)))
    $g.Transform = $tg; $g
}

function Render([int]$n, [scriptblock]$draw) {
    $dv = [Windows.Media.DrawingVisual]::new()
    $dc = $dv.RenderOpen(); & $draw $dc; $dc.Close()
    $bmp = [Windows.Media.Imaging.RenderTargetBitmap]::new($n, $n, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($dv)
    $enc = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $ms = [IO.MemoryStream]::new(); $enc.Save($ms); ,([byte[]]$ms.ToArray())
}

function Get-WinFrame([int]$n) {
    $geo = if ($n -le 32) { Get-SmallGeo $n } else { Get-ScaledKitGeo $n 0.94 }
    $haloW = [Math]::Max(1.0, $n / 40.0)   # half of the pen width shows outside the mark
    Render $n {
        param($dc)
        # light outline drawn first, then the ink mark on top: invisible on light backgrounds,
        # keeps the silhouette readable on a dark taskbar
        $dc.DrawGeometry($null, ([Windows.Media.Pen]::new(([Windows.Media.SolidColorBrush]::new($Halo)), $haloW * 2)), $geo)
        $dc.DrawGeometry(([Windows.Media.SolidColorBrush]::new($Ink)), $null, $geo)
    }.GetNewClosure()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$frames = @{}; foreach ($s in $sizes) { $frames[$s] = Get-WinFrame $s }

# ICO container with PNG-compressed entries
$ms = [IO.MemoryStream]::new(); $bw = [IO.BinaryWriter]::new($ms)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
foreach ($s in $sizes) {
    $b = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$b); $bw.Write([byte]$b); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$frames[$s].Length); $bw.Write([uint32]$offset)
    $offset += $frames[$s].Length
}
foreach ($s in $sizes) { $bw.Write([byte[]]$frames[$s]) }
$bw.Flush(); $ico = $ms.ToArray()
foreach ($dst in "$root\src\Assets\app.ico", "$root\avalonia\src\Assets\app.ico") { [IO.File]::WriteAllBytes($dst, $ico); "wrote $dst" }

# macOS tile: Paper rounded square (Big Sur grid: 824 px body inside 1024, radius ~185) with the ink mark
$mac = Render 1024 {
    param($dc)
    $rect = [Windows.Rect]::new(100, 100, 824, 824)
    $dc.DrawRoundedRectangle(([Windows.Media.SolidColorBrush]::new($Paper)),
        ([Windows.Media.Pen]::new(([Windows.Media.SolidColorBrush]::new($PaperEdge)), 4)), $rect, 185, 185)
    $dc.DrawGeometry(([Windows.Media.SolidColorBrush]::new($Ink)), $null, (Get-ScaledKitGeo 1024 0.62))
}
[IO.File]::WriteAllBytes("$root\avalonia\mac\AppIcon-1024.png", $mac); "wrote $root\avalonia\mac\AppIcon-1024.png"

if ($Preview) {
    New-Item -ItemType Directory -Force $Preview | Out-Null
    foreach ($s in $sizes) { [IO.File]::WriteAllBytes("$Preview\icon-$s.png", $frames[$s]) }
}
