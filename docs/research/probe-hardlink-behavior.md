# 探针：文件硬链接（mklink /H）行为实测 — Windows 10.0.19045

> **入库说明（2026-12-08）**：由启动器需求里「单文件条目用文件符号链接还是硬链接」这个未定项发起的专项探针，供 #3 汇编启动器需求 M4 和用户拍板使用。探针产物（源码 + 原始输出 + RESULT.md）在 `D:\AppPath\sfm2-prototypes\probes\hardlink\`。

- 日期：2026-12-08。状态：已完成，结论全部有实测证据。
- 主会话完整性：**High（提权管理员）**；非提权复测用 `runas /trustlevel:0x20000`（Basic User 受限令牌），降权证据：whoami /groups 里 `BUILTIN\Administrators ... 只用于拒绝的组`，`net session` 报 `发生系统错误 5。拒绝访问。`。开发者模式未开启（见 probe-junction-behavior.md 表 #7a）。

## 结论（一句话）

**非提权、无需开发者模式即可创建文件硬链接（同卷）；跨卷失败；.NET 6 无法把硬链接和普通文件区分开；「临时文件+改名覆盖」式写入会让硬链接悄悄脱钩（双向）；就地写入会改到源文件；删除只删名字。**

| # | 问题 | 结论 |
|---|------|------|
| 1 | 非提权建同卷硬链接 | ✅ 可建，无需任何权限 |
| 2 | 跨卷（D:→C:） | ❌ 失败：`The system cannot move the file to a different disk drive.` / `系统无法将文件移到不同的磁盘驱动器。` |
| 3 | .NET 6 识别 | ✅ 无法区分：`LinkTarget=null`、无 ReparsePoint；`LinkType` 在 net6.0 不存在（CS1061）。判定靠 `fsutil hardlink list`（非提权可用）或 P/Invoke `GetFileInformationByHandle` 比对 (VolumeSerial, FileIndex) |
| 4 | 编辑器保存式覆盖（临时文件+改名） | ⚠️ 硬链接**双向悄悄脱钩**：`File.Move(overwrite)` 与 `File.Replace` 都让另一端停在旧内容，nLinks 变 1，无报错 |
| 5 | 通过部署链接就地写入 | ✅ 直接改源文件（同一份数据） |
| 6 | 删除 | ✅ `File.Delete(部署路径)` / `Directory.Delete(dep, true)` 都只删名字，源数据完好 |
| 7 | 不带 /D /H 的 mklink（文件符号链接） | 非提权失败：`你没有足够的权限执行此操作。`；提权成功——权限要求与 /D 一致 |
| 8 | 空格+中文路径 | ✅ 建/读/写/删全正常 |

## 证据表

| # | 问题 | 命令 | 输出摘录 | 结论 |
|---|------|------|----------|------|
| 1 | 非提权建同卷硬链接（D:→D:） | runas 降权进程内 `mklink /H "…\dep\hl_unpriv.txt" "…\lib\base.txt"` | `为 D:\…\dep\hl_unpriv.txt <<===>> D:\…\lib\base.txt 创建了硬链接`；文件存在检查 FILE_EXISTS | ✅ **非提权可创建文件硬链接** |
| 2 | 跨卷：目标 D:、链接建 C:（%TEMP%） | 提权与非提权各测 `mklink /H "%TEMP%\hprobe_c\hl_cross.txt" "D:\…\lib\base.txt"` | 提权：`The system cannot move the file to a different disk drive.`；非提权：`系统无法将文件移到不同的磁盘驱动器。`；FILE_MISSING | ❌ **硬链接不能跨卷**（两令牌一致） |
| 3a | .NET 6 识别 | net6.0 控制台 `FileInfo.LinkTarget`（`LinkType` 编译失败 CS1061） | 硬链接与普通文件均 `LinkTarget=null`；Attributes 均 `Archive, NotContentIndexed`（无 ReparsePoint）；`LinkType` **在 net6.0 不存在**（.NET 7 才有） | ✅ **从 .NET 6 链接 API 上完全无法区分硬链接和普通文件** |
| 3b | fsutil 判定（非提权） | `fsutil hardlink list "…\dep\hl_unpriv.txt"` | 列出 `\…\lib\base.txt` 和 `\…\dep\hl_unpriv.txt` 两个路径 | ✅ **非提权可用**，能列出同一数据的全部名字 |
| 3c | P/Invoke 判定 | `GetFileInformationByHandle` 读 `BY_HANDLE_FILE_INFORMATION.nNumberOfLinks` + FileIndex（probe\Program.cs） | 硬链接两端 `nNumberOfLinks=4`（相等）、volume serial 相同、**FileIndex 相同**；普通文件 `nNumberOfLinks=1` | ✅ 非提权可用；**比对 (VolumeSerial, FileIndex) 即可判定「是同一份数据」**（>1 只说明有别的名字，不说明和库里那份同源） |
| 4a | 源被「临时文件+改名覆盖」（编辑器保存式） | `File.WriteAllText(tmp)` + `File.Move(tmp, src, overwrite:true)`，再读部署链接 | 部署链接读到**旧内容 T2**；两端 `nNumberOfLinks` 都变 **1** | ⚠️ **硬链接悄悄脱钩**：Move 覆盖 = 新文件顶掉旧名字，链接名仍指旧数据 |
| 4b | 源被 `File.Replace` | `File.Replace(tmp, src, null)`，再读部署链接 | 部署链接读到**旧内容 T3** | ⚠️ 同样脱钩 |
| 4c | 反向：部署链接被「临时+Move 覆盖」 | 对部署路径做同 4a，再读源文件 | 源读到**旧内容 ORIG** | ⚠️ **双向脱钩**：对部署名覆盖更新同样不会写回库 |
| 5 | 通过部署链接写入 | `File.WriteAllText(部署路径, "WROTE-THROUGH-LINK")`，读源 | 源内容变为 `WROTE-THROUGH-LINK` | ✅ **就地写入 = 改源文件**（同一份数据） |
| 6 | 删除 | ① `File.Delete(部署路径)`；② `Directory.Delete(dep, true)` | ① 源文件仍在、内容不变；② dep 目录整体删除后源文件仍完好 | ✅ **删除只少一个名字**，源数据不受影响 |
| 7 | 不带 /D、不带 /H 的 mklink（文件符号链接） | 非提权与提权各测 `mklink "…\dep\sym_*.txt" "…\lib\base.txt"` | 非提权：`你没有足够的权限执行此操作。`；提权：`symbolic link created for …` | ✅ 文件符号链接与 /D 目录符号链接权限要求一致：**非提权+无开发者模式即失败** |
| 8 | 空格+中文路径 | C# 程序调 `cmd /c mklink /H`：目录 `测试 库 v1.1`/`部署 目录 副本`，文件 `摩多 文件.txt`→`硬链 接.txt` | `Hardlink created for …\部署 目录 副本\硬链 接.txt <<===>> …\测试 库 v1.1\摩多 文件.txt`；读、写（写后源同步）、删全部正常 | ✅ 含空格与中文路径无碍 |

## 未测清单

1. exFAT / FAT32 卷上的硬链接（FAT 系不支持硬链接，未实测——本机 C/D 均为 NTFS）。
2. UNC / 网络路径。
3. 单文件硬链接数上限（NTFS 上限 1024）。
4. 跨卷时 .NET 程序层（P/Invoke）的行为差异——mklink 层已证实不可跨卷，.NET `File.Move` 到他卷是拷贝语义，未测。
5. 文件符号链接的 .NET 6 识别与更新脱钩行为（对照表留空的两格）。

## 与文件符号链接 / 目录联接的对照（只写三份探针已实测的事实）

| 维度 | 目录联接 junction | 硬链接 | 文件符号链接 symlink | 出处 |
|------|-------------------|--------|----------------------|------|
| 非提权（无开发者模式）可建 | ✅（junction #1c） | ✅（本探针 #1） | ❌（/D：junction #7c；不带开关：本探针 #7） | probe-junction-behavior.md L11、L19；本探针证据表 |
| 提权可建 | ✅（junction #1b） | ✅（本探针 #1 对照组） | ✅（/D：junction #7b；不带开关：本探针 #7） | probe-junction-behavior.md L10、L18；本探针证据表 |
| 跨本地卷 | ✅ 可建（junction #2，fsutil 证实 Mount Point 标签） | ❌ 不可（本探针 #2） | 未测（只测过同卷） | probe-junction-behavior.md L12；本探针证据表 |
| .NET 6 识别 | ✅ LinkTarget 返回目标、Attributes 含 ReparsePoint（junction #3） | ❌ LinkTarget=null、无 ReparsePoint、net6.0 无 LinkType（本探针 #3a） | 未测（文件符号链接的 .NET 识别未单独测） | probe-junction-behavior.md L13；本探针证据表 |
| 递归删除安全性 | ✅ 三种删法都不穿入目标（junction #5） | ✅ 删名字不动数据（本探针 #6） | 未测 | probe-junction-behavior.md L15；本探针证据表 |
| 空格+中文路径 | ✅（junction #6） | ✅（本探针 #8） | 未测 | probe-junction-behavior.md L16；本探针证据表 |
| 更新内容是否脱钩 | 不适用（目录） | ⚠️ Move/Replace 覆盖即脱钩（#4a–c）；就地写入会改源（#5） | 未测 | 本探针证据表 |

未测格说明：文件符号链接的就地写入/覆盖脱钩行为、其 .NET 6 识别（LinkTarget 应返回目标但未实测）。

## 给实现者的三条硬要求（如果将来选硬链接）

1. **识别**：.NET 6 没有 `LinkType`（编译错误 CS1061），`LinkTarget` 恒为 null——识别「是硬链接 / 是库里同一份数据」必须用 P/Invoke `GetFileInformationByHandle` 比对 `(dwVolumeSerialNumber, nFileIndexHigh/Low)`（最小代码在 `D:\AppPath\sfm2-prototypes\probes\hardlink\probe\Program.cs`），或外调 `fsutil hardlink list`（非提权可用）。`nNumberOfLinks>1` 只说明别处还有名字，**不能**作为「指向库里那份」的证据。
2. **更新内容**：必须**先 `File.Delete` 旧链接名、再重建硬链接**；用 `File.Move(tmp, overwrite)` 或 `File.Replace` 会静默脱钩（#4a–c），已部署副本停在旧内容且不报错。也不能对部署路径就地写入后当作「更新完成」——那会直接改库源（#5）。
3. **同卷**：mod 库必须与游戏目录在同一本地卷，跨卷 `mklink /H` 报 `The system cannot move the file to a different disk drive.`（#2）。启动器部署前要检测并给出明确报错（推断：比较两路径 `DriveInfo`）。

## 对决策的含义

- **得（硬链接）**：非提权、无需开发者模式即可部署单文件 mod——实测 #1。文件符号链接做不到（#7），开发者模式未开启时启动器只有提权或硬链接两条路。前提：mod 库与游戏在同一卷（#2 跨卷失败）。
- **失**：不能跨卷。mod 库装 D: 游戏装 C: 的用户无法用硬链接部署单文件（目录条目用 junction 不受影响，上次探针已证 junction 跨本地卷可行）。启动器需检测两路径是否同卷（比较 DriveInfo），不同卷时明确报错。（#2 实测 + 「报错策略」为推断）
- **失**：.NET 6 无法识别硬链接（#3a）。「卸载/还原」时**无法像 junction 那样先用 LinkTarget 校验再删**；要确认「这个文件和库里是同一份」只能 P/Invoke 比对 (VolumeSerialNumber, FileIndex)（#3c，最小代码在 probe\Program.cs）或外调 fsutil。删除本身安全（#6），但删完无法区分「删的是链接还是拷贝」。（推断：还原前校验逻辑需改为 FileIndex 比对，或接受盲删——硬链接删除对源无害，盲删风险低）
- **失（最关键坑）**：任何「写临时文件再改名覆盖」的保存方式（编辑器另存、启动器对已部署文件做版本更新）都会让硬链接**悄悄脱钩**且双向（#4a–c），不报任何错。启动器更新 mod 内容时不能对已部署名用 Move/Replace 覆盖，必须**先删旧链接名、再重建硬链接**；也不能依赖「游戏内编辑 mod 文件会同步回库」。（#4 实测 + 「先删再建」为推断的应对方案）
- **注意**：通过部署路径的就地写入会直接改库里源文件（#5）——对「就地改配置」的 mod 是期望行为，但「重置 mod 文件」逻辑必须意识到源已共享被改。

## 探针产物

位置：`D:\AppPath\sfm2-prototypes\probes\hardlink\`。

- `probe\`（net6.0，零 NuGet）：#3a/#3c/#4/#5/#6 的 C# 实测，`GetFileInformationByHandle` 最小代码在 `probe\Program.cs`。
- `cn\`（net6.0）：#8 中文+空格路径。
- `el.bat`：提权侧建链接与取证；`unpriv.bat`：降权侧（runas /trustlevel:0x20000）；`out\`：原始输出文件（GBK）。
- %TEMP%\hprobe_c、hprobe_e 及探针目录均已清理；lib\ 留有 fixture 文件可复跑。
