# 事实卡（占位）：more-actions（纯配置动作包）

| 项 | 值 |
|---|---|
| 内容类型 type | `animation` |
| 格式代码 format | `more-actions` |
| 宿主插件 | MoreActions —— `local.sfm.moreactions` |
| 包内路径形态 | `plugins/<任意目录>/Actions/<动作名>/action.json`（可带 `<名>.bundle`、`expression.json`、音频） |
| 落点 | 不单独链接，随 `plugins/` 的 junction 生效 |
| 冲突键 | 动作目录名 |
| 校验器 | 路径形态、`action.json` 存在且 JSON 可解析、bundle 头；**不校验 action.json 字段** |

- 同步日期：2026-12-08。**占位卡**：以下事实没有进游戏验证过。
- 本卡自足：出处见卡末"维护者出处（生成时不读）"。

## 已知事实（未实测）

- MoreActions 插件扫描自己所在目录下的 `Actions/<动作名>/`；所以包内路径必须是 `plugins/<x>/Actions/<动作名>`（mod.json Schema 的正则：`^plugins/.+/Actions/[^/]+$`）。
- `action.json` 只写"非默认字段"。已知最小写法：
  - `{"stats":{"staminaPerSecond":0.05}}` —— 只改数值参数；
  - `{"nativeKind":"SitDildo"}` —— 复用游戏内置动作。
- 带 bundle 的动作包属于第 3 层能力，本原型期不做。
- "纯配置动作包是否真的可行"仍是待定项：没有任何一个进游戏跑通过的样本。

## 本原型期能做到 / 做不到

- **能做到**：生成 mod.json 的 content 条目（`path` = `plugins/<x>/Actions/<名>`，`name` = 动作目录名）+ `action.json`（字段由用户给出）+ README；打印"不单独链接"的说明；判读"插件已就绪"的日志行。
- **做不到**：告诉用户有哪些动作名和字段可用；校验字段；保证生效。用户没给字段来源（现成样例或插件文档）时只说明做不到，不编字段。

## 日志关键行

见 `references/log-lines.json` 的 `more-actions` 段（未实测）。

## 维护者出处（生成时不读）

`docs/research/map-loader-packages.md:171-189`（结构、action.json 最小写法、`*.action.json` 也接受）、`:196-210`（GUID 表）；`docs/research/host-content-scan-roots.md:14`、`:40-45`（扫描根 = 插件程序集所在目录的上级）；`docs/research/function-plugin-packages.md:46`；`schemas/mod-json/v1.schema.json` contentEntry 的 more-actions 分支；`docs/specs/skill-toolchain-v1.md` §11（纯配置动作包可行性待定）。
