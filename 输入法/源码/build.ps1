param([string]$Kit=(Join-Path $env:TEMP 'KaoPocket-TSF-tools'))
$ErrorActionPreference='Stop'
$env:PYTHONUTF8='1'
$env:PYTHONIOENCODING='utf-8'
$env:PYTHONPATH=$Kit
$env:ZIG_GLOBAL_CACHE_DIR=Join-Path $Kit 'cache'
$env:ZIG_LOCAL_CACHE_DIR=Join-Path $Kit 'local'
$zig=Join-Path $Kit 'ziglang/zig.exe'
$out=Join-Path $Kit 'bin'
New-Item -ItemType Directory -Path $out -Force | Out-Null
Set-Location -LiteralPath $PSScriptRoot
python dictionary.py "$out\dict.inc" "..\..\源码\codes.txt"
if($LASTEXITCODE){throw '词库构建失败'}
$flags=@('-std=c++17','-fno-exceptions','-fno-rtti','-nostdlib++','-Os','-s',"-I$out",'-luser32','-lgdi32','-lole32','-luuid','-ladvapi32')
foreach($bits in @(64,32)){
    $arch=if($bits -eq 64){'x86_64'}else{'x86'}
    & $zig c++ -target "$arch-windows-gnu" @flags -shared KaoTip.cpp KaoTip.def -o "$out\KaoTip$bits.dll"
    if($LASTEXITCODE){throw '输入法编译失败'}
    & $zig c++ -target "$arch-windows-gnu" @flags verify.cpp -o "$out\test$arch.exe"
    if($LASTEXITCODE){throw '测试程序编译失败'}
    & "$out\test$arch.exe"
    if($LASTEXITCODE){throw '测试失败，请检查大写锁定或修饰键状态'}
    & $zig c++ -target "$arch-windows-gnu" @flags status.cpp -o "$out\status$bits.exe"
    if($LASTEXITCODE){throw '检测工具编译失败'}
}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$setup=Join-Path (Split-Path $PSScriptRoot -Parent) '安装或卸载颜文字输入法.exe'
& $compiler /target:winexe /nologo /optimize+ /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll "/resource:$out\KaoTip64.dll,tip64" "/resource:$out\KaoTip32.dll,tip32" "/resource:..\..\LICENSE-kaomojikan.txt,license" "/resource:..\..\LICENSE-kaomojiya.txt,kaomojiya" "/resource:..\..\LICENSE-picker.txt,picker" "/resource:..\..\NOTICE-picker.txt,notice" "/out:$setup" Setup.cs
if($LASTEXITCODE){throw '安装程序编译失败'}
Get-Item -LiteralPath $setup | Select-Object FullName,Length
