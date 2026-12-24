# Draws assets\NavyNight.ico (a crescent moon on navy). Only needed when the icon design changes.
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\assets\NavyNight.ico'
$images = foreach ($s in 16, 24, 32, 48, 64, 256) {
    $bmp = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $navy = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(0x28, 0x2C, 0x34))
    $grey = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(0xAB, 0xB2, 0xBF))
    $g.FillEllipse($navy, 0, 0, $s - 1, $s - 1)
    $moon = New-Object Drawing.Drawing2D.GraphicsPath
    $moon.AddArc($s * .22, $s * .22, $s * .56, $s * .56, 0, 270)
    $moon.AddBezier($s * .5, $s * .22, $s * .304, $s * .444, $s * .556, $s * .696, $s * .78, $s * .5)
    $g.FillPath($grey, $moon)
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    [pscustomobject]@{ Size = $s; Bytes = $ms.ToArray() }
}
$w = New-Object IO.BinaryWriter ([IO.File]::Create($out))
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($i in $images) {
    $w.Write([byte]($i.Size % 256)); $w.Write([byte]($i.Size % 256)); $w.Write([uint16]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$i.Bytes.Length); $w.Write([uint32]$offset)
    $offset += $i.Bytes.Length
}
foreach ($i in $images) { $w.Write($i.Bytes) }
$w.Close()
