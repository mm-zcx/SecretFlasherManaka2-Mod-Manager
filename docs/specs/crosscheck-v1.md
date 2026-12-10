# 规格交叉校对清单 v1（票 #3）

- **版本**：v1.0（票 #3 最终收口版）。
- **状态**：已收口。原「待回填」的 #10 / #19 原型期事项均已结案回写（#10、#19 已结案关闭）；仍需实机验证或留待下一阶段的条目留在 §3 交接「建设地图」。
- **最后核对**：2026-12-10（2026-12-08 按 L1–L22 回写见 §3.1；2026-12-09 回写 B1 用户定案；2026-12-10 最终对齐提交 `492ccb2`、`3f0c88c`、`2a4568d`、`4d6567d` 并回写 L23–L26 与第 7 轮 / 阶段 1d 收口，见 §3.2、§5）。
- **依据的决策票号**：#1（规格地图：D1–D17、Decisions so far、Not yet specified、Out of scope）、#3（本票：输入清单、负责人定案建议、B8 定案、提前开工说明、L1–L26）、#20 #11 #16 #14 #21 #22 #18 #8 #6 #12（决策票）、#10 #19（原型票，均已结案关闭；只取已核实事实与收口提交）。
- **校对对象**：docs/specs/mod-json-v1.md、docs/specs/launcher-requirements-v1.md、docs/specs/skill-toolchain-v1.md、docs/adr/0001-launcher-stack.md；用词以 GLOSSARY.md 为准（GLOSSARY-MAP.md 是索引）。
- **行号**：都是 2026-12-08 本次汇编**之后**的行号（`文件:行`）；文件再改动后行号会漂，按「问题」列的关键词 grep 即可。

## 1 怎么读

- 一行一个问题：问题是什么、在哪、怎么处理、依据哪张票。
- 类别：**字段**（mod.json 字段名 / 取值 / 上限）、**边界**（谁负责什么、三档用词、硬约束）、**术语**（GLOSSARY）、**引用**（票号 / 路径 / 行号 / 章节号）、**过期内容**、**互相矛盾**、**研究笔记出入**（不改笔记，交负责人）、**定案落实**（#3 定案建议 A / B / C / D 的落笔）、**已知事实**（本次核实后写进文档的）、**占位**（写成占位、待回填）。
- 「处理」列的状态：已处理 / 待回填 / 交负责人 / 交用户。

## 2 校对清单

### 2.1 #3 定案建议 A（mod 规范）

| 编号 | 类别 | 问题 | 涉及文件:行 | 处理 | 依据 |
| --- | --- | --- | --- | --- | --- |
| A-01 | 字段 | `name` 长度三处写法不一：Schema 硬上限 500、规范写 1–64、用例 `name-too-long` 按规范报错 | docs/specs/mod-json-v1.md:41、:137 | 已处理：§3 改「建议 ≤ 64 字，硬上限 500 字」，超过 64 给警告、超过 500 给错误 | #3 定案 A1 |
| A-02 | 字段 | `authors` 等数组重复项：§6.3 写「数组里有重复项」，字段表只对 tags / languages 写不重复，Schema 只有 tags / languages / gameVersions 有 uniqueItems | docs/specs/mod-json-v1.md:59、:127 | 已处理（规范）：四个字符串数组不重复、四个对象数组按 guid / path 去重 = 错误。**已处理（2026-12-08 定案 L2）**：Schema 给 `authors` 加 `uniqueItems` 由 skill 原型同一轮改（Schema + 校验器副本 + 用例），随 #19 的提交入库——**已落地**：#19 阶段 1d 已改 `schemas/mod-json/v1.schema.json` 与校验器副本，见 §3.1 | #3 定案 A2；#19 交叉核对真分歧 2 |
| A-03 | 边界 | `content[].path` 在 `plugins/` 下且不是 more-actions：规范 §3 不允许、Schema 正则会拒，启动器原型只警告后导入 | docs/specs/mod-json-v1.md:127；docs/specs/launcher-requirements-v1.md:90 | 已处理：规范不变并写明「启动器正式实现按错误处理」 | #3 定案 A3；#19 交叉核对真分歧 1 |
| A-04 | 字段 | more-actions 的 `content[].path` 写法：§4 文字与 Schema 正则不一致 | docs/specs/mod-json-v1.md:74 | 已处理：以 Schema 正则为准，文字改 `plugins/<目录>/Actions/<动作包名>` | #3 定案 A4 |
| A-05 | 边界 | 文件层检查（文件类型、bundle 头、icon、内容 JSON 可解析）规范没写是错误还是警告；「§4 清单」里没有一份文件类型白名单 | docs/specs/mod-json-v1.md:80、:82–96、:132 | 已处理：错误 / 警告各一组写进 §6；白名单按 §4 表「包里应有的东西」归纳成表。**已处理（2026-12-08 定案 L1）**：白名单以校验器现行清单为准写进 §4（来源 `.agents/skills/sfm2-mod-kit/scripts/packutil.py:24–104`，只读）；`.bytes` 去掉 = 出现即错误；包根另允许 CREDITS / LICENSE 文本；任务 v2 资源子目录、音频格式：在清单内即可，清单外 = 错误。附带发现：`packutil.py` 的 `PLUGIN_DIR_EXTS` 里 toml 写成无点的 `toml`，规范按 `.toml` 写，校验器同步时一并修（交 #19）——**已落地**：#19 阶段 1d 去掉 `.bytes`、修正 `.toml` 笔误，新增用例 `filetype-bytes-not-allowed`、`ok-plugin-toml`，见 §3.1。**按 L13 / L14 更新**：bundle 头分两档——签名不是 `UnityFS` 或 size 字段 ≠ 文件大小 = 错误，格式版本 ≠ 8 或修订号不在已知列表 = 警告 `W_BUNDLE_HEADER_MISMATCH`；`plugins/` 白名单加 `.pdb` | #3 定案 A5、L13、L14；#19 BUILD-RESULT 疑问 |
| A-06 | 字段 | §7 写「声明了内容格式 = 自动硬依赖宿主，不必再写 depends」，而 skill 的任务规则要求显式写（不写出 `W_DEP_HOST_NOT_DECLARED`） | docs/specs/mod-json-v1.md:139、:153 | 已处理：§7 写明显式写只是建议；§6 警告 3 保持 | #3 定案 A6 |
| A-07 | 字段 | `plugins[].path` 指向目录里有多个 DLL、或目录里有未声明的 DLL，规范未写 | docs/specs/mod-json-v1.md:140 | 已处理：写进 §6 警告 4（任一 DLL 与声明一致即通过） | #3 定案 A7 |
| A-08 | 字段 | 任务包之间无法用 `conflicts` 声明冲突（只认插件 GUID） | docs/specs/mod-json-v1.md:154、:192；docs/specs/launcher-requirements-v1.md:196 | 已处理：写明 v1 不扩展，靠落点重复、`stageType` 跨包去重、内置规则表；是否扩展列入尚未定案 | #3 定案 A8；#10 原型疑问 2 |
| A-09 | 占位 | MoreActions 的扫描根若是「自身程序集目录的父级」，现行「包内 plugins/ → 一条目录联接」看不到别的包的 Actions | `docs/specs/mod-json-v1.md` §4 / §5 / §10；`docs/specs/launcher-requirements-v1.md` §4.4 / §7 | **已闭环（2026-12-10，L23 / L26）**：反编译确认（`492ccb2`）MoreActions 1.7.1 只扫 `<MoreActions 插件目录>/Actions/`，旧扫描根推断推翻；§5 废除「按顶层目录逐个联接」占位，改为仅 `plugins[]` 非空时建 `BepInEx/plugins/<id>` 联接，独立动作包 v1 不自动部署并给 `W_CONTENT_MANUAL_INSTALL` | #3 定案 A9、L23、L26；`492ccb2`、`2a4568d` |

### 2.2 #3 定案建议 B（启动器）

| 编号 | 类别 | 问题 | 涉及文件:行 | 处理 | 依据 |
| --- | --- | --- | --- | --- | --- |
| B-01 | 占位 | 文件符号链接的特权来源没定；降权且未开开发者模式时单文件内容条目（任务包）装不上 | docs/specs/launcher-requirements-v1.md:77–85；docs/adr/0001-launcher-stack.md §8 第 2 条；docs/specs/mod-json-v1.md:108 | **已定案（用户 2026-12-09，#3 B1 = 甲）**：单文件条目保持文件符号链接（`mklink` 不带 `/D`），特权来源 = 用户打开一次 Windows 开发者模式（本机已核实注册表 `AllowDevelopmentWithoutDevLicense = 1`），启动器普通权限运行；检测不到特权时明确提示、不回退拷贝。乙（硬链接）、丙（混合）被否，理由留在 launcher §4.1 的表里 | #3 定案 B1、L12；#12；#10 原型问题 6 |
| B-02 | 边界 | 非受管内容之间的已知冲突（真实副本里 Custom Missions 1.x 与 v2 同时手装）每次操作都重复出警告 | docs/specs/launcher-requirements-v1.md:34、:114 | 已处理：降到提示级，只在「未接管」分组与环境体检里列；非受管 × 受管的冲突仍是警告（#16 规则 11） | #3 定案 B2；#10 原型问题 5 |
| B-03 | 边界 | S1「清理旧项目残留」的识别范围：#6 写三类（指向旧项目目录的联接、旧框架的 DLL、旧项目配置文件），#3 定案 B3 写三类（旧联接 4 个、旧格式 mod.json、旧项目的 mod 库目录），两份清单不完全重合 | docs/specs/launcher-requirements-v1.md:50、:132–144；GLOSSARY.md:83 | 已处理：合并成五类封闭清单。**已处理（2026-12-08 定案 L3）**：范围确认，加三条限制（mod 库目录只报告不删；旧格式 mod.json 只是识别依据；配置文件只随所属插件一起删）+ 删 ManakaFramework 前列出依赖它的插件 | #6 S1；#3 定案 B3；docs/research/manaka-mod-station-inventory.md:65–68 |
| B-04 | 边界 | M5 没说清被阻断的 mod 留不留在启用集合、依赖满足后要不要再点一次 | docs/specs/launcher-requirements-v1.md:111、:162；GLOSSARY.md:232 | 已处理：启用 = 意图、部署 = 结果；「无法生效」的 mod 留在启用集合，依赖满足后的下一次检查自动部署并提示；AC4 补「自动完成部署」；GLOSSARY 新增词条 | #3 定案 B4；#10 原型疑问 7 |
| B-05 | 边界 | 导入 = 拷贝入库，体积翻倍，要不要「原地导入」 | docs/specs/launcher-requirements-v1.md:93 | 已处理：写明 v1 保持拷贝入库，不做原地导入 | #3 定案 B5；#10 原型疑问 10 |
| B-06 | 边界 | 还原纯原版「只删不补」：基线里缺的、被改过的文件怎么处理 | docs/specs/launcher-requirements-v1.md:128、:195 | 已处理：写明只报告不修复（负责人确认，2026-12-08 定案 L5）；「从基线拷回」留在尚未定案（v2） | #3 定案 B6；#10 原型疑问 6 |
| B-07 | 边界 | 两份校验器各查什么没有总说明：启动器原型不查任务 v1 的内容规则，skill 校验器不查文件类型白名单 | docs/specs/launcher-requirements-v1.md:96；docs/specs/mod-json-v1.md:115–121；docs/specs/skill-toolchain-v1.md:86；GLOSSARY.md:262 | 已处理：三处写同一分工——启动器只查清单层 + 文件层，内容内部规则只由 skill 查；能写成 Schema 的以后整理到 `schemas/content/`（v2）。**第 7 轮终态（`2a4568d`、`4d6567d`，skill `0.2.7` / 110 用例）**：valid 42/42 导入成功；invalid 68 条里 48 条被拒且错误码集合恰好相等，另 20 条导入成功——全是任务 v1 的字段级规则用例，按分工由 skill 查、启动器 M16 不查 | #3 定案 B7、L16；#19 交叉核对「启动器未查 26」 |
| B-08 | 边界 | C# 侧 JSON Schema 库未定；两边在 BOM、非 UTF-8、重复键三条用例上判定不同 | docs/specs/launcher-requirements-v1.md:44、:90；docs/adr/0001-launcher-stack.md:40、:101、:126；docs/specs/mod-json-v1.md:117、:120 | 已处理：JsonSchema.Net 6.0.3（net6.0 钉此版本）；启动器调库前自己做严格 UTF-8 解码、拒绝 BOM、拒绝重复键；Schema 之外每个实现各写一份手写规则（约 42 条），用例集共用。**第 7 轮终态（`2a4568d`、`4d6567d`）**：110 条用例 **MATCH 79 / MISMATCH 0 / NO_CHECK 31 / 0 条 `notWarnings` 违规**（19 条带「不发」断言），`acceptance-r7.ps1` **14/14 PASS**（含 `GameScanner` 不吞占坑目录非受管插件），**77 启动器码 vs 124 登记码，0 漏登 / 0 级别冲突 / 0 发出方冲突**（第六轮 107 用例曾达 MATCH 76 / MISMATCH 0 / NO_CHECK 31、acceptance 31/31）；BepInEx 常量以 HardDependency = 1、SoftDependency = 2 为准（见 N-05）；if/then 输出按 Python 语义过滤（L17，见 §4.4） | #3 B8 定案、L17、L25、L26；docs/research/probe-jsonschema-net.md |
| B-09 | 已知事实 | 存档落点与「换副本不等于换存档」没写进 M11 | docs/specs/launcher-requirements-v1.md:39 | 已处理：M11 写明落点 `%USERPROFILE%\AppData\LocalLow\SheableSoft\SecretFlasherManaka\SaveData\`（0.sd、s.sd；旁边 SaveDataBackup\）、位置由 `app.info` 的公司名 / 产品名决定、任何副本共用同一份存档 | #3 定案 B9；#10 评论 2；本次只读核实 |
| B-10 | 占位 | 定案建议「exe 文件版本 → changelog.txt 首个版本 → 都取不到就跳过」在真实副本上两个来源都读不到游戏版本（读到的是 Unity 引擎版本与 BepInEx 的变更日志） | docs/specs/launcher-requirements-v1.md:146–158；docs/specs/mod-json-v1.md:138；GLOSSARY.md:238 | **已处理（2026-12-08 定案 L4）**：§4.8 改为「设置里手填一次，默认留空；留空 = 跳过警告并显示提示」，附核实记录（实际值见 §5）与理由；读目录名、解析 data.unity3d 记为已否 | #3 定案 B10；本次只读核实 |
| B-11 | 定案落实 | 参考实现的位置与形态没有在需求规格里说明 | docs/specs/launcher-requirements-v1.md:176 | 已处理：§6 写明参考实现保留在 `prototypes/launcher/`（Sfm2.Launcher.Core + Sfm2.Launcher.Cli，命令行入口） | #3 定案 B11；prototypes/launcher/README.md |

### 2.3 #3 定案建议 C（skill）

| 编号 | 类别 | 问题 | 涉及文件:行 | 处理 | 依据 |
| --- | --- | --- | --- | --- | --- |
| C-01 | 定案落实 | 校验器退出码只有 0 / 1，工具自身失败（参数、jsonschema、报告目录落在包内）没有区分 | docs/specs/skill-toolchain-v1.md:89；GLOSSARY.md:282 | 已处理：补退出码 2 = 工具自身失败，与「包不合格」分开。**终态（L20、L21）**：`E_TOOL_` 前缀 = 工具自损 = 退出码 2，不进校验结论；skill 的 argparse 用法错没有码、退出码 2；启动器的用法错 = `E_TOOL_ARGS`；外部输入不存在或无效 = `E_TOOL_ENV`（两边各一码，不拆） | #3 定案 C1；SKILL.md:65 |
| C-02 | 过期内容 | 「用例集从现有 7 个边界用例起步」已过期（实际从零建、终态 110 条：valid 42 / invalid 68，19 条带「不发」断言，校验器 0.2.7 终值；登记表 102 行 124 码；另有 6 条工具自损 CLI 自测与 `judge_log.py` 6 条离线合成日志自测 PASS） | `docs/specs/skill-toolchain-v1.md` §5；`GLOSSARY.md`「用例集」 | 已处理：改为「从零建，条数以 `schemas/mod-json/cases/README.md` 为准；改规则前先加用例」，并同步 110 条 / 124 码 / `0.2.7` 终态 | #3 定案 C2、L25、L26；`4d6567d` |
| C-03 | 定案落实 | 用例集的警告期望落后于校验器 0.2.0 | docs/specs/skill-toolchain-v1.md:172–186；schemas/mod-json/cases/README.md:17–18 | 已处理：§11 记录现状——期望已回填（88 / 101 条改动）；已按 L9 定案保持「必须包含」+ `expect.notWarnings`/`expect.notNeedsInGame`（19 条），是否升级成「恰好相等」交建设地图 | #3 定案 C3、L9；BUILD-RESULT §9 |
| C-04 | 定案落实 | 「以 DLL 为准」规则需要真实编译的最小 DLL 夹具（假 DLL 读不出元数据，8 条用例不可比） | docs/specs/skill-toolchain-v1.md:168；schemas/mod-json/cases/README.md:19、:141 | 已处理：§10 记录夹具现状（`schemas/mod-json/cases/_fixtures/`：README、build.ps1、src）；夹具由 skill 原型一轮入库。**补充（#19 阶段 1f）**：第三个真实夹具 `depends-soft.dll`（`[BepInDependency("com.example.hello", DependencyFlags.SoftDependency)]`；BepInEx.Core 6.0.0-be.793 的构造函数带 flags 就带不了最低版本）4608 字节，SHA-256 d16c74a0…c0823；`_fixtures/build.ps1` 修两处（PowerShell 5.1 的 `Join-Path` 只收两个参数；other 构建缺 `-p:AssemblyName`）；带硬依赖的夹具：第四轮起验收 4a 改用自建夹具 `harddep-nodep`（见 B-08）；用例集「按实现分期望」的格式（`expectByImpl`）仍没做（见 §4.4） | #3 定案 C4；#19 |
| C-05 | 占位 | 「每种内容类型的关键行表」只有 Custom Missions 1.x 的 3 条成功行见过真实日志 | `docs/specs/skill-toolchain-v1.md` §7、§10、§11 | **已回写（2026-12-10，部分已验证 + 实机样本移交建设地图）**：`log-lines.json` 共 35 条模式——11 条 `verified`（BepInEx 2 条；Custom Missions 1.x 3 条含进游戏第 1/2 轮 Run 2 `Found 8 files` 证成；v2 2 条；MoreActions / Bicycle 4 条反编译比对确认），其余 24 条 `unverified`（含反编译确认但未见真实含包样本的 `ACTION_BUNDLE_CLIP_READY` / `ACTION_PACK_REJECTED` / `ACTION_BUNDLE_IMPORT_FAILED`）移交建设地图实机收集；`judge_log.py` 完成 6 条离线合成日志自测 PASS | #3 定案 C5；#19；`492ccb2`、`4d6567d` |
| C-06 | 定案落实 | 示例包的坐标是占位值，README 没说明 | examples/mission-pack/README.md:24 | 已处理：加一句「示例里的坐标是占位值，校验器会出占位坐标警告（`W_COORD_PLACEHOLDER`）」 | #3 定案 C6 |

### 2.4 #3 定案建议 D（ADR）

| 编号 | 类别 | 问题 | 涉及文件:行 | 处理 | 依据 |
| --- | --- | --- | --- | --- | --- |
| D-01 | 定案落实 | ADR §8 第 1 条「C# 侧 JSON Schema 库」仍列为未定案 | docs/adr/0001-launcher-stack.md:40、:101、:126 | 已处理：§2 加一行、§6 加已实测、§8 改为「已关闭」并记备选不采用的理由 | #3 定案 D、B8 |
| D-02 | 定案落实 | §8 第 3 条「命令行入口的形态」未写 | docs/adr/0001-launcher-stack.md:128 | 已处理：按原型写回（全局选项在前、子命令在后、简体中文 + 稳定关键字、RESULT 行、退出码 0 / 1 / 2 / 3，现 12 个子命令含 `schemadump`；「是否随 v1 发布物分发」已由 L8 定为不分发） | #3 定案 D、L7、L8；`prototypes/launcher/README.md` |
| D-03 | 定案落实 | §8 第 4 条「三层怎么落到工程」未写 | docs/adr/0001-launcher-stack.md:129 | 已处理：两个工程（Sfm2.Launcher.Core + Sfm2.Launcher.Cli），界面工程原型未建 | #3 定案 D；prototypes/launcher/README.md |
| D-04 | 定案落实 | §8 第 5 条「WPF 界面层自动化测试」未写 | docs/adr/0001-launcher-stack.md:122、:130 | 已处理：写明原型没有界面层、自动化测试没做，仍未验证 | #3 定案 D |

### 2.5 术语、字段、边界、引用、过期内容、矛盾

| 编号 | 类别 | 问题 | 涉及文件:行 | 处理 | 依据 |
| --- | --- | --- | --- | --- | --- |
| T-01 | 术语 | GLOSSARY「启动器」词条写「启停、排序、依赖/冲突检测」，GLOSSARY-MAP 写「依赖/冲突/排序检测」，与 #16「不做排序界面」矛盾（沿用自地图 D5） | GLOSSARY.md:176–179；GLOSSARY-MAP.md:15 | 已处理：去掉「排序」，边界写「不提供排序——加载顺序由 BepInEx 按插件自己声明的依赖决定」 | #16；地图 Out of scope |
| T-02 | 术语 | 文档里反复用「启用 / 部署」「检查结果三档」「校验分层」「本机游戏版本」但 GLOSSARY 没有词条 | GLOSSARY.md:232、:238、:256、:262；docs/specs/launcher-requirements-v1.md:19 | 已处理：按 GLOSSARY-FORMAT 新增四个词条（定义 / Avoid / 边界 / 场景），启动器规格 §2 的术语清单同步 | GLOSSARY-FORMAT.md；#3 B4、B7、#16 |
| T-03 | 术语 | 「非受管内容」「未接管」边界没写 B2 的提示级 | GLOSSARY.md:68–71、:75 | 已处理：边界补「彼此之间的已知冲突只到提示级，只在未接管分组与环境体检里列出」 | #3 B2 |
| T-04 | 术语 | 「清理旧项目残留」边界只举例，不是封闭清单 | GLOSSARY.md:80–83 | 已处理：边界改为封闭清单（见 B-03） | #3 B3 |
| T-05 | 术语 | 「校验器（skill 一侧）」写「退出码 0 或 1」；「用例集」写「从现有 7 个边界用例起步」 | GLOSSARY.md:282、:336 | 已处理：随 C-01、C-02 改 | #3 C1、C2 |
| T-06 | 术语 | GLOSSARY 头部仍写「服务于四份待产出的规格」 | GLOSSARY.md:5 | 已处理：改为「四份规格（已汇编）」 | #3 |
| X-01 | 互相矛盾 | skill 规格 §1 说「产物只落在本地 mod 库」，§7 第 3 步说「产物写输出目录、由用户在启动器里导入」 | docs/specs/skill-toolchain-v1.md:13、:69 | 已处理：§1 改为「只落在用户本地的输出目录，由用户在启动器里导入 mod 库；不上传、不分发」 | #8 第 3 步；GLOSSARY「输出目录」 |
| X-02 | 互相矛盾 | M6「只警告」与 B2「非受管之间只到提示级」 | docs/specs/launcher-requirements-v1.md:34、:114 | 已处理：M6 改「最多到警告」 | #3 B2 |
| X-03 | 互相矛盾 | ADR §8 第 1 条未定 vs #3 B8 已定 | docs/adr/0001-launcher-stack.md:126 | 已处理（同 D-01） | #3 B8 |
| X-04 | 互相矛盾 | 地图 D5「排序」「不做版本检测」与 #16（无排序界面）、#20（gameVersions 警告）字面不一致 | 地图 #1 正文（本票不改） | 不改地图：排序已被 #16 取代并进 Out of scope；gameVersions 只警告不拦截，不属「版本适配 / 更新检测」。**已交负责人**（2026-12-08 定案 L11：地图正文由负责人在收尾时补注，文档不再改） | #16；#20；地图 Out of scope |
| X-05 | 互相矛盾 | 两份原型结果文档对「副本与真实安装是否共用存档」说法不同：launcher RESULT.md §7 写「没有核实」，#10 评论 2 写「共用」 | docs/specs/launcher-requirements-v1.md:39 | 已处理：以 #10 评论 2 + 本次只读核实为准（共用），写进 M11 | #3 B9 |
| X-06 | 互相矛盾 | S1 识别范围两份清单不重合（同 B-03） | docs/specs/launcher-requirements-v1.md:132–144 | 已处理（合并为五类；范围已确认，2026-12-08 定案 L3） | #6；#3 B3 |
| X-07 | 互相矛盾 | 两边对 `icon.png` 的检查深度不同（mod-json-v1 §6 只写「`icon.png`」，不规定深度） | docs/specs/mod-json-v1.md:118、:140 | 处理：作为已知差异记录，v1 接受（#3 负责人定案 L22）：skill 查 PNG 签名 + 首块 IHDR，启动器另查逐块 CRC32 与 IEND，只影响「签名正确但内容损坏」的 PNG；另两条记录见 §4.5 | #3 负责人最终同步（2026-12-08） |
| R-01 | 引用 | ADR §1 / §4 / §6 用启动器规格的**行号**做引用（:137、:37、:29 …），规格一改行号就失效 | docs/adr/0001-launcher-stack.md:12–27、:75、:108 | 已处理：全部改成「文件 + 章节 + 需求编号」（如 §3.1 M12） | 本次核对 |
| R-02 | 引用 | 启动器规格 §6 把 #12、#10 写成「留给下游的输入」，#12 已定案、#10 已到 90% | docs/specs/launcher-requirements-v1.md:176 | 已处理：改为「与下游的衔接（现状）」：#12 已定（ADR-0001）、#10 参考实现位置、#3 本票 | #12；#10 |
| R-03 | 引用 | mod-json §10 的三条指针（导入向导、依赖检测算法、skill 合规）仍写成「留给 #6 / #16 / #18」 | docs/specs/mod-json-v1.md:177–182 | 已处理：改为「已定 + 指向文档章节」；另补 #21 扫描根更正与 map-loader-packages 补充节 | #6；#16；#18；#8；#21 |
| R-04 | 引用 | 引用的文件路径、票号、章节号逐个核对 | 四份规格 + ADR + GLOSSARY | 已处理：所有 `docs/research/*.md`、`prototypes/launcher/README.md`、`schemas/mod-json/v1.schema.json`、`.agents/skills/sfm2-mod-kit/references/error-codes.md`、`examples/mission-pack/README.md` 都存在；票号 #3 #5 #6 #8 #10 #11 #12 #14 #16 #18 #19 #20 #21 #22 都是地图 #1 的子票；ADR 引用的研究笔记行号（launcher-tech-selection-brief.md:52、:101；probe-junction-behavior.md:18、:19、:27）未变 | 本次核对 |
| O-01 | 过期内容 | skill 规格 §5「从现有 7 个边界用例起步」（同 C-02） | docs/specs/skill-toolchain-v1.md:91 | 已处理 | #3 C2 |
| O-02 | 过期内容 | ADR §6「文件符号链接未单独测」：原型已在提权环境建成、降权环境建不成 | docs/adr/0001-launcher-stack.md:108 | 已处理：改写为原型事实 | #10 RESULT |
| N-01 | 研究笔记出入 | MoreActions 发现行的关键字两份笔记不一样：host-content-scan-roots.md 写 `ACTION_BUNDLES_DISCOVERED`，map-loader-packages.md 写 `ACTION_BUNDLES_READY` | docs/research/ 两处（未改） | **已闭环（`492ccb2`）**：反编译确认两者均为真实存在的不同阶段行——`ACTION_BUNDLES_DISCOVERED bundles=` 在后台发现完成时打出，`ACTION_BUNDLES_READY actions= ring= replacements=` 在队列耗尽时打出（见 `docs/research/moreactions-discovery-logic.md` Q2/Q6 与 `log-lines.json`） | #21；#20；`492ccb2` |
| N-02 | 研究笔记出入 | launcher-tech-selection-brief.md 以 .NET 10 为基线，决策是 .NET 6 | docs/research/launcher-tech-selection-brief.md（未改） | 不改笔记：ADR §3、§5 已记录取舍与被否方案 | #12；D17 |
| N-03 | 研究笔记出入 | 研究笔记写 SfmPoC「按自身 DLL 目录 + Maps 扫描」，#21 已更正为 plugins 根 | docs/research/map-loader-packages.md（未改，补充节已记更正） | 不改笔记；规范 §5 与 §10 按 #21 更正写 | #21；#14 第 5 条 |
| N-04 | 研究笔记出入 | map-loader-packages.md「纯配置型动作包成立」推断偏强：两个样本（自行车插件的 `Bicycle/action.json`、`BicycleSeatUse/action.json`）是该插件自己动作的调参覆盖，动作本体由 SFM.Bicycle.dll + bicycle-original.bundle 提供 | docs/research/map-loader-packages.md（未改）；`docs/specs/skill-toolchain-v1.md` §2、§11 | **已闭环（`492ccb2`、L24）**：反编译确认 MoreActions 1.7.1 静默跳过无 `bundle`/`clipAsset` 的 `action.json`，「纯配置型动作包」不成立，已移出 skill 第一档并整体归入第三档（不做），见 `docs/research/moreactions-discovery-logic.md` Q5 与 §3.2 | 负责人核实（2026-12-08）；#8；`492ccb2`、`4d6567d` |
| N-05 | 研究笔记出入 | probe-srm-plugin-metadata.md:16、:37 把 Bicycle → MoreActions 写成「Flags=0(Hard)」，实际 flags = 2 = SoftDependency：特性 blob = `01 00 | 15 "local.sfm.moreactions" | 02 00 00 00`，BepInEx.Core 6.0.0.0 反射核对（HardDependency = 1、SoftDependency = 2） | docs/research/probe-srm-plugin-metadata.md:16、:37；docs/specs/mod-json-v1.md §7 | 处理：笔记原文不动，按负责人授权在表格下方追加一行【修订 2026-12-08】；规格里把自行车 + MoreActions 当硬依赖例子的句子（mod-json §7）改正为软依赖；票面评论不改 | #3 负责人第四轮通知（2026-12-08） |

## 3 尚未定案汇总（交接建设地图 / 实机阶段）

#10 与 #19 原型期遗留的扫描根（A9）、纯配置动作包（L24）、`custom-missions-v1` 文件符号链接读取等均已闭环（见 §3.1、§3.2）；以下只保留真正移交下一张「建设地图」或社区阶段的事项，每条写清等谁、等什么证据、落在哪份文档哪一节（标「★」的等负责人或用户拍板）。

| 项 | 等谁 | 等什么证据 / 选项 | 落在哪 |
| --- | --- | --- | --- |
| ★ WPF 界面层自动化测试做到什么程度 | 建设地图 | FlaUI 未验证；原型没有界面层 | `docs/adr/0001-launcher-stack.md` §8 |
| 独立动作包（`more-actions` 且 `plugins[]` 为空，L26）是否自动部署 | 建设地图 | 评估候选项：a) 运行时定位已安装 MoreActions 目录并建联接到 `Actions/<name>/`；b) 保持 v1 手动安装提示（`W_CONTENT_MANUAL_INSTALL`） | `docs/specs/mod-json-v1.md` §4、§5、§10；`docs/specs/launcher-requirements-v1.md` §7 |
| 其余内容格式实机链接读取与 `ModImages` / `ModCosplays` / `ModMaterials` 子目录闸门 | 建设地图（实机阶段） | Texture Replacer 是否扫 `ModImages/<包id>/` 子目录（不通过则退到逐文件符号链接）；Cosplay Loader 是否扫共享目录嵌套子目录；SfmPoC / SFM_CustomStage 实机透过链接读取（S2、S3；通过前只导入不部署） | `docs/specs/mod-json-v1.md` §4、§5、§10；`docs/specs/launcher-requirements-v1.md` §3.2 S2/S3、§7 |
| 还原纯原版后进游戏验证（AC7 后半） | 建设地图（实机阶段） | 原型已完成文件清单与 SHA-256 复核；实机确认还原后游戏正常启动 | `docs/specs/launcher-requirements-v1.md` §5 AC7、§7 |
| 两个任务宿主（Custom Missions 1.x 与 v2）在体检里的提示措辞 | 建设地图 | 真实日志抽样已见二者同场加载；结合实机覆盖行为定体检提示措辞 | `docs/specs/launcher-requirements-v1.md` §4.4、§7 |
| `anim-replacer` 的宿主 GUID 与扫描根 | 社区 DLL 样本 | 本机没有该 DLL；规则表按 DLL 文件名匹配 | `docs/specs/mod-json-v1.md` §4、§10 |
| 内容包之间用 `conflicts` 声明冲突（A8） | 建设地图 | 按实际样本评估要不要按「内容格式 + name」声明（v1 不扩展） | `docs/specs/mod-json-v1.md` §7、§10；`docs/specs/launcher-requirements-v1.md` §7 |
| 导入向导的布局对照表覆盖哪些社区包 | 建设地图 | 实现期按样本补；原型未覆盖 M2 向导重排 | `docs/specs/launcher-requirements-v1.md` §4.3、§6 |
| Blender 是否必需；interop 临时索引工具的形态 | 建设地图 | 第二档实测（服装档、功能插件档实施时） | `docs/specs/skill-toolchain-v1.md` §2、§4、§8、§11 |
| 真实含包动作包与其余 `unverified` 格式日志样本、任务游戏内目视确认、`★ judge_log.py` 退出码升格 | 建设地图 / 负责人 | 收集 `ACTION_BUNDLE_CLIP_READY` / `ACTION_PACK_REJECTED` / `ACTION_BUNDLE_IMPORT_FAILED` 与各未验证格式真实日志；任务包游戏内目视与坐标效果确认；负责人拍板 `judge_log.py` 退出码升格正式规范 | `docs/specs/skill-toolchain-v1.md` §7、§11 |
| 跨包任务 id 重复（v2 工程） | 建设地图 | v1 不受影响（落点重复规则已覆盖，`LANDING_DUP`）；v2 工程的身份与跨包规则没有实测样本 | `docs/specs/mod-json-v1.md` §10 |
| 用例集「恰好相等」断言、`expectByImpl` 与第四个硬依赖夹具 | 建设地图 | 实现 `expectByImpl`、固定 `SFM2_GAME_DIR` / `SFM2_GAME_VERSION` 并补第四个带硬依赖的真实夹具 | `docs/specs/skill-toolchain-v1.md` §5、§11 |

### 3.1 已处理（2026-12-08 负责人定案 L1–L22，回写位置）

| 项 | 定案 | 回写到 |
| --- | --- | --- |
| 文件类型白名单（A5，L1） | 以校验器现行清单为准；`.bytes` 出现即错误；包根另允许 CREDITS / LICENSE 文本；清单内即可、清单外 = 错误 | mod-json-v1 §4 白名单表；§10 删去该行 |
| `authors` uniqueItems（A2，L2） | 已改；#19 阶段 1d 已入库（精确比较、区分大小写） | mod-json-v1 §3 |
| L1 / L2 落地（#19 阶段 1d，lead 复核） | 校验器白名单去掉 `.bytes`、修正 `PLUGIN_DIR_EXTS` 里 `.toml` 缺点号的笔误；Schema `authors` 加 `uniqueItems`；用例集当时 103 条 = valid 38 / invalid 65（1e/1f 时 107 条，收口终值 110 条见 §3.2），新增 `filetype-bytes-not-allowed`、`ok-plugin-toml` | `schemas/mod-json/cases/README.md`（条数以此为准）；`schemas/mod-json/cases/_fixtures/`（夹具与 `build.ps1`）；skill-toolchain-v1 §5 |
| 用例集 1e + 1f（校验器 0.2.3 起，阶段 1f 时值 0.2.6） | 当时 107 条 = valid 41 / invalid 66（收口终值 110 条见 §3.2）；`bundle-bad` 移为 valid `warn-bundle-version-mismatch`；新增 invalid `bundle-not-unityfs`、`bundle-size-mismatch`，valid `ok-plugin-pdb`、`warn-plugin-dll-dep-undeclared`（L19 改名前叫 `warn-plugin-hard-dep-heuristic`）；用例格式加 `expect.notWarnings` / `expect.notNeedsInGame`「不发」断言（当时 17 条，收口后 19 条，口径仍是 must-include + not）；`test_cases.py` 第 6 项机检（ast 扫码 ↔ error-codes.md 双向比对；当时登记表 100 行、122 个码 = skill 47 / 两边 67 / 启动器 8，收口终值见 §3.2） | skill-toolchain-v1 §5、§11；本清单 C-02、L9 行、§4.4 |
| S1 五类范围（B3，L3） | 范围确认 + 三条限制 + 删框架前列出依赖它的插件 | launcher-requirements-v1 §4.7；GLOSSARY「清理旧项目残留」 |
| 本机游戏版本（B10，L4） | 设置里手填一次，默认留空；留空 = 跳过警告并显示提示；②③ 已否；参考实现第六轮落地 `--game-version` / `SFM2_GAME_VERSION`（默认空 = 不比对、不发 `W_GAMEVERSIONS_LACKS_LOCAL`，doctor 打印 `GAME_VERSION`） | launcher-requirements-v1 §4.8、§7；GLOSSARY「本机游戏版本」 |
| 原版文件修复（B6，L5） | v1 只报告不修复；「从基线拷回」留 v2 | launcher-requirements-v1 §4.6、§7 |
| 还原纯原版确认粒度（L6） | 一张清单、默认全选、可逐项取消、一次确认；自建链接 / 目录不单独确认 | launcher-requirements-v1 §4.6、§7 |
| 命令行退出码（L7） | 0 成功 / 1 有错误 / 2 工具自身失败 / 3 阻断；RESULT 行保留；参考实现已落地；`E_TOOL_` 前缀 = 退出码 2、不进校验结论（L20） | launcher-requirements-v1 §6、§7；ADR-0001 §8 第 3 条 |
| 命令行是否分发（L8） | 不分发；发布物 = 界面程序 + 核心库 | ADR-0001 §8 第 6 条 |
| 用例集断言（L9） | v1 保持「必须包含」；「恰好相等」交建设地图；#19 阶段 1f 加 `expect.notWarnings` / `expect.notNeedsInGame`「不发」断言（当时 17 条，收口后 19 条），口径仍是 must-include + not，不是精确相等 | skill-toolchain-v1 §5、§11 |
| venv 措辞（L10） | 「不自动安装」= 不装进全局或系统环境 | skill-toolchain-v1 §4、§11 |
| X-04（L11） | 已交负责人补注地图正文 | 本清单 X-04 |
| B1 特权来源（L12；用户 2026-12-09 定） | 甲：文件符号链接 + 明确提示、不回退拷贝；特权来源 = 用户打开一次 Windows 开发者模式（本机 `AllowDevelopmentWithoutDevLicense = 1`），启动器普通权限运行；乙、丙被否 | launcher §4.1 表、§7 已定；ADR §8 第 2 条；mod-json §5、§10；本清单 B-01 |
| bundle 头分两档（L13） | 签名不是 `UnityFS` 或 size ≠ 文件大小 = 错误；格式版本 ≠ 8 或修订号不在已知列表 = 警告 `W_BUNDLE_HEADER_MISMATCH` | mod-json-v1 §4 说明、§6 错误第 8 条 / 警告第 5 条；launcher §4.2 分工段；本清单 A-05 |
| `plugins/` 白名单加 `.pdb`（L14） | .NET 调试符号，不可执行；证据 examples/plugin-hello 的 Release 产物 | mod-json-v1 §4 白名单表；本清单 A-05 |
| 错误码文档规则（L15） | 校验器会发的每个码必须列在 error-codes.md；漏列的 3 个由 skill 侧补（已补齐，提交 e32c0e3） | skill-toolchain-v1 §5；launcher M16 |
| `W_REDLINE_EXPLICIT_SUSPECT` 归属（L16） | 内容内部规则，只由 skill 校验器发，启动器不查 | launcher M16、§4.2 分工段；本清单 B-07 |
| JsonSchema.Net if/then 输出（L17） | 按 Python 语义过滤；Schema 加 oneOf / if 时用 schemadump 重核 | 本清单 §4.4 |
| 软依赖的启用期语义（L18） | 软依赖不参与「依赖缺失 → 无法生效」，不阻断、不标无法生效；启用某 mod 时其 DLL 里的软依赖目标已导入但未启用 → 一条「提示」级信息，不自动启用、v1 不提供一键启用；DLL 软依赖没写进 `depends` 不算错，写了即按硬依赖处理 | launcher M5、§4.2、§7；mod-json §6 第 7 条、§7；GLOSSARY「硬依赖 / 软依赖」「无法生效」「启用 / 部署」 |
| 错误码登记表与改名（L19） | error-codes.md 是两份实现共用的登记表，加「发出方」列；启动器导入期独有的 5 个码入表（`E_PLUGIN_HARD_DEP_UNDECLARED`、`E_DEP_RANGE_EXCLUDES_DLL_MIN`、`E_PLUGIN_GUID_DUP`、`W_PLUGIN_DLL_UNREADABLE`、`W_CONTENT_GATE_UNVERIFIED`），启用期 / 规则表的码不进表；`W_PLUGIN_HARD_DEP_HEURISTIC` → `W_PLUGIN_DLL_DEP_UNDECLARED`，用例改名为 `warn-plugin-dll-dep-undeclared` | skill-toolchain §5；launcher M16、§4.2 |
| 第四轮比对与 Bicycle 依赖类型（2026-12-08） | 用例集 107 条：MATCH 76 / MISMATCH 0 / NO_CHECK 31；Bicycle → MoreActions 是软依赖（flags = 2），旧探针笔记的 Flags=0 是解码错误 | 本清单 B-07、B-08、N-05、§5；ADR §6 |
| 工具自损码（L20、L21） | `E_TOOL_` 前缀 = 工具自损 = 退出码 2，不进校验结论；`E_TOOL_ENV` 不拆码 = 调用方给的外部输入不存在或无效（skill：`SFM2_MOD_JSON_SCHEMA` 指的 schema 不可用，不悄悄退回仓库 schema；启动器：`--game` / 环境变量给的游戏目录不存在）；skill 的 argparse 用法错无码、退出码 2，启动器用法错 = `E_TOOL_ARGS` | skill-toolchain §5；launcher M16、§6、§7；本清单 C-01 |
| 级别用词 | 备注级统一叫「备注」（JSON 字段仍叫 `needsInGame`，Markdown 报告标题仍写「需进游戏验证 / 用户确认」） | skill-toolchain §5；GLOSSARY「检查结果三档」「needsInGame」 |
| 登记表与校验器阶段 1f 时值 | `references/error-codes.md` 当时 100 行、122 个码 = skill 47 / 两边 67 / 启动器 8；校验器 0.2.6；用例 107 + 工具自测 6，`test_cases.py` 共 118 条 PASS（2026-12-10 收口终值 102 行 / 124 码 / 0.2.7 / 110 用例见 §3.2） | skill-toolchain §5；本清单 C-02、§5 |
| 启动器参考实现第六轮 | `--game-version` / `SFM2_GAME_VERSION`（L4）；`E_TOOL_ARGS` / `E_TOOL_ENV` / `E_TOOL_SCHEMA`；doctor 在游戏目录不存在时 TOOL_FAIL(2)；验收 31/31；用例核对与第四、五轮逐条相同 | launcher §4.8、§6、§7；本清单 B-07、B-08、§5 |

### 3.2 最终收口定案（2026-12-10，L23–L26 与第 7 轮 / 阶段 1d 收尾）

| 项 | 定案与落地事实 | 回写到 |
| --- | --- | --- |
| MoreActions 扫描根（L23，提交 `492ccb2`） | 反编译确认 MoreActions 1.7.1 只扫自身插件目录下的 `Actions/` 子目录（cfg `[Actions] Directory` 默认 `"Actions"`）；Bicycle 的 `action.json` 由 `SFM.Bicycle.dll` 自读自用，推翻旧「自身父级」推断 | `docs/research/moreactions-discovery-logic.md`；`mod-json-v1` §4、§5、§10；`launcher` §7；本清单 A-09 |
| 纯配置型动作包证伪（L24，提交 `492ccb2`、`4d6567d`） | 反编译确认无 `bundle`/`clipAsset` 的 `action.json` 被 MoreActions 静默跳过；移出 skill 第一档（取消「实验性」），动作包整体归第三档（不做），保留对已有包的离线校验与日志判读 | `skill-toolchain-v1` §2、§11；`GLOSSARY.md`「纯配置型动作包」「支持档位」；`references/more-actions-config.md`；`SKILL.md` |
| 独立动作包惰性检查 `E_MORE_ACTIONS_INERT`（L25，提交 `2a4568d`、`4d6567d`） | 独立动作包（`more-actions` 且 `plugins[]` 为空）的 `action.json` 顶层须含非空/非纯空白字符串键 `bundle` 或 `clipAsset`（大小写不敏感），否则两边均报 `E_MORE_ACTIONS_INERT` 拒导；自带 `plugins[]` 的 Bicycle 型跳过内部检查 | `mod-json-v1` §4、§6；`launcher` §4.2、§3.1 M16；`references/error-codes.md` |
| 独立动作包 v1 不自动部署（L26，提交 `2a4568d`） | 废除 A9「按顶层目录逐个联接」占位；仅 `plugins[]` 非空时建 `BepInEx/plugins/<id>` 联接；独立动作包不建联接、`import`/`enable`/`list` 发 `W_CONTENT_MANUAL_INSTALL`（保留宿主硬依赖检查，`--with-deps` 仍部署宿主；混装其它格式仍部署其它格式）；`GameScanner` 按 `plugins[]` 非空判断，不吞占坑目录非受管插件 | `mod-json-v1` §4、§5、§10；`launcher` §3.1 M4/M16、§4.4、§7；`GLOSSARY.md`「独立动作包」 |
| 第 7 轮 / 阶段 1d 终态数据与实测证成（`2a4568d`、`4d6567d`） | skill `0.2.7`、`SKILL.md` 147 行、用例 110 条（valid 42 / invalid 68，19 条带「不发」断言）、登记表 102 行 124 码（skill 47 / 两边 68 / 启动器 9）、`judge_log.py` 6 条离线合成日志自测 PASS、`log-lines.json` 35 条（11 verified / 24 unverified）；启动器第 7 轮 `acceptance-r7.ps1` 14/14 PASS、双侧核对 110 用例 MATCH 79 / MISMATCH 0 / NO_CHECK 31 / 0 `notWarnings` 违规（valid 42/42，invalid 48/68）、77 启动器码 vs 124 登记码 0 漏登 0 冲突；进游戏第 1/2 轮 Run 2 `Found 8 files` 证成 `custom-missions-v1` 文件符号链接读取与目录联接加载插件 | 四份规格各对应章节；`ADR-0001` §6、§8；`GLOSSARY.md`；本清单 §5 |


## 4 交给建设地图的输入

### 4.1 四份文档各覆盖了哪些已定决策

| 文档 | 覆盖的决策 | 版本头 |
| --- | --- | --- |
| docs/specs/mod-json-v1.md | #20（12 条：包结构、id / version、多语言 name、tags / primaryTag / explicitContent / languages、gameVersions、链接部署、depends / conflicts、saveRisk、校验、谁写 mod.json、与旧 v1 异同）；#11（12 个内容类型标签、主标签、承载形式 3 种、分级开关、语言代码）；#16（§7 写法：全硬依赖、不设排序、检测行为指针）；#14 / #20 回填（两种地图格式、stageType、sfmpoc-map 落点）；#21（三类扫描根、固定子路径）；#22（不做改现有关卡）；#5（插件经目录联接加载实测）；#3 A1–A8、L23–L26（A9 已闭环）；#6 补充决定（成环、以 DLL 为准）；#10 / #19（已关闭） | v1.0；已定稿；2026-12-10；#20 #11 #16 #14 #21 #22 #18 #8 #6 #5 #3 #10 #19 |
| docs/specs/launcher-requirements-v1.md | #6（M1–M16、S1–S3、W1–W9、AC1–AC11、两条补充决定）；#16（规则表 11 条、三档、检测时机）；#20（链接部署、不拷贝、只写三个根）；#14（S3 闸门）；#22（W8）；#3 B1–B11、D、L23–L26；#10 原型与第 7 轮收口（已关闭） | v1.0；已定稿；2026-12-10；#6 #16 #20 #14 #22 #3 #10 #12 |
| docs/specs/skill-toolchain-v1.md | #8（工具链、v1 三档范围、校验器规范、五步验证回路、知识库、模板、宿主与安装、产出）；#18（范围三档、产物、输入、四条红线、验证两层）；#14 / #22（地图不进 skill、改现有关卡不做）；#19 原型与阶段 1d 收口（已关闭）；#3 C1–C6、L23–L26 | v1.0；已定稿；2026-12-10；#8 #18 #20 #16 #6 #12 #19 #3 |
| docs/adr/0001-launcher-stack.md | #12（net6.0 / C# 10、WPF、三层、SRM、mklink /J、文件符号链接、JSON 状态、发布、构建；.NET 6 取舍与退出条件；被否方案）；D17（用本机 .NET 6 SDK）；#3 B1、B8（JsonSchema.Net 6.0.3）、D（§8 按原型回写）；#10 / #19（已关闭） | v1.0；已采纳；2026-12-10；#12 #6 #8 #3 #10 #19 |

### 4.2 地图「用户决定」D1–D17 落在哪

| 决策 | 落点 | 备注 |
| --- | --- | --- |
| D1 终点 = 四份规格 | 四份文档本身 + 本清单 | 建设另开地图 |
| D2 先自用、仅 Windows | docs/specs/launcher-requirements-v1.md §1；docs/adr/0001-launcher-stack.md §3 | 推社区前要做的改动记在 ADR §3 退出条件 |
| D3 mod 由用户用 AI 生成；启动器只装 skill 产出的包 | docs/specs/skill-toolchain-v1.md §1；docs/specs/launcher-requirements-v1.md §1（不是下载器） | — |
| D4 分类法由 lead 起草、用户批准 | #11 → docs/specs/mod-json-v1.md §3 tags | — |
| D5 启停 + 排序 + 依赖/冲突检测 + 备份还原 + NSFW + 启动游戏 | docs/specs/launcher-requirements-v1.md §3.1 M4、M5、M7、M15、M9 | 「排序」已被 #16 取代（W1）；「不做版本检测」= 不做适配与更新检测，gameVersions 只警告（#20） |
| D6 仓库只放代码与元数据 | docs/specs/skill-toolchain-v1.md §8（知识库不打包游戏派生知识）、§6 红线 3 | — |
| D7 界面 mod 用游戏自身 UI 框架 | docs/specs/skill-toolchain-v1.md §2 第三档（界面 mod 不做，第二阶段） | 细则地图 Not yet specified |
| D8 skill = 标准 Agent Skill 包；启动器不内置 AI | docs/specs/skill-toolchain-v1.md §3；docs/specs/launcher-requirements-v1.md §1 | — |
| D9 愿望清单（新服装、新剧情、界面、新地图、汉化） | docs/specs/skill-toolchain-v1.md §2 范围表（服装第二档、新剧情 = 任务第一档、界面第三档、新地图不做 + 流程指引、汉化 = translation + zh） | — |
| D10 分级一致、拒绝未成年 / 非自愿、产物只存本地 | docs/specs/skill-toolchain-v1.md §6 红线 1、2；docs/specs/mod-json-v1.md §3 explicitContent | — |
| D11 旧项目推倒重来 | docs/specs/launcher-requirements-v1.md §3.1 M2（全新实现）、S1（只清理残留）；GLOSSARY「清理旧项目残留」 | — |
| D12 承载 = BepInEx 6 + 带 mod.json 的包目录；不修改 data.unity3d | docs/specs/mod-json-v1.md §1、§2、§5；docs/specs/launcher-requirements-v1.md §1 | — |
| D13 分类法五轴（修订：承载形式 3 种） | docs/specs/mod-json-v1.md §3（tags / primaryTag / languages / explicitContent）、§2（承载形式由内容推出，不写进清单）、§7（前置 = 依赖） | — |
| D14 界面改进类 mod 第二阶段 | docs/specs/skill-toolchain-v1.md §2 | — |
| D15 新地图先研究、标签预留 | #7 → #14：装现成地图包进启动器（docs/specs/mod-json-v1.md §4 两种格式）；生成不进 skill（docs/specs/skill-toolchain-v1.md §2） | — |
| D16 中文、附推荐与事实依据 | 四份文档文风；docs/adr/0001-launcher-stack.md §3 | — |
| D17 #8 / #12 全部按推荐 + 本机 .NET 6 SDK | docs/specs/skill-toolchain-v1.md 全文；docs/adr/0001-launcher-stack.md §2、§3 | 不要把任何地方改回 .NET 10 |

### 4.3 研究 → 规格的对应

| 研究票 / 笔记 | 被谁用 |
| --- | --- |
| #2 launcher-tech-options.md、launcher-tech-selection-brief.md | ADR §1、§5 |
| #4 data-unity3d-and-runtime-replacement.md | skill §2（动作 / 贴图 / 界面的承载方式）；mod-json §1 边界 |
| #5 插件构建与链接加载实测 | mod-json §5「已实测」；ADR §6；examples/plugin-hello/ |
| #7 new-scene-feasibility.md | skill §2（完整新地图不做，只留流程指引）；#14 |
| #9 cosplay-loader-format.md | mod-json §4 cosplay-part / cosplay-material；skill §2 第二档 |
| #13 custom-missions-format.md | mod-json §4 任务 v1 / v2；skill §2、§7 |
| #15 translation-anim-texture-formats.md | mod-json §4；skill §2 |
| #17 il2cpp-plugin-workflow.md | skill §2 第二档、§9 插件模板；examples/plugin-hello/ |
| #21 host-content-scan-roots.md | `mod-json` §4 落点、§5；`launcher` S2 / S3 |
| `moreactions-discovery-logic.md`（提交 `492ccb2`） | `mod-json` §4、§5、§10；`skill` §2、§7、§11；`launcher` §7（推翻原 MoreActions 扫描父级与纯配置动作包假设） |
| #20 回填：map-loader-packages.md 末尾补充节 | mod-json §4（sfmpoc-map 落点、more-actions 结构、customstage id ≥ 16、宿主 GUID） |
| docs/research/probe-jsonschema-net.md | ADR §2、§6；launcher M16；mod-json §6 |
| docs/research/probe-junction-behavior.md、probe-srm-plugin-metadata.md、dsh-skill-discovery.md、bepinex6-plugin-loading-facts.md | ADR §6；skill §3 |

### 4.4 给建设地图的提醒

- **Schema 以后加 `oneOf` / `if`–`then` 时，用参考实现的 `schemadump` 重新核对两边一致**（#3 负责人定案 L17）：JsonSchema.Net 对 if/then 条件的输出比 Python 多列内部失败，参考实现已按 Python 语义过滤（`prototypes/launcher/README.md` 的 `schemadump` 子命令）。不加这两类关键字的 Schema 改动不需要重核，但每次改 Schema 都要重跑用例集。
- **硬依赖的正反用例这轮没做**（#19 阶段 1f）：Python 读不了 `BepInDependency`，两边预期不同。用例集需要一个「按实现分期望」的格式（例如 `expectByImpl`），以及一个带硬依赖的第四个真实夹具。
- **JsonSchema.Net 6.0.3 经 Json.More.Net 把 System.Text.Json 抬到 8.0.0**（#3 负责人核实，2026-12-08）：在 net6.0 上可运行、无漏洞公告；升级 SDK 时重新评估这个传递依赖（docs/adr/0001-launcher-stack.md §6 未测、§7）。

### 4.5 两份实现的已知差异（v1 接受，#3 负责人定案 L22）

- **icon 检查深度不同**：skill 查 PNG 签名 + 首块 IHDR；启动器另查逐块 CRC32 与 IEND。只影响「签名正确但内容损坏」的 PNG，v1 接受；mod-json-v1 §6 只写「`icon.png`」，不规定深度。
- 启动器内部异常（`INTERNAL`）不带码。
- doctor 在报工具自损码之前会先打印几行环境信息。

## 5 本次核实过的事实（只读，没有写游戏目录）

| 项 | 实际看到的值 | 用在哪 |
| --- | --- | --- |
| 存档落点 | `%USERPROFILE%\AppData\LocalLow\SheableSoft\SecretFlasherManaka\SaveData\`：0.sd（107,840 字节，2026-12-07 23:04）、s.sd（4,096 字节，2026-12-07 23:05）；同级有 `SaveDataBackup\`、`InputActionOverrides.json`；`SecretFlasherManaka_Data\app.info` = SheableSoft / SecretFlasherManaka | 启动器 M11 |
| 游戏 exe 文件版本（`D:\AppPath\SecretFlasherManaka v1.1.3\SecretFlasherManaka.exe`） | FileVersion `2022.3.62.7762112`；ProductVersion `2022.3.62f2 (7670c08855a9)`；文件时间 2025-10-29 → 是 Unity 引擎版本 | 启动器 §4.8 |
| 游戏根 `changelog.txt` 首个版本 | 首行「79 changes since v6.0.0-pre.2」→ 是 BepInEx 自带的变更日志 | 启动器 §4.8 |
| `SecretFlasherManaka_Data\` 里有没有游戏版本 | 没有 `globalgamemanagers`；`app.info`、`boot.config` 无版本字符串；`readme.txt`（Shift-JIS）无版本号 → 游戏版本 1.1.3 只在目录名与研究笔记里 | 启动器 §4.8 |
| C# / Python 校验器一致性 | 纯 Schema 判定 98 / 101 一致，3 条差异全在解析层（BOM、GBK、重复键）；Schema 之外共同手写规则 42 条 | ADR §6；mod-json §6 |
| 用例集与第 7 轮双侧核对 | **110 条**：valid **42** / invalid **68**（校验器 **`0.2.7`** 终值，提交 `4d6567d`；另有 6 条工具自损 CLI 自测与 `judge_log.py` **6 条离线合成日志自测** PASS）；期望语义：valid 的 warnings / needsInGame 必须出现，invalid 的 errors 恰好；可选 `notWarnings` / `notNeedsInGame` 断言不出现（**19 条**）；第 7 轮比对（`2a4568d` + `4d6567d`，核对脚本固定传 `--game-version 1.1.3`）：**MATCH 79 / MISMATCH 0 / NO_CHECK 31 / 0 条 `notWarnings` 违规**；valid 42/42 导入成功；invalid 68 条里 48 条被拒且错误码集合恰好相等，20 条导入成功（任务 v1 字段级规则，M16 不查）；`acceptance-r7.ps1` **14/14 PASS**（此前第六轮 107 用例 MATCH 76 / MISMATCH 0 / NO_CHECK 31、acceptance 31/31） | `skill` §5；`launcher` §6；`schemas/mod-json/cases/README.md` |
| 错误码登记表 | `.agents/skills/sfm2-mod-kit/references/error-codes.md` **102 行、124 码** = skill **47** / 两边 **68** / 启动器 **9**（含 L25 `E_MORE_ACTIONS_INERT`、L26 `W_CONTENT_MANUAL_INSTALL`；`test_cases.py` `ast` 机检通过）；启动器第 7 轮 **77 个启动器码 vs 124 登记码，0 漏登 / 0 级别冲突 / 0 发出方冲突** | `skill` §5；`launcher` §3.1 M16、§6；`mod-json` §6 |
| 原型命令行 | 12 个子命令（含 `schemadump` 诊断命令）；`RESULT` 行保留；退出码 0 / 1 / 2 / 3（L7 已落地）；`--game-version` / `SFM2_GAME_VERSION`、`E_TOOL_ARGS` / `E_TOOL_ENV` / `E_TOOL_SCHEMA` / `E_TOOL_IO`；第 6 轮 31/31、第 7 轮 14/14 PASS | `ADR` §8 第 3 条；`prototypes/launcher/README.md` |
| 日志关键行表 | `log-lines.json` **35 条**，**11 条**已验证（BepInEx 2 条、Custom Missions 1.x 3 条含 Run 2 `Found 8 files`、v2 2 条、MoreActions / Bicycle 4 条），**24 条**待验证（含反编译确认但无真实含包样本的 `ACTION_BUNDLE_CLIP_READY` / `ACTION_PACK_REJECTED` / `ACTION_BUNDLE_IMPORT_FAILED`） | `skill` §7 |
| MoreActions 发现逻辑 | 反编译 `SFM.MoreActions.dll` 1.7.1 与 `SFM.Bicycle.dll` 1.1.0（`492ccb2`）：只扫 `<MoreActions 插件目录>/Actions/`，无 `bundle`/`clipAsset` 静默跳过，Bicycle 自读 `action.json` | `docs/research/moreactions-discovery-logic.md`；`mod-json` §4、§5；`skill` §2、§7 |
| 进游戏第 1/2 轮实测 | 目录联接加载插件、`custom-missions-v1` 文件符号链接被宿主读取（Custom Missions 1.x 日志 `Found 8 files`）已实测证成 | `mod-json` §5；`skill` §7；`ADR` §6 |
| 纯配置型动作包的样本 | 只有自行车插件自带的 `Bicycle/action.json`（`{"stats":{"staminaPerSecond":0.05}}`）与 `BicycleSeatUse/action.json`（`{"nativeKind":"SitDildo"}`），由自身 DLL 读取；反编译证伪纯配置型动作包路线 | `skill` §2、§11；`GLOSSARY.md` |
| Bicycle → MoreActions 的依赖类型 | **软依赖**，不是硬依赖（#3 负责人核实，2026-12-08）：SFM.Bicycle.dll 的 BepInDependency 特性 blob = `01 00 \| 15 "local.sfm.moreactions" \| 02 00 00 00`，flags = 2 = SoftDependency（BepInEx.Core 6.0.0.0：HardDependency = 1、SoftDependency = 2）；旧探针笔记 probe-srm-plugin-metadata.md 的「Flags=0(Hard)」是解码错误 | `docs/research/probe-srm-plugin-metadata.md` 表格下方的修订行；本清单 N-05；`docs/specs/mod-json-v1.md` §7 |
| 副本终态（#10 原型收口） | 7 个 mod 已启用；check 无错误（1 条非受管的加载器互斥警告） | `launcher-requirements-v1` §7；#10 |
| 开发者模式（#3 B1） | 本机注册表 `AllowDevelopmentWithoutDevLicense = 1`（#3 负责人核实，2026-12-09）；用户答复「1 A / 2 你自己启动」→ B1 = 甲 | `launcher` §4.1；`ADR` §8 第 2 条；本清单 B-01 |

## 6 没有动的东西

- 本次 #3 最终收口（2026-12-10）只修改 `docs/specs/mod-json-v1.md`、`docs/specs/skill-toolchain-v1.md`、`docs/specs/launcher-requirements-v1.md`、`docs/adr/0001-launcher-stack.md`、`GLOSSARY.md`、`docs/specs/crosscheck-v1.md` 六个文件；`docs/research/`、`prototypes/launcher/`、`.agents/skills/`、`schemas/`、`examples/`、`docs/agents/domain.md`、地图 #1 正文均未改。
- 没有执行 `git commit`、没有 `push`，保留改动供审查。
