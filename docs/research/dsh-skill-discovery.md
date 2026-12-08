# DSH Agent Skill 发现与加载机制（事实笔记）

> 调查日期：2026-12-08。来源：本机 DSH 安装源码（只读）D:\AppPath\DeespeekHarness\resources\app.asar\dsh\node_modules\@deepseek-ai\（下文以 <dsh> 指代该目录），以及 C:\Users\mm-kzl\.dsh\（只读）。检索方式：递归搜索 SKILL.md / skill 定位到核心包 dsh-skill-filesystem、dsh-skill、dsh-tool-skill，按行号精读源码。

## 结论速览

- 工作区级：`.dsh/skills` 与 `.agents/skills`（项目根 = 向上找到第一个含 `.git` 的目录）；用户级：`~/.dsh/skills` 与 `~/.agents/skills`。不需要任何登记。
- 只扫根目录一层（每个子目录找 SKILL.md，也接受根下平铺的 `*.md` 文件），不递归；符号链接会被跟随。
- frontmatter 必需 `name`（kebab-case）与 `description`；可选 `whenToUse`、`disable-model-invocation`、`user-invocable`、`metadata`，未知字段静默忽略。
- 目录注入摘要只用 `name` + `description`（description 截到 500 字符）；全文经 `skill` 工具按需加载，无大小限制。
- 脚本执行无内置规定，完全由 SKILL.md 正文命令决定；无官方校验命令。

## 1 发现路径

出处：`<dsh>/dsh-skill-filesystem/src/index.ts`。

- 根列表（`roots()`，256–269 行）：项目根下 `.dsh/skills`（rank 100）、`.agents/skills`（rank 200）；自定义 `customSkillDirs`（300）；用户级 `~/.dsh/skills`（400，跳过 `.system` 子目录）、`~/.agents/skills`（500）；打包内置目录 `DSH_BUNDLED_SKILL_DIR`（600）。dshHome/agentsHome 可被 `DSH_HOME` / `DSH_AGENTS_HOME` 环境变量覆盖（53–56、166–167 行）。
- 项目根定位：`findProjectRoot()` 959–969 行，自 cwd 向上找第一个含 `.git` 的目录；找不到则用 cwd 本身。
- 深度：`discoverRoot()` 737–765 行，只读根目录一层；子目录读 `SKILL.md`（743 行），平铺 `*.md` 文件也当作 skill（744–745 行），其它类型跳过。不递归进入子目录。
- 符号链接：`nodeEntryKind()` 913–929 行，symlink 用 stat 跟随目标，目录/文件均可；跟随失败仅告警并跳过。watch 配置另有 `watchFollowSymlinks`（69–70 行）。
- 无需登记：无 settings.yaml 注册环节，目录存在即被发现；根读取失败仅告警跳过（195–204 行）。目录有 watcher，改动自动重扫（274 行起）。
- 实测：`C:\Users\mm-kzl\.dsh\skills\` 下确有 design、drawio-skill、qt 等；`~/.dsh/agent-skills\` 存在但为空（不是发现路径，本版未使用该名字）。

## 2 frontmatter

出处：`<dsh>/dsh-skill-filesystem/src/index.ts` `parseSkillFile()` 811–854 行；`<dsh>/dsh-skill/src/index.ts` 21、35 行。

- 解析：`parseFrontmatter()` 931–943 行，首行必须是 `---`，YAML 对象；缺失或无效 → 告警并忽略该 skill（819–826 行）。
- 必需：`name`（非空字符串且匹配 `/^[a-z0-9]+(?:-[a-z0-9]+)*$/`，dsh-skill:21、834 行）与 `description`（非空字符串，830 行）；缺任一 → 忽略。
- 可选：`whenToUse`（848 行）、`disable-model-invocation` / `user-invocable`（布尔，宽容解析 true/false/1/0/yes/no/on/off，1014–1051 行；旧驼峰写法如 disableModelInvocation 会直接报错并忽略整个 skill，1026–1029 行）、`metadata`（对象，1053–1059 行）。
- 未知字段：静默忽略，不报错（解析器只读取上述字段）。
- name 与目录名不一致：允许。标识符一律取 frontmatter 的 `name`（751 行），从不与目录名比对；目录名只影响排序（740 行）。
- 解析失败/字段非法一律「告警 + 跳过该 skill」，不影响其它 skill。

## 3 加载方式

出处：`<dsh>/dsh-tool-skill/src/index.ts`；`<dsh>/dsh-skill/src/index.ts` 170–200 行。

- 目录/会话注入的是 catalog：仅 `name` + `description`，description 截断为 500 字符（DEFAULT_CATALOG_DESCRIPTION_MAX_LENGTH，tool-skill:28；`catalogDescription` 411 行）。提示语明确「目录只含摘要，先调 skill 工具再照做」。
- 全文加载：模型调用 `skill` 工具（tool-skill:86 定义）→ ctx.skills 取候选 → 读 SKILL.md 正文（frontmatter 之后的 body，filesystem:852 行）→ 以 `<skill_content name="...">` 包裹注入（dsh-skill:170–183 行），附 `<skill_resources>` 资源基目录提示（185–200 行，指示按需加载引用资源）。
- `references/`、`scripts/`、`assets/`：发现与加载阶段不做任何特殊处理，只有目录 resourceBase 路径提示模型按需自行读取。
- 篇幅限制：正文无大小/长度限制（源码中未找到任何 body 截断逻辑）；唯一限制是 catalog 里 description 500 字符。

## 4 脚本执行

- 结论：没有内置规定。全仓未发现任何执行 skill scripts/ 的代码；`skill` 工具只返回文本。脚本的解释器、参数、工作目录完全由 SKILL.md 正文的命令行决定，实际执行走通用 shell/终端工具，工作目录为 agent 当前工作目录（tool-skill:136 行 lookup 用 agent cwd，仅为发现；执行无 skill 特有 cwd）。

## 5 官方校验器

- 未找到。检索了 skills-ref、validate skill、skill validate 等模式（全部 @deepseek-ai 包），无任何校验 CLI。仅有运行时软校验（frontmatter 字段检查，见第 2 节），违规即告警忽略。跨宿主校验请用各宿主自己的工具。

## 6 给本项目的建议

- 一步照做：在仓库根新建 `.dsh/skills/ai-generate-mod/SKILL.md`（frontmatter 含 kebab-case `name` 与描述用法的 `description`，建议 ≤500 字符保证摘要完整）。DSH 在本工作区（项目根含 `.git`）会自动发现，无需登记。
- 若希望其它 agent 宿主共用，可放 `.agents/skills/`（DSH 同样支持）；宿主差异详见 docs/research/agent-skill-format-and-hosts.md（Claude Code 用 `.claude/skills` 等）。

## 7 仍未回答

- bundled skill（DSH_BUNDLED_SKILL_DIR）的具体目录配置值未追（在宿主装配层，不在本次三包内）。
- `~/.dsh/skill-lifecycle\` 目录（drafts/staging/archive 等）属于另一套 skill 生命周期子系统，与本发现路径的关系未深挖（含 `.schema.json`、`engine`，疑为插件 mattskillsdeck 的工单后端）。
- 平铺 `.md` skill 在 trustedHost 与 ctx.fs 两条读取路径的细微差异（symlink 处理不同，913 vs 769 行）未做行为实测。

## 参考出处

（<dsh> = D:\AppPath\DeespeekHarness\resources\app.asar\dsh\node_modules\@deepseek-ai\）

- `<dsh>/dsh-skill-filesystem/src/index.ts`：35–43（rank 常量）、48–72（Config）、53–56（环境变量）、166–176（home 解析）、185–204（list/失败跳过）、251–271（roots）、256–257（项目级 .dsh/skills、.agents/skills）、263–264（用户级）、274+（watcher）、737–765（discoverRoot：一层扫描、SKILL.md、平铺 md）、741（跳过 .system）、811–854（parseSkillFile 必需字段）、819–826（frontmatter 缺失忽略）、834–836（name 校验）、848/1014–1059（可选字段）、913–929（symlink 跟随）、931–943（frontmatter 解析）、959–969（项目根=.git 向上）
- `<dsh>/dsh-skill/src/index.ts`：21（SKILL_NAME 正则）、35–37（isSkillName）、170–200（renderSkillContent + resource hint）
- `<dsh>/dsh-tool-skill/src/index.ts`：28（500 字符截断）、86–88（skill 工具定义）、130–162（加载全文）、226–230（catalog 生成）、275（「先加载再照做」提示）
- `C:\Users\mm-kzl\.dsh\skills\qt\SKILL.md`：1–15（样例 frontmatter）
