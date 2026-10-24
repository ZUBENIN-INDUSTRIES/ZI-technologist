<#
.SYNOPSIS
  Рисует иконку приложения installer\ZI-technologist.ico (собственный рисунок: тёмный квадрат, акцентная рамка-чертёж и буквы ZI).
  Запускать нужно только при смене рисунка; готовый .ico лежит в репозитории.
#>
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot 'ZI-technologist.ico'
$sizes = 16, 24, 32, 48, 64, 128, 256

function New-Png([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.Clear([System.Drawing.Color]::Transparent)
    $r = [single]($s * 0.18)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2; $w = $s - 1
    $path.AddArc(0, 0, $d, $d, 180, 90); $path.AddArc($w - $d, 0, $d, $d, 270, 90)
    $path.AddArc($w - $d, $w - $d, $d, $d, 0, 90); $path.AddArc(0, $w - $d, $d, $d, 90, 90); $path.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 24, 28, 36))), $path)
    $accent = [System.Drawing.Color]::FromArgb(255, 0, 188, 212)
    $pen = New-Object System.Drawing.Pen $accent, ([single][math]::Max(1, $s / 20))
    # рамка листа ЕСТД: внутренняя рамка и штамп внизу
    $m = [single]($s * 0.16)
    $g.DrawRectangle($pen, $m, $m, $s - 2 * $m, $s - 2 * $m)
    $g.DrawLine($pen, $m, [single]($s * 0.70), $s - $m, [single]($s * 0.70))
    $font = New-Object System.Drawing.Font 'Segoe UI', ([single]($s * 0.30)), ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat; $sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
    $rect = New-Object System.Drawing.RectangleF $m, ([single]($s * 0.20)), ($s - 2 * $m), ([single]($s * 0.46))
    $g.DrawString('ZI', $font, [System.Drawing.Brushes]::White, $rect, $sf)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    return , $ms.ToArray()
}

$images = foreach ($s in $sizes) { , (New-Png $s) }
$fs = [System.IO.File]::Create($out); $bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $images[$i].Length
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s }))); $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$len); $bw.Write([uint32]$offset); $offset += $len
}
foreach ($img in $images) { $bw.Write($img) }
$bw.Dispose(); $fs.Dispose()
Write-Host "Иконка: $out"
