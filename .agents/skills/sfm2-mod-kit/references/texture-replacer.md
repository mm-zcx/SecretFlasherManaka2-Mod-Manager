# 事实卡（占位）：texture-replacer（贴图包）

| 项 | 值 |
|---|---|
| 内容类型 type | `texture` |
| 格式代码 format | `texture-replacer` |
| 宿主插件 | kumarin 的 Texture Replacer —— `com.kumarin.Texture_Replacer`（已知样本版本 1.4.0.2） |
| 包内路径形态 | 一个目录，里面是按"目标贴图"命名的 PNG，可带子目录 |
| 落点 | `BepInEx/plugins/ModImages/<包内相对路径>` |
| 冲突键 | 目标贴图的相对路径 |
| 校验器 | 目录骨架、PNG 文件类型白名单；**不校验文件名规则** |

- 同步日期：2026-12-08。**占位卡**：以下事实没有进游戏验证过。
- 本卡自足：出处见卡末"维护者出处（生成时不读）"。

## 已知事实（未实测）

- 插件从 `BepInEx/plugins/ModImages/` 读贴图；文件名形如 `texture_00_<CRC32 十六进制>_.png`，可以放在子目录里（如 `Select/<套装名>/`）。
- 游戏里 Alt+F11 / Alt+Shift+F11 把当前贴图导出到 `ModImagesDump/<场景>/`，导出文件名就是要替换的名字（F12 在套装间切换）。
- "ModImages 是多个包共享的平铺目录"时启动器怎么建链接还没定，未实测。

## 本原型期能做到 / 做不到

- **能做到**：写 mod.json 的 content 条目（`path` = 贴图目录，`name` = 包内名字）+ 复制用户给的 PNG + README；打印部署命令（按文件逐个建符号链接）。
- **做不到**：自己截取 / 提取游戏贴图；校验文件名是否符合 `texture_00_<crc32>_.png`；保证替换生效。
- 用户给的贴图必须是用户自己做的或可再分发的；**不能**从游戏副本里导出后打包。

## 日志关键行

见 `references/log-lines.json` 的 `texture-replacer` 段（未实测）。

## 维护者出处（生成时不读）

`docs/research/translation-anim-texture-formats.md:107-125`（ModImages、导出快捷键、Select 子目录、版本）；`docs/research/host-content-scan-roots.md:17`、`:60-64`（扫描根 = 插件目录下的 ModImages）；`docs/specs/mod-json-v1.md` §4（贴图行、静态检查）、§10（共享平铺目录的链接方式待定）；`docs/specs/skill-toolchain-v1.md` §6（红线：不打包游戏自带素材）。
