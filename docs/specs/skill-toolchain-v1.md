# skill 工具链规范 v1（票 #8）

- **版本**：v1.0（汇编收口稿，票 #3）。
- **状态**：已定稿（票 [#8](https://github.com/mm-zcx/SecretFlasherManaka2-Mod-Manager/issues/8)，2026-12-08，用户「全部按推荐」+ Q15 修订）；决策以该票结论评论为事实来源。#3 汇编时并入原型（#19）产物与定案建议 C1–C6；2026-12-10 结合反编译与原型收口（提交 `492ccb2`、`4d6567d`）完成 #19 阶段 1d 收口回写（#19 已结案关闭；定案 L23–L26 已落实，纯配置型动作包证伪移出第一档，其余未实测项移交建设地图，见 §11）。
- **最后核对**：2026-12-10（交叉校对记录见 [docs/specs/crosscheck-v1.md](crosscheck-v1.md)）。
- **依据的决策票号**：#8（本文档）、#18（skill 范围、产物与内容边界）、#20（mod.json 规范）、#16（依赖与冲突）、#6（启动器需求，含补充决定）、#12（启动器技术栈，决策记录 docs/adr/0001-launcher-stack.md）、#3（定案 B7 / B8、C1–C6、L23–L26）、#19（原型与阶段 1d 收口，已结案关闭）。
- **上游**：[docs/specs/mod-json-v1.md](mod-json-v1.md)（产物合规依据，#20）。
- **下游**：skill 原型（#19 已结案关闭，参考实现在 `.agents/skills/sfm2-mod-kit/`）、启动器校验器（#10 已结案关闭）、建设地图（实现）。
- **读者**：独立开发者本人与编码代理（skill 的直接用户）。事实依据见 `docs/research/` 下各笔记，本文不重复证据。

## 1 一句话定位

skill 是一个标准 Agent Skill 包（`sfm2-mod-kit`），在用户自己的编码代理中运行：输入自然语言描述与可选素材，产出一个合规的 mod 包目录（过 `schemas/mod-json/v1.schema.json` 与 mod-json-v1 §6 校验）加一份只存本地的校验报告。启动器不内置它；产物只落在用户本地的输出目录（由用户在启动器里导入 mod 库），不上传、不分发。

## 2 范围

三档支持范围（#18 定，#8 修订第一档）：

| 档 | 内容类型 | 状态 | 前提 |
| --- | --- | --- | --- |
| 第一档 | 任务 v1（`custom-missions-v1`）、任务 v2（`custom-missions-v2`）、翻译包、贴图包 | 必做 | 不需要 Unity；可离线校验 |
| 第二档 | 服装 descriptor + 改现成 GLB（不从零建模）；功能插件（基于参考工程生成小插件，必须过「编译 + 日志」回路） | 在同一个 skill 里预留位置，原型通过后逐个补 | 需要用户提供素材 / 本机 .NET SDK；服装档可能需要 Blender（是否必需交建设地图实测） |
| 第三档 | 完整新地图、动作包（`more-actions`，含原设想的「纯配置型动作包」）、界面 mod | 不做 | 经反编译确认（`docs/research/moreactions-discovery-logic.md`，提交 `492ccb2`），MoreActions 1.7.1 静默跳过无 `bundle`/`clipAsset` 的 `action.json`，「纯配置型动作包」不成立（#3 定案 L24，不再保留「实验性」并移出第一档）；`more-actions` 须带 Unity AssetBundle + `clipAsset`，整体归第三档不做。对**已有**动作包，skill 仍提供离线校验（含 L25 `E_MORE_ACTIONS_INERT`）、手动安装指引（L26）与日志判读（`judge_log.py`），见 `references/more-actions-config.md`。地图只留制作流程指引；界面 mod 属第二阶段 |

- 现成地图包**不进 skill**：由启动器的导入向导处理（#6 已定）。skill 的知识库只记两种地图格式的校验点（bundle 文件头、stageType 唯一）。
- 产物只能是 mod-json-v1 §4 对照表里的格式，v1 不设自定义格式。

## 3 结构与安装位置

规范位置：仓库根 `.agents/skills/sfm2-mod-kit/`（仓库里只有这一份；整个目录可拷走，不依赖仓库的 `examples/`）。

```
.agents/skills/sfm2-mod-kit/
├─ SKILL.md          ≤ 300 行（当前 147 行），只写路由（用户要什么 → 走哪个事实卡）与通用流程
├─ references/       每种内容类型一张事实卡（见 §8）
├─ scripts/          共用脚本：doctor.py、校验器等
└─ assets/           模板与样板（见 §9）
```

宿主发现位置：

| 宿主 | 位置 | v1 保障 |
| --- | --- | --- |
| DSH、Codex、Cursor、Gemini、OpenCode | `.agents/skills/sfm2-mod-kit/` 直接发现 | DSH 保证可用；其余只给位置，不测试 |
| Claude Code | 另放到 `.claude/skills/`（拷贝或目录联接） | 只给位置 |
| DSH 双路径 | DSH 同时读 `.dsh/skills` 与 `.agents/skills`，文档提醒**不要两处都放** | — |

DSH 的四条约束（依据 `docs/research/dsh-skill-discovery.md`）：

1. 目录注入只取 frontmatter 的 `name` + `description`，`description` 截到 500 字符 → 必须写 500 字符以内。
2. `compatibility` 与 `allowed-tools` 在 DSH 被忽略 → 外部依赖只能靠 doctor.py 自检兜底。
3. 脚本命令在 SKILL.md 里要写带 skill 目录的完整路径（执行时工作目录是代理的 cwd，不是 skill 目录）。
4. frontmatter 的 `name` 与目录名保持一致（`sfm2-mod-kit`）。

## 4 工具链与自检

| 项 | 决定 |
| --- | --- |
| 脚本语言 | Python 3.12（本机 3.12.10） |
| 第三方依赖 | 只有 `jsonschema` 一个 |
| 外部工具 | 功能插件档：dotnet SDK ≥ 6 + 本机 BepInEx/interop（引用副本 `BepInEx/core/*.dll` + `BepInEx/interop/*.dll`，`Private=false`，`dotnet build` 即可，不用 NuGet，不用 `BepInEx.Templates`）；服装档：可能需要 Blender（是否必需交建设地图实测） |

doctor.py 自检（SKILL.md 第一步先跑）：

| 检查项 | 哪一档需要 | 缺项行为 |
| --- | --- | --- |
| Python | 所有档 | 一行安装指引 |
| jsonschema | 所有档 | 一行安装指引（`pip install jsonschema`）；原型做法（#19 阶段 1b）：缺 jsonschema 时由代理在输出目录自建 venv 安装，不装全局、不改系统设置（「不自动安装」= 不装进全局或系统环境，#3 负责人定案，2026-12-08，见 §4 的原则） |
| dotnet SDK ≥ 6 | 仅功能插件档 | 一行安装指引 |
| BepInEx/interop 目录 | 仅功能插件档 | 提示先在已改装副本上运行一次 BepInEx |
| Blender | 仅服装档 | 一行安装指引 |

原则：缺什么给一行安装指引，**不自动安装**——「不自动安装」指不装进全局或系统环境；允许代理在输出目录内新建虚拟环境（venv）并只往里装 jsonschema（SKILL.md 已如此做；#3 负责人定案，2026-12-08）。

## 5 校验器规范

- **校验对象**：① `mod.json`（`schemas/mod-json/v1.schema.json`，draft 2020-12，本机已验证 `npx --yes ajv-cli@5` 可用）叠加 mod-json-v1 §6 条款（Schema 之外的手写规则约 42 条，与启动器各写一份）；② 内容文件按事实卡的字段表——**内容内部规则只由 skill 校验器查**；③ 红线机检两项——`explicitContent` 与 `saveRisk` 必填；包内只允许 mod-json-v1 §4「文件类型白名单」列出的文件类型。
- **输出**（标准输出一份 JSON）：

| 字段 | 含义 |
| --- | --- |
| `ok` | 无错误为 true |
| `errors` | 数组，每条含稳定错误码、严重度、路径、中文说明 |
| `warnings` | 同结构的警告数组 |
| `needsInGame` | 备注级（级别用词统一叫「备注」；JSON 字段仍叫 needsInGame，Markdown 报告标题仍写「需进游戏验证 / 用户确认」）：只能进游戏验证的项 |
| `checksRun` | 本次跑过的检查清单 |

- **退出码**：0（无错误）/ 1（有错误）/ 2（工具自身失败：参数错误、jsonschema 不可用、报告目录落在包内等；#3 定案 C1）。2 把「工具坏了」和「包不合格」分开，自动化只看退出码就能分清。工具自损码的命名与含义见下文（L20、L21）。
- **报告**：上述 JSON 加一段 Markdown 摘要，写在包目录之外的 `reports/`，包目录保持纯净。
- **与启动器校验的关系**（#3 定案 B7、B8）：共享同一份 JSON Schema 与同一个用例集——用例集放 `schemas/mod-json/cases/`，从零建起，终态共 **110 条**（**valid 42 / invalid 68**，以该目录 `README.md` 为准；校验器终值 **`0.2.7`**，提交 `4d6567d`；另有 6 条工具自损 CLI 自测与 `judge_log.py` **6 条离线合成日志自测** PASS）。阶段 1d 收口新增 `valid/more-actions-bundle`、`valid/more-actions-with-plugin`、`invalid/more-actions-inert`、`invalid/more-actions-inert-empty`（原 `valid/more-actions-config` 订正为 `invalid/more-actions-inert`）。启动器第 7 轮（`prototypes/launcher/README.md`）对 110 条用例的双侧核对结果为 **MATCH 79 / MISMATCH 0 / NO_CHECK 31 / 0 条 `notWarnings` 违规**（valid 42/42，invalid 48/68，其余 20 条为任务 v1 字段级规则、按 M16 只由 skill 查）。改一条规则前先加用例、再改实现。Schema 之外每个实现各写一份手写规则（约 42 条；C# / Python 两份实现在纯 Schema 层对 101 条用例 98 条结论一致，3 条差异全在解析层，见 `docs/research/probe-jsonschema-net.md`）。解析层要求两边相同：严格 UTF-8 解码、拒绝 BOM、拒绝重复键。没有共享代码的约束（skill 用 Python，启动器用 C#，#12）。
- **用例集格式**（`schemas/mod-json/cases/cases.json`，#19 阶段 1f / 1d）：每条用例的 `expect` 列**必须出现**的码（valid：`warnings` / `needsInGame`；invalid：`errors` 恰好相等），另有两个可选字段 `expect.notWarnings` / `expect.notNeedsInGame` 列**不许出现**的码（「不发」方向，valid、invalid 都能写；现 **19 条**用例带「不发」断言），用来钉住 must-include 查不出多发的盲区。断言口径仍是 must-include + not，不是精确相等（L9 不变）。硬依赖的正反用例还没有——Python 读不了 `BepInDependency`，两边预期不同；用例集需要一个「按实现分期望」的格式（例如 `expectByImpl`）和第四个带硬依赖的真实夹具，交建设地图。
- skill 产出的 mod.json 必须同时过 Schema 与 mod-json-v1 §6 条款校验；0 错误才算「生成完成」。
- 用词对应「检查结果三档」的前两档：`errors` = 错误，`warnings` = 警告。校验器没有「提示」档；`needsInGame` 不是错误也不是警告，不算一档，统一叫「备注」（#3 负责人定案，2026-12-08）。
- **错误码清单规则（#3 负责人定案 L15）**：校验器会发出的每一个码都必须列在 `.agents/skills/sfm2-mod-kit/references/error-codes.md`（码名、档位、触发条件、修法）；加新码先补这份文档再改实现，删码同步删文档。启动器的错误码与本文件同名（见 docs/specs/launcher-requirements-v1.md M16）。**L19 / L25 / L26**：`error-codes.md` 是两份实现**共用**的登记表，带「发出方」列；L25 补入两边共享的 `E_MORE_ACTIONS_INERT`，L26 补入启动器独有的 `W_CONTENT_MANUAL_INSTALL`（连同导入期独有的 5 个码、`E_TOOL_ARGS`、`N_PLUGIN_NATIVE_DLL`、`N_PLUGIN_DLL_UNREADABLE` 共 9 个；启用期 / 规则表的码不进表）。`test_cases.py` 第 6 项机检用 `ast` 扫三个脚本会发出的码，与 `references/error-codes.md` 双向比对。登记表终值（2026-12-10，提交 `4d6567d`）：**102 行、124 个码 = 只由 skill 发 47 / 两边都发 68 / 只由启动器发 9**（启动器第 7 轮 77 码核对 0 漏登、0 级别冲突、0 发出方冲突）。
- **工具自损码（#3 负责人定案 L20、L21）**：`E_TOOL_` 前缀 = 工具自损 = 退出码 2；工具自损不是包的问题，不进校验结论。`E_TOOL_ENV` 不拆码，含义 =「调用方给的外部输入不存在或无效」——skill 一侧 = 环境变量 `SFM2_MOD_JSON_SCHEMA` 指的 schema 文件不存在、读不出或自身不合法（给了值就必须能用，不悄悄退回仓库里的 schema）；启动器一侧 = `--game` 或环境变量给的游戏目录不存在。skill 的 argparse 用法错没有码、退出码 2；启动器的用法错 = `E_TOOL_ARGS`。

## 6 生成约定

- 任务默认生成 **v1**（单个 JSON、可静态校验、有热重载）；逻辑复杂或要用 v2 的脚本 API 时才生成 v2，生成前向用户说明一句。
- 文档写明：v1 / v2 插件互斥（同挂会互相覆盖任务 UI）；「只装 v2 + CM1 Emulator 跑 v1」这条路线**未实测**。
- 内容红线（#18 四条硬规则）写死在 SKILL.md，不逐次询问：
  1. 不生成涉及未成年角色或非自愿情节的性内容。
  2. `explicitContent`、`saveRisk` 如实填写（任务包、服装包 `saveRisk` 默认 true）。
  3. 产物不含游戏自带资产（贴图、模型、音频）。
  4. 第三方素材必须有可再分发的来源说明，否则不用。
- 红线的机检两项见 §5；其余红线靠 SKILL.md 约束与人工审查。

## 7 验证回路（五步）

| 步 | 谁做 | 输入 | 输出 | 失败怎么办 |
| --- | --- | --- | --- | --- |
| 1 生成 | skill | 自然语言 + 可选素材（PNG / GLB / 字体 / 文本表） | 包目录草稿；不从游戏副本提取资产 | 按事实卡重问用户或改模板 |
| 2 静态校验 | 校验器 | 包目录 | stdout JSON + 报告；0 错误才算「生成完成」 | 代理按错误码修正后重跑 |
| 3 导入并启用 | 用户 | 输出目录 | 启动器里导入；skill 不写游戏目录、不建链接 | 启动器做出之前（#19 原型期），skill 打印按 mod-json-v1 §5 写的部署命令，由用户手动执行 |
| 4 游戏内触发 | 用户 | — | 玩到触发点后退出游戏 | — |
| 5 日志判读 | skill | 本次 `BepInEx/LogOutput.log` | 按「每种内容类型的关键行表」判读并写进校验报告；判读不了的列入 `needsInGame`，由用户口头确认 | — |

skill 自己不启动游戏。

现状（2026-12-10，提交 `4d6567d`）：`references/log-lines.json` 共 **35 条模式**，其中 **11 条标 `verified`**——BepInEx 全局 2 条（Chainloader initialized / startup complete）；Custom Missions 1.x 3 条（宿主被加载、`Found N files in CustomMissions`、逐个列出 `CustomMissions\<文件>.json`，已在真实日志抽样及 #10 / #19 进游戏第 1/2 轮 Run 2 `Found 8 files` 实测证成）；Custom Missions v2 2 条（宿主被加载、Load Font）；MoreActions / Bicycle 4 条（`MORE_ACTIONS_READY`、`ACTION_BUNDLES_DISCOVERED`、`ACTION_BUNDLES_READY`、`BICYCLE_READY`，由反编译确认并与真实副本实测日志比对）。其余 **24 条标 `unverified`**（包含反编译已确认代码路径但未见真实含包样本的 `ACTION_BUNDLE_CLIP_READY`、`ACTION_PACK_REJECTED`、`ACTION_BUNDLE_IMPORT_FAILED`，以及各格式的推测失败行与其它宿主加载行），诚实留待建设地图 / 实机阶段收集真实日志样本后回填。

| 格式代码 | 日志关键行 | 判读结论 | 状态 |
| --- | --- | --- | --- |
| custom-missions-v1（成功） | `Loading [Custom Missions <版本>]`；`Found <N> files in CustomMissions`；`CustomMissions\<文件>.json`（逐个列出被读取的任务文件） | 宿主被加载、本包的任务文件被读到 | **已验证**（真实抽样 + #10 / #19 进游戏第 1/2 轮 Run 2 `Found 8 files` 证成；游戏内目视与坐标效果仍需用户确认） |
| custom-missions-v1（失败） | 宿主或 .json 相关的 Error / Fatal 行 | 任务没被读到或条件不成立 | 未验证（推测；等真实失败样本） |
| custom-missions-v2 | `Loading [Custom Missions v2 <版本>]`、`Load Font`（已验证）；项目加载行（推测） | v2 读到本包项目 | 部分已验证（宿主加载已验证；项目加载行待真实样本） |
| more-actions（已验证行） | `MORE_ACTIONS_READY version= packs=`、`ACTION_BUNDLES_DISCOVERED bundles=`、`ACTION_BUNDLES_READY actions= ring= replacements=`、`BICYCLE_READY` | 宿主或自带插件就绪；Bicycle 型包在 `packs=0` 下通过 `BICYCLE_READY` 判读为 `undetermined` 提示人工核对，不误判失败 | **已验证**（反编译确认 + 真实副本 `packs=0` 日志比对） |
| more-actions（待实包日志行） | `ACTION_BUNDLE_CLIP_READY id= clip=`（成功注册单个 clip）；`ACTION_PACK_REJECTED file= reason=`、`ACTION_BUNDLE_IMPORT_FAILED file= asset=`（失败） | 动作包被发现并注册 clip / 被宿主拒绝或导入失败 | **反编译确认，未见真实含包日志样本**（`unverified`，移交建设地图收集真实样本） |
| translation / texture-replacer / cosplay-* / sfmpoc-map / customstage / anim-replacer | 宿主加载行、报错行（推测 / DLL 字符串） | 宿主被加载 / 本包内容被读到 | 未验证（移交建设地图实机收集） |

`judge_log.py`（结论 `pass` / `fail` / `undetermined`，退出码 `0` / `1` / `2`）已在提交 `4d6567d` 补齐对 `more-actions` 计数的专项判定并通过 **6 条离线合成日志自测**；其退出码约定升格为正式规范交建设地图 / 负责人拍板（见 §11）。

## 8 知识库（references/）

每种内容格式一张事实卡。事实卡模板：

| 区块 | 内容 |
| --- | --- |
| 卡首 | 同步日期 + 来源（`docs/research/` 笔记路径，带行号） |
| 字段表 | 该格式包内文件的必填 / 可选字段与取值 |
| 校验点 | 离线可查的规则（含 bundle 文件头、stageType 唯一这类跨包点） |
| 日志关键行 | 该格式在 `LogOutput.log` 的成功 / 失败特征行（已验证行见 `references/log-lines.json`，其余未验证格式由建设地图 / 实机阶段收集真实日志后回填） |
| 已知坑 | 如 v1/v2 同挂互斥、`reset` 默认 true 等 |
| 出处 | 每条事实指向 `docs/research/` 的具体笔记 |

人工同步规则：调研笔记更新时，在**同一个提交**里同步事实卡；不自动抓网页。

不进仓库的东西：

- 任何提取资产；游戏派生知识（枚举、状态名、资源名）不打包。
- 插件档的 API 表：运行时从本机 interop 生成临时索引，具体工具移交建设地图实测。
- 事实卡只放公开的格式文档与字段表（即 `docs/research/` 的结论）。

## 9 模板清单（assets/）

| 模板 | 用途 |
| --- | --- |
| mod.json 样板 | 所有包的清单起点 |
| 任务 v1 JSON 样板 | `custom-missions-v1` |
| 任务 v2 骨架 | `custom-missions-v2`（`.code` + `meta.json`） |
| 翻译 JSON 样板 | 翻译包文本表 |
| 插件工程模板 | csproj + Plugin.cs（net6.0，引用副本 interop，`Private=false`） |

仓库的 `examples/` 只作文档示例，skill 不依赖它。

## 10 与下游的衔接（2026-12-10 收口现状）

- **#19 skill 原型 → 已结案关闭，参考实现在 `.agents/skills/sfm2-mod-kit/`**：`SKILL.md` 147 行，已交出 `doctor.py`、校验器 **`0.2.7`**（`4d6567d`）、用例集测试脚本（110 条用例：valid 42 / invalid 68；19 条带 `notWarnings`/`notNeedsInGame` 断言）、日志判读脚本 `judge_log.py`（6 条离线合成日志自测 PASS）、任务 v1 生成器、部署命令打印脚本（含 L26 独立动作包不建联接提示）与各格式的事实卡（含订正后的 `references/more-actions-config.md`）；3 个盲测任务包生成并过离线校验（2–4 分钟），且 Custom Missions 1.x 文件符号链接读取经进游戏第 1/2 轮 Run 2 `Found 8 files` 证成；`references/error-codes.md` 终值 102 行 / 124 码（skill 47 / 两边 68 / 启动器 9）。
- **#10 启动器原型 → 已结案关闭，参考实现在 `prototypes/launcher/`**：第 7 轮（`2a4568d`、`4d6567d`）完成 L25 / L26 落地与双侧对齐，专项验收 14/14 PASS，110 条用例 **MATCH 79 / MISMATCH 0 / NO_CHECK 31 / 0 条 `notWarnings` 违规**，77 启动器码 vs 124 登记码 0 漏登 0 冲突。
- **#3 规格汇编 → 本文档已收口定稿**；校对记录见 `docs/specs/crosscheck-v1.md`。
- **建设地图** → 事实卡、校验器、模板以原型为基础继续建，不另起炉灶，并承接 §11 列出的待实测 / 待决定项。

## 11 尚未定案与已关闭项

移交建设地图 / 实机阶段的未决项（本文不预设结论）：

| 项 | 现状 | 等谁 / 等什么证据 | 落在哪 |
| --- | --- | --- | --- |
| 服装档是否真的离不开 Blender | 写「可能需要」 | 建设地图实测（第二档实施时） | §2 第二档、§4 |
| interop 临时索引工具的具体形态 | 只定了「运行时从本机 interop 生成临时索引，不进仓库」 | 建设地图实测（第二档功能插件实施时） | §8 |
| 真实含包动作包日志样本与其余未验证格式日志行 | `log-lines.json` 35 条里 24 条仍 `unverified`（含反编译确认的 `ACTION_BUNDLE_CLIP_READY` / `ACTION_PACK_REJECTED` / `ACTION_BUNDLE_IMPORT_FAILED`，以及 v2 项目加载 / 贴图 / 地图 / 服装 / 动画替换行） | 建设地图 / 实机阶段收集真实 `LogOutput.log` 样本 | §7 |
| 任务包游戏内目视与真实坐标效果确认 | Custom Missions 1.x Run 2 已证成宿主读到任务文件，游戏内触发与坐标目视效果未在此阶段逐一验收 | 建设地图 / 用户实机确认 | §7 |
| `judge_log.py` 结论与退出码升格为正式规范 | 原型已有实现（`pass` / `fail` / `undetermined`，退出码 0 / 1 / 2）并通过 6 条离线合成日志自测 | 建设地图 / 负责人拍板 | §7 |
| 用例集「恰好相等」断言与硬依赖夹具 | v1 保持 must-include + `notWarnings`/`notNeedsInGame`（19 条） | 建设地图：实现 `expectByImpl`、固定 `SFM2_GAME_DIR` / `SFM2_GAME_VERSION` 并补第四个带硬依赖的真实夹具 | §5 |
| Claude Code 侧 `.claude/skills/` 用拷贝还是目录联接 | 未定，由使用者选择 | 使用者 | §3 |

已关闭 / 已回写（不再悬置）：

- 纯配置型动作包能否在游戏里生效 → **已关闭（#3 定案 L24，2026-12-10）**：反编译确认（`docs/research/moreactions-discovery-logic.md`，提交 `492ccb2`）MoreActions 1.7.1 静默跳过无 `bundle`/`clipAsset` 的 `action.json`；已移出第一档，动作包整体归第三档（不做），`references/more-actions-config.md` 与 `SKILL.md` 已订正（`4d6567d`），见 §2。
- 校验器错误码具体清单 → **已关闭（L15 / L19 / L25 / L26）**：终值 102 行 / 124 码（skill 47 / 两边 68 / 启动器 9）已定格在 `.agents/skills/sfm2-mod-kit/references/error-codes.md` 并由 `test_cases.py` 双向机检，见 §5。
- Custom Missions 1.x 成功加载特征行与 MoreActions 反编译关键行 → **已回写**：Run 2 `Found 8 files` 证成文件符号链接与 1.x 成功行；MoreActions 4 条计数/就绪行标 `verified`，3 条含包行按反编译结果录入并标 `unverified`，见 §7。
- 缺 jsonschema 时由代理在输出目录自建 venv → **已定（2026-12-08，L10）**：允许；「不自动安装」= 不装进全局或系统环境，见 §4。
