# ADR-0001：启动器技术栈（C# / WPF / net6.0）

- 版本：v1.0（汇编收口稿，票 #3）。最后核对：2026-12-10（2026-12-09 回写 B1 用户定案；2026-12-10 同步 #10 / #19 结案与第 7 轮对齐状态）。
- 状态：已采纳（2026-12-08，issue #12「定：技术选型」；#3 定案 B8 补上「JSON Schema 校验」一行）。
- 依据的决策票号：#12（本文）、#6（需求输入）、#8（前提：skill 用 Python、两边各写一份校验器）、#3（B1：特权来源；B8：JSON Schema 库；D：按 #10 原型的实际形态回写 §8 第 3 / 4 / 5 条）、#10（原型事实与第 7 轮收口，已结案关闭）、#19（skill 原型与阶段 1d 收口，已结案关闭）。
- 日期：2026-12-08
- 负责人：mm-zcx
- 决定来源：票 #12 的决策评论（2026-12-08）。本文只记录已定的决定，不新增决定；决策评论没有覆盖的问题列在 §8「尚未定案」。
- 事实依据：docs/research/launcher-tech-selection-brief.md（候选对比，下称「简报」）、docs/research/probe-junction-behavior.md（目录联接探针）、docs/research/probe-srm-plugin-metadata.md（读 DLL 元数据探针）、docs/specs/launcher-requirements-v1.md（需求规格）。引用写作「路径:行号」，行号对应 2026-12-08 的版本。
- 术语沿用 GLOSSARY.md（链接部署、落点、mod 库、宿主加载器、规则表、部署台账）。

## 1 背景

需求规格留给技术选型的输入有六条（docs/specs/launcher-requirements-v1.md §6）。还原成技术栈必须跨过的硬门槛：

1. **只读解析 mod DLL 的 .NET 元数据（M12）**：从插件 DLL 读出 BepInPlugin / BepInDependency 的 GUID、名称、版本，且不加载、不执行 mod 程序集（docs/specs/launcher-requirements-v1.md §3.1 M12；docs/research/launcher-tech-selection-brief.md:16）。这是候选之间唯一的结构性分水岭：C# 栈由框架自带的 System.Reflection.Metadata 直接满足，非 C# 栈要靠第三方解析器或另起一个 sidecar，且仍属未验证（docs/research/launcher-tech-selection-brief.md:27、:70）。
2. **建目录联接与文件符号链接，并能识别它们（M4）**：链接部署不拷贝，只写三个根；目录联接免特权，符号链接要管理员或开发者模式（docs/specs/launcher-requirements-v1.md §3.1 M4；docs/research/launcher-tech-selection-brief.md:14）。
3. **无在线更新（W2）**：「自带官方 updater」不加分；体积、误报、签名都缺一手实测，只能按量级看（docs/specs/launcher-requirements-v1.md §3.3 W2；docs/research/launcher-tech-selection-brief.md:74）。
4. **简体中文桌面界面（M14）**：列表、卡片、图标、分组、确认对话框（docs/specs/launcher-requirements-v1.md §3.1 M14；docs/research/launcher-tech-selection-brief.md:23）。
5. **状态是 JSON 文件（M13）**、**存档快照是小文件复制（M11）**：无数据库，没有大文件搬运（docs/specs/launcher-requirements-v1.md §3.1 M13；docs/specs/launcher-requirements-v1.md §3.1 M11；docs/research/launcher-tech-selection-brief.md:19、:21）。

另有两项背景要求：导入时按 JSON Schema（draft 2020-12）校验（M16，docs/specs/launcher-requirements-v1.md §3.1 M16；C# 的基础类库没有现成实现，docs/research/launcher-tech-selection-brief.md:52）；启动器只做 Windows（W9，docs/specs/launcher-requirements-v1.md §3.3 W9）。共性结论：全部是「文件系统 + JSON + 进程 + 一个桌面 UI」，不需要网络服务、数据库或 GPU（docs/research/launcher-tech-selection-brief.md:27）。

本机工具链事实（2026-12-08 只读探测）：

- dotnet SDK 只有 6.0.428，没有 .NET 10 SDK；运行时 NETCore / AspNetCore / WindowsDesktop 均有 6.0.36、8.0.21、10.0.11（docs/research/launcher-tech-selection-brief.md:31）。Visual Studio 2022 Community 17.14.45 已装，但加载不了 .NET 10 SDK（.NET 10 SDK 对应 VS 2026 18.x）（docs/research/launcher-tech-selection-brief.md:33）。
- Windows 10 专业版 64 位，版本 10.0.19045（docs/research/launcher-tech-selection-brief.md:37；docs/research/probe-junction-behavior.md:1）；开发者模式未开启（docs/research/probe-junction-behavior.md:17）；.NET 8 已于 2026-11-10 结束支持，简报因此以 .NET 10 LTS 为候选基线（docs/research/launcher-tech-selection-brief.md:32）。.NET 6 已于 2024-11-12 结束支持（票 #12 决策评论）。

## 2 决定

| 项 | 决定 |
| --- | --- |
| 语言与运行时 | C#。目标框架 net6.0，语言级别 C# 10。依据：本机 SDK 6.0.428，运行时 6.0.36 含 WindowsDesktop |
| 界面 | WPF，简体中文界面；界面层保持薄，只做展示与调用核心 |
| 结构 | 三层：核心类库（部署、依赖与冲突检查、台账、快照与还原，纯逻辑，可单元测试）+ 命令行入口（原型期用它跑通验收）+ 薄界面（WPF） |
| 读 DLL 元数据（M12） | 用 .NET 自带的 System.Reflection.Metadata（PEReader + MetadataReader）：只读，不加载、不执行 mod 程序集；BepInPlugin / BepInDependency 特性自己解码 |
| 目录联接（M4） | 调系统命令 `mklink /J`（.NET 没有建目录联接的官方 API）；删除只删链接本身；识别用 `FileSystemInfo.LinkTarget` / `ResolveLinkTarget` |
| 文件符号链接（M4） | 沿用 #6：需要管理员或 Windows 开发者模式；不具备时明确提示，不回退拷贝。特权来源已定 = 开发者模式（#3 定案 B1，见 §8 第 2 条） |
| 状态存储（M13） | JSON 文件（`state/`），无数据库 |
| JSON Schema 校验（M16） | 用 JsonSchema.Net 6.0.3（json-everything，MIT，完整支持 draft 2020-12）；**net6.0 必须钉在 6.0.3**（9.x 的传递依赖只面向 net10）。调它之前启动器自己做三项预检：严格 UTF-8 解码、拒绝 BOM、拒绝重复键（#3 定案 B8；依据 docs/research/probe-jsonschema-net.md） |
| 发布方式 | v1 自用：按「框架依赖」发布，几 MB，依赖本机 .NET 桌面运行时。推社区之前改为「自包含单文件」，并先升级运行时（§3） |
| 构建 | 一律用 `dotnet` 命令行构建；VS 2022（17.14）可以直接打开 net6.0 工程 |

前提（来自 #8 的决定）：skill 的脚本用 Python；两边各写一份校验器，只共享 Schema 与用例集。所以启动器和 skill 之间没有共享代码的约束，「与 skill 共享代码」这一选型轴归零（docs/research/launcher-tech-selection-brief.md:72）。

## 3 .NET 6 的取舍

这是与简报原推荐（C# .NET 10 + WPF，docs/research/launcher-tech-selection-brief.md:88）唯一不同之处。用户决定：现在不装 .NET 10 SDK，先用本机已有的 .NET 6 SDK。本节各条均出自票 #12 决策评论。

- **代价**：.NET 6 已于 2024-11-12 结束支持，不再有安全更新；语言限于 C# 10；NuGet 依赖要选仍支持 net6.0 的版本。
- **为什么可以接受**：v1 只在本机自用，不联网、不分发；零安装就能开工（SDK 6.0.428 已在本机，docs/research/launcher-tech-selection-brief.md:31）；读 DLL 特性的探针本来就是在 net6.0 上验证的（docs/research/probe-srm-plugin-metadata.md:6），原定「.NET 10 上重编译确认」这一项随之消失；VS 2022 可以直接打开工程（它加载不了 .NET 10 SDK，docs/research/launcher-tech-selection-brief.md:33）。
- **退出条件**（满足任一条就升级到 .NET 10 LTS）：
  1. 准备把启动器发给社区之前；
  2. 用户装好 .NET 10 SDK 之后；
  3. 某个必需的 NuGet 包不再支持 net6.0；
  4. 需要只有新框架才有的 API。
- **升级时的改动范围**：换目标框架，重跑探针和 #10 的验收。
- **对代理写代码的要求**：任务说明里写明「net6.0 / C# 10」；越界的语法会在编译期立刻报错。

## 4 后果

**正面**

- M12 由框架自带的库直接满足：零第三方依赖，不加载、不执行 mod 程序集，天然免疫恶意 mod 代码（docs/research/probe-srm-plugin-metadata.md:47、:59）。
- 读 DLL 特性，以及目录联接的建、删、识别，都已在 net6.0 上实测（§6），原定「.NET 10 上重编译确认」的待验证项随之消失。
- 零安装开工，VS 2022 可以直接打开 net6.0 工程（docs/research/launcher-tech-selection-brief.md:31、:33）；强类型加编译期报错，利于代理调试（简报标为推断，docs/research/launcher-tech-selection-brief.md:53）；核心是纯类库，业务逻辑可以单元测试（docs/research/launcher-tech-selection-brief.md:51）；同类工具已有 .NET / WPF 先例（KKManager，docs/research/launcher-tech-selection-brief.md:55）；框架依赖发布只有几 MB（docs/research/launcher-tech-selection-brief.md:71）。

**负面**

- .NET 6 已停止支持，没有安全更新；语言与 NuGet 依赖都受 net6.0 约束（§3）。JSON Schema 校验就是一例：基础类库没有，要靠 NuGet（docs/research/launcher-tech-selection-brief.md:52）——已定用 JsonSchema.Net 6.0.3 并钉版本（§2）；原型验收时已跑 `dotnet list package --vulnerable` 确认当前无漏洞公告，正式实现与升级框架时需复核。
- .NET 没有建目录联接的官方 API，只能调系统命令 `mklink /J`（docs/research/launcher-tech-selection-brief.md:59）。
- WPF 没有官方 UI 测试路径，界面自动化只能靠第三方的 FlaUI，本机未验证（docs/research/launcher-tech-selection-brief.md:51、:101）。
- 文件符号链接要管理员或开发者模式，而本机开发者模式未开（docs/research/probe-junction-behavior.md:17、:19）；这一条任何栈都一样（docs/research/launcher-tech-selection-brief.md:42）。**更新（2026-12-09）**：用户已打开开发者模式（注册表 `AllowDevelopmentWithoutDevLicense = 1`，#3 定案 B1）；按定案，文件符号链接用 `mklink` 不带 `/D` 创建，启动器普通权限运行。

**缓解**

- 四条退出条件（§3）保证不会长期停在 .NET 6 上；任务说明写明「net6.0 / C# 10」，越界语法在编译期报错。
- 删链接前先用 `LinkTarget` 校验它指向自己的 mod 目录再删，防误删真实游戏目录（docs/research/probe-junction-behavior.md:28）；首次部署前做特权检测，不具备时明确提示、不回退拷贝（docs/specs/launcher-requirements-v1.md §3.1 M4；验收标准 AC11，docs/specs/launcher-requirements-v1.md §5）。
- 界面层保持薄，把逻辑放进可单元测试的核心类库，以此弥补 UI 测试路径的缺口（docs/research/launcher-tech-selection-brief.md:51）。

## 5 被否的方案

| 方案 | 不选的理由 |
| --- | --- |
| Tauri 2 + sidecar | 读 C# DLL 要靠 sidecar（多打一个自包含 exe）或小众 Rust 库，Rust 对代理调试成本高（推断；docs/research/launcher-tech-selection-brief.md:64）；它体积最小、自带官方 updater 的优势，在 v1 无在线更新的前提下不重要（docs/research/launcher-tech-selection-brief.md:74）。简报只把它列为「拒绝 sidecar 且拒绝装运行时」时的降级方案（docs/research/launcher-tech-selection-brief.md:88）。 |
| Electron | 一切可行，但体积 80–150 MB，且 Node 没有 .NET 元数据解析器（docs/research/launcher-tech-selection-brief.md:65）。 |
| Go+Wails | 生态最年轻；目录联接与 .NET 元数据解析都要自写或自己找库；Wails v2→v3 变动大（简报句末标【推断】；docs/research/launcher-tech-selection-brief.md:66）。 |
| PySide6 | DLL 元数据解析是硬缺口；LGPLv3 + PyInstaller 单文件合规未解（docs/research/launcher-tech-selection-brief.md:62）；与 skill 同语言的收益，因 #8 定了「各写一份校验器」而归零（docs/research/launcher-tech-selection-brief.md:72）。 |
| Avalonia 11 | 备选而非不可行：同享 C# 栈的优势并有官方 Headless 测试，但代理语料比 WPF 少、坑更多（间接证据、低置信度）（docs/research/launcher-tech-selection-brief.md:60、:88）。 |
| WinForms / Tkinter | 满足不了列表、卡片、图标、分组这类控件要求（docs/research/launcher-tech-selection-brief.md:75）；WinForms 数据绑定、布局、观感最弱，Tkinter 观感差，均为推断（docs/research/launcher-tech-selection-brief.md:61、:50）。 |
| 现在就装 .NET 10 SDK | 这是简报的原推荐，前提是先装 SDK（docs/research/launcher-tech-selection-brief.md:31、:88）。用户决定不装、先用本机已有的 .NET 6 SDK，取舍见 §3。附带事实：VS 2022（17.14）不能加载 .NET 10 SDK（docs/research/launcher-tech-selection-brief.md:33）。 |

## 6 事实依据

**已实测（2026-12-08）**

- 目录联接免特权可建：在 `runas /trustlevel:0x20000` 的降权进程里 `mklink /J` 成功（docs/research/probe-junction-behavior.md:11）；跨本地卷（C:↔D:）也能建，`fsutil` 证实重分析标签 0xa0000003（Mount Point）（docs/research/probe-junction-behavior.md:12）；带空格与中文的路径无碍（docs/research/probe-junction-behavior.md:16）。
- .NET 6 能识别目录联接：`LinkTarget` / `ResolveLinkTarget` 返回目标全路径，`Attributes` 含 `ReparsePoint`（docs/research/probe-junction-behavior.md:13）。
- 删目录联接不伤目标：`rmdir` 与非递归 `Directory.Delete` 只摘联接（docs/research/probe-junction-behavior.md:14）；`Directory.Delete(link, true)`、`rd /s /q`、`Remove-Item -Recurse` 三种递归删除都不穿入目标（docs/research/probe-junction-behavior.md:15）。
- 符号链接要特权：提权下 `mklink /D` 成功（docs/research/probe-junction-behavior.md:18）；非提权且开发者模式未开时失败，报「你没有足够的权限执行此操作。」（docs/research/probe-junction-behavior.md:19）。
- JSON Schema 库：JsonSchema.Net 6.0.3 在 net6.0 上对 101 条用例与 Python jsonschema 4.26.0 结论 98 条一致，3 条差异全在解析层（BOM、非 UTF-8、重复键），Schema 能力上零差异（docs/research/probe-jsonschema-net.md）。
- 只读解析 .NET 元数据：System.Reflection.Metadata 在 net6.0 上零 PackageReference、全程不调 `Assembly.Load`，读出 9/9 个样本 DLL 的 BepInPlugin / BepInDependency（docs/research/probe-srm-plugin-metadata.md:6、:24），与字节扫描交叉验证一致（docs/research/probe-srm-plugin-metadata.md:40）；IL2CPP 插件同样成功（docs/research/probe-srm-plugin-metadata.md:63）；特性解码的两条路径都可行：`ICustomAttributeTypeProvider` 约 20 行，或手工读 blob 约 120 行（docs/research/probe-srm-plugin-metadata.md:52、:55）。

**未测**

- BepInEx 5（BIPInPlugin 变体）的 DLL：样本全是 BepInEx 6（docs/research/probe-srm-plugin-metadata.md:67）；named arguments 解码路径未实触发（docs/research/probe-srm-plugin-metadata.md:68）。
- 单文件发布与 AOT 下 MetadataReader 的可用性（docs/research/probe-srm-plugin-metadata.md:69）；自包含发布的实际体积、杀软误报、代码签名（docs/research/launcher-tech-selection-brief.md:99）；探针在 .NET 10 上重新编译（docs/research/probe-srm-plugin-metadata.md:71）：net6.0 决定下不需要，升级时才做（票 #12 决策评论）。
- 游戏透过链接读内容：插件经目录联接加载（票 #5）与 `custom-missions-v1` 经文件符号链接被宿主读取（#10 / #19 进游戏第 1/2 轮 `Found 8 files`）已实测证成；其余内容格式（`SfmPoC`、`SFM_CustomStage`、`Cosplay Loader`、`Texture Replacer`）的实机链接读取留给建设地图（`docs/specs/mod-json-v1.md` §5、§10；`docs/specs/launcher-requirements-v1.md` §7）。文件符号链接本身：探针只测了目录符号链接（`mklink /D`，docs/research/probe-junction-behavior.md:18、:19、:27）；原型（#10）在开发者模式下建成单文件符号链接并运行通过（降权且未开开发者模式时按预期失败并提示，见 §8 第 2 条）。
- 其余：FAT32/exFAT 卷上建联接、UNC/网络路径目标的报错原文、联接成环（docs/research/probe-junction-behavior.md:33-35）；非托管 PE / 损坏 DLL 的容错路径（docs/research/probe-srm-plugin-metadata.md:70）；WPF 的 FlaUI 可用性（docs/research/launcher-tech-selection-brief.md:101）。
- JsonSchema.Net 6.0.3 经 Json.More.Net 把 System.Text.Json 抬到 8.0.0（传递依赖）：在 net6.0 上可运行、无漏洞公告，但「换目标框架后这个传递依赖要不要钉 / 降版本」未测（#3 负责人核实，2026-12-08；建设地图提醒见 docs/specs/crosscheck-v1.md §4.4）——升级 SDK 时重新评估。

## 7 重审触发条件

- §3 的四条退出条件，满足任一条就重审本文。重审动作是换目标框架、重跑探针和 #10 的验收，并重新评估 System.Text.Json 8.0.0 这个传递依赖（见 §6 未测）；若因「准备发给社区」触发，还要把发布方式改成自包含单文件。
- §8 第 2 条（特权来源）已定为开发者模式 + 文件符号链接（#3 定案 B1）；若将来改用硬链接：重审「文件符号链接」一行与 §6 的探针结论（硬链接不能跨卷，识别与删除方式也不同）。
- #8 的前提被推翻（skill 改为与启动器共享校验代码）：复核本票的技术栈结论（票 #12 的结案条件）；建设地图 / 实机阶段的测试推翻 §6 引用的探针结论（如 BepInEx 5 变体 DLL 读不出、其余内容格式不接受链接读取）：至少重审「读 DLL 元数据」「目录联接」「文件符号链接」三行。

## 8 尚未定案与已回写的条目

决策评论没有覆盖、本文不预设结论的问题：

- WPF 界面层的自动化测试做到什么程度（FlaUI 未验证，docs/research/launcher-tech-selection-brief.md:101）。**现状**：原型没有界面层，这一条仍然未验证。

已回写（#3 定案 D，按 #10 原型的实际形态；原型不是正式实现，建设地图可以改，改了要回来更新本节）：

1. **JSON Schema 校验在 C# 侧用哪个库 → 已关闭**（#3 定案 B8）：JsonSchema.Net 6.0.3，net6.0 钉此版本，见 §2、§6；第 7 轮对齐核对（110 条用例）达到 **MATCH 79 / MISMATCH 0 / NO_CHECK 31**。备选不采用的理由：NJsonSchema 11.x 以 draft-04 为先、2020-12 不完整；Newtonsoft.Json.Schema 3.x 是 AGPL / 商业授权（docs/research/probe-jsonschema-net.md）。
2. **特权来源 → 已定案**（#3 定案 B1，用户 2026-12-09 答复「1 A / 2 你自己启动」）：甲——单文件条目保持文件符号链接（`mklink` 不带 `/D` 创建），特权来源 = 用户打开一次 Windows 开发者模式（本机已核实：注册表 `AllowDevelopmentWithoutDevLicense = 1`），启动器以普通权限运行；检测不到特权时明确提示、不回退拷贝。硬链接（乙）与混合（丙）被否，理由留在 docs/specs/launcher-requirements-v1.md §4.1 的表里。原型做法（不改系统设置，只在首次部署前实际试建一个临时文件符号链接来检测特权，不具备时提示「以管理员运行或开启开发者模式；不会改用复制」）与定案一致，保留。
3. **命令行入口的形态**：`sfm2-launcher [--home <HOME>] [--game <GAME>] [--game-version <版本>] [--rules <rules.json>] [--schema <v1.schema.json>] <命令> [参数]`——全局选项在前、子命令在后；输出简体中文并带稳定的关键字（`LINK_CREATED`、`LANDING_DUP`、`REJECTED` 等），最后一行固定 `RESULT: OK | BLOCKED | FAIL | TOOL_FAIL`。退出码按正式约定（#3 负责人定案，2026-12-08）已在原型落地：0 = 成功；1 = 有错误（操作被拒绝或失败）；2 = 工具自身失败（`E_TOOL_*`）；3 = 阻断（未执行，不算错误）——与 skill 校验器对齐「2 = 工具自身失败」，阻断单独一码，脚本不必解析文本。原型期共 12 个子命令（`doctor`、`import`、`enable`、`disable`、`uninstall`、`list`、`unmanaged`、`check`、`dllinfo`、`schemadump`、`remove-all`、`restore-pristine`）；#10 与 #19 均已结案关闭，第 7 轮专项验收 14/14 PASS，双侧对齐 110 用例 0 MISMATCH、124 码 0 漏登（见 `docs/specs/launcher-requirements-v1.md` §6 与 `prototypes/launcher/README.md`）。
4. **三层怎么落到工程上**：两个工程——`Sfm2.Launcher.Core`（核心类库：清单、读 DLL 元数据、规则表、依赖与冲突检查、部署、台账、还原；纯逻辑，可单元测试）+ `Sfm2.Launcher.Cli`（薄入口，只做参数解析与输出）；界面工程（WPF）原型没有建，名字未定。两个工程都目标 net6.0；`Sfm2.Launcher.Core` 仅引入一个 NuGet 依赖（`JsonSchema.Net 6.0.3`）。
5. **界面层的自动化测试**：没有做（原型没有界面层），见上。
6. **命令行是否随 v1 发布物分发 → 已定，不分发**（#3 负责人定案，2026-12-08）：命令行只留在仓库供开发与验收；发布物 = 界面程序 + 核心库；推社区时再评估。
