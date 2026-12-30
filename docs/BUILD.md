# 在 Windows x64 上构建

使用 PowerShell 7、.NET Framework 4.8、Python 3.11。请从仓库根目录运行以下命令。构建和单元测试无需安装输入法。

## 桌面程序

```powershell
pwsh -NoProfile -File ./源码/build.ps1 -Test
pwsh -NoProfile -File ./源码/build.ps1
```

测试文件写入独立临时目录。若正式程序正在运行，请先从托盘退出，或加 `-Stage` 生成 `颜文字口袋.next.exe`。正常构建会把词库、拼音索引、图标、许可嵌入根目录的 `颜文字口袋.exe`。

## 独立输入法

```powershell
$kit = Join-Path $env:TEMP 'KaoPocket-TSF-tools'
python -m pip install --target $kit --only-binary=:all: ziglang==0.13.0 pypinyin==0.53.0
pwsh -NoProfile -File ./输入法/源码/build.ps1 -Kit $kit
```

构建脚本用 Python 生成索引，调用 Zig 附带的 C++ 编译器编译两种架构的 DLL，并通过测试后将它们嵌入 `输入法/安装或卸载颜文字输入法.exe`。没有安装步骤。修改词库后请先构建输入法，再构建桌面版，两端共用生成的 `源码/codes.txt`。

- `源码/faces.tsv` 每行保存转义后的原文、上游分类、原始标签、读音和额外中文别名。顺序决定相同优先级内的候选顺序。
- `源码/categories.txt` 和 `源码/tags.txt` 每行首词是上游标识，后面是搜索词。
- `输入法/源码/dictionary.py` 按音节生成全拼和双拼，附加简拼。索引里的 `@` 表示小鹤专用编码，实际输入时不用打。
- `verify.cpp` 使用模拟文本服务上下文加载实际 DLL，验证索引、选词和上屏。测试不会操作用户聊天窗口。
- 安装后可执行临时工具目录 `bin` 下的 `status64.exe` 和 `status32.exe` 核对 TSF 注册状态。安装前请退出旧版程序，更新不同版本时建议先卸载旧输入法。

## 可选的真实上屏测试

先安装输入法，在当前用户的交互桌面上运行。仅在测试进程内切换输入方案，使用一个临时 RichEdit 控件。切换输入法时窗口焦点可能短暂变化。

```powershell
$kit = Join-Path $env:TEMP 'KaoPocket-TSF-tools'
$out = Join-Path $kit 'bin'
$zig = Join-Path $kit 'ziglang/zig.exe'
foreach ($arch in 'x86_64','x86') {
    $bin = Join-Path $out "integration-$arch.exe"
    & $zig c++ -target "$arch-windows-gnu" -std=c++17 -fno-exceptions -fno-rtti -nostdlib++ -Os -s "-I$out" -luser32 -lgdi32 -lole32 -luuid -ladvapi32 ./输入法/源码/integration.cpp -o $bin
    if ($LASTEXITCODE) { throw '编译测试失败' }
    & $bin
    if ($LASTEXITCODE) { throw '上屏测试失败' }
}
```

默认方案测试 `weiqu`。若本机开启小鹤双拼，测试会连续输入 `wwqu` 和 `weiqu`，检查最终文本是否恰好为两个 `(◞‸◟)`。
