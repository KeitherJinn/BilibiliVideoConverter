$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$icon = Join-Path $PSScriptRoot '..\src\BilibiliVideoConverter\BilibiliVideoConverter.ico'
$sizes = @(16,20,24,32,40,48,64,128,256)
$images = @()
foreach($size in $sizes) {
    $bmp = [Drawing.Bitmap]::new(256,256)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $bounds = [Drawing.Rectangle]::new(2,2,252,252)
    $brush = [Drawing.Drawing2D.LinearGradientBrush]::new($bounds,[Drawing.ColorTranslator]::FromHtml('#FF7295'),[Drawing.ColorTranslator]::FromHtml('#E32661'),65)
    $shape = [Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc(2,2,114,114,180,90)
    $shape.AddArc(140,2,114,114,270,90)
    $shape.AddArc(140,140,114,114,0,90)
    $shape.AddArc(2,140,114,114,90,90)
    $shape.CloseFigure()
    $g.FillPath($brush,$shape)
    $pen=[Drawing.Pen]::new([Drawing.Color]::White,19)
    $pen.StartCap='Round';$pen.EndCap='Round';$pen.LineJoin='Round'
    $g.DrawLine($pen,48,112,48,148)
    $g.DrawLine($pen,84,76,84,184)
    $g.DrawLine($pen,120,96,120,164)
    $play = [Drawing.Drawing2D.GraphicsPath]::new()
    $play.AddLine(158,88,216,123)
    $play.AddBezier(216,123,222,127,222,132,216,136)
    $play.AddLine(216,136,158,171)
    $play.AddBezier(158,171,152,174,149,170,149,165)
    $play.AddLine(149,165,149,94)
    $play.AddBezier(149,94,149,88,153,85,158,88)
    $play.CloseFigure()
    $g.FillPath([Drawing.Brushes]::White,$play)
    $scaled = [Drawing.Bitmap]::new($size,$size)
    $paint = [Drawing.Graphics]::FromImage($scaled)
    $paint.InterpolationMode='HighQualityBicubic'
    $paint.PixelOffsetMode='HighQuality'
    $paint.DrawImage($bmp,0,0,$size,$size)
    $ms=[IO.MemoryStream]::new()
    $scaled.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
    $images += ,$ms.ToArray()
    $ms.Dispose();$paint.Dispose();$scaled.Dispose();$g.Dispose();$bmp.Dispose();$brush.Dispose();$shape.Dispose();$pen.Dispose();$play.Dispose()
}
$writer = [IO.BinaryWriter]::new([IO.File]::Create($icon))
try {
    $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Length)
    $offset = 6 + 16*$sizes.Length
    for($i=0; $i -lt $sizes.Length; $i++) {
        $size = $sizes[$i] % 256
        $writer.Write([byte]$size);$writer.Write([byte]$size);$writer.Write([uint16]0)
        $writer.Write([uint16]1);$writer.Write([uint16]32)
        $writer.Write([int]$images[$i].Length);$writer.Write([int]$offset)
        $offset += $images[$i].Length
    }
    foreach($png in $images){ $writer.Write([byte[]]$png) }
} finally { $writer.Dispose() }
