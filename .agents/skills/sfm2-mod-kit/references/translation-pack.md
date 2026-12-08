# 事实卡（占位）：翻译包

| 项 | 值 |
|---|---|
| 内容类型 type | 无（走 `plugins`，没有专门的内容格式） |
| 格式代码 format | — |
| 宿主插件 | 取决于目标：本地化插件 DLL 由用户指定（已知有泰语、乌克兰语两个现成包） |
| 包内路径形态 | `plugins/<目录>/` 里放 DLL + 文本表 JSON + 可选字体 |
| 落点 | `BepInEx/plugins/<包 id>/`（整个 plugins/ 目录 → junction） |
| 冲突键 | 插件 GUID |
| 校验器 | 只校验 mod.json 的 plugins 条目（DLL 的 GUID / 版本与声明一致）与文件类型白名单 |

- 同步日期：2026-12-08。**占位卡**：以下事实没有进游戏验证过。
- 本卡自足：出处见卡末"维护者出处（生成时不读）"。

## 已知事实（未实测）

- 市面上的翻译包都是**插件形态**：本地化插件 DLL + 它读的文本表 JSON + 可选字体，所以没有内容格式，整包走 `plugins`。
- 已知最小形态：`BepInEx/plugins/<包目录>/` 里 DLL 与 JSON 同目录；字体可能放在游戏根目录（如 `NotoSerifSC-Regular.otf`）。
- 文本表的键结构取决于目标插件，各不相同。

## 本原型期能做到 / 做不到

- **能做到**：写 mod.json（`plugins` 条目：path / guid / version 从 DLL 读出来核对）+ 复制用户给的文本表和字体 + README；打印部署命令。
- **做不到**：生成文本表内容、猜键结构、校验文本表、保证显示效果（字体缺字要进游戏看）。
- 生成前必须让用户给出：目标插件及其 DLL、一份现成的文本表样例、要替换的条目。产物含游戏原文时只留在用户本地，不分发。

## 日志关键行

见 `references/log-lines.json` 的 `translation` 段（未实测）。

## 维护者出处（生成时不读）

`docs/research/translation-anim-texture-formats.md:22-62`（插件形态、最小目录草图、字体、泰语 / 乌克兰语包）；`docs/specs/mod-json-v1.md` §3（plugins 条目）、§4 末（"翻译包走 plugins，不设内容格式"）；`docs/specs/skill-toolchain-v1.md` §6（产物只限本地）。
