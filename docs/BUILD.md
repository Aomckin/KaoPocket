# 在 Windows x64 上构建

使用 PowerShell 7、.NET Framework 4.8、Python 3.11。请从仓库根目录运行以下命令。构建和单元测试无需安装输入法。

## 构建一体版

```powershell
$kit = Join-Path $env:TEMP 'KaoPocket-TSF-tools'
python -m pip install --target $kit --only-binary=:all: ziglang==0.13.0 pypinyin==0.53.0
pwsh -NoProfile -File ./输入法/源码/build.ps1 -Kit $kit
$env:KAOPOCKET_TEST_KIT = $kit
pwsh -NoProfile -File ./源码/build.ps1 -Test -Kit $kit
pwsh -NoProfile -File ./源码/build.ps1 -Kit $kit
```

输入法脚本用 Python 生成索引，再调用 Zig 编译并测试两种架构的 DLL。面板脚本将它们压缩后与词库、拼音索引、图标和许可一起嵌入根目录的 `颜文字口袋.exe`。构建不会安装输入法。修改词库后务必按以上顺序重建。正式程序正在运行时，可在最后一条命令加 `-Stage` 生成 `颜文字口袋.next.exe`。

两端构建均调用 `源码/icon.ps1` 生成 16 至 256 像素的十档图标。Zig RC 将图标编入两个 DLL 的首个图标组，中文与独立语种配置均使用 64 位 DLL 的图标索引 0。`verify.cpp` 会加载 DLL 的多种尺寸图标。

登录启动项位于当前用户 `Software\Microsoft\Windows\CurrentVersion\Run` 下，名称为 `KaoPocket`，指向已安装的 `KaoPocket132.exe` 并带 `--tray`。用户在菜单里的选择保存在 `Software\KaoPocket\StartAtLogin`。卸载仅移除指向本版的启动命令。测试使用独立随机测试键验证注册和清理。

设置 `KAOPOCKET_TEST_KIT` 后，面板测试会用上一步生成的两个测试程序验证旧文件迁移、双向读写、关闭记录和 48 条上限。测试使用临时目录和专用注册表项 `HKCU\Software\KaoPocket\TestLibrary13`，请串行执行。仅测试面板时可省略该环境变量，直接运行 `pwsh -NoProfile -File ./源码/build.ps1 -Test`。

面板测试检查置顶、失焦、连续选取、搜索、翻页、快捷键、生成器消息和关闭按钮，跳过系统剪贴板写入和模拟按键。无法取得前台焦点时会输出 `SKIP`。

- `源码/faces.tsv` 每行保存转义后的原文、上游分类、原始标签、读音和额外中文别名。顺序决定相同优先级内的候选顺序。
- `源码/picker.tsv` 收录 [kaomoji-picker-mcp](https://github.com/zyeonheenim/kaomoji-picker-mcp) 1.0.2 主库 22,364 条和动物 1,306 条。保留分类、符号标签和原文，过滤方向控制符等不可见字符。来源和许可随包分发。若有上游源码副本，可运行 `python 输入法/源码/import_picker.py 上游目录/src 新快照.tsv` 在本地复核，不执行上游脚本。当前快照的 SHA-256 为 `ed65afbfdb4dc94d1f144b30c44ba1e57d4b36dbddf86eb1271f86d14707b37f`。
- `输入法/源码/catalog.py` 将单行表情按 NFC 规范化，忽略排版空白和文本或表情显示选择符，保留全半角差异。多行字符画按原文比较。相同项合并关键词和分类，优先保留旧库显示文本。旧版收藏里的空格变体仍可读。分类用 64 位掩码，候选编号为 16 位无符号整数。
- 五档按长度、组合附加符号、装饰字符、扩展字符和换行划分。精选从前三档取长度 5–16、包含常见表情五官且未检测到连续英文、汉字或日文台词的记录。规则不能覆盖所有字体或语境。
- `源码/categories.txt` 和 `源码/tags.txt` 每行首词是上游标识，后面是搜索词。
- `输入法/源码/dictionary.py` 按音节生成全拼和双拼，附加简拼。索引里的 `@` 表示小鹤专用编码，实际输入时不用打。
- `输入法/源码/generator.py` 在构建时扫描合并后的 24,500 条词库，按脸框、脸颊、成对眼睛与嘴巴拆解单行表情。1.3.2 可拆解 6,578 条，其中 5,662 条来自扩充词库。按出现频次筛选 488 组常用五官，连同五组部件写入 `源码/parts.tsv`。未能可靠拆解的原文仍可搜索。
- `源码/poses.tsv` 保存原有动作和示例，`源码/actions.tsv` 增加动作、风格和菜单分类。前 3 列分别为名称、手在框内的位置（L、R 或 -）、用竖线分隔的 11 个部件。按中文分类和动作风格匹配五官、脸颊并去重，生成 `源码/recipes.tsv`。面板和输入法共用这份数据。修改词库或动作后按上述顺序重建，提交两份生成的 TSV，请勿直接编辑它们。
- 原生输入法用 64 位掩码表示主题，最多支持 64 个动作。构建检查 52 个动作的 9,079 种组合是否重复或超过 UTF-16 长度限制。
- `verify.cpp` 使用模拟文本服务上下文加载实际 DLL，验证索引、选词和上屏。另在全拼和小鹤模式各生成 1,500 批，检查同批及相邻批去重、翻页稳定、主题匹配、最近选词排序与示例。测试不会操作用户聊天窗口。
- 安装后可执行临时工具目录 `bin` 下的 `status64.exe` 和 `status32.exe` 核对 TSF 注册状态。1.3.2 使用独立的 CLSID、语言配置、候选窗口类、`KaoTip132-32.dll` 和 `KaoTip132-64.dll`。安装时将同一程序复制为 `KaoPocket132.exe`，供输入法在托盘退出时按需打开生成器。升级时先启用新输入项，再停用当前用户的旧输入项。旧组件可能仍驻留在已打开的程序里。可通过 `class=3df4d940` 确认已启用 1.3.2。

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

测试还会检查 F2 收藏、从收藏和最近选词。随后输入 `suiji`，用 Tab 换一批、Page Down 翻页、5 选中第十项。小鹤模式还会用 `svji` 和空格选中首项。还检查 `suijikaixin`、小鹤模式的 `svjimcmc` 以及 `tutu`。随机结果必须来自对应的动作组合，兔兔必须匹配词库首选。

隔离测试桌面没有前台键盘分发时，可显式加 `--direct-sink`。该选项把测试按键直接交给已安装的输入服务，检查当前线程的 1.3.2 候选窗口和 RichEdit 上屏结果。它不验证系统前台按键分发，默认测试也不会自动切到这个模式。
