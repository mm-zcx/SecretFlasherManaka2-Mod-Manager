# Junction（目录联接）行为实测 — Windows 10.0.19045

> **入库说明（2026-12-08）**：原路径 `D:\AppPath\sfm2-downloads\probes\junction\RESULT.md`，探针源码仍在该目录；正文除标【修订 2026-12-08】的行外原样保留。docs/research/launcher-tech-selection-brief.md 里的「junction RESULT.md」即本文。

日期：2026-12-08。主工具会话完整性：**High（提权管理员）**（whoami /groups 证实）；补充实验用 `runas /trustlevel:0x20000`（Basic User 受限令牌）做了非提权复测（见 1c/7c）。

| # | 事实 | 命令 | 实际输出摘要 | 结论 |
|---|------|------|--------------|------|
| 1 | 提权状态证明 | `%SystemRoot%\System32\whoami.exe /groups`、`net session` | 主会话：`BUILTIN\Administrators ... Enabled ... Group owner`、`Mandatory Label\High Mandatory Level S-1-16-12288`；net session 成功（非提权应为拒绝） | ⚠️ 主会话是提权环境 |
| 1b | mklink /J 建联接（提权） | `mklink /J "%TEMP%\jprobe\link" "%TEMP%\jprobe\target"` | `Junction created ... <<===>> ...target`，EXIT=0，透过联接能读到 `file.txt` | ✅ |
| **1c** | mklink /J 建联接（**非提权**） | `runas /trustlevel:0x20000 "cmd /c (... mklink /J ... > unpriv_result.txt)"`；降权证据：whoami 里 Administrators 变 `只用于拒绝`（deny-only），`net session` 报 `系统错误 5。拒绝访问。` | 输出原文：`为 C:\...\lJ <<===>> C:\...\tgt 创建的联接` | ✅ **非提权可建目录联接**（注意：进程里 Mandatory Label 仍显示 High，但 Administrators 已 deny-only、net session 被拒，降权事实成立；JEXIT 等退出码变量在父 cmd 被提前展开，不作数，以输出文本为准） |
| 2 | 跨卷（C:→D: 与 D:→C:） | `mklink /J "%TEMP%\jprobe\link2" "D:\...\d_target"` 及反向；补证：`fsutil reparsepoint query <link>` | 两方向均 `Junction created ... EXIT=0`。fsutil 输出：`Reparse Tag Value : 0xa0000003`（Tag value: **Mount Point**，非符号链接的 0xa000000C）；`Substitute Name: \??\D:\AppPath\...\dvol_target`；`Print Name: D:\AppPath\...\dvol_target`。透过联接写入 `via.txt`，从 D 盘原路径 `type` 读出内容 `throughlink` | ❌ **不符预期**：本机两块本地 NTFS 卷之间跨卷联接**确实可建**（有 fsutil 重分析标签硬证据）。与 dotnet/runtime#69030 对比表「联接不支持跨卷」相反，也与部分 Microsoft Q&A 帖子（称跨盘报 "Local volumes are required"）不符——那些报错更可能涉及 UNC/映射盘。适用范围：联接目标必须是**本地卷路径**，UNC/网络路径与映射盘会报 `Local volumes are required to complete the operation.`（出处：Microsoft Q&A 帖 learn.microsoft.com/en-us/answers/questions/2675601 等，**官方主文档未查到明确原文，未查到官方出处**） |
| 3 | .NET 6 识别 | net6.0 控制台：`DirectoryInfo.LinkTarget / ResolveLinkTarget / Attributes` | 联接：`Attributes=Directory, ReparsePoint, NotContentIndexed`；`LinkTarget=C:\...\测试 目录 v1.1`；`ResolveLinkTarget(true/false)` 均返回目标全路径。普通目录：`LinkTarget=null`，Attributes 无 ReparsePoint | ✅ 可用 Attributes 含 ReparsePoint 判别联接 |
| 4 | 只删联接（非递归） | ① cmd `rmdir link`；② `Directory.Delete(link)` | ① `rmdir EXIT=0`，target 仍列出 `file.txt`；② 删除后 target 文件存在 | ✅ 只摘联接，目标完好 |
| 5 | 危险：递归删除联接 | ① `Directory.Delete(link, true)`；② cmd `rd /s /q link`；③ PowerShell 5.1 `Remove-Item -Recurse -Force link` | 三者退出均正常，输出 `target exists: True file: True` | ✅ **三者均安全**：递归删除作用在联接本身，不穿入目标 |
| 6 | 空格+中文路径 | 目标 `%TEMP%\jprobe\测试 目录 v1.1\文件.txt`，`mklink /J linkcn ...` | `Junction created ... EXIT=0`；`dir /b linkcn` 列出 `文件.txt`；.NET LinkTarget 正确返回全路径 | ✅ 含空格与中文路径无碍（`SecretFlasherManaka v1.1.3` 同理） |
| 7a | 开发者模式开关 | `reg query HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock /v AllowDevelopmentWithoutDevLicense`（只读） | `ERROR: The system was unable to find the specified registry key or value.`（键不存在） | ✅ 未开启 |
| 7b | mklink /D 符号链接（提权） | `mklink /D "%TEMP%\jprobe\linksym" "%TEMP%\jprobe\target"` | `symbolic link created ... EXIT=0`，透过链接可读文件 | ⚠️ 提权下成功（管理员无需开发者模式） |
| **7c** | mklink /D 符号链接（**非提权**） | 同 1c 的 runas /trustlevel:0x20000 进程内 `mklink /D` | 输出原文：`你没有足够的权限执行此操作。`（实际语义即缺 SeCreateSymbolicLinkPrivilege；与预期文案「客户端没有所需的特权」措辞不同） | ✅ **非提权、开发者模式未开启时符号链接失败**——启动器要建符号链接必须开发者模式或提权，联接则不需要 |

探针源码（本目录）：mk.bat / mk2.bat / mk3.bat / del.bat / del2.bat / mkd.bat / clean*.bat / who.bat / cross.bat / unpriv.bat / dec.bat、unpriv_result.txt（GBK 原始输出）、dotnetprobe\（Program.cs + probe.csproj）、dd.ps1。临时目录 %TEMP%\jprobe、jprobe2、jprobe3 及 D 盘探针目标目录均已清理。

## 对启动器设计的含义

- 跨本地 NTFS 卷可建联接（fsutil 证实 Mount Point 标签 + D 盘目标路径），mod 库与游戏目录**不必同卷**；但 UNC/映射盘不行，游戏装在网盘路径时会失败。
- **非提权**即可建联接（1c 实测），且符号链接不行（7c）——「部署」选 junction 而非 symlink，无需开发者模式、无需提权。
  - 【修订 2026-12-08】上一条只对目录条目成立。单文件条目按规范用文件符号链接（`more-actions` 除外，见 docs/specs/mod-json-v1.md §5 部署规则），需要管理员或 Windows 开发者模式（#6 决定）；启动器不具备时明确提示，不回退拷贝。另：7b / 7c 实测的是 `mklink /D`（目录符号链接），不带 `/D` 的文件符号链接未单独测，留给 #10。
- 「一键还原」安全底线：`Directory.Delete(link)`（递归/非递归）、`rd /s /q`、`Remove-Item -Recurse` 实测都不动目标内容；还原前用 .NET `LinkTarget` 校验指向自己的 mod 目录再删，防误删真实游戏目录。
- 带空格/中文路径无需特殊处理，cmd 批处理记得加引号。

## 未测清单

1. FAT32/exFAT 卷上建联接 —— 本机 C/D 均为 NTFS。
2. UNC/网络路径目标建联接的报错原文 —— 本机无网络共享可测，仅引用 Microsoft Q&A 他人报错（未查到官方出处）。
3. 联接成环 / 指向不存在目标的解析行为 —— 不在范围。
4. runas /trustlevel 进程内 Mandatory Label 仍显示 High 的原因（trustlevel 只剥离特权组，不改完整性标签？）——现象已记录，机制未查证。
