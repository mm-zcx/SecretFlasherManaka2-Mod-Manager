# 事实卡（占位）：地图 / 关卡 / 服装 / 动画替换

本原型期这四种内容类型都**只写 mod.json 的 content 条目 + 目录骨架 + README**，字段表与校验器都还没有。下面每种格式的条目写法照抄，字段值全部由用户提供；出处见卡末"维护者出处（生成时不读）"。同步日期：2026-12-08；全部未实测。

## sfmpoc-map（地图包）

| 项 | 值 |
|---|---|
| 条目 | `{"type":"map","format":"sfmpoc-map","path":"maps/<名>","name":"<名>"}` |
| 宿主插件 | SfmPoC —— `com.sfm.poc` |
| 包内形态 | 目录里有 `map.json`（`id` = 目录名 = `name`；`enabled`、`stageType`、`sceneName`、`sceneBundle`；可选 `missionBundle`、`thumbnail`）+ 场景 bundle（可选任务 bundle、`scene_text.json`、缩略图） |
| 落点 | `BepInEx/plugins/SfmPoC/Maps/<name>/`（目录联接；落点经插件指南原文核实） |
| 冲突键 | `stageType`、场景名 |
| 校验器 | `map.json` 存在且 `id` = `name`；bundle 头；跨包 `stageType` 去重 |

- **能做到**：条目 + `map.json` 骨架 + 复制用户给的 bundle。**做不到**：做新地图、校验 `stageType` / `sceneName` 是否存在。

## customstage（关卡包）

| 项 | 值 |
|---|---|
| 条目 | `{"type":"map","format":"customstage","path":"stages/<名>","name":"<名>"}` |
| 宿主插件 | SFM_CustomStage —— `local.sfm.customstage` |
| 包内形态 | 目录里有 `stage.json`（`id` ≥ 16）+ `*.bundle` + 可选 `assets/`、`props/`、`CREDITS.txt`、封面 |
| 落点 | `BepInEx/plugins/SFM_CustomStage/stages/<name>/`（目录联接；README 核实） |
| 冲突键 | stage id；模板舞台名 |
| 校验器 | bundle 头；文件类型白名单 |

- **做不到**：校验 `stage.json` 字段；做关卡。

## cosplay-part / cosplay-material（服装包）

| 项 | 值 |
|---|---|
| 条目 | `{"type":"costume","format":"cosplay-part","path":"cosplays/<名>","name":"<名>"}`（材质包用 `cosplay-material`） |
| 宿主插件 | Cosplay Loader —— `com.TetoraFetora.SFMCosplayLoaderMod` |
| 包内形态 | `cosplay-part`：目录里有 `descriptor.json` + `mesh.glb`；`cosplay-material`：`descriptor.json` + PNG |
| 落点 | `BepInEx/plugins/ModCosplays/<name>/`；材质包 `…/ModMaterials/<name>/` |
| 冲突键 | 模型名 / 材质名 |
| 校验器 | 文件类型白名单、JSON 可解析 |

- **能做到**：条目 + 复制用户给的 `descriptor.json` 与 GLB / PNG（本原型期有字段表草图，但没做成校验器）。**做不到**：做网格、改 GLB、校验 descriptor 字段。

## anim-replacer（动画替换包）

| 项 | 值 |
|---|---|
| 条目 | `{"type":"animation","format":"anim-replacer","path":"anims/<名>","name":"<名>"}` |
| 宿主插件 | AnimReplacer —— **GUID 未知**（校验器给 `W_CONTENT_HOST_GUID_UNKNOWN`） |
| 包内形态 | 目录里是**没有扩展名**的 `animbundle` 文件 |
| 落点 | `BepInEx/plugins/AnimReplacer/<包内相对路径>`（扫描根由 DLL 字符串推断，未实测） |
| 冲突键 | 文件名 |
| 校验器 | 文件名必须是 `animbundle` 或 `*.animbundle` |

- **做不到**：确认宿主 GUID；做 bundle；保证替换生效。

## 维护者出处（生成时不读）

`docs/research/map-loader-packages.md:63-95`（map.json 字段）、`:96-112`（stage.json）、`:171-181`（SfmPoC 落点，指南原文 `MAP_DEV_GUIDE_EN.md:62-65`）、`:183-189`（MoreActions 结构）、`:190-194`（customstage id ≥ 16）、`:196-210`（GUID 表）；`docs/research/cosplay-loader-format.md:14-62`、`:114-118`；`docs/research/translation-anim-texture-formats.md:63-106`（anim-replacer）；`docs/research/host-content-scan-roots.md:14`、`:20`、`:81-83`（扫描根；AnimReplacer 未定）；`docs/specs/mod-json-v1.md` §4（四种格式的落点与冲突键）、§10（AnimReplacer GUID 待补）；`docs/specs/skill-toolchain-v1.md` §6（第 3 层能力不做）。
