---
name: sfm2-mod-kit
description: "为《Secret Flasher Manaka 2》生成和校验 mod 包：把自然语言任务描述变成含 mod.json、任务 v1 JSON、README 的包目录，离线校验到 0 错误，打印手动部署命令，判读 BepInEx LogOutput.log。当用户要做自定义任务（Custom Missions 任务文件）、翻译包、贴图包，或要检查、部署、验证一个 SFM2 mod 包目录（含 more-actions 动作包）时使用。"
---

# SFM2 Mod Kit —— 生成合规的 mod 包

把一个自然语言描述变成《Secret Flasher Manaka 2》（Unity 2022.3 + IL2CPP + BepInEx 6）的 mod 包目录，并走完"生成 → 校验 → 用户部署 → 用户进游戏 → 判读日志"的回路。

**本 skill 自足**：生成时不需要、也不要去读本 skill 目录之外的任何文档（仓库里的规范、研究笔记、术语表、issue 都不用读）。各事实卡的内容出处在卡末"维护者出处（生成时不读）"一节，只给维护者同步时用。

## 怎么用本目录

- 本文件只写通用流程和路由；每种内容格式的字段表在 `references/` 里，按路由表去读，不要凭记忆写字段。
- 所有脚本都在**本文件所在目录下的 `scripts/`**。执行时工作目录不是本目录，所以命令里的 `<skill 目录>` 必须换成宿主加载本 skill 时给出的本文件所在目录的绝对路径。
- 下文 `<py>` = Python 3.12 解释器命令。第 0 步的 `doctor.py` 会给出当前解释器路径；`jsonschema` 缺失时按第 0 步在输出目录建虚拟环境，之后 `<py>` 用虚拟环境里的解释器。
- 输出目录（包目录、报告）放在用户工作区里，**不要**放进本 skill 目录，也不要放进任何游戏目录。

## 红线（任何情况都不越过）

1. **不生成**涉及未成年人的性内容，以及任何非自愿（强迫、迷奸、催眠等）的性内容。描述触及这条就拒绝，并说明原因；不含糊、不改写绕过。
2. `explicitContent` / `saveRisk` **如实声明**。任务包、服装包的 `saveRisk` 默认 `true`，写 `false` 必须在 README 里说明为什么不影响存档。条件或脚本里用到成人向状态（要求裸体 `Naked`、`Exposed_*`、`AdultToy_*`、`Action_Use*`、`Orgasm` 等）就必须 `explicitContent: true`；只是要求"穿着整齐"（`!Naked`）不算。
3. **不打包游戏自带的素材**（贴图、模型、音频）。不从游戏副本里提取任何东西；需要的素材只能由用户提供。
4. **第三方素材必须有可再分发的来源说明**（来源 URL + 许可证），写进包内 README 的"素材来源与许可"；给不出来源就不用。

另外三条硬约束：skill 自己**不启动游戏**、**不写游戏目录、不建链接**（部署命令只打印给用户）、脚本**不自动安装**任何工具（唯一例外见第 0 步：缺 `jsonschema` 时代理可以在输出目录的虚拟环境里自己装）。任务 v1 与任务 v2 的宿主插件**互斥**（两个插件同挂任务 UI、互相覆盖），一个包只用一种；"v2 + CM1 Emulator 跑 v1"这条路线未实测。

## 通用流程（五步回路）

### 第 0 步：自检

```bash
<py> "<skill 目录>/scripts/doctor.py" --tier base --workdir "<输出目录>"
```

输出 JSON：`checks[]` 每项 `status` 为 有 / 缺 / 跳过，缺项带一行 `hint`；缺 `jsonschema` 时还带 `fix.windows` / `fix.posix`——两条可直接执行的"建虚拟环境 + 安装"命令（给了 `--workdir` 就带具体路径）。处理规则：

- **缺 `jsonschema`（或 Python 版本不够）：代理自己装，但只能装进虚拟环境。** 在输出目录（或用户工作区）里建 venv 并安装，命令用 `fix.windows`（`…\.venv\Scripts\python.exe`）或 `fix.posix`（`…/.venv/bin/python`）之一；**不得装到全局 Python，不得改系统设置**（PATH、开发者模式、注册表都不动）。装好后把 `<py>` 换成该虚拟环境里的解释器，重跑本步直到 `ok=true`；`jsonschema` 没装好**不能**进入第 3 步。
- 缺的是本次内容类型用不到的层级（.NET SDK、interop、Blender）：告诉用户，不影响本次生成。做插件（`--tier plugin`）或服装（`--tier costume`）前先按对应层级再跑一次。
- 联系不到用户时：`jsonschema` 能自装就继续；其它缺项记入报告。

### 第 1 步：判断内容类型，读事实卡，列出要问清的信息

1. 按下面的路由表判断用户要的是哪种格式；判断不了就先问一句，不要猜。
2. 读对应事实卡（`references/<卡>.md`），字段、舞台名、状态名、脚本名**只能来自事实卡**。
3. 把"必须向用户问清的信息"一次列出来问（见下文清单），已经说清楚的不要重复问。
4. 定下两个红线字段：`explicitContent`（条件里有没有成人向状态）、`saveRisk`（任务包默认 `true`）。
5. 任务默认用 v1。只有用户明确要复杂逻辑 / v2 脚本 API 时才用 v2，并先告知 v1 / v2 互斥、"v2 + Emulator"未实测、v2 事实卡是占位。
6. 用户的需求落在事实卡"常见需求 → 能否做到"对照表里时，按表里的"推荐近似写法"和"对用户的标准说法"处理，不自己发明写法；表里写"做不到 / 未实测"的，写进 README"已知问题"和报告。

### 第 2 步：从模板生成包目录

1. 输出目录建议 `<用户工作区>/out/<包 id 末段>/`，里面是 `mod.json` + `README.md` + 内容文件。
2. 复制 `assets/` 里的模板再改：`mod.json` → `assets/mod.json`，任务 v1 → `assets/mission-v1.json`，README → `assets/pack-README.md`（`{{…}}` 是待填占位）。其余模板只是占位说明（见 `assets/README.md`）。
3. `mod.json` 必填：`schemaVersion`(=1) / `id`(反域名式小写，如 `com.example.sfm2-mission-pack`) / `version`(semver) / `name`(按语言) / `authors` / `tags`+`primaryTag` / `explicitContent` / `languages`(BCP-47，如 `zh-CN`) / `saveRisk` / `gameVersions`(如 `["1.1.3"]`) / `depends` / `conflicts` / `plugins` / `content`。路径一律相对包目录、正斜杠、不含 `..`。
4. 任务 v1：`content` 写 `{"type":"mission","format":"custom-missions-v1","path":"missions/<名>.json","name":"<名>"}`，文件名主干 = `name`（落点是 `CustomMissions/<name>.json`）。坐标必须来自用户用 F9 在游戏里读到的值；拿不到时写占位坐标并在 README 和报告里标明"坐标未实测"。(0,0,0) 的坐标校验器会报 `W_COORD_PLACEHOLDER` 并列入 `needsInGame`（`N_COORD_UNTESTED`）——**不要为了让它消失而随手改成一个非零数字**，它要等用户用 F9 实测后替换。
5. 不照抄官方示例（`testmission*.json`），不从游戏副本拷任何文件。

### 第 3 步：校验到 0 错误

```bash
<py> "<skill 目录>/scripts/validate_mod.py" "<包目录>" --report-dir "<输出目录>/reports"
```

- stdout 一份 JSON：`ok` / `errors[code,severity,path,message]` / `warnings[]` / `needsInGame[]` / `checksRun[]`；退出码 0 = 无错误，1 = 有错误，2 = 工具本身失败（`E_TOOL_*` 码：包目录不存在、mod.json 读不了、schema 读不到或没有 jsonschema、报告目录在包内；E_TOOL_ 前缀 = 退出码 2，不算包的错误）。退出码 2 时按那一条码的 message 改命令或环境后重跑，不要改包。报告文件写在 `reports/`（包目录之外），同名 `.json` + `.md`。
- 修正回路：按 `errors[].code` 查 `references/error-codes.md` → 改包 → 重跑。一次只改一类错误；同一错误码连续 3 轮没变化就停下对照事实卡，不要为了通过校验而放宽或绕开规则（比如改 `format`、删字段、把文件挪出扫描范围）。
- `warnings` 逐条处理：能改的改，改不动的写进 README"已知问题"。红线相关的警告（`W_REDLINE_*`）必须处理，不能只记下。占位坐标 `W_COORD_PLACEHOLDER` 只有拿到用户用 F9 读的真实坐标才能消掉：拿不到就保留，写进 README"已知问题"，不要随手填一个非零数字。
- `needsInGame` 原样进报告，这是第 5 步的清单（占位坐标 `N_COORD_UNTESTED`、布尔形式 Detection `N_MISSION1_NUMERIC_BOOL` 等都会出现在这里）。
- **`ok=true` 且 errors 为空才算"生成完成"**；之后把报告的 `.md` 路径告诉用户。

### 第 4 步：给用户部署命令（skill 不执行）

```bash
<py> "<skill 目录>/scripts/deploy_commands.py" "<包目录>" --game-dir "<游戏目录>"
```

`--game-dir` 可以省略，省略时取环境变量 `SFM2_GAME_DIR`，命令里会多一行"若游戏目录不是此路径请带 --game-dir 重跑"；两者都没有时脚本报错退出——这时**问用户**游戏目录，不要猜（也不要把事实卡里的本机路径当成用户的游戏目录）。

把打印出来的命令**原样**交给用户，由用户自己在游戏副本上执行，并说明：只会在 `BepInEx/plugins/`、`CustomMissions/`、`CustomMissions2/` 下建链接；落点已有东西时跳过不覆盖；`saveRisk: true` 时提醒先备份存档；宿主插件要已装好（`depends` 里的 GUID）。卸载 / 禁用 = 只删链接（`--uninstall` 打印对应命令）。细则见 `references/deploy-commands.md`。

### 第 5 步：判读日志，写结论

用户进游戏触发任务、退出游戏后：

```bash
<py> "<skill 目录>/scripts/judge_log.py" "<游戏目录>/BepInEx/LogOutput.log" --format <格式代码> --name <content.name>
```

- 输出 JSON：`verdict` = pass / fail / undetermined；退出码 0 / 1 / 2。`--markdown` 打印一段"## 进游戏验证结论"，粘到报告 `.md` 末尾对应的节下面。
- `fail`：把 `problems` 和对应日志行告诉用户，回到第 2 / 3 步修。
- `undetermined` 或 `needsInGame` 里剩下的条目（坐标、面板显示、实际效果、存档影响等）：让用户口头确认，确认结果也写进结论。日志特征行表 `references/log-lines.json` 里标 `unverified` 的行，结论里要注明"依据未实测的特征行"。
- 实测到新的特征行就回填 `references/log-lines.json`（`status` 改 `verified`，附来源），下次才能自动判读。

## 路由表：用户要什么 → 读哪张卡

| 用户的话里有 | 格式代码（type） | 宿主插件 GUID | 读这张卡 | 本原型期能做到 |
|---|---|---|---|---|
| 只有一段自然语言，没提 v1 / v2、没说格式 | 先按下面各行定内容类型；"做个任务"之类 → `custom-missions-v1` | `SFM_custom_mission` | 先读对应卡；任务读 `references/custom-missions-v1.md` | 任务默认 v1（第 1 步第 5 点）；只有用户明确要 v2 才用 v2 |
| 自定义任务、任务文件、CustomMissions、"做个任务" | `custom-missions-v1`（mission） | `SFM_custom_mission` | `references/custom-missions-v1.md`（完整卡） | 生成 + 全量字段校验 + 部署命令 + 日志判读 |
| 任务 v2、`.code` 脚本、任务设置项、复杂分支 | `custom-missions-v2`（mission） | `SFM_custom_mission_v2` | `references/custom-missions-v2.md`（占位） | 只能生成 mod.json 条目 + 目录骨架 + 骨架文件；字段不校验 |
| 翻译、汉化、文本表 | （无内容格式，走 `plugins`） | 看目标插件 | `references/translation-pack.md`（占位） | 只能写 mod.json 条目；文本表格式要用户给样例；产物只限本地 |
| 替换贴图、ModImages | `texture-replacer`（texture） | `com.kumarin.Texture_Replacer` | `references/texture-replacer.md`（占位） | 目录骨架 + PNG 文件名提示；文件名规则不校验 |
| 动作包、action.json、"改体力消耗" | `more-actions`（animation） | `local.sfm.moreactions` | `references/more-actions-config.md`（已订正） | 不做（纯配置动作包不成立，无 bundle/clipAsset 会被静默跳过；需 Unity bundle + clipAsset，属第三档；已有包可做离线校验与日志判读） |
| 地图、关卡、stageType / sceneName | `sfmpoc-map`、`customstage`（map） | `com.sfm.poc`、`local.sfm.customstage` | `references/other-formats.md`（占位） | 只能写 mod.json 条目 + bundle 头检查；不能做新地图 |
| 服装、cosplay、GLB | `cosplay-part`、`cosplay-material`（costume） | `com.TetoraFetora.SFMCosplayLoaderMod` | `references/other-formats.md`（占位） | 只能写 mod.json 条目；不做网格 |
| 动画替换、animbundle | `anim-replacer`（animation） | 未知（见卡） | `references/other-formats.md`（占位） | 只能写 mod.json 条目；宿主 GUID 未知会出警告 |
| 写一个插件 / DLL / 新功能 | （`plugins`） | — | `assets/plugin-template/README.md`（占位） | 不做；说明需要 .NET 6 SDK + interop，另立工作项 |
| 检查 / 部署 / 看日志 | 已有包目录 | — | 本文第 3 / 4 / 5 步 | 直接跑脚本 |

做任务 v1 时，用户的需求（"一开始就…"、"失败重开"、"晚上"、"传送"、"脱下…"、"分支"…）先对照 `references/custom-missions-v1.md` 第 5 节"常见需求 → v1 能否做到 → 推荐近似写法 → 对用户的标准说法"，按表回答和落笔。

标签 `tags` 从固定集合选（mission map costume texture animation translation character item vehicle ui tweak fix），`primaryTag` 必须在其中；内容类型与标签对应不上校验器会警告。

## 任务 v1：必须向用户问清的信息

1. **舞台**：事实卡 §3 的 8 个舞台名之一（Apart / Convenience / FashionShop / Residence / ShoppingMall / StationFront / Park / Mansion）。用户只说场景时，由代理对照后确认一句。
2. **地点坐标**：每个区域中心的 x y z、半径（米）；请用户在游戏里按 F9 读控制台里的坐标。没有坐标 = 占位，标"未实测"（(0,0,0) 会被校验器当作占位警告）。
3. **触发条件**：用什么状态表达（穿衣 / 动作 / 蹲坐 / 时间 / 持有物 / 子条件），只能用事实卡 §4 列出的状态名；用户说的状态表里没有就说明做不到，不编造。可比较的状态（如 Detection）用 `状态<阈值` 的写法。
4. **持续时间、奖励**（`duration` 秒、`rp` 一次性或 `rppersec` 每秒，二者互斥）、**进度条 / 面板**是否显示（`hideprogress` / `hidepanel`）、离开区域是否重置（`reset` 默认 `true`）。
5. **分支与后果**：要不要 `travelcondition`（路上条件，违反退回上一检查点）、`nextcheckpoint`（顺序 / 指定 / 随机）、完成后脚本（`oncomplete`：掉落 / 收回物品、传送、切换舞台、穿脱服装等，见事实卡脚本表）。
6. **展示**：标题、是否出现在任务列表（`listmission`）、界面语言（`languages`）。
7. **红线字段**：条件里是否含成人向状态（→ `explicitContent`）；是否接受 `saveRisk: true`（任务包默认）。
8. **宿主**：游戏里装的是 Custom Missions 1.x 还是 v2（决定 v1 / v2，互斥）；游戏目录在哪（第 4 步要用，不要猜）。

## 交付物清单（每次都一样）

- 包目录：`mod.json` + 内容文件 + `README.md`（有第三方素材时还要"素材来源与许可"）。
- 校验报告（`reports/<包名>-validation.md` + `.json`）：离线结果 + `needsInGame` 清单 + 第 5 步回填的"进游戏验证结论"。
- 给用户的部署命令（第 4 步打印的原文）。

## 文件地图

```
references/custom-missions-v1.md   任务 v1 完整事实卡（字段表、表达式、需求对照表、校验点、已知坑；卡末维护者出处）
references/custom-missions-v2.md   任务 v2 占位卡
references/translation-pack.md     翻译包占位卡      references/texture-replacer.md  贴图包占位卡
references/more-actions-config.md  动作包（more-actions）事实卡（已订正：第三档不做）  references/other-formats.md  地图 / 关卡 / 服装 / 动画替换占位卡
references/deploy-commands.md      部署命令规则
references/error-codes.md          校验器错误码 / 警告码 / 退出码与修法
references/log-lines.json          日志关键行表（格式代码 → 成功 / 失败特征行；多数标 unverified）
scripts/doctor.py                  自检   scripts/validate_mod.py  校验   scripts/test_cases.py  用例回归
scripts/deploy_commands.py         打印部署命令（不执行）   scripts/judge_log.py  判读 LogOutput.log
scripts/schema/mod-json-v1.schema.json   打包的 mod.json Schema（test_cases.py 会与仓库里的副本比对）
assets/                            模板：mod.json、mission-v1.json、pack-README.md 可用；其余为占位说明
```

（维护者改 skill 时才做，生成任务包时忽略：改校验规则前先在仓库 `schemas/mod-json/cases/` 加用例，再改 `scripts/`，然后跑 `<py> "<skill 目录>/scripts/test_cases.py"` 到全绿。）
