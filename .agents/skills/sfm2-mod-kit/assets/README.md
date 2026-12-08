# assets/ —— 模板目录

生成包时把这些文件**复制到输出目录再改**，不要在原地改。文件名占位说明见每节的"占位"。

| 文件 | 用途 | 状态 |
|---|---|---|
| `mod.json` | 任务包的 mod.json 样板（只带 content，custom-missions-v1） | 可用（本身能通过校验） |
| `mission-v1.json` | 任务 v1 JSON 最小样例（自己写的，2 个区域、3 个检查点、1 个子条件、1 个 travelcondition、1 个 oncomplete 脚本） | 可用；**坐标是占位值**，必须用 F9 实测替换 |
| `pack-README.md` | 包内 README 样板（`{{…}` 是待填占位） | 可用 |
| `custom-missions-v2.code` | 任务 v2 的 .code 骨架 | 占位：只有注释，未实测 |
| `meta.json` | 任务 v2 的 meta.json 骨架 | 占位：字段来自研究笔记，未实测 |
| `translation.json` | 翻译文本表样板 | 占位：目标插件不同格式不同，未实现 |
| `plugin-template/` | 插件工程模板（csproj + Plugin.cs，net6.0，interop 引用，Private=false） | 占位：本原型期不实现（第 2 层能力） |

## 占位说明

- 任务 v2 骨架、翻译文本表、插件工程模板在本原型期都**只留文件名与说明**，对应的占位事实卡在 `references/`。需要时按事实卡里"本原型期能做到 / 做不到"向用户说明。
- 任务 v1 之外的内容格式（地图、关卡、服装、贴图、动作）没有模板：只能生成 mod.json 条目 + 目录骨架 + README。
