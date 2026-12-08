# 调研笔记：Agent Skill 标准格式与各宿主支持差异

- **问题**：为「雷赛卡2」启动器的 AI 生成 mod 方案提供事实依据 —— Agent Skills 标准/格式、各宿主支持差异、skill 如何携带工具与校验器、第三方运行时产物类 skill 的先例、skill 说明写作要点。
- **日期**：2026-12-08
- **状态**：完成（广度优先，约 25 分钟内；未逐项实测各宿主）
- **方法**：一手来源优先（agentskills.io 规范、Claude/OpenAI/Cursor/Gemini 官方文档、DSH 本机实例），辅以一份做了逐宿主核对的开源调研（seanwinslow28/groundwork，2026-07-16）。

---

## 1. Agent Skills 标准与格式

### 1.1 开放标准（agentskills.io）

规范原文：<https://agentskills.io/specification>（可机器读版本 <https://agentskills.io/specification.md>）。标准「最初由 Anthropic 开发」，现为开放标准，clients 页确认 Claude Code、Codex、Cursor、Gemini CLI、GitHub Copilot/VS Code、Goose、OpenCode、Amp、Roo Code 等支持。

**目录结构**（scripts/、references/、assets/ 均为推荐约定，非强制）：

    skill-name/
    ├── SKILL.md          # 必需：frontmatter + Markdown 指令
    ├── scripts/          # 可选：可执行代码
    ├── references/       # 可选：按需加载的文档
    └── assets/           # 可选：模板、静态资源

**Frontmatter 字段**（出处：agentskills.io/specification）：

| 字段 | 必需 | 约束 |
| - | - | - |
| name | 是 | 1–64 字符，仅小写字母/数字/连字符，不首尾连字符、不连续连字符，**必须与目录名一致** |
| description | 是 | 1–1024 字符；写「做什么 + 什么时候用」，含关键词 |
| license | 否 | 许可证名或指向随包 LICENSE 文件 |
| compatibility | 否 | ≤500 字符；环境要求（目标产品、系统包、网络等）——**声明外部依赖（如 .NET SDK、Python）的规范位置** |
| metadata | 否 | string→string 任意键值 map |
| allowed-tools | 否 | 空格分隔的预批准工具；**Experimental，各实现支持不一** |

**渐进式披露**：启动时仅加载 metadata（~100 token）→ 激活时加载 SKILL.md 全文（建议 <5000 token / <500 行）→ 按需加载 scripts/references/assets。文件引用用相对路径、只一层深。

**校验器**：官方参考库 skills-ref validate ./my-skill（<https://github.com/agentskills/agentskills/tree/main/skills-ref>）。

**\$ARGUMENTS 不是标准字段**：它是 Claude Code 的扩展（见 1.3）。

### 1.2 DSH 的 skill 包格式

本机实例：C:\\Users\\mm-kzl\\.dsh\\profiles\\desktop\\node_modules\\dsh-mattpocock-skills-deck\\bundled-skills\\（27 个技能，同步自 <https://github.com/mattpocock/skills> v1.3.2）。

- 实例 frontmatter 仅 name + description 两字段（如 bundled-skills/research/SKILL.md），完全落在开放标准内。
- 该插件 README 明确：「frontmatter name: 与目录名一致，符合 **dsh-skill-filesystem 的 discoverRoot 校验**」——即 DSH 的 skill 文件系统加载器要求 name=目录名（与开放标准一致）。
- 观察到的加载行为（本会话）：DSH 在系统提示里只注入每个 skill 的 name+description 摘要（渐进披露第一层），由模型按需用 skill 工具加载全文；skill 正文可引用相对路径文件（如 writing-for-agents 引用 SKILL-MECHANICS.md）。
- 未找到：DSH 对 allowed-tools、compatibility 等可选字段的具体处理逻辑（需读 DSH 源码）。

### 1.3 与标准的差异（Claude Code 扩展面）

Claude Code 官方自述遵循 Agent Skills 标准并扩展（<https://code.claude.com/docs/en/skills>）：调用控制（disable-model-invocation）、子智能体执行（context: fork / agent:）、动态上下文注入（\`!\`command\`\`）、参数替换（\$ARGUMENTS / \$N / \${CLAUDE_SKILL_DIR} / \${CLAUDE_PROJECT_DIR}）、skill 级 hooks、allowed-tools 预批准。这些字段在标准之外，其他宿主大多静默忽略。

---

## 2. 各宿主支持差异

以下逐宿主结论主要引自 <https://raw.githubusercontent.com/seanwinslow28/groundwork/refs/heads/main/research/2026-07-16-skill-md-portability.md>（其每条标注官方一手来源，2026-07-16 抓取），关键条目我抽查了官方文档核对。

| 宿主 | 原生 SKILL.md | 项目/用户目录 | 手动 /name 调用 | 说明 |
| - | - | - | - | - |
| Claude Code | ✅（基线，扩展最多） | .claude/skills/、~/.claude/skills/、plugin；**跟随 symlink** | ✅ | frontmatter 的 name/description 在 Claude Code 里反而**可选**（缺省取目录名/首段）——但懒写会在别的宿主校验失败 |
| Codex CLI/IDE | ✅ | 仓库 .agents/skills/（CWD→repo root 逐级扫描）、用户 ~/.codex/skills 与 ~/.agents/skills | ✅（/skills、\$ 提及） | 只认 name/description；agents/openai.yaml sidecar 可声明调用策略与 **MCP 依赖**（dependencies.tools）；不读 .claude/skills/ |
| Cursor | ✅ | .agents/skills/、.cursor/skills/；**兼容直读 .claude/skills/ 与 .codex/skills/** | ✅ | 支持 disable-model-invocation、paths；与 Claude Code 最接近的 drop-in；hooks/子智能体存在但不与 skill frontmatter 挂钩 |
| Gemini CLI | ✅（v0.25–0.26 起默认开启，2026-01） | .gemini/skills/ / .agents/skills/（同层 .agents 优先），用户级 ~/.gemini/skills/ | ❌ 仅模型驱动激活 + **每次激活要用户同意**；/skills 仅管理用 | 只认 name/description；激活后 SKILL.md 入上下文、skill 目录加入允许路径；捆绑脚本执行需批准 |
| OpenCode | ✅ | 项目 .opencode/skills/；兼容 .claude/skills/、.agents/skills/（全局同）；单文件 skills/x.md 也行 | skill 工具按需加载 | 出处：<https://opencode.ai/docs/skills.md>；从当前目录向上扫描，深 6 层 |
| DSH | ✅（自有加载器 dsh-skill-filesystem） | 见 1.2 | skill 工具按需加载 | 标准内格式即可 |

**通用性结论**（事实层面）：

1. 一份**规范干净**（显式 name+description、只用标准字段 + compatibility）的 SKILL.md + scripts/references/assets，可以在 Claude Code、Codex、Cursor、Gemini CLI、OpenCode、DSH 直接被发现与自动调用——「拷一个 SKILL.md 就跨宿主失败」的旧说法对核心已不成立。
2. 会坏的只是扩展面：hooks、子智能体、动态注入、\$ARGUMENTS、allowed-tools 在 Claude 之外的宿主**静默失效**（未知 frontmatter 处理未定义，失败模式是沉默而非报错）。
3. 目录公约：.agents/skills/<name>/ 是 Codex/Cursor/Gemini 都读的唯一目录；Claude Code 官方文档未列 .agents/skills/（groundwork 做法：canonical .agents/skills/ + .claude/skills/ symlink，Claude 跟随 symlink）。Cursor 反向兼容直读 .claude/skills/。
4. 把 Claude 专属写法（\$ARGUMENTS、\`!\`cmd\`\`、hooks）写进 SKILL.md，在其他宿主会变成普通文本——跨宿主就避免使用，或用 compatibility 字段声明。

---

## 3. skill 如何携带工具

- **脚本分发**：scripts/ 目录随 skill 分发是标准做法，语言取决于宿主（Python/Bash/JS/TS/PowerShell 均见实践；OpenCode 示例用 .ts）。规范要求脚本自包含或明确声明依赖、错误信息友好（agentskills.io/specification）。Claude Code 用 \${CLAUDE_SKILL_DIR} 引用 skill 内脚本（Claude 专属）；跨宿主写法是「相对路径 + 正文给出完整命令行」。
- **模板/脚手架**：assets/ 放模板与配置样板；references/ 放按域拆分的参考文档（官方 best-practices 的 Pattern 1/2）。
- **校验器被 skill 调用**：官方 best-practices 模式是「脚本流水线 + 把校验器输出回喂给模型」，示例（pdf skill）：analyze_form.py 产出 JSON → validate_boxes.py 校验，返回 OK 或列出冲突 → 模型读冲突列表自行修正重跑。即：**校验器就是一个普通脚本，约定输出机器可读错误（列表/JSON），正文明确指示「跑它、把非 OK 输出当反馈修」**。官方还有 Convert plan to code → Validate → Iterate 工作流模式与可复制 checklist（best-practices "Workflows and feedback loops" 节）。
- **外部工具链依赖声明**：规范位置是 compatibility frontmatter（例：Requires Python 3.14+ and uv、Requires git, docker, jq, and access to the internet）。Codex 的 MCP 依赖可写 agents/openai.yaml；其余宿主 MCP 需各自另行配置。skill 正文也应自检依赖（如先跑 dotnet --version）。
- **二进制/大文件**：未找到规范层面对二进制随包的明确指引。可佐证的实践信号：minecraft-agent-skills 等包以纯文本源码为主，不在 skill 包里塞大二进制；「下载脚本 vs 随包」的官方对比未找到（列入未回答）。

---

## 4. 「为既有程序生成第三方运行时产物」的先例

**minecraft-agent-skills**（<https://github.com/jahrome907/minecraft-agent-skills>）：13 个 skill，覆盖 NeoForge/Fabric/Forge mod、Paper 插件、原版 datapack、资源包、测试、CI 发布。给模型准备了：版本基线说明、minecraft-testing（JUnit/MockBukkit/GameTests 测试回路）、minecraft-ci-release 发布管线、**「Bundled validators check file structure and common mistakes」**（自带校验器查结构与常见错误）；并区分「校验器能查的」与「需要真实构建/进游戏验证的」。安装表按宿主给不同目录（.agents/skills/ vs .claude/skills/），并警告装两份会重复。这是与本项目场景（为既有游戏生成数据包）最接近的公开先例。

**BepInEx skill**：存在社区分发的 bepinex skill（<https://skills.rest/skill/bepinex>：「Create, test, and manage BepInEx Unity game plugins with dependency checks」；亦见 <https://eliteai.tools/agent-skills/bepinex>）。说明「Unity 游戏插件生成」类 skill 已成规模出现；正文细节本次未抓取。

**MC-AI-Coding-Assistant-Tool**（<https://github.com/guguzea/MC-AI-Coding-Assistant-Tool>，中文）：让 Cursor/Claude Code 更好写 Minecraft 模组的完整工具包——非 SKILL.md 形态但同题（API 约束 + 工具包喂给编码代理）。

**有效性/失败模式**（证据有限，标注置信度）：
- 被证明有效的做法（minecraft-agent-skills 自述 + 官方 best-practices 支撑）：捆绑结构校验器、脆弱环节用低自由度「精确跑这个命令」写法、测试回路 skill、按宿主给安装说明。
- 常见失败（官方 best-practices 隐含 + 领域常识，**未找到系统性实证研究**）：无校验时模型幻觉 API/字段名；资源管线（贴图/音频打包）过于复杂导致出错——官方对「脆弱且易错的操作」的建议就是降低自由度、给死脚本。

---

## 5. 给 skill 写说明的官方要点

出处均为 <https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices> 与 agentskills.io 规范：

1. **description 是选择器**：模型在 100+ 个 skill 里靠 description 决定选谁；必须写「做什么 + 何时用 + 触发关键词」，反面例子「Helps with documents」（best-practices "description field" 节）。
2. **简洁**：默认假设模型已经很聪明，只写模型不知道的；每段要值它的 token 成本（"Concise is key"，含 50-token 好 vs 150-token 差对照例）。
3. **自由度分级**：脆弱/必须一致的操作给低自由度（精确脚本、别改命令）；多解法给高自由度文本指令（"Set appropriate degrees of freedom"）。
4. **篇幅与渐进加载**：SKILL.md <500 行 / body <5000 token；细料拆进 references/，>100 行参考文件加目录（best-practices；规范同）。
5. **脚本使用**：给脚本配确切命令行 + 输入/输出格式示例（best-practices "Utility scripts" 例）。
6. **反馈回路**：复杂任务用分步 workflow + 可复制 checklist；校验脚本输出错误列表回喂模型迭代（"Workflows and feedback loops" 节）。
7. **测试要求**：官方 checklist 要求至少 3 个评估、用 Haiku/Sonnet/Opus 多模型实测、真实场景实测（"Testing" 节）。
8. **本地经验**（DSH writing-for-agents skill，与官方一致）：description 是 context pointer，措辞决定触发的可靠性；触发词前置、一个分支一个触发词。

---

## 仍未回答的问题

1. DSH 对 allowed-tools/compatibility 等可选 frontmatter 字段的具体处理逻辑（需读 DSH 源码 dsh-skill-filesystem）。
2. 「skill 随包二进制 vs 下载脚本」的官方指引或成熟先例对比。
3. 「哪些做法被证明失败」的系统性实证综述（幻觉 API、资源管线复杂度）——只有零散社区信号。
4. Cursor 在 .claude/skills/ 与 .agents/skills/ 同名去重行为（groundwork 亦列为未验证）。
5. Codex/Cursor/Gemini 对未知 frontmatter 是静默忽略还是告警（三家文档均未写）。
6. bepinex skill 正文内容（是否含 API 桩/测试回路细节）本次未深入。

## 需要登录 / 人工处理的链接

- 无需登录的阻塞项。
- https://prod.cursor.com/docs/skills 与 https://cursor.com/docs/skills 在本环境 web_fetch 中 308 重定向到 https://docs.grok.com（疑似环境代理或站点迁移异常），未取得 Cursor 官方 skills 正文；Cursor 一节结论引自 groundwork 调研（其 2026-07-16 曾抓取 cursor.com/docs/skills）与 agentskills.io client 列表。建议人工在浏览器确认 Cursor 文档现址。
- Codex 官方文档 https://developers.openai.com/codex/skills 据 groundwork 当时 308 重定向到 https://learn.chatgpt.com/docs/build-skills.md，且 openai/codex 仓库 docs/skills.md 为指向性 stub——文档正在迁移，引用路径前建议人工复核。

## 主要来源

- 规范：<https://agentskills.io/specification>（/specification.md）、<https://github.com/agentskills/agentskills/tree/main/skills-ref>
- Claude：<https://code.claude.com/docs/en/skills>、<https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices>
- OpenCode：<https://opencode.ai/docs/skills.md>
- Gemini CLI：<https://github.com/google-gemini/gemini-cli/blob/main/docs/cli/skills.md> 系、<https://geminicli.com/docs/cli/tutorials/skills-getting-started/>
- 逐宿主核对调研（二手但每条标一手出处）：<https://raw.githubusercontent.com/seanwinslow28/groundwork/refs/heads/main/research/2026-07-16-skill-md-portability.md>
- DSH 实例：dsh-mattpocock-skills-deck/bundled-skills/（README + research/SKILL.md，本机只读查看）
- 先例：<https://github.com/jahrome907/minecraft-agent-skills>、<https://skills.rest/skill/bepinex>、<https://github.com/guguzea/MC-AI-Coding-Assistant-Tool>
