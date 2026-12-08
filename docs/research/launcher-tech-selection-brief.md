# 简报：启动器技术选型（票 #12）——候选基线 .NET 10 LTS

> **入库说明（2026-12-08）**：本简报原写于仓外 `D:\AppPath\sfm2-downloads\briefs\brief-launcher-tech.md`，供票 #12（定：技术选型）决策使用；现拷入仓库作为决策证据。正文除三处标【修订 2026-12-08】的行外原样保留。
> 【修订 2026-12-08】#12 已定目标框架 net6.0（见 docs/adr/0001-launcher-stack.md）；本文里出现的 .NET 10 字样是决策前的候选基线，正文未改。
>
> 文中简称对照：「junction RESULT.md」= docs/research/probe-junction-behavior.md；「srm RESULT.md」= docs/research/probe-srm-plugin-metadata.md；「options.md」= docs/research/launcher-tech-options.md；「prior-art」= docs/research/mod-manager-prior-art.md；「REQ」= docs/specs/launcher-requirements-v1.md；「MOD」= docs/specs/mod-json-v1.md。

日期：2026-12-08。只做调研整理，不做决定。引用格式：仓库 路径:行号；网页 URL。术语沿用 GLOSSARY.md（链接部署、落点、未接管、宿主加载器等）。

## §1 需求对技术栈的硬约束

来源：docs/specs/launcher-requirements-v1.md（下称 REQ）、docs/specs/mod-json-v1.md（下称 MOD）。

1. 建目录联接 + 文件符号链接、识别链接指向、落点占用检测（REQ:29 M4；MOD:80-88）。**已实测（junction RESULT.md）**：非提权（runas /trustlevel:0x20000 降权进程）即可 `mklink /J` 建联接；文件符号链接在非提权且开发者模式未开启时失败（报错原文「你没有足够的权限执行此操作。」）；跨本地卷（C:↔D:）可建联接（fsutil 证实重分析标签 0xa0000003 Mount Point，旧预期「跨卷不支持」被实测推翻），但目标不能是 UNC/网络路径（报「Local volumes are required…」，未查到官方主文档出处）；删除联接五种方式（Directory.Delete 非递归/递归、rmdir、rd /s /q、PowerShell 5.1 Remove-Item -Recurse）都不伤目标内容；带空格/中文路径无碍。识别：.NET 6 的 LinkTarget/ResolveLinkTarget 对联接返回目标全路径，Attributes 含 ReparsePoint 可判别（junction RESULT.md 表格第 3 行【修订 2026-12-08：原文写「§3」，系引用笔误】；官方文档 https://learn.microsoft.com/en-us/dotnet/api/system.io.filesysteminfo.resolvelinktarget?view=net-10.0 ）。
2. 只写 BepInEx/plugins、CustomMissions、CustomMissions2 三个根，绝不覆盖他人文件（REQ:29 M4；MOD:84）。
3. 只读解析插件 DLL 的 BepInPlugin/BepInDependency 特性并与 mod.json 比对（REQ:37 M12；REQ:79；BepInEx 运行时用 Mono.Cecil 读，见 bepinex6-plugin-loading-facts.md §2-3）。
4. 读 UnityFS 文件头：魔数、版本 8、revision 2022.3.62f2、size=文件大小（MOD:74）。
5. 按内置规则表 + 包内声明做依赖/冲突检测，三档 错误/警告/提示（REQ:30 M5；GLOSSARY「规则表」；SemVer Range 语义见 bepinex6-plugin-loading-facts.md §3）。
6. 状态与部署台账为 JSON 文件、无数据库（REQ:38 M13）。
7. 只读 LogOutput.log，高亮 Error/Warning 行（REQ:35 M10；REQ:34 M9）。
8. 存档目录快照与恢复（REQ:36 M11）——少量小文件复制。
9. 启动游戏 exe（不带参数）（REQ:34 M9）。
10. 简体中文桌面界面：列表、卡片、图标、分组、确认对话框（REQ:39 M14；AC1/AC2/AC6/AC7）。
11. 核心文件哈希比对与还原（REQ:32 M7②）——遍历目录、逐文件哈希。
12. 导入时按 JSON Schema 校验（REQ:41 M16；Schema 在 schemas/mod-json/v1.schema.json，draft 2020-12）。

共性结论：全部是「文件系统 + JSON + 进程 + 一个桌面 UI」，不需要网络服务、数据库或 GPU。难点集中：*读 .NET 元数据*（约束 3）是唯一结构性分水岭；junction 各栈都能做。

## §2 本机工具链事实（2026-12-08 只读探测）

- dotnet SDK：仅 6.0.428；**无 .NET 10 SDK（选 .NET 10 时的前提：先装 .NET 10 SDK，winget/VS 安装器均可）**。运行时：NETCore / AspNetCore / WindowsDesktop 均有 6.0.36、8.0.21、10.0.11。
- **.NET 8 支持已于 2026-11-10 结束**（官方支持策略 https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core ；Ubuntu 版本表：.NET 8 EOL 2026-11-10、.NET 10 LTS EOL 2028-11-14，https://ubuntu.com/developers/docs/reference/availability/dotnet/ ）→ 今天（2026-12-08）新项目应以 .NET 10（LTS）为目标；本节以下及 §3–§6 均按 .NET 10 表述。
- Visual Studio 2022 Community 17.14.45 已装（vswhere 确认，含 MSBuild）。【修订 2026-12-08】原文写「装 .NET 10 SDK 或用 VS 构建均可行」，查微软官方说明后更正：VS 2022（17.14）配套的是 .NET 9 SDK，.NET SDK 不会加载进低于其最低版本的 Visual Studio（.NET 10 SDK 对应 VS 2026 18.x；出处 https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs）→ 启动器一律用 `dotnet` 命令行构建，VS 2022 打不开 net10.0 工程的设计器。
- Python 3.12.10（py 主解释器）；另有 uv 托管的 3.11.15。
- Node v24.18.0 / npm 11.16.0；cargo / rustc 1.100.1。
- WebView2 运行时已装，pv = 150.0.4078.65（注册表查询）。
- Windows 10 专业版 64 位；C: 剩 57.3 GB，D: 剩 227.6 GB。
- 结论：所有候选的语言工具链本机都已具备（.NET 10 仅缺 SDK，装 SDK 是前提）。

## §3 候选对比（.NET 10 基线）

通用事实（各列相同）：junction 均免特权可行；symlink 均需特权（launcher-tech-options.md:14-23）；bundle 头是明文魔数（MOD:74），任何语言读前 64 字节即可。

| 轴 | ① WPF (.NET 10) | ② Avalonia 11 | ③ WinForms | ④ PySide6 | ⑤ Tkinter | ⑥ Tauri 2 | ⑦ Electron | ⑧ Go+Wails |
|---|---|---|---|---|---|---|---|---|
| ① junction/symlink | **已实测可行**：mklink /J 非提权可建、跨本地卷可建、删除不伤目标、LinkTarget/ResolveLinkTarget 识别正常（junction RESULT.md）；建联接无 BCL API【未查到官方 API】→ mklink /J 或 P/Invoke | 同左 | 同左 | os.symlink + _winapi.CreateJunction【推断】 | 同左【推断】 | symlink_dir + junction crate，最顺（options.md:22） | fs.symlink；junction 需包或 mklink /J | os.Symlink + x/sys；CreateJunction 需自写【推断】 |
| ② 读 .NET 特性 | **已实测可行**：纯 System.Reflection.Metadata（net6.0 自带、零 PackageReference、不调 Assembly.Load）读出 9/9 样本 DLL 的 BepInPlugin/BepInDependency（GUID/Name/Version/依赖+Flags），与字节扫描交叉验证一致；两条路径都可行（ICustomAttributeTypeProvider+DecodeValue 约 20 行，或手工读 blob 约 120 行）；样本均为 BepInEx 6 插件，BepInEx 5 的 BIPInPlugin 变体未测（srm RESULT.md） | 同左 | 同左 | pythonnet 或 dnfile 库【推断】 | 更弱 | Rust 侧小众 crate 或 sidecar【推断】 | 无成熟解析器【推断】 | 无成熟解析器【推断】 |
| ③ bundle 头 | 可 | 可 | 可 | 可 | 可 | 可 | 可 | 可 |
| ④ 单文件自包含 | 可，60–150 MB 量级（options.md:24，待实测）；机器已有 .NET 10 运行时→框架依赖发布可 <10 MB；杀软误报无独立证据【未查到】 | ≈WPF | 同左，最小 | PyInstaller 数十至 100+ MB、启动慢（options.md:24） | 需装 Python 或打包 30+ MB | 约 2.5–10 MB + 系统 WebView2（options.md:24；本机已装） | 80–150 MB（options.md:24） | ≈Tauri 量级【推断，未实测】 |
| ⑤ 中文桌面 UI | 原生中文/输入法成熟 | 成熟（Skia 自绘） | 成熟但控件旧 | Qt 成熟 | 中文字体/HiDPI 需手调，观感差【推断】 | Web 前端，最灵活 | 同左 | Web 前端（WebView2） |
| ⑥ 无界面自动化测试 | 业务层可纯类库测试；UI 靠 FlaUI（第三方，options.md:27） | **官方 Headless 测试**（options.md:27） | 同 WPF | 业务层 pytest；UI pytest-qt | 弱 | Rust 单测 + 前端任意栈 | Playwright 官方 | Go test + 前端栈 |
| ⑦ JSON Schema 校验 | BCL 无；NuGet JsonSchema.Net / NJsonSchema 成熟【推断】 | 同左 | 同左 | **官方 jsonschema 库支持 draft 2020-12**（https://pypi.org/project/jsonschema/） | 同一第三方库 | 前端 ajv + Rust jsonschema crate | ajv 成熟 | santhosh-tekuri/jsonschema【推断】 |
| ⑧ 代理编码可靠度 | 强类型+编译期错误、语料多、增量构建快【推断】 | 同左但语料较少、API 变动快（间接证据，options.md:28） | 同 WPF，技术过时 | 动态类型错误晚暴露；Qt 信号槽有坑 | 语料多但无正经桌面工具先例 | 前端侧代理经验最丰富；Rust 借用检查常卡代理【推断】 | 同 Tauri 前端侧 | Go 简单、语料中等【推断】 |
| ⑨ 许可证 | MIT | MIT（XPF 商业另售，options.md:30） | MIT | LGPLv3，动态链接义务（options.md:30、§4） | PSF | MIT/Apache-2.0（tauri.app/blog/tauri-20/） | MIT | MIT（Wails v2，https://wails.io） |
| ⑩ 同类先例 | KKManager = .NET/WPF（prior-art §2.6）；tcli = dotnet tool | 少见 | 少见 | 少见 | 无 | 新项目增长快（options.md:29） | r2modman = Electron（prior-art §2.3） | 少见 |

### 关键风险

- **WPF**：junction 与 M12 均已实测可行（junction/srm RESULT.md，见 §1、§3 表）；BCL 建联接仍无官方 API【未查到官方 API；dotnet/runtime#69030 仅旁证】，用 mklink /J 或 P/Invoke；剩余风险：探针在 net6.0 验证，.NET 10 上需重新编译确认（srm RESULT.md 未测清单）。
- **Avalonia**：当前稳定版 11.3.x（GitHub 发布讨论 11.3.12，https://github.com/AvaloniaUI/Avalonia/discussions/20673 ）；官方 Headless 测试路径截至 11.3 系列仍在（options.md:27，未重新一手核实）；是否官方声明以 .NET 10 为目标——未查到一手来源（库 multi-target，运行于 .NET 10 属常规情形【推断】）。代理语料比 WPF 少、坑更多——间接证据、低置信度（options.md:28）。
- **WinForms**：数据绑定/布局/观感最弱，代理改 UI 效率最低【推断】。
- **PySide6**：若 #8 定 Python 可共享校验逻辑；LGPLv3 + PyInstaller 单文件合规未解（options.md:49）；DLL 元数据解析是硬缺口。
- **Tkinter**：满足不了 M14 的卡片/图标/分组要求【推断】。
- **Tauri 2**：体积最小 + 官方 updater；但读 C# DLL 需 sidecar（多打一个自包含 exe）或小众 Rust 库；Rust 对代理调试成本高【推断】。
- **Electron**：一切可行但 80–150 MB；Node 无 .NET 元数据解析器。
- **Go+Wails**：生态最年轻；junction 与 .NET 元数据均需自写/自找库；Wails v2→v3 变动大【推断】。

## §4 分水岭问题（候选间答案真正不同）

1. **M12 读 DLL 特性：C# 原生还是 sidecar？** C# 栈原生可读**已实测验证**（srm RESULT.md）；非 C# 栈（sidecar 或第三方解析器）仍属未验证。若选 C# 栈此项消失；若选其他栈，sidecar 是待原型验证的路径。
2. **终端用户能否被要求装运行时？** 自用 → 框架依赖发布（本机已有 .NET 10 运行时 10.0.11，§2）几 MB 即可，WPF 无负担；推社区网盘直发 → self-contained 60–150 MB 或 Tauri 类 3–10 MB。
3. **与 skill（#8）共享代码重要吗？** 重要且 #8 定 Python → PySide6 直接复用校验器；否则退化为「共享 Schema + 各自实现」（工作假设本就如此），此轴归零。
4. **代理写 UI 的可靠度优先级多高？** 高 → 强类型+编译检查优于动态类型，Rust 最贵，Web 前端代理经验最丰富【推断，间接证据】。
5. **体积与杀软误报敏感吗？** v1 无在线更新（REQ W2），更新不重要；体积/误报/签名均缺一手实测（options.md §3）→ 只能按量级排序。
6. **需要现代控件吗（AC1 列表/卡片/图标/分组）？** 需要 → 排除 WinForms/Tkinter；WPF/Avalonia/Web 都满足。

## §5 需要用户拍板的问题（≤8 条）

1. **接受「sidecar C# 工具」混合架构吗？**【推荐接受】理由：把唯一硬约束变成几十行的独立 exe，解锁所有轻量 UI 栈；代价：多一个构建产物、JSON 约定。
2. **分发目标：只自用，还是推社区？**【推荐先自用】理由：决定体积与签名要求；代价：推社区时可能要重新打包。
3. **接受终端机器装 .NET 10 Desktop Runtime 吗？**【推荐接受，先框架依赖发布】理由：本机已有（§2），发布物 <10 MB；代价：换机器多装一个官方运行时。
4. **要为「代理写 UI 顺手」选 Web 前端（Tauri/Electron/Wails）吗？**【推荐不为此单独选型】理由：本启动器是中等复杂度列表工具，WPF/Avalonia 够用；代价：放弃前端生态。
5. **读 DLL 元数据用 Mono.Cecil 还是 System.Reflection.Metadata？**【推荐 SRM】理由：BCL 自带、零依赖、只读元数据不加载程序集（正是 M12 要求）；代价：按 BepInEx Attributes.cs 逐条对齐特性读取。
6. **PySide6 因 #8 可能同语言而加分吗？**【推荐只作备选理由】理由：工作假设是共享 Schema 各自实现，语言统一收益有限；代价：LGPL+打包合规、DLL 解析缺口。
7. ~~junction 的 .NET P/Invoke 先做原型？~~ **已实测，无需拍板**：junction 非提权可建/可删/可识别（junction RESULT.md），#10 原型期直接用，无需预检。
8. **要不要写 ADR？**【推荐写一份短 ADR】理由：选型难逆转 + 有真实权衡（sidecar 与否、自用与社区分发），满足 ADR 条件；代价：一份文档。

**总推荐**：主选 **C# .NET 10 + WPF**（前提：先装 .NET 10 SDK，见 §2）——M12 被 SRM 一等支持直接满足（options.md:16）；本机已有 .NET 10 运行时与 VS 2022（§2，缺的只是 SDK）；junction 与 M12 均已实测可行（junction/srm RESULT.md）；强类型利于 AI 代理调试；KKManager 证明此类工具 .NET 可行（prior-art §2.6）。备选 **Avalonia 11**——同享 C# 栈优势 + 官方 Headless 测试（options.md:27），代价是代理语料较少（低置信度）。若用户拒绝 sidecar 且拒绝装运行时，降级为 **Tauri 2 + sidecar**。

若主选 C#（WPF/Avalonia）落定，则 §5 的问题 1（sidecar）、4（Web 前端）、5（Cecil vs SRM，定 SRM）、6（PySide6 同语言加分）、7（junction 原型，已实测）都不再需要拍板——真正剩下的只有：问题 2（分发目标：自用 vs 社区）、3（装 .NET 10 运行时）、8（写不写 ADR）。

## §6 缺口

**已实测（2026-12-08，见探针笔记）**：junction 非提权可建/跨本地卷可建/五种删除方式不伤目标/LinkTarget 识别正常（junction RESULT.md）；SRM 读 BepInPlugin/BepInDependency 9/9 成功、零依赖（srm RESULT.md）。

**仍未测**：
- 探针在 .NET 10 上重新编译验证（本机仅 SDK 6.0.428；装 .NET 10 SDK 是前提项）。
- BepInEx 5 的 BIPInPlugin 变体 DLL（srm RESULT.md 未测清单）。
- self-contained 发布实际体积、杀软误报证据、是否需要代码签名（无一手数据）。
- UNC/网络路径目标建联接的官方出处与实测（本机无可测网络共享）。
- WPF 无官方 UI 测试路径下 FlaUI 的可用性；Avalonia Headless 本机 CI 可用性（options.md:46）。
- VS 2022（17.x）加载 .NET 10 SDK：已查到官方说明——不支持（最低 VS 2026 18.0，出处见 §2 的修订行）；改用 `dotnet` CLI 构建，不受影响。【修订 2026-12-08】

## 来源

仓库：docs/specs/launcher-requirements-v1.md:26-41（M1–M16）、:71-72、:97、:105-113、:123-133（AC）、:137（对 #12 的输入）；docs/specs/mod-json-v1.md:30（BOM/64KB）、:59-72（对照表）、:74（bundle 头）、:80-88（部署规则）、:90-104（校验规则）；docs/research/launcher-tech-options.md:14-16（junction/SRM）、:22-30（对比表及所引 URL）、§3（待实测）、§4（未答）；docs/research/mod-manager-prior-art.md §2.3/§2.6（r2modman/KKManager/tcli）；docs/research/bepinex6-plugin-loading-facts.md §2-6；GLOSSARY.md（规则表、部署台账词条）；schemas/mod-json/v1.schema.json（draft 2020-12）。
本机：§2 全部为 2026-12-08 只读命令输出（dotnet/py/node/cargo/vswhere/注册表/磁盘/系统版本）。
网页：dotnet/runtime#69030 https://github.com/dotnet/runtime/issues/69030 ；PyPI jsonschema https://pypi.org/project/jsonschema/ ；Wails https://wails.io ；Tauri 2.0 公告 https://tauri.app/blog/tauri-20/ ；BepInEx MetadataHelper https://docs.bepinex.dev/v6.0.0-pre.1/api/BepInEx.MetadataHelper.html 。