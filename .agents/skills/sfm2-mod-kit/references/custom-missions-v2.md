# 事实卡（占位）：custom-missions-v2（任务 v2）

| 项 | 值 |
|---|---|
| 内容类型 type | `mission` |
| 格式代码 format | `custom-missions-v2` |
| 宿主插件 | Custom Missions v2 —— `BepInEx/plugins/SFM_custom_mission_v2.dll`，GUID `SFM_custom_mission_v2`（已知样本版本 2.4.0） |
| 包内路径形态 | 一个目录（`.code` 脚本 + 可选 `meta.json` + 资源子目录） |
| 落点 | 游戏根目录 `CustomMissions2/<content.name>/`（目录 → junction） |
| 冲突键 | 同名项目目录 |
| 校验器 | 无（只校验 mod.json 条目与 JSON 可解析） |

- 同步日期：2026-12-08。**占位卡**：以下事实来自公开资料，没有进游戏验证过，字段表也没有。
- 本卡自足：出处见卡末"维护者出处（生成时不读）"。

## 已知事实（未实测）

- 一个任务 v2 项目 = `CustomMissions2/` 下的一个目录，里面有若干 `.code` 文件（加载时全部合并；顺序"大概按字母序"，不要依赖）+ 可选 `meta.json`（标题、描述、设置项、默认是否激活）+ 资源子目录。
- `.code` 是类似 Python 的缩进语言，有 `label:`；具体 API 只有插件自带的文档，本原型期没有整理。
- 条件表达式语言与 v1 同源（仍是 `[a,b]` 且、`(a,b)` 或、`!` 取反，状态表更长）。
- **v1 与 v2 两个插件互斥**：两个 DLL 引用同一批任务 UI 类，同装会互相覆盖（具体症状未实测）。"只装 v2 + CM1 Emulator 扫 `Missions/` 跑 v1 任务"的社区路线未验证。
- 字体：v2 按精确文件名加载字体（如 `NotoSerifSC-Regular.ttf`、`NotoSansKR-Regular.otf`）。
- v2 插件自己的目录 `SFM_custom_mission_v2/` 下有 GUI、存档、快照。

## 本原型期能做到 / 做不到

- **能做到**：生成 mod.json 的 content 条目（`{"type":"mission","format":"custom-missions-v2","path":"missions/<名>","name":"<名>"}`）+ 项目目录骨架（`assets/custom-missions-v2.code`、`assets/meta.json` 都是占位）+ README；打印部署命令；判读"v2 插件已加载"这一行日志。
- **做不到**：写 `.code` 脚本；校验 v2 字段；保证任务能跑。
- 规则：用户没有明确要 v2（复杂逻辑 / 需要 v2 脚本 API）就用 v1；决定用 v2 前先把"互斥"和"未实测"告诉用户。

## 日志关键行

见 `references/log-lines.json` 的 `custom-missions-v2` 段（除"插件已加载"外都未实测）。

## 维护者出处（生成时不读）

`docs/research/custom-missions-format.md:17-20`（插件与目录）、`:22`（与 v1 同挂任务 UI）、`:43-58`（v2 项目）、`:47-56`（`.code` 与表达式）、`:64`（CM1 Emulator）、`:83-87`（社区路线、字体）；`docs/specs/mod-json-v1.md` §4（落点、冲突键）、§5、§6；`docs/specs/skill-toolchain-v1.md` §6（任务默认 v1、互斥）；`BepInEx/LogOutput.log` 实样（2026-12-08，1.1.3 副本）：`Loading [Custom Missions v2 2.4.0]`、`Load Font NotoSerifSC-Regular.otf`。
