<#
    アプリのアイコン (.ico) を生成する。
    図柄は「4 つの観点（開発・API・管理・AI）を表す 4 分割タイルと、調査結果の虫眼鏡」。
    サイボウズ社のロゴ・商標は使わず自前で描く。

        powershell -ExecutionPolicy Bypass -File build\make-icon.ps1 [-OutPath src\KintoneGuideViewer.App\app.ico]
#>
[CmdletBinding()]
param(
    [string] $OutPath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
if (-not $OutPath) { $OutPath = Join-Path $root 'src\KintoneGuideViewer.App\app.ico' }

function New-RoundedPath([float] $x, [float] $y, [float] $w, [float] $h, [float] $r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, $r, $r, 180, 90)
    $p.AddArc($x + $w - $r, $y, $r, $r, 270, 90)
    $p.AddArc($x + $w - $r, $y + $h - $r, $r, $r, 0, 90)
    $p.AddArc($x, $y + $h - $r, $r, $r, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconBitmap([int] $size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 256.0

    # 下地（成果物の配色 #0B5AA6 → #0B7A5C）
    $rect = New-Object System.Drawing.RectangleF 0, 0, $size, $size
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 11, 90, 166),
        [System.Drawing.Color]::FromArgb(255, 11, 122, 92),
        45.0)
    $path = New-RoundedPath 0 0 $size $size ([Math]::Max(4, 54 * $s))
    $g.FillPath($bg, $path)

    # 4 分割タイル（開発／API／管理／AI）
    $tile = 76 * $s; $gap = 14 * $s; $ox = 38 * $s; $oy = 38 * $s
    $colors = @(
        [System.Drawing.Color]::FromArgb(235, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(200, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(200, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(235, 255, 255, 255)
    )
    $i = 0
    foreach ($row in 0..1) {
        foreach ($col in 0..1) {
            $b = New-Object System.Drawing.SolidBrush $colors[$i]
            $tp = New-RoundedPath ($ox + $col * ($tile + $gap)) ($oy + $row * ($tile + $gap)) $tile $tile ([Math]::Max(2, 14 * $s))
            $g.FillPath($b, $tp)
            $tp.Dispose(); $b.Dispose()
            $i++
        }
    }

    # タイルの中の記号（行＝開発、山形＝API、盾＝管理、星＝AI）は小さいサイズでは省略
    if ($size -ge 48) {
        $ink = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 13, 43, 78))
        $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 13, 43, 78)), ([float][Math]::Max(1.5, 9 * $s))
        $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        # 開発: 3 行
        foreach ($k in 0..2) {
            $g.FillRectangle($ink, [float]($ox + 16 * $s), [float]($oy + (20 + $k * 16) * $s), [float]((44 - $k * 10) * $s), [float](7 * $s))
        }
        # API: 山形 < >
        $bx = $ox + $tile + $gap
        $g.DrawLine($pen, [float]($bx + 30 * $s), [float]($oy + 22 * $s), [float]($bx + 16 * $s), [float]($oy + 38 * $s))
        $g.DrawLine($pen, [float]($bx + 16 * $s), [float]($oy + 38 * $s), [float]($bx + 30 * $s), [float]($oy + 54 * $s))
        $g.DrawLine($pen, [float]($bx + 46 * $s), [float]($oy + 22 * $s), [float]($bx + 60 * $s), [float]($oy + 38 * $s))
        $g.DrawLine($pen, [float]($bx + 60 * $s), [float]($oy + 38 * $s), [float]($bx + 46 * $s), [float]($oy + 54 * $s))
        # 管理: 盾
        $by = $oy + $tile + $gap
        $shield = New-Object System.Drawing.Drawing2D.GraphicsPath
        $shield.AddLine([float]($ox + 38 * $s), [float]($by + 14 * $s), [float]($ox + 60 * $s), [float]($by + 22 * $s))
        $shield.AddLine([float]($ox + 60 * $s), [float]($by + 22 * $s), [float]($ox + 56 * $s), [float]($by + 46 * $s))
        $shield.AddLine([float]($ox + 56 * $s), [float]($by + 46 * $s), [float]($ox + 38 * $s), [float]($by + 62 * $s))
        $shield.AddLine([float]($ox + 38 * $s), [float]($by + 62 * $s), [float]($ox + 20 * $s), [float]($by + 46 * $s))
        $shield.AddLine([float]($ox + 20 * $s), [float]($by + 46 * $s), [float]($ox + 16 * $s), [float]($by + 22 * $s))
        $shield.CloseFigure()
        $g.FillPath($ink, $shield)
        $shield.Dispose()
        # AI: 4 点星
        $cx = $bx + 38 * $s; $cy = $by + 38 * $s; $r1 = 26 * $s; $r2 = 8 * $s
        $star = New-Object System.Drawing.Drawing2D.GraphicsPath
        $pts = @()
        for ($k = 0; $k -lt 8; $k++) {
            $ang = [Math]::PI / 4 * $k - [Math]::PI / 2
            $rr = if ($k % 2 -eq 0) { $r1 } else { $r2 }
            $pts += New-Object System.Drawing.PointF ([float]($cx + $rr * [Math]::Cos($ang))), ([float]($cy + $rr * [Math]::Sin($ang)))
        }
        $star.AddPolygon($pts)
        $g.FillPath($ink, $star)
        $star.Dispose()
        $pen.Dispose(); $ink.Dispose()
    }

    # 虫眼鏡（右下）
    $mcx = 190 * $s; $mcy = 186 * $s; $rad = 40 * $s
    $glass = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(230, 232, 243, 252))
    $g.FillEllipse($glass, [float]($mcx - $rad), [float]($mcy - $rad), [float]($rad * 2), [float]($rad * 2))
    $ring = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 13, 43, 78)), ([float][Math]::Max(1.5, 14 * $s))
    $g.DrawEllipse($ring, [float]($mcx - $rad), [float]($mcy - $rad), [float]($rad * 2), [float]($rad * 2))
    $handle = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 13, 43, 78)), ([float][Math]::Max(1.5, 18 * $s))
    $handle.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $handle.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $d = $rad * 0.72
    $g.DrawLine($handle, [float]($mcx + $d), [float]($mcy + $d), [float](236 * $s), [float](232 * $s))

    $handle.Dispose(); $ring.Dispose(); $glass.Dispose(); $path.Dispose(); $bg.Dispose(); $g.Dispose()
    return $bmp
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngs = @()
foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += , $ms.ToArray()
    $ms.Dispose(); $bmp.Dispose()
}

$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $size = $sizes[$i]
    $w.Write([byte]$(if ($size -ge 256) { 0 } else { $size }))
    $w.Write([byte]$(if ($size -ge 256) { 0 } else { $size }))
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($png in $pngs) { $w.Write($png) }
$w.Flush()

$dir = Split-Path -Parent $OutPath
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
[System.IO.File]::WriteAllBytes($OutPath, $out.ToArray())
$w.Dispose(); $out.Dispose()

$preview = Join-Path (Split-Path -Parent $OutPath) 'app-icon-preview.png'
$bmp = New-IconBitmap 256
$bmp.Save($preview, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()

Write-Host "icon written: $OutPath ($((Get-Item $OutPath).Length) bytes, $($sizes.Count) sizes)"
Write-Host "preview     : $preview"
