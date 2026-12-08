# skill 工具链规范 v1（票 #8）

- **状态**：已定稿（票 [#8](https://github.com/mm-zcx/SecretFlasherManaka2-Mod-Manager/issues/8)，2026-12-08，用户「全部按推荐」+ Q15 修订）。决策以该票结论评论为事实来源。
- **上游**：[docs/specs/mod-json-v1.md](mod-json-v1.md)（产物合规依据，#20）；skill 范围与内容边界（#18）；依赖与冲突规则（#16）；启动器需求（#6，含补充决定）；启动器技术栈（#12，决策记录 docs/adr/0001-launcher-stack.md）。
- **下游**：skill 原型（#19）、启动器校验器（#10）、规格汇编（#3）。
- **读者**：独立开发者本人与编码代理（skill 的直接用户）。事实依据见 `docs/research/` 下各笔记，本文不重复证据。

## 1 一句话定位

skill 是一个标准 Agent Skill 包（`sfm2-mod-kit`），在用户自己的编码代理中运行：输入自然语言描述与可选素材，产出一个合规的 mod 包目录（过 `schemas/mod-json/v1.schema.json` 与 mod-json-v1 §6 校验）加一份只存本地的校验报告。启动器不内置它，产物只落在本地 mod 库，不上传、不分发。

## 2 范围

三档支持范围（#18 定，#8 修订第一档）：

| 档 | 内容类型 | 状态 | 前提 |
| --- | --- | --- | --- |
| 第一档 | 任务 v1（`custom-missions-v1`）、任务 v2（`custom-missions-v2`）、翻译包、贴图包 | 必做 | 不需要 Unity；可离线校验 |
| 第一档 | 纯配置型动作包（`more-actions` 只有 `action.json`、不带 bundle） | **实验性** | #19 先实测能否生效；验证通过前 skill 只生成和校验，并在产物中注明「未验证」 |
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
| jsonschema | 所有档 | 一行安装指引（`pip install jsonschema`） |
| dotnet SDK ≥ 6 | 仅功能插件档 | 一行安装指引 |
| BepInEx/interop 目录 | 仅功能插件档 | 提示先在已改装副本上运行一次 BepInEx |
| Blender | 仅服装档 | 一行安装指引 |

原则：缺什么给一行安装指引，**不自动安装**。

## 5 校验器规范

- **校验对象**：① `mod.json`（`schemas/mod-json/v1.schema.json`，draft 2020-12，本机已验证 `npx --yes ajv-cli@5` 可用）叠加 mod-json-v1 §6 条款；② 内容文件按事实卡的字段表；③ 红线机检两项——`explicitContent` 与 `saveRisk` 必填；包内只允许 mod-json-v1 §4 列出的文件类型（§6）。
- **输出**（标准输出一份 JSON）：

| 字段 | 含义 |
| --- | --- |
| `ok` | 无错误为 true |
| `errors` | 数组，每条含稳定错误码、严重度、路径、中文说明 |
| `warnings` | 同结构的警告数组 |
| `needsInGame` | 只能进游戏验证的项 |
| `checksRun` | 本次跑过的检查清单 |

- **退出码**：0（无错误）或 1。
- **报告**：上述 JSON 加一段 Markdown 摘要，写在包目录之外的 `reports/`，包目录保持纯净。
- **与启动器校验的关系**：共享「JSON Schema + 测试用例集」——用例集放 `schemas/mod-json/cases/`（合法、非法各一组，从现有 7 个边界用例起步）；两边的实现各写一份（skill 用 Python，启动器用 C#，见 #12），没有共享代码的约束。以后新增规则先加用例、再改实现。
- skill 产出的 mod.json 必须同时过 Schema 与 mod-json-v1 §6 条款校验；0 错误才算「生成完成」。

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

skill 自己不启动游戏。**「每种内容类型的关键行表」此处只留占位**：内容由 #19 原型期逐格式实测后回填（表格式：格式代码 / 日志关键行 / 判读结论）。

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

## 10 留给下游

- **#19 skill 原型**：实测无 bundle 的 `action.json` 能否生效（决定纯配置型动作包是否摘掉「实验性」）；Blender 是否必需；interop 临时索引工具的形态；回填 §7 的「每种内容类型的关键行表」；3 个描述的成败与失败点清单。
- **#10 启动器原型**：启动器一侧的校验器（C# 实现）与 `schemas/mod-json/cases/` 用例集对齐。
- **#3 规格汇编**：把本文档与 mod-json-v1、launcher-requirements-v1 交叉校对。

## 11 尚未定案

以下条目决策评论未覆盖，本文不预设结论：

- 纯配置型动作包能否在游戏里生效 → #19 实测；通过前保持「实验性」标注。
- 服装档是否真的离不开 Blender → #19 实测。
- interop 临时索引工具的具体形态 → #19 实测。
- 「每种内容类型的关键行表」的内容 → #19 实测后回填 §7。
- Claude Code 侧 `.claude/skills/` 用拷贝还是目录联接的维护方式 → 未定，由使用者选择。
- 校验器错误码的具体清单 → 随 #19 原型建立，本文只定结构（稳定错误码 + 严重度 + 路径 + 中文说明）。
