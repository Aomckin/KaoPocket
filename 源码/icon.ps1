# One vector drawing for the TSF icon group, executable and panel.
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$sizes=16,20,24,32,40,48,64,96,128,256
$frames=foreach($size in $sizes){
    $canvas=[Drawing.Bitmap]::new(512,512)
    $g=[Drawing.Graphics]::FromImage($canvas)
    $g.SmoothingMode='AntiAlias'
    $g.ScaleTransform(8,8)
    $cat=[Drawing.Drawing2D.GraphicsPath]::new()
    $cat.AddBezier(5,32, 6,24, 4,6, 8,5)
    $cat.AddBezier(8,5, 11,4, 18,10, 23,14)
    $cat.AddBezier(23,14, 29,12, 35,12, 41,14)
    $cat.AddBezier(41,14, 46,10, 53,4, 56,5)
    $cat.AddBezier(56,5, 60,6, 58,24, 59,32)
    $cat.AddBezier(59,32, 65,50, 51,59, 32,59)
    $cat.AddBezier(32,59, 13,59, -1,50, 5,32)
    $cat.CloseFigure()
    $fill=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(25,4),[Drawing.Point]::new(35,60),[Drawing.Color]::FromArgb(110,115,255),[Drawing.Color]::FromArgb(59,54,199))
    $white=[Drawing.Brushes]::White
    $edge=[Drawing.Pen]::new([Drawing.Color]::White, $(if($size -le 24){6}else{4}))
    $g.DrawPath($edge,$cat)
    $g.FillPath($fill,$cat)
    $pink=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,157,186))
    $g.FillEllipse($pink,10,40,10,5)
    $g.FillEllipse($pink,44,40,10,5)
    $stroke=[Drawing.Pen]::new([Drawing.Color]::White,$(if($size -le 24){4.6}else{3.6}))
    $stroke.StartCap=$stroke.EndCap='Round'
    $stroke.LineJoin='Round'
    $g.FillEllipse($white,15,26,7,10)
    $g.DrawLines($stroke,[Drawing.Point[]]@([Drawing.Point]::new(49,27),[Drawing.Point]::new(42,32),[Drawing.Point]::new(49,35)))
    $g.DrawBezier($stroke,23,38,23,45,30,45,32,39)
    $g.DrawBezier($stroke,32,39,34,45,41,45,41,38)
    if($size -ge 32){
        $g.FillPolygon($pink,[Drawing.Point[]]@([Drawing.Point]::new(10,11),[Drawing.Point]::new(11,21),[Drawing.Point]::new(18,17)))
        $g.FillPolygon($pink,[Drawing.Point[]]@([Drawing.Point]::new(54,11),[Drawing.Point]::new(53,21),[Drawing.Point]::new(46,17)))
    }
    $g.Dispose();$stroke.Dispose();$cat.Dispose();$fill.Dispose();$edge.Dispose();$pink.Dispose()
    $bitmap=[Drawing.Bitmap]::new($size,$size)
    $g=[Drawing.Graphics]::FromImage($bitmap)
    $g.InterpolationMode='HighQualityBicubic'
    $g.PixelOffsetMode='Half'
    $g.DrawImage($canvas,0,0,$size,$size)
    $g.Dispose();$canvas.Dispose()
    $png=[IO.MemoryStream]::new()
    $bitmap.Save($png,[Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    if($size -eq 64){[IO.File]::WriteAllBytes((Join-Path $Folder 'cat.png'),$png.ToArray())}
    [pscustomobject]@{Side=$size%256;Bytes=$png.ToArray()}
    $png.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $Folder 'cat.ico')))
try{
    $writer.Write([byte[]]@(0,0,1,0,$frames.Count,0))
    $offset=6+16*$frames.Count
    foreach($frame in $frames){
        $writer.Write([byte[]]@($frame.Side,$frame.Side,0,0,1,0,32,0))
        $writer.Write([int]$frame.Bytes.Length)
        $writer.Write([int]$offset)
        $offset+=$frame.Bytes.Length
    }
    foreach($frame in $frames){$writer.Write($frame.Bytes)}
}finally{$writer.Dispose()}
