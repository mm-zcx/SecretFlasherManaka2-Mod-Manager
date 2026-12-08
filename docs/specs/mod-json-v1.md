# mod 规范 v1：包目录与 mod.json 清单

- **状态**：已定稿（票 [#20](https://github.com/mm-zcx/SecretFlasherManaka2-Mod-Manager/issues/20)，2026-12-08，用户逐条确认）。落点与宿主 GUID 已按文档与 DLL 字符串核实（2026-12-08，见 §4、§10）；扫描根与联接粒度已按 docs/research/host-content-scan-roots.md 回填（2026-12-08）。仍待原型票（[#10](https://github.com/mm-zcx/SecretFlasherManaka2-Mod-Manager/issues/10) 启动器原型）实测的格子是「内容落点用链接读取是否被各加载器接受」。
- **适用**：游戏 1.1.3 + BepInEx 6（IL2CPP，be.793 实测）。
- **依据**：`docs/research/` 下的调研笔记；插件的链接加载已在本机进游戏验证（票 [#5](https://github.com/mm-zcx/SecretFlasherManaka2-Mod-Manager/issues/5)）。
- **配套文件**：JSON Schema `schemas/mod-json/v1.schema.json`；示例包 `examples/plugin-hello/`、`examples/mission-pack/`。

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

文件固定叫 `mod.json`，放包根目录；UTF-8 无 BOM；严格 JSON（不许注释、尾逗号）；≤ 64KB。

| 字段 | 必填 | 类型与取值 | 规则 |
| --- | --- | --- | --- |
| `schemaVersion` | 是 | 整数，本版 = 1 | 比启动器认识的大 → 该包只读（可看可卸，不可部署）。 |
| `id` | 是 | 小写「作者.名字」式：≥ 2 段，点分隔，每段 `[a-z0-9][a-z0-9_-]{0,63}`，总长 ≤ 128 | 首次导入后不可改；改 id = 另一个 mod。启动器查重。 |
| `version` | 是 | 语义化版本（`主.次.修订`，允许预发布/构建号） | 同一 id 只留最高版本；降级要用户确认。 |
| `name` | 是 | 对象：语言代码 → 文字（≥ 1 种；每条 1–64 字） | 取值顺序：界面语言 → 同语言其他地区 → 英文 → 第一个。skill 固定产出中文 + 英文。 |
| `description` | 否 | 对象：语言代码 → 文字（每条 ≤ 500 字） | 同上回退。 |
| `authors` | 是 | 字符串数组，1–16 项 | 自由署名。 |
| `license` | 否 | 字符串（≤ 64） | 建议 SPDX 标识。 |
| `homepage` | 否 | http(s) 地址 | 发布页或源码页。 |
| `tags` | 是 | 内容类型代码数组，≥ 1，不重复 | 12 个封闭代码：`mission` `map` `costume` `texture` `animation` `translation` `character` `item` `vehicle` `ui` `tweak` `fix`。 |
| `primaryTag` | 是 | 一个内容类型代码 | 必须同时出现在 `tags` 里。 |
| `explicitContent` | 是 | true / false | 是否新增露骨的性内容。 |
| `languages` | 是 | 语言代码数组，≥ 1，不重复 | 这个 mod 带来哪些语言的游戏内文字。 |
| `saveRisk` | 是 | true / false | 停用或卸载后，已有存档可能读档出错或丢进度。任务包、服装包由 skill 默认置 true。 |
| `gameVersions` | 是 | 版本字符串数组，≥ 1 | 作者验证过的游戏版本，如 `["1.1.3"]`；本机版本不在列表 → 警告，不拦截。 |
| `depends` | 否 | `[{ guid, version? }]` | 硬依赖，见 §7。省略 = 无。 |
| `conflicts` | 否 | `[{ guid, reason? }]` | 不能共存的插件，见 §7。省略 = 无。 |
| `plugins` | 是（可为空数组） | `[{ path, guid, version }]` | `path`：`plugins/` 下的目录或 dll；`guid`、`version`：该 dll 的 BepInEx 插件 GUID 与版本（从 dll 读出来核对）。 |
| `content` | 是（可为空数组） | `[{ type, format, path, name }]` | `type`：内容类型代码；`format`：§4 对照表里的格式代码；`path`：包内目录或文件（不得在 `plugins/` 下；唯一例外是 `more-actions`，它的动作包本来就放在 `plugins/` 里）；`name`：落点里用的名字（`sfmpoc-map` 必须等于 `map.json` 的 `id`）。 |

约束：`plugins` 与 `content` 至少一个非空。语言代码用 BCP-47 写法（`zh-CN`、`en`、`ja`、`th`、`uk`），比较时不区分大小写，规范写法是地区大写。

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
| `more-actions` | animation | `plugins/` 下的一个目录（动作包） | `action.json`（只写与默认不同的字段）+ 可选 `<名>.bundle`、`expression.json`、音频 | 宿主插件自身目录的父级（＝部署后的 plugins 根）+ 任意插件目录/`Actions/<name>/`（扫描根：DLL 字符串推断；不另建链接：随包的 `plugins/` 整体联接进 `BepInEx/plugins/<id>/`） | 随 `plugins/` 整体联接 | `local.sfm.moreactions`（MoreActions） | 动作目录名 |
| `anim-replacer` | animation | 一个目录 | 无后缀的 `animbundle` 文件 | plugins 根 + `AnimReplacer/<包内相对路径>`（落点：作者帖明示；扫描根：未知） | 未知 | AnimReplacer（GUID **待补**，见 §10） | 文件名 |

说明：

- 翻译包在市面上都是插件形态（dll + 文本表 + 字体），所以走 `plugins`，不设内容格式。
- 装前静态校验：bundle 看文件头（`UnityFS`、版本 8、revision `2022.3.62f2` 或 `2022.3.62f2c1`、size 字段 = 文件大小）；JSON 必须可解析；`stageType` 跨包去重；同名文件 / 目录跨包去重。
- 新增一种格式 = 对照表小版本更新，不改 `schemaVersion`。v1 不设「自定义格式」逃生口。

## 5. 部署规则（链接部署）

- mod 包只存放在启动器的 **mod 库**（项目安装位置下的目录）。游戏副本里只出现**链接**，不出现副本：
  - 包内 `plugins/` → `<副本>/BepInEx/plugins/<id>`：一条目录联接（junction）。
  - 每个 `content` 条目 → 该格式的落点：目录条目用目录联接，单文件条目用文件符号链接（`more-actions` 除外，它随 `plugins/` 的联接一起进去）。落点的上级目录不存在时（如 `SfmPoC/Maps/`）由启动器创建并登记为自己所有。
- **停用 / 卸载 = 删除链接**。链接指向的内容永不删除、永不改写；config、存档、进度一概不动。对 `saveRisk: true` 的 mod 停用或卸载前弹确认。
- **所有权**：启动器记录自己创建的每一条链接。落点位置已有「不是自己创建的链接」的东西（原版文件、手放的旧插件、别的工具建的链接）→ 拒绝部署并报告，绝不覆盖。
- **允许写入的根只有三个**：`BepInEx/plugins/`、`CustomMissions/`、`CustomMissions2/`；对照表以外的路径一律拒绝。
- **特权**：目录联接不需要管理员权限；文件符号链接需要管理员或 Windows「开发者模式」。启动器首次部署时检测，不具备时明确提示，不退回到拷贝。
- 落点＝根类别＋固定子路径；固定子路径的末级目录名是宿主硬编码常量，启动器不可改名，只能在常量路径下为每个 mod 建下一级联接。
- 共享平铺目录（ModImages：texture-replacer 包根下的平铺 PNG）的联接方式未定，见 §10。
- **已实测**：BepInEx 6 递归扫描 `BepInEx/plugins`，穿过目录联接正常加载插件（票 #5）。内容落点的链接读取由启动器原型（#10）实测。

## 6. 校验规则

**错误**（拒绝导入 / 部署）：

1. JSON 语法错误；非 UTF-8 或带 BOM；超过 64KB。
2. 缺必填字段；字段类型或取值非法（枚举、语言代码、版本号、路径）。
3. `primaryTag` 不在 `tags` 里；数组里有重复项。
4. `plugins` 与 `content` 都为空。
5. `plugins[].path` 指不到 dll；从 dll 读出的 GUID / 版本与声明不符；`content[].path` 在包里不存在。
6. 依赖成环；`depends` 指向不存在且未被管理的插件（行为见 #16 与 #6 补充决定：拒绝本次操作，启用集合不变；单包自身 depends 成环拒绝导入）。
7. `depends` 未覆盖插件 DLL 中 `BepInDependency` 声明的全部硬依赖，或版本范围不含其最低版本——**以 DLL 为准**（#6 补充决定）；软依赖不强制。导入向导从 DLL 元数据生成 depends。

**警告**（可继续）：

1. 未知字段（保留不丢）。
2. `name` 缺界面语言；`gameVersions` 不含本机版本。
3. 声明了内容格式但宿主加载器不在已启用列表里（由 #16 定行为）。

通用：启动器从不改写 `mod.json`；用户设置、启用状态存在启动器自己的库里。

## 7. 依赖与冲突的写法

- `depends`、`conflicts` 一律引用**插件的 BepInEx GUID**（`^[a-zA-Z0-9._-]+$`）。理由：没被启动器管理的插件也能凭 dll 认出来。
- `version` 是范围：比较符写法（`>=1.7.1 <2.0.0`），支持 `^`、`~`、通配符，语义与 BepInEx 6 的 SemVer Range 相同；**裸版本 = 精确匹配**（BepInEx 6 的规则，v5 曾是 ≥）；省略 = 任意版本。
- 全部是硬依赖。不设可选依赖——要捆绑就放进同一个包（例：自行车 + MoreActions）。
- 不设 loadBefore / loadAfter / priority：插件顺序由 BepInEx 按插件自己的 `[BepInDependency]` 决定；内容包没有顺序概念。
- 声明了某种内容格式 = 自动硬依赖该格式的宿主加载器，不必再写进 `depends`。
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

- 已回填（2026-12-08 落点核实，见 `docs/research/map-loader-packages.md` 末尾补充节）：`sfmpoc-map` 落点、`more-actions` 结构、`customstage` 的 id ≥ 16、`anim-replacer` 落点。仍未定：`anim-replacer` 的宿主 GUID（没找到一手来源）→ 由 #16 定「GUID 未知时的识别方式」。
- 内容落点用链接读取是否被各加载器接受 → 启动器原型（#10）实测。
- 导入向导 → #6；依赖检测算法与冲突行为 → #16；skill 如何保证产出合规 → #18。
- 共享平铺目录（ModImages：texture-replacer 平铺 PNG）的联接方式：逐文件链接，还是依赖加载器支持子目录（未验证）→ 由 #6 定、#10 原型实测。
- SfmPoC 是否硬拼 `SfmPoC` 路径段、MoreActions 是否递归扫描：仅有 DLL 字符串证据，待运行时确认。
- 示例 `examples/mission-pack/` 是结构示例，进游戏验证在 skill 原型（#19）做。
