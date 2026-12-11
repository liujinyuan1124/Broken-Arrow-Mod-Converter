# BA_mod_converter（断箭模组 JSON 修复器）

《断箭 / Broken Arrow》数据库模组 JSON 修复小工具。单文件，无外部依赖（.NET Framework 4.8 / WinForms）。

## 背景

2026 年末的游戏更新给 \`DataBaseCompiled\` 资产新增了一个顶层序列化字段 \`MainBuildDatabase\`，同时各安装的 \`m_Script\` 引用也不同。
旧工具链（工坊 / 启动器 / 社区模组包）导出的 JSON 仍是更新前的扁平结构，直接安装会报：

> UABEADump 退出码 1：ERROR: Missing field 'MainBuildDatabase' in JSON. Parent field is MonoBehaviour Base.

只手工补这个字段还不够——模组外壳里携带的 \`m_Script\` 是模组作者机器上的引用，写进本机游戏会变成无法解析的空壳。

## 原理

1. 调用游戏工具链里现成的 \`UABEADump.exe extract\`（**只读**游戏文件），从**本机** \`data.unity3d\` 提取当前 \`DataBaseCompiled\` 外壳（含 \`MainBuildDatabase\`、有效的 \`m_Script\`/\`m_GameObject\`、\`Level\` 等全部字段）；
2. 把模组 JSON 里的 24 张**加密表**（\`ZmhrM3Mw\` 前缀的 base64 字段）原样搬进外壳——不解密、不修改任何表数据；
3. 按启动器兼容格式（UTF-8 无 BOM、2 空格缩进、CRLF）写出修复版 JSON。

修复版 JSON 可直接投喂 BA模组启动器 / 断箭模组工坊。外壳按游戏包（文件大小+修改时间）缓存，游戏更新后自动重新提取。

## 用法

**GUI**：直接双击运行。填游戏目录与模组 JSON（支持多选/整文件夹/拖放），点「修复」。UABEADump 路径留空会自动寻找（游戏旁 \`ModLoader\UABEADump\\\`、工坊配置等）。

**CLI**：

\`\`\`powershell
BA_mod_converter.exe --mod "D:\...\DataBaseCompiled_modded.json"   # 也可传含 json 的文件夹
  [--game "D:\Broken Arrow"]        # 默认从工坊/启动器配置和模组位置猜
  [--dump "...\UABEADump.exe"]      # 默认自动寻找
  [--out "输出目录"]                # 默认模组旁 修复输出\
  [--shell "外壳.json"]             # 跳过 extract（离线用，见下）
  [--force-extract]                 # 忽略缓存重新提取
\`\`\`

非 \`DataBaseCompiled\` 结构的 json 自动跳过，不会写坏任何东西。

## 离线 / 跨机器

\`--shell\` 允许使用提前提取好的外壳（\`UABEADump extract <data.unity3d> --game <BrokenArrow_Data> -o shell.json\`）。
给别人的模组包在自己机器上修一次最稳；也可以把 \`--shell\` + \`--out\` 组合用于脚本化批量。

## 构建

\`\`\`powershell
./build.ps1    # 输出 bin/BA_mod_converter.exe
\`\`\`

源码三个文件各管一摊：\`json.cs\`（保序 JSON 解析/序列化）、\`engine.cs\`（探测/提取/合并）、\`gui.cs\`（WinForms + CLI 入口）。

## 安全说明

- 全程**不写游戏文件**（UABEADump 只跑 extract，import/安装仍由启动器完成）；
- **不解密任何模组数据**（代码里没有 AES 密钥，只做字段搬运）；
- 缓存与输出都在用户指定位置，删除 \`%LOCALAPPDATA%\BAModJsonFixer\` 即可清理。

---

Signed with a self-made code-signing certificate; source released under the MIT License.
