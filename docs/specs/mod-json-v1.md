# mod 规范 v1：包目录与 mod.json 清单

- **版本**：v1.0（汇编稿，票 #3）。
- **状态**：已定稿（票 [#20](https://github.com/mm-zcx/SecretFlasherManaka2-Mod-Manager/issues/20)，2026-12-08，用户逐条确认）；#3 汇编时按负责人定案建议 A1–A8 补齐条款，A9 等 [#10](https://github.com/mm-zcx/SecretFlasherManaka2-Mod-Manager/issues/10) 进游戏验证。
- **最后核对**：2026-12-09（2026-12-09 回写 B1 用户定案；交叉校对记录见 [docs/specs/crosscheck-v1.md](crosscheck-v1.md)）。
- **依据的决策票号**：#20（本规范）、#11（分类法）、#16（依赖与冲突）、#14 / #21 / #22（地图格式、扫描根、改现有关卡不做）、#18 / #8（skill 一侧怎么用本规范）、#6（导入向导进 v1；成环与「以 DLL 为准」两条补充决定）、#5（插件链接加载实测）、#3（A1–A9、校验分工 B7、共享 Schema B8）。
- **适用**：游戏 1.1.3 + BepInEx 6（IL2CPP，be.793 实测）。
- **依据**：`docs/research/` 下的调研笔记；插件的链接加载已在本机进游戏验证（票 [#5](https://github.com/mm-zcx/SecretFlasherManaka2-Mod-Manager/issues/5)）。
- **配套文件**：JSON Schema `schemas/mod-json/v1.schema.json`；用例集 `schemas/mod-json/cases/`；示例包 `examples/plugin-hello/`、`examples/mission-pack/`。
- **仍未实测的格子**：「内容落点用链接读取是否被各加载器接受」与「MoreActions 的扫描根」（都等 #10 进游戏，见 §10）。

## 1. 一句话

一个 mod = 一个带 `mod.json` 的目录。目录里只有两类东西：**插件**（`plugins/` 下的 BepInEx 插件目录）和**内容**（交给某个现有加载器读取的数据）。启动器只负责把这些目录**链接**进已改装副本，从不拷贝，从不修改原版文件，从不碰 `data.unity3d`。

## 2. 包目录结构

```
<包根>/
├─ mod.json          必需
├─ README.md         可选
├─ icon.png          可选，256×256
├─ plugins/          可选：插件；整个目录被链接到 BepInEx/plugins/<id>/
│  └─ <插件目录名>/…  插件 dll 及其随行文件（bundle、json、说明）
└─ <任意内容目录>/    可选：内容包数据，由 content[].path 指向
```

- 路径一律是包内相对路径，用正斜杠；不允许 `..`、反斜杠、盘符、绝对路径。
- 包里不放 BepInEx 的 config：运行时产物属于副本，不属于包。
- 一个包可以只有插件、只有内容，或两者都有。承载形式（内容包 / 插件 / 混合）由启动器按包里实际有什么算出，**不写进清单**。

## 3. mod.json 字段表

文件固定叫 `mod.json`，放包根目录；UTF-8 无 BOM；严格 JSON（不许注释、尾逗号）；≤ 64KB。同一个对象里出现重复键按语法错误处理（两份校验器都在解析前显式拒绝，依据 docs/research/probe-jsonschema-net.md）。

| 字段 | 必填 | 类型与取值 | 规则 |
| --- | --- | --- | --- |
| `schemaVersion` | 是 | 整数，本版 = 1 | 比启动器认识的大 → 该包只读（可看可卸，不可部署）。 |
| `id` | 是 | 小写「作者.名字」式：≥ 2 段，点分隔，每段 `[a-z0-9][a-z0-9_-]{0,63}`，总长 ≤ 128 | 首次导入后不可改；改 id = 另一个 mod。启动器查重。 |
| `version` | 是 | 语义化版本（`主.次.修订`，允许预发布/构建号） | 同一 id 只留最高版本；降级要用户确认。 |
| `name` | 是 | 对象：语言代码 → 文字（≥ 1 种；每条建议 ≤ 64 字，硬上限 500 字） | 取值顺序：界面语言 → 同语言其他地区 → 英文 → 第一个。超过 64 字只是警告（版式问题），超过 500 字（Schema 的 `maxLength`）才是错误。skill 固定产出中文 + 英文。 |
| `description` | 否 | 对象：语言代码 → 文字（每条 1–500 字，硬上限） | 同上回退。 |
| `authors` | 是 | 字符串数组，1–16 项，不重复（精确比较，区分大小写；Schema `uniqueItems`，#19 阶段 1d 已加） | 自由署名，每项 1–64 字符；重复 = 错误。 |
| `license` | 否 | 字符串（≤ 64） | 建议 SPDX 标识。 |
| `homepage` | 否 | http(s) 地址 | 发布页或源码页。 |
| `tags` | 是 | 内容类型代码数组，≥ 1，不重复 | 12 个封闭代码：`mission` `map` `costume` `texture` `animation` `translation` `character` `item` `vehicle` `ui` `tweak` `fix`。 |
| `primaryTag` | 是 | 一个内容类型代码 | 必须同时出现在 `tags` 里。 |
| `explicitContent` | 是 | true / false | 是否新增露骨的性内容。 |
| `languages` | 是 | 语言代码数组，≥ 1，不重复 | 这个 mod 带来哪些语言的游戏内文字。 |
| `saveRisk` | 是 | true / false | 停用或卸载后，已有存档可能读档出错或丢进度。任务包、服装包由 skill 默认置 true。 |
| `gameVersions` | 是 | 版本字符串数组，≥ 1，不重复 | 作者验证过的游戏版本，如 `["1.1.3"]`；本机版本不在列表 → 警告，不拦截。「本机版本」从哪里取由启动器需求定（docs/specs/launcher-requirements-v1.md §4.8），取不到就不比对。 |
| `depends` | 否 | `[{ guid, version? }]` | 硬依赖，见 §7。省略 = 无；同一个 `guid` 只能出现一次（重复 = 错误）。 |
| `conflicts` | 否 | `[{ guid, reason? }]` | 不能共存的插件，见 §7。省略 = 无；同一个 `guid` 只能出现一次（重复 = 错误）。 |
| `plugins` | 是（可为空数组） | `[{ path, guid, version }]` | `path`：`plugins/` 下的目录或 dll，同一个 `path` 只能出现一次（重复 = 错误）；`guid`、`version`：该 dll 的 BepInEx 插件 GUID 与版本（从 dll 读出来核对）。 |
| `content` | 是（可为空数组） | `[{ type, format, path, name }]` | `type`：内容类型代码；`format`：§4 对照表里的格式代码；`path`：包内目录或文件（不得在 `plugins/` 下，违反 = 错误；唯一例外是 `more-actions`，它的动作包本来就放在 `plugins/` 里），同一个 `path` 只能出现一次（重复 = 错误）；`name`：落点里用的名字（`sfmpoc-map` 必须等于 `map.json` 的 `id`）。 |

约束：`plugins` 与 `content` 至少一个非空。语言代码用 BCP-47 写法（`zh-CN`、`en`、`ja`、`th`、`uk`），比较时不区分大小写，规范写法是地区大写。

数组不重复（#3 定案 A2）：四个字符串数组（`authors`、`tags`、`languages`、`gameVersions`）不允许重复项；四个对象数组按各自的键去重——`depends` / `conflicts` 按 `guid`，`plugins` / `content` 按 `path`；重复都是错误。Schema 给四个字符串数组（含 `authors`）都写了 `uniqueItems`（精确比较、区分大小写；`authors` 的一条由 #19 阶段 1d 补进 `schemas/mod-json/v1.schema.json` 与校验器副本，并加了用例；#3 负责人定案，2026-12-08），对象数组的去重由 Schema 之外的手写规则拒绝（见 §6）。

## 4. 内容格式对照表（v1）

格式代码是封闭清单；每种格式对应的宿主加载器、固定落点、冲突键写在启动器内置的对照表里，`mod.json` 只引用格式代码，不重复这些信息。

| 格式代码 | 类型 | 包内 `path` 指向 | 包里应有的东西 | 落点（在已改装副本内） | 联接粒度 | 宿主加载器（BepInEx GUID） | 冲突键 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `custom-missions-v1` | mission | 一个 `.json` 文件 | 任务 JSON（title / zones / checkpoints…） | 游戏根 + `CustomMissions/<name>.json`（扫描根：已核实） | 文件级（单文件条目用文件符号链接，§5 已定） | `SFM_custom_mission`（Custom Missions 1.x） | 同文件名 |
| `custom-missions-v2` | mission | 一个目录（项目） | `*.code`（UTF-8）+ 可选 `meta.json` + 资源子目录 | 游戏根 + `CustomMissions2/<name>/`（扫描根：DLL 字符串推断） | 目录级 | `SFM_custom_mission_v2`（Custom Missions v2） | 同项目目录名 |
| `sfmpoc-map` | map | 一个目录（地图） | `map.json`（必填 `id`＝目录名、`enabled`、`stageType`、`sceneName`、`sceneBundle`；可选 `missionBundle`、`thumbnail` 等）+ 场景 bundle + 可选任务 bundle、`scene_text.json`、缩略图 | plugins 根 + `SfmPoC/Maps/<name>/`（落点：开发指南已核实；扫描根：DLL 字符串推断；`name` 必须等于 `map.json` 的 `id`） | 目录级 | `com.sfm.poc`（SfmPoC） | `stageType`（枚举名或数字串，全游戏唯一，跨包去重）；场景名 |
| `customstage` | map | 一个目录（关卡） | `stage.json`（`id` ≥ 16，避开原版舞台）+ `*.bundle` + 可选 `assets/props/`、`CREDITS.txt`、封面 | plugins 根 + `SFM_CustomStage/stages/<name>/`（落点：README 已核实；扫描根：DLL 字符串推断） | 目录级 | `local.sfm.customstage`（SFM_CustomStage） | 关卡 id（≥ 16）；`templateStage` |
| `cosplay-part` | costume | 一个目录 | `descriptor.json` + `mesh.glb` | plugins 根 + `ModCosplays/<name>/`（扫描根：DLL 字符串推断） | 共享目录——待实测（加载器是否扫嵌套子目录未验证） | `com.TetoraFetora.SFMCosplayLoaderMod`（Cosplay Loader） | 部件 `modelName` |
| `cosplay-material` | costume | 一个目录 | `descriptor.json` + 贴图 PNG | plugins 根 + `ModMaterials/<name>/`（扫描根：DLL 字符串推断） | 共享目录——待实测（加载器是否扫嵌套子目录未验证） | 同上 | 材质名 |
| `texture-replacer` | texture | 一个目录 | PNG；文件名形如 `texture_00_<crc32 十六进制>_.png`，可带子目录（如 `Select/<套装>/`） | plugins 根 + `ModImages/<包内相对路径>`（扫描根：DLL 字符串推断） | 共享平铺目录——待实测 | `com.kumarin.Texture_Replacer`（Texture Replacer） | 目标相对路径 |
| `more-actions` | animation | `plugins/<目录>/Actions/<动作包名>`（Schema 正则 `^plugins/.+/Actions/[^/]+$` 为准） | `action.json`（只写与默认不同的字段）+ 可选 `<名>.bundle`、`expression.json`、音频 | 宿主插件自身目录的父级（＝部署后的 plugins 根）+ 任意插件目录/`Actions/<name>/`（扫描根：DLL 字符串推断，等 #10 进游戏；不另建链接：随包的 `plugins/` 整体联接进 `BepInEx/plugins/<id>/`） | 随 `plugins/` 整体联接（若扫描根的推断被证实且 MoreActions.dll 深一层，要改为按顶层目录逐个联接，见 §5、§10） | `local.sfm.moreactions`（MoreActions） | 动作目录名 |
| `anim-replacer` | animation | 一个目录 | 无后缀的 `animbundle` 文件 | plugins 根 + `AnimReplacer/<包内相对路径>`（落点：作者帖明示；扫描根：未知） | 未知 | AnimReplacer（GUID **待补**，见 §10） | 文件名 |

说明：

- 翻译包在市面上都是插件形态（dll + 文本表 + 字体），所以走 `plugins`，不设内容格式。
- 装前静态检查分两档（#3 定案 A5；已写进 §6 的错误 / 警告清单）：**错误** = 内容文件类型不在下方白名单里、bundle 文件头签名不是 `UnityFS` 或头部 size 字段 ≠ 文件实际大小、`icon.png` 不是 PNG 或无法解码、内容 JSON 不可解析；**警告**（`W_BUNDLE_HEADER_MISMATCH`）= bundle 的格式版本 ≠ 8，或修订号不在已知列表（本机 `2022.3.62f2`，另有 `2022.3.62f2c1` 的写法）——bundle 头这样分两档是 #3 负责人定案 L13；`icon.png` 尺寸不是 256×256 也是警告。`stageType` 跨包去重、同名文件 / 目录跨包去重不是单包校验，是启动器部署前的冲突检查（#16 规则 5、6）。

**文件类型白名单（v1）**——「内容文件类型不在 §4 清单 = 错误」里的那份清单。规范表与校验器必须一致：本表以校验器现行清单为准（`.agents/skills/sfm2-mod-kit/scripts/packutil.py` 里的 `FORMATS[].exts` 与 `PLUGIN_DIR_EXTS`），已确认（#3 负责人定案，2026-12-08）。在清单内即可，清单外 = 错误（§6 错误第 8 条）；任务 v2 的资源子目录、音频的具体格式都按本表算；要新增类型走对照表小版本更新（见下一条）。

| 位置 | 允许的文件后缀 |
| --- | --- |
| 包根 | `mod.json`、`README.md`、`icon.png`；另允许 CREDITS / LICENSE 文本（`.md` / `.txt`） |
| `plugins/` 下 | `.dll` 及随行文件：`.json`、`.bundle`、`.md`、`.txt`、`.ttf`、`.otf`、`.png`、`.jpg`、`.jpeg`、`.xml`、`.cfg`、`.config`、`.toml`、`.csv`、`.wav`、`.ogg`、`.mp3`、`.pdb`（.NET 调试符号，不可执行；证据：examples/plugin-hello 的 Release 构建产物自带 Sfm2HelloMod.pdb；#3 负责人定案 L14）。**`.bytes` 不在清单里**：来路不明的二进制，出现即错误（校验器已同步去掉并加用例：#19 阶段 1d，用例 `filetype-bytes-not-allowed`；同轮修正 `.toml` 缺点号的笔误，用例 `ok-plugin-toml`） |
| `custom-missions-v1` | `.json` |
| `custom-missions-v2` | `.code`、`.json`、`.png`、`.jpg`、`.jpeg`、`.txt`、`.ttf`、`.otf`、`.wav`、`.ogg`、`.mp3`（资源子目录里的文件同样只认这些后缀） |
| `sfmpoc-map` | `.json`、`.bundle`、`.png`、`.jpg`、`.jpeg` |
| `customstage` | `.json`、`.bundle`、`.png`、`.jpg`、`.jpeg`、`.txt` |
| `cosplay-part` | `.json`、`.glb` |
| `cosplay-material` | `.json`、`.png` |
| `texture-replacer` | `.png` |
| `more-actions` | `.json`、`.bundle`、`.wav`、`.ogg`、`.mp3`、`.png` |
| `anim-replacer` | 无后缀的 `animbundle` 文件（没有后缀清单，按文件名判） |
- 新增一种格式 = 对照表小版本更新，不改 `schemaVersion`。v1 不设「自定义格式」逃生口。

## 5. 部署规则（链接部署）

- mod 包只存放在启动器的 **mod 库**（项目安装位置下的目录）。游戏副本里只出现**链接**，不出现副本：
  - 包内 `plugins/` → `<副本>/BepInEx/plugins/<id>`：一条目录联接（junction）。
  - **占位（等 #10 进游戏，#3 定案 A9）**：MoreActions 的扫描根若证实是「自身程序集所在目录的父级」，而它的 dll 又比别的包深一层（原型副本里在 `BepInEx/plugins/local.sfm.moreactions/SFMMoreActions/`），那么「一条目录联接」会让它看不到别的包的 `Actions/`；届时本条改为「按 `plugins/` 下顶层目录逐个联接」。验证方法：进游戏看日志里的 `ACTION_BUNDLES_DISCOVERED`（docs/research/host-content-scan-roots.md）或 `MORE_ACTIONS_READY version= packs=` / `ACTION_BUNDLES_READY actions=`（docs/research/map-loader-packages.md）——两处 DLL 字符串不一样，以进游戏的实际日志为准，看动作包数有没有把别的包的 `Actions/` 算进去。改动只涉及本条与 §4 的 `more-actions` 行，`mod.json` 字段不变。
  - 每个 `content` 条目 → 该格式的落点：目录条目用目录联接，单文件条目用文件符号链接（`more-actions` 除外，它随 `plugins/` 的联接一起进去）。落点的上级目录不存在时（如 `SfmPoC/Maps/`）由启动器创建并登记为自己所有。
- **停用 / 卸载 = 删除链接**。链接指向的内容永不删除、永不改写；config、存档、进度一概不动。对 `saveRisk: true` 的 mod 停用或卸载前弹确认。
- **所有权**：启动器记录自己创建的每一条链接。落点位置已有「不是自己创建的链接」的东西（原版文件、手放的旧插件、别的工具建的链接）→ 拒绝部署并报告，绝不覆盖。
- **允许写入的根只有三个**：`BepInEx/plugins/`、`CustomMissions/`、`CustomMissions2/`；对照表以外的路径一律拒绝。
- **特权**：目录联接不需要管理员权限；文件符号链接需要管理员或 Windows「开发者模式」。启动器首次部署时检测，不具备时明确提示，不退回到拷贝。特权来源已定（#3 定案 B1，用户 2026-12-09）：用户打开一次 Windows 开发者模式，启动器普通权限运行；硬链接方案被否。见 docs/specs/launcher-requirements-v1.md §4.1。
- 落点＝根类别＋固定子路径；固定子路径的末级目录名是宿主硬编码常量，启动器不可改名，只能在常量路径下为每个 mod 建下一级联接。
- 共享平铺目录（ModImages：texture-replacer 包根下的平铺 PNG）的联接方式未定，见 §10。
- **已实测**：BepInEx 6 递归扫描 `BepInEx/plugins`，穿过目录联接正常加载插件（票 #5）。内容落点的链接读取由启动器原型（#10）实测。

## 6. 校验规则

谁校验什么（#3 定案 B7、B8；两份校验器 = skill 校验器（Python）与启动器（C#））：

- **清单层**：JSON Schema（`schemas/mod-json/v1.schema.json`，两边共享同一份）＋ 本节的条款。Schema 之外约 42 条业务规则（路径存在性、GUID / 版本与 DLL 对应、依赖环、64KB、重复项……）两边各写一份，用例集（`schemas/mod-json/cases/`，107 条，条数以该目录 README.md 为准）共用。
- **文件层**：路径、文件类型白名单（§4）、bundle 文件头、`icon.png`——两边都查。
- **内容内部规则**（某种内容格式自己的字段规则，如任务 v1）：只由 skill 校验器查，启动器不查。以后能写成 JSON Schema 的整理到 `schemas/content/` 两边共用（v2 工作项）。
- 启动器调 Schema 库之前先做三项预检：严格 UTF-8 解码、拒绝 BOM、拒绝重复键。两个引擎对同一份 Schema、101 个用例的纯 Schema 判定 98 条一致，3 条差异全在这三项上；补了预检两边才一致，「共享同一份 Schema」才成立（docs/research/probe-jsonschema-net.md）。
- 三档里的「提示」只用于启动器的依赖与冲突检查（docs/specs/launcher-requirements-v1.md M5）；本节只有错误与警告两档。

**错误**（拒绝导入 / 部署）：

1. JSON 语法错误（含重复键）；非 UTF-8 或带 BOM；超过 64KB。
2. 缺必填字段；字段类型或取值非法（枚举、语言代码、版本号、路径）；`content[].path` 在 `plugins/` 下（唯一例外 `more-actions`）——启动器原型对这一条只给了警告，正式实现按错误处理（#3 定案 A3）。
3. `primaryTag` 不在 `tags` 里；数组里有重复项（哪些数组见 §3 末尾的「数组不重复」）。
4. `plugins` 与 `content` 都为空。
5. `plugins[].path` 指不到 dll；从 dll 读出的 GUID / 版本与声明不符；`content[].path` 在包里不存在。
6. 依赖成环；`depends` 指向不存在且未被管理的插件（行为见 #16 与 #6 补充决定：拒绝本次操作，启用集合不变；单包自身 depends 成环拒绝导入）。
7. `depends` 未覆盖插件 DLL 中 `BepInDependency` 声明的全部硬依赖，或版本范围不含其最低版本——**以 DLL 为准**（#6 补充决定）；软依赖不强制，不写不算错，写了即按硬依赖处理；软依赖缺失不阻断、不标「无法生效」，只在启用时给一条「提示」（启用期语义见 docs/specs/launcher-requirements-v1.md M5，#3 定案 L18）。导入向导从 DLL 元数据生成 depends。
8. 内容文件类型不在 §4 的白名单里；bundle 文件头签名不是 `UnityFS`，或头部 size 字段 ≠ 文件实际大小（#3 负责人定案 L13）；`icon.png` 不是 PNG 或无法解码；内容 JSON 不可解析（#3 定案 A5）。

**警告**（可继续）：

1. 未知字段（保留不丢）。
2. `name` 缺界面语言；`name` 任一条超过 64 字（建议值，硬上限 500）；`gameVersions` 不含本机版本（本机版本取不到时不比对）。
3. 声明了内容格式但 `depends` 没有显式写宿主加载器（写不写都不会漏检，显式写只是建议；#3 定案 A6）。
4. `plugins[].path` 指向的目录里有多个插件 DLL，或有未在 `plugins` 里声明的插件 DLL（任一 DLL 的 GUID / 版本与声明一致即通过；#3 定案 A7）。
5. bundle 的格式版本 ≠ 8，或修订号不在已知列表（`W_BUNDLE_HEADER_MISMATCH`）；`icon.png` 尺寸不是 256×256（#3 定案 A5；bundle 分档见 #3 负责人定案 L13）。

「声明了内容格式但宿主加载器没启用」不是校验器的警告，是启动器的依赖检查：不部署、标「无法生效」（#16 规则 1、2）。

通用：启动器从不改写 `mod.json`；用户设置、启用状态存在启动器自己的库里。

## 7. 依赖与冲突的写法

- `depends`、`conflicts` 一律引用**插件的 BepInEx GUID**（`^[a-zA-Z0-9._-]+$`）。理由：没被启动器管理的插件也能凭 dll 认出来。
- `version` 是范围：比较符写法（`>=1.7.1 <2.0.0`），支持 `^`、`~`、通配符，语义与 BepInEx 6 的 SemVer Range 相同；**裸版本 = 精确匹配**（BepInEx 6 的规则，v5 曾是 ≥）；省略 = 任意版本。
- `depends` 里写的全部按硬依赖处理，不设可选依赖字段。插件 DLL 里声明为软依赖（`DependencyFlags.SoftDependency`）的不写进 `depends`——不写不算错，写了即按硬依赖处理；要捆绑就放进同一个包（#3 定案 L18）。例：SFM.Bicycle → MoreActions 在 DLL 里是**软依赖**（#3 负责人核实 2026-12-08，证据见 docs/research/probe-srm-plugin-metadata.md 表格下方的修订行），所以自行车包的 `depends` 不写 MoreActions。
- 不设 loadBefore / loadAfter / priority：插件顺序由 BepInEx 按插件自己的 `[BepInDependency]` 决定；内容包没有顺序概念。
- 声明了某种内容格式 = 自动硬依赖该格式的宿主加载器，不必再写进 `depends`；显式写进去只是建议（写法示例见 `examples/mission-pack/README.md`），没写时校验器出警告、不拦截（#3 定案 A6）。
- `conflicts` 只认插件 GUID，内容包之间不能用它声明冲突。v1 不扩展（#3 定案 A8）：内容层的冲突靠落点重复、`stageType` 跨包去重、启动器内置规则表兜底（#16 规则 5、6、8）。
- 检测流程与冲突时的行为 → 票 #16。BepInEx 6 的实际判定链（同 GUID 取最高版本；硬依赖缺失或版本不符 → 跳过该插件；成环 → 本轮全部插件不加载）见 `docs/research/bepinex6-plugin-loading-facts.md`。

## 8. 与旧项目 mod.json v1 的异同

| | 旧 v1（Manaka MOD Station） | 新 v1 |
| --- | --- | --- |
| 保留 | 文件名、`schemaVersion`、id 点分小写、semver、name / description / authors / license / homepage、`icon.png` + `README.md` 约定、UTF-8 ≤ 64KB | 同左；id 从 2 段放宽到 ≥ 2 段 |
| 改掉 | `type` 四类（plugin / missions / map / asset） | `tags` + `primaryTag` |
| | `entry`（单一入口） | `plugins` + `content` |
| | `dependsOn`（只有 id，必填） | `depends`（GUID + 版本范围）+ `conflicts` |
| | `i18n` 键 | `name` / `description` 直接多语言 |
| 新增 | — | `explicitContent`、`languages`、`saveRisk`、`gameVersions` |
| 去掉 | `apiVersion`、`settings[]` | （已推倒的旧框架专用） |
| 反转 | 禁止声明安装落点、禁止 `gameVersion` | 落点由对照表决定；`gameVersions` 必填 |

## 9. 谁产生 mod.json

① skill 生成新 mod 时写（票 #18）；② 启动器「导入向导」给社区下载的现成包生成——用户选类型 / 格式、填名字，其余由启动器按对照表推断并校验（已定进 v1，#6 需求 M2，且从 DLL 元数据生成 depends）；③ 手写。三种来源产物同一规范、同一校验器。

## 10. 尚未定案 / 留给下游

已定的指针（2026-12-08 汇编时更新）：

- 导入向导 → 已定进 v1（#6 需求 M2，见 §9）。
- 依赖检测算法与冲突行为 → 已定（#16：规则表 11 条 + 检测流程；成环与「以 DLL 为准」两条补充决定来自 #6，已写入 §6）。
- skill 如何保证产出合规 → 已定（#18、#8：离线校验 0 错误才算生成完成，见 docs/specs/skill-toolchain-v1.md §5、§7）。
- 落点与结构核实记录：docs/research/map-loader-packages.md 末尾「补充（2026-12-08 落点核实）」（`sfmpoc-map` 落点、`more-actions` 结构、`customstage` 的 id ≥ 16、`anim-replacer` 落点）。
- `anim-replacer` 的宿主 GUID 仍没有一手来源；识别方式已定（#16）：规则表按 DLL 文件名匹配。
- 扫描根（#21，docs/research/host-content-scan-roots.md）：三类——plugins 根 / 游戏根 / 宿主插件自身目录的父级（只有 MoreActions）；SfmPoC 的扫描根是 plugins 根，不随 DLL 位移（更正了此前「相对自身 DLL」的说法）。
- 单文件内容条目的特权来源 → 已定（#3 B1，用户 2026-12-09）：用户打开一次 Windows 开发者模式，启动器普通权限运行；「文件符号链接 + 不具备时提示、不回退拷贝」不变（docs/specs/launcher-requirements-v1.md §4.1）。

尚未定案：

| 项 | 等谁 / 等什么证据 | 会影响的条款 |
| --- | --- | --- |
| MoreActions 的扫描根与联接粒度（#3 定案 A9） | #10 进游戏看 MoreActions 的发现行（`ACTION_BUNDLES_DISCOVERED` / `ACTION_BUNDLES_READY`，见 §5） | §5「包内 `plugins/` → 一条目录联接」可能改为「按顶层目录逐个联接」；§4 `more-actions` 行的落点说明 |
| 内容落点用链接读取是否被各加载器接受 | #10 进游戏（SfmPoC、SFM_CustomStage、Cosplay Loader；Custom Missions v1 经文件符号链接） | §4 各行「联接粒度：待实测」；通过前内容包只导入 + 校验、不部署（#14、#6 S3） |
| 共享平铺目录（ModImages）与共享目录（ModCosplays、ModMaterials）的联接方式 | #10 实测 Texture Replacer / Cosplay Loader 是否扫子目录 | §4 三行的「联接粒度」；启动器需求 S2：通过 → 目录联接 `ModImages/<包id>/`，不通过 → 逐文件符号链接 |
| MoreActions 是否递归扫描、运行时实际根路径、Texture Replacer `Select/` 层级 | #10 进游戏日志 | §4 对应行 |
| 内容包之间用 `conflicts` 声明冲突（现只认插件 GUID） | v1 不扩展（#3 定案 A8）；要不要按「内容格式 + name」声明，留给建设地图按实际样本评估 | §7、§4「冲突键」列；现由 #16 规则 5、6 与内置规则表兜底 |
| 跨包任务 id 重复（v2 工程） | 建设地图：v2 工程的身份与跨包规则没有实测样本。v1 不受影响——任务 v1 文件的身份就是落点文件名，已由落点重复规则覆盖（落点冲突 → 错误，docs/specs/launcher-requirements-v1.md §4.4、§7；原型输出关键字 `LANDING_DUP`，docs/adr/0001-launcher-stack.md §8 第 3 条） | §4 `custom-missions-v2` 行、§7 |

- 示例 `examples/mission-pack/` 是结构示例，坐标是占位值；进游戏验证在 skill 原型（#19）做。
