param([switch]$Test,[switch]$Stage,[string]$Kit=(Join-Path $env:TEMP 'KaoPocket-TSF-tools'))
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out=Join-Path (Split-Path $PSScriptRoot -Parent) '颜文字口袋.exe'
$work=Join-Path $env:TEMP ('KaoPocket-'+[guid]::NewGuid().ToString('N'))
if($Stage){$out=Join-Path (Split-Path $PSScriptRoot -Parent) '颜文字口袋.next.exe'}
New-Item -ItemType Directory -Path $work | Out-Null
$ico=Join-Path $work 'cat.ico'
Add-Type -AssemblyName System.Drawing
$bitmap=[Drawing.Bitmap]::new(64,64)
$g=[Drawing.Graphics]::FromImage($bitmap)
$g.SmoothingMode='AntiAlias'
$blue=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(82,91,230))
$g.FillEllipse($blue,2,14,60,46)
$g.FillPolygon($blue,[Drawing.Point[]]@([Drawing.Point]::new(3,37),[Drawing.Point]::new(7,3),[Drawing.Point]::new(32,19),[Drawing.Point]::new(57,3),[Drawing.Point]::new(61,37)))
$g.FillEllipse([Drawing.Brushes]::White,16,29,6,9)
$g.FillEllipse([Drawing.Brushes]::White,42,29,6,9)
$pen=[Drawing.Pen]::new([Drawing.Color]::White,3.5)
$g.DrawArc($pen,24,36,8,8,0,180)
$g.DrawArc($pen,32,36,8,8,0,180)
$g.FillEllipse([Drawing.Brushes]::LightPink,11,41,10,5)
$g.FillEllipse([Drawing.Brushes]::LightPink,43,41,10,5)
$png=[IO.MemoryStream]::new()
$bitmap.Save($png,[Drawing.Imaging.ImageFormat]::Png)
$image=Join-Path $work 'cat.png'
[IO.File]::WriteAllBytes($image,$png.ToArray())
$stream=[IO.BinaryWriter]::new([IO.File]::Create($ico))
$stream.Write([byte[]]@(0,0,1,0,1,0,64,64,0,0,1,0,32,0))
$stream.Write([int]$png.Length)
$stream.Write([int]22)
$stream.Write($png.ToArray())
$stream.Dispose()
$png.Dispose()
$g.Dispose()
$blue.Dispose()
$pen.Dispose()
$bitmap.Dispose()
$options=@('/nologo','/optimize+','/codepage:65001','/platform:x64','/utf8output',"/win32icon:$ico","/resource:$image,cat",
 '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/resource:catalog.gz,catalog','/resource:codes.txt,codes','/resource:poses.tsv,poses',
 '/resource:categories.txt,categories','/resource:..\LICENSE-picker.txt,picker','/resource:..\LICENSE-kaomojiya.txt,kaomojiya','/resource:..\NOTICE-picker.txt,notice','/resource:..\LICENSE-kaomojikan.txt,license')
if($Test){
    $out=Join-Path $work 'test.exe'
    $options+=@('/target:exe','/define:TEST')
}else{
    $options+='/target:winexe'
    foreach($bits in 32,64){
        $dll=Join-Path $Kit "bin/KaoTip$bits.dll"
        if(!(Test-Path -LiteralPath $dll)){throw '请先运行输入法源码下的 build.ps1，再构建一体版。'}
        $packed=Join-Path $work "tip$bits.gz"
        $stream=[IO.File]::Create($packed)
        try{
            $zip=[IO.Compression.GZipStream]::new($stream,[IO.Compression.CompressionLevel]::Optimal)
            try{$bytes=[IO.File]::ReadAllBytes($dll);$zip.Write($bytes,0,$bytes.Length)}finally{$zip.Dispose()}
        }finally{$stream.Dispose()}
        $options+="/resource:$packed,tip$bits"
    }
}
& $compiler @options "/out:$out" Library.cs SharedLists.cs Native.cs Tiles.cs Pocket.cs Program.cs "..\输入法\源码\Setup.cs"
if($LASTEXITCODE){throw "编译失败 $LASTEXITCODE"}
if($Test){
    Write-Output $work
    & $out $work
    if($LASTEXITCODE){throw "测试失败 $LASTEXITCODE"}
}
Get-Item -LiteralPath $out | Select-Object FullName,Length
