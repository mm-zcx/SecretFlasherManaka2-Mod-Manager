# skill 工具链规范 v1（票 #8）

- **版本**：v1.0（汇编稿，票 #3）。
- **状态**：已定稿（票 [#8](https://github.com/mm-zcx/SecretFlasherManaka2-Mod-Manager/issues/8)，2026-12-08，用户「全部按推荐」+ Q15 修订）；决策以该票结论评论为事实来源。#3 汇编时并入原型（#19）已经做出的东西与负责人的定案建议 C1–C6；纯配置型动作包、Blender、interop 工具、日志关键行表四项本张地图内没有可测样本，仍是尚未定案（§11）。
- **最后核对**：2026-12-08（交叉校对记录见 [docs/specs/crosscheck-v1.md](crosscheck-v1.md)）。
- **依据的决策票号**：#8（本文档）、#18（skill 范围、产物与内容边界）、#20（mod.json 规范）、#16（依赖与冲突）、#6（启动器需求，含补充决定）、#12（启动器技术栈，决策记录 docs/adr/0001-launcher-stack.md）、#3（定案 B7 / B8、C1–C6）、#19（原型发现，回填 §5、§7、§10）。
- **上游**：[docs/specs/mod-json-v1.md](mod-json-v1.md)（产物合规依据，#20）。
- **下游**：skill 原型（#19，参考实现在 `.agents/skills/sfm2-mod-kit/`）、启动器校验器（#10）、建设地图（实现）。
- **读者**：独立开发者本人与编码代理（skill 的直接用户）。事实依据见 `docs/research/` 下各笔记，本文不重复证据。

## 1 一句话定位

skill 是一个标准 Agent Skill 包（`sfm2-mod-kit`），在用户自己的编码代理中运行：输入自然语言描述与可选素材，产出一个合规的 mod 包目录（过 `schemas/mod-json/v1.schema.json` 与 mod-json-v1 §6 校验）加一份只存本地的校验报告。启动器不内置它；产物只落在用户本地的输出目录（由用户在启动器里导入 mod 库），不上传、不分发。

## 2 范围

三档支持范围（#18 定，#8 修订第一档）：

| 档 | 内容类型 | 状态 | 前提 |
| --- | --- | --- | --- |
| 第一档 | 任务 v1（`custom-missions-v1`）、任务 v2（`custom-missions-v2`）、翻译包、贴图包 | 必做 | 不需要 Unity；可离线校验 |
| 第一档 | 纯配置型动作包（`more-actions` 只有 `action.json`、不带 bundle）。注意：手头仅有的两个样本（自行车插件自带的 `Bicycle/action.json`、`BicycleSeatUse/action.json`）是该插件自己动作的调参覆盖，动作本体由它的 DLL + bundle 提供，不是独立动作包——证据只支持「MoreActions 接受只有 action.json 的描述符」，不支持「没有插件的动作包也能被发现并生效」 | **实验性** | 目前**没有可测样本**；#19 进游戏验证（在没有 DLL 的插件目录下放 `Actions/<名>/action.json`，如 `{"nativeKind":"<原版动作名>"}`，看日志是 `ACTION_BUNDLES_DISCOVERED` / `MORE_ACTIONS_READY packs=` 的计数里出现，还是 `ACTION_PACK_REJECTED file=`）；验证通过前 skill 只生成和校验，并在产物中注明「未验证」 |
| 第二档 | 服装 descriptor + 改现成 GLB（不从零建模）；功能插件（基于参考工程生成小插件，必须过「编译 + 日志」回路） | 在同一个 skill 里预留位置，原型通过后逐个补 | 需要用户提供素材 / 本机 .NET SDK；服装档可能需要 Blender（是否必需在 #19 实测） |
| 第三档 | 完整新地图、带 bundle 的动作包、界面 mod | 不做 | 地图只留制作流程指引；界面 mod 属第二阶段 |

- 现成地图包**不进 skill**：由启动器的导入向导处理（#6 已定）。skill 的知识库只记两种地图格式的校验点（bundle 文件头、stageType 唯一）。
- 产物只能是 mod-json-v1 §4 对照表里的格式，v1 不设自定义格式。

## 3 结构与安装位置

规范位置：仓库根 `.agents/skills/sfm2-mod-kit/`（仓库里只有这一份；整个目录可拷走，不依赖仓库的 `examples/`）。

```
.agents/skills/sfm2-mod-kit/
├─ SKILL.md          ≤ 300 行，只写路由（用户要什么 → 走哪个事实卡）与通用流程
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
| 外部工具 | 功能插件档：dotnet SDK ≥ 6 + 本机 BepInEx/interop（引用副本 `BepInEx/core/*.dll` + `BepInEx/interop/*.dll`，`Private=false`，`dotnet build` 即可，不用 NuGet，不用 `BepInEx.Templates`）；服装档：可能需要 Blender（是否必需 #19 实测） |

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
- **与启动器校验的关系**（#3 定案 B7、B8）：共享同一份 JSON Schema 与同一个用例集——用例集放 `schemas/mod-json/cases/`，从零建起，现 107 条（合法 41 / 非法 66，以该目录的 README.md 为准；另有 6 条工具自测，`test_cases.py` 共 118 条 PASS——终值；#19 阶段 1d–1f：`bundle-bad` 移为 valid `warn-bundle-version-mismatch`，新增 invalid `bundle-not-unityfs`、`bundle-size-mismatch`、`filetype-bytes-not-allowed`，valid `ok-plugin-pdb`、`warn-plugin-dll-dep-undeclared`（L19 改名前叫 `warn-plugin-hard-dep-heuristic`）、`ok-plugin-toml`）；改一条规则前先加用例、再改实现。Schema 之外每个实现各写一份手写规则（约 42 条；C# / Python 两份实现在纯 Schema 层对 101 条用例 98 条结论一致，3 条差异全在解析层，见 docs/research/probe-jsonschema-net.md）。解析层要求两边相同：严格 UTF-8 解码、拒绝 BOM、拒绝重复键。没有共享代码的约束（skill 用 Python，启动器用 C#，#12）。
- **用例集格式**（`schemas/mod-json/cases/cases.json`，#19 阶段 1f）：每条用例的 `expect` 列**必须出现**的码（valid：`warnings` / `needsInGame`；invalid：`errors` 恰好相等），另有两个可选字段 `expect.notWarnings` / `expect.notNeedsInGame` 列**不许出现**的码（「不发」方向，valid、invalid 都能写；现 17 条用例带「不发」断言），用来钉住 must-include 查不出多发的盲区。断言口径仍是 must-include + not，不是精确相等（L9 不变）。硬依赖的正反用例还没有——Python 读不了 `BepInDependency`，两边预期不同；用例集需要一个「按实现分期望」的格式（例如 `expectByImpl`）和第四个带硬依赖的真实夹具，交建设地图。
- skill 产出的 mod.json 必须同时过 Schema 与 mod-json-v1 §6 条款校验；0 错误才算「生成完成」。
- 用词对应「检查结果三档」的前两档：`errors` = 错误，`warnings` = 警告。校验器没有「提示」档；`needsInGame` 不是错误也不是警告，不算一档，统一叫「备注」（#3 负责人定案，2026-12-08）。
- **错误码清单规则（#3 负责人定案 L15）**：校验器会发出的每一个码都必须列在 `.agents/skills/sfm2-mod-kit/references/error-codes.md`（码名、档位、触发条件、修法）；加新码先补这份文档再改实现，删码同步删文档。#19 阶段 1d 发现漏列 `W_NAME_LANG_MISSING`、`W_LANG_CASE`、`W_GAMEVERSIONS_LACKS_LOCAL`，已由 skill 侧补齐（提交 e32c0e3）。启动器的错误码与本文件同名（见 docs/specs/launcher-requirements-v1.md M16）。**L19（2026-12-08）**：error-codes.md 是两份实现**共用**的登记表，加「发出方」列；启动器导入期独有的 5 个码入表（`E_PLUGIN_HARD_DEP_UNDECLARED`、`E_DEP_RANGE_EXCLUDES_DLL_MIN`、`E_PLUGIN_GUID_DUP`、`W_PLUGIN_DLL_UNREADABLE`、`W_CONTENT_GATE_UNVERIFIED`），启用期 / 规则表的码不进表。码改名：`W_PLUGIN_HARD_DEP_HEURISTIC` → `W_PLUGIN_DLL_DEP_UNDECLARED`（旧名会诱导用户把可选依赖写成必装项），用例 `valid/warn-plugin-hard-dep-heuristic` 随之改名 `warn-plugin-dll-dep-undeclared`。落地方式（#19 阶段 1f）：`test_cases.py` 第 6 项机检——用 `ast` 扫三个脚本会发出的码，与 `references/error-codes.md` 双向比对。登记表终值（2026-12-08）：100 行、122 个码 = 只由 skill 发 47 / 两边都发 67 / 只由启动器发 8。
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

**「每种内容类型的关键行表」仍是占位**（#3 提前开工说明：等 #19 进游戏验证后回填）。现状（2026-12-08）：原型里已有 `references/log-lines.json`（30 条模式），其中标「已验证」的 7 条全部来自同一份真实 `LogOutput.log` 的抽样——BepInEx 自身 2 条（Chainloader initialized / startup complete）、Custom Missions 1.x 3 条（宿主被加载、Found N files、逐个列出任务文件）、Custom Missions v2 2 条（宿主被加载、Load Font）；其余 23 条（各格式的失败特征行、v2 的项目加载行、其它宿主的加载行）都是推测，一条真实样本都没见过。

| 格式代码 | 日志关键行 | 判读结论 | 状态 |
| --- | --- | --- | --- |
| custom-missions-v1（成功） | `Loading [Custom Missions <版本>]`；`CustomMissions\<文件>.json`（逐个列出被读取的任务文件） | 宿主被加载、本包的任务文件被读到 | 已有一份真实日志；等 #19 进游戏复验 |
| custom-missions-v1（失败） | 宿主或 .json 相关的 Error / Fatal 行 | 任务没被读到或条件不成立 | 等真实日志 |
| custom-missions-v2 | `Loading [Custom Missions v2 <版本>]`（已验证）；项目加载行（推测） | v2 读到本包项目 | 等真实日志 |
| more-actions | `MORE_ACTIONS_READY version= packs=`、`ACTION_BUNDLES_READY actions=`（DLL 字符串，未实测） | 动作包被发现 | 等进游戏 |
| translation / texture-replacer / cosplay-* / sfmpoc-map / customstage / anim-replacer | 宿主加载行、报错行（推测） | 宿主被加载 / 本包内容被读到 | 等进游戏 |

日志判读脚本的原型形态（`judge_log.py`：结论 `pass` / `fail` / `undetermined`，退出码 0 / 1 / 2）尚未定案，见 §11。

## 8 知识库（references/）

每种内容格式一张事实卡。事实卡模板：

| 区块 | 内容 |
| --- | --- |
| 卡首 | 同步日期 + 来源（`docs/research/` 笔记路径，带行号） |
| 字段表 | 该格式包内文件的必填 / 可选字段与取值 |
| 校验点 | 离线可查的规则（含 bundle 文件头、stageType 唯一这类跨包点） |
| 日志关键行 | 该格式在 `LogOutput.log` 的成功 / 失败特征行（#19 实测后回填） |
| 已知坑 | 如 v1/v2 同挂互斥、`reset` 默认 true 等 |
| 出处 | 每条事实指向 `docs/research/` 的具体笔记 |

人工同步规则：调研笔记更新时，在**同一个提交**里同步事实卡；不自动抓网页。

不进仓库的东西：

- 任何提取资产；游戏派生知识（枚举、状态名、资源名）不打包。
- 插件档的 API 表：运行时从本机 interop 生成临时索引，具体工具在 #19 实测。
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

## 10 与下游的衔接（2026-12-08 现状）

- **#19 skill 原型 → 进行中，参考实现在 `.agents/skills/sfm2-mod-kit/`**：已交出 doctor.py、校验器 0.2.6（终值，#19 阶段 1f 后）、用例集测试脚本、日志判读脚本、任务 v1 生成器、部署命令打印脚本与各格式的事实卡 / 说明；3 个盲测任务包都生成成功（2–4 分钟）。还没做的：进游戏验证与 §7 的回填、纯配置型动作包能否生效、Blender 是否必需、interop 临时索引工具的形态。
- **#10 启动器原型 → 进行中**：启动器一侧的 C# 校验器已与用例集交叉核对一次——方向一致 65 条；真分歧 2 条（`content[].path` 在 `plugins/` 下原型只警告；`authors` 重复与否规范自身含糊），两处已在 #3 定案并写进 mod-json-v1 §6；不可比 8 条（假 DLL 只有文件头，读不出元数据）改用真实编译的最小 DLL 夹具；启动器未查 26 条全是内容内部规则，按 B7 留给 skill。
- **#3 规格汇编 → 本文档已汇编**；校对记录见 docs/specs/crosscheck-v1.md。
- **建设地图** → 事实卡、校验器、模板以原型为基础继续建，不另起炉灶。

## 11 尚未定案

以下条目本张规格地图内没有可测样本或没有决策，本文不预设结论：

| 项 | 现状 | 等谁 / 等什么证据 | 落在哪 |
| --- | --- | --- | --- |
| 纯配置型动作包能否在游戏里生效 | 标「实验性」；**没有可测样本**——仅有的两个样本是自行车插件自带动作的调参覆盖（docs/research/map-loader-packages.md:186「纯配置型动作包成立」的推断偏强，见 docs/specs/crosscheck-v1.md N-04）；验证通过前 skill 只生成和校验，并注明未验证 | #19 进游戏：在没有 DLL 的插件目录下放 `Actions/<名>/action.json`（如 `{"nativeKind":"<原版动作名>"}`），看日志出现 `ACTION_BUNDLES_DISCOVERED` / `MORE_ACTIONS_READY packs=` 的计数，还是 `ACTION_PACK_REJECTED file=` | §2 第一档 |
| 服装档是否真的离不开 Blender | 写「可能需要」 | #19 实测 | §2 第二档、§4 |
| interop 临时索引工具的具体形态 | 只定了「运行时从本机 interop 生成临时索引，不进仓库」 | #19 实测 | §8 |
| 「每种内容类型的关键行表」的内容 | 占位；原型 `log-lines.json` 30 条里 23 条是推测 | #19 进游戏验证 | §7 |
| 日志判读脚本的结论与退出码（`undetermined`、退出码 2） | 原型做法 | 负责人（规范未定） | §7 |
| 用例集断言用「必须包含」还是「恰好相等」 | **已定（2026-12-08）**：v1 保持「必须包含」（少发会红）；多发的盲区用 `expect.notWarnings` / `expect.notNeedsInGame`「不发」断言钉住（#19 阶段 1f，现 17 条），口径仍是 must-include + not，不是精确相等 | 「恰好相等」交给建设地图，前提：测试脚本固定 `SFM2_GAME_DIR`、`SFM2_GAME_VERSION` 等环境变量 | §5 |
| 缺 jsonschema 时由代理在输出目录自建 venv | **已定（2026-12-08）**：允许；「不自动安装」= 不装进全局或系统环境，§4 已按此改写 | — | §4 |
| Claude Code 侧 `.claude/skills/` 用拷贝还是目录联接 | 未定，由使用者选择 | 使用者 | §3 |
| 校验器错误码的具体清单 | 随 #19 原型建立，现见 `.agents/skills/sfm2-mod-kit/references/error-codes.md` | #19 | §5 |
