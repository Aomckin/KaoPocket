# 在 Windows x64 上构建

使用 PowerShell 7、.NET Framework 4.8、Python 3.11。请从仓库根目录运行以下命令。构建和单元测试无需安装输入法。

## 桌面程序

```powershell
pwsh -NoProfile -File ./源码/build.ps1 -Test
pwsh -NoProfile -File ./源码/build.ps1
```

测试文件写入独立临时目录。若正式程序正在运行，请先从托盘退出，或加 `-Stage` 生成 `颜文字口袋.next.exe`。正常构建会把词库、拼音索引、图标、许可嵌入根目录的 `颜文字口袋.exe`。

桌面交互测试使用独立窗口验证置顶、失焦、连续选取、搜索与翻页状态、快捷键和关闭按钮。测试跳过系统剪贴板写入和模拟按键，只检查自动粘贴前的目标与焦点。若测试窗口无法取得前台焦点，会输出 `SKIP`。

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
- `源码/poses.tsv` 同时供桌面复杂生成器和输入法使用。每行动作依次写名称、框内手的位置（L、R 或 -）、11 个部件、五官组合和脸颊组合，列间用制表符，选项之间用竖线。五官用空格分隔左右眼和中间的嘴，左右脸颊用逗号分隔。修改后重新构建两端。生成索引时会检查组合去重和 UTF-16 长度。
- `verify.cpp` 使用模拟文本服务上下文加载实际 DLL，验证索引、选词和上屏。另在全拼和小鹤模式各生成 500 批，检查同批去重、翻页稳定和三个示例。测试不会操作用户聊天窗口。
- 安装后可执行临时工具目录 `bin` 下的 `status64.exe` 和 `status32.exe` 核对 TSF 注册状态。1.1 使用独立的 CLSID、语言配置、候选窗口类和 `KaoTip11-32.dll`、`KaoTip11-64.dll`。从 1.0 升级时先启用新输入项，再停用当前用户的旧输入项。旧组件可能仍驻留在已打开的程序里。可通过 `class=e7c52c38` 确认已启用 1.1。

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

随后输入 `suiji`，用 Tab 换一批、Page Down 翻页、5 选中第十项。小鹤模式还会用 `svji` 和空格选中首项。两次都检查上屏内容是否属于动作表中的有效组合。

隔离测试桌面没有前台键盘分发时，可显式加 `--direct-sink`。该选项把测试按键直接交给已安装的输入服务，检查当前线程的 1.1 候选窗口和 RichEdit 上屏结果。它不验证系统前台按键分发，默认测试也不会自动切到这个模式。
