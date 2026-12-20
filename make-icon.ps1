# Draws Swiper's icon ("connect the letters": three letter dots joined by one swipe on coral)
# into src\Swiper\swiper.ico at 16-256 px. Run with Windows PowerShell; rerun after changing it.
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($s / 120.0, $s / 120.0)  # drawn on a 120-unit grid
    $thick = if ($s -le 32) { 1.7 } else { 1.0 } # small sizes get bolder lines and dots
    $r = 26.0
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $tile.AddArc(0, 0, 2 * $r, 2 * $r, 180, 90); $tile.AddArc(120 - 2 * $r, 0, 2 * $r, 2 * $r, 270, 90)
    $tile.AddArc(120 - 2 * $r, 120 - 2 * $r, 2 * $r, 2 * $r, 0, 90); $tile.AddArc(0, 120 - 2 * $r, 2 * $r, 2 * $r, 90, 90)
    $tile.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(0xE0, 0x56, 0x3B))), $tile)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), (6 * $thick)
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $line = New-Object System.Drawing.Drawing2D.GraphicsPath
    $line.AddBezier(24, 84, 36, 20, 54, 26, 60, 38); $line.AddBezier(60, 38, 68, 54, 72, 98, 96, 74)
    $g.DrawPath($pen, $line)
    foreach ($d in @(@(24, 84, 8), @(60, 38, 8), @(96, 74, 10))) {
        $dr = $d[2] * [math]::Min($thick, 1.35)
        $g.FillEllipse([System.Drawing.Brushes]::White, $d[0] - $dr, $d[1] - $dr, 2 * $dr, 2 * $dr)
    }
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    , $ms.ToArray()
}
# .ico = header, one 16-byte entry per size, then the PNGs.
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $b = [byte]($sizes[$i] % 256)  # 256 is written as 0
    $w.Write($b); $w.Write($b); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $root "src\Swiper\swiper.ico"), $out.ToArray())
"Wrote src\Swiper\swiper.ico ($($out.Length) bytes, $($sizes.Count) sizes)"
