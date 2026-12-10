# 部署命令（启动器做出来之前的过渡做法）

**skill 自己不写游戏目录、不建链接、不启动游戏**（skill-toolchain-v1 §7）。本页是给用户手动执行用的；`scripts/deploy_commands.py` 会按下面的规则把命令打印出来。

## 规则来源：mod-json-v1 §5

1. 包放在启动器的 mod 库里（原型期：用户指定的任意目录，不要放进游戏目录）；游戏副本里**只放链接**。
2. `plugins/` → `<游戏目录>/BepInEx/plugins/<包 id>`，一条目录联接（junction）。
3. 每个 `content` 条目 → 该格式的落点（见下表）：目录条目用目录联接，单文件条目用文件符号链接；`more-actions` 分两种：自带 `plugins[]` 的（Bicycle 型）随 `plugins/` 联接一起进去由自身插件读取；`plugins[]` 为空的独立动作包 v1 不自动建链接，需用户手动放到 MoreActions 插件目录下的 `Actions/<name>/`。
4. 落点的上级目录不存在时先创建（如 `SfmPoC/Maps/`）。
5. 落点已经有东西、且不是启动器/skill 建的链接 → **不覆盖，停下来问用户**（§5："never overwrite"）。
6. 可写根只有三个：`BepInEx/plugins/`、`CustomMissions/`、`CustomMissions2/`；其它位置一律不碰。
7. 目录联接不需要管理员权限；文件符号链接需要管理员权限或开发者模式。
8. 禁用 / 卸载 = 只删链接，不删包。
9. `saveRisk: true` 的包在禁用前要确认。
10. 落点里固定不变的子路径（`CustomMissions/`、`SfmPoC/Maps/`、`ModImages/`、`AnimReplacer/` …）是宿主插件的常量，不能改名。

## 落点速查（mod-json-v1 §4）

| format | 包内 path | 落点（相对游戏目录） | 链接类型 |
|---|---|---|---|
| custom-missions-v1 | 单个 .json | `CustomMissions/<name>.json` | 文件符号链接 |
| custom-missions-v2 | 目录 | `CustomMissions2/<name>/` | 目录联接 |
| sfmpoc-map | 目录 | `BepInEx/plugins/SfmPoC/Maps/<name>/` | 目录联接 |
| customstage | 目录 | `BepInEx/plugins/SFM_CustomStage/stages/<name>/` | 目录联接 |
| cosplay-part | 目录 | `BepInEx/plugins/ModCosplays/<name>/` | 目录联接 |
| cosplay-material | 目录 | `BepInEx/plugins/ModMaterials/<name>/` | 目录联接 |
| texture-replacer | 目录 | `BepInEx/plugins/ModImages/<包内相对路径>`（每个文件一条；平铺目录的联接方式未定，见 §10） | 文件符号链接 |
| anim-replacer | 目录 | `BepInEx/plugins/AnimReplacer/<包内相对路径>` | 目录联接 |
| more-actions | `plugins/…/Actions/<name>` | 带 `plugins[]`：随 `plugins/` 联接；独立动作包（`plugins[]` 为空）：手动放到 `MoreActions/Actions/<name>/` | — |

## 怎么生成命令

    py -3.12 <skill目录>/scripts/deploy_commands.py <包目录> --game-dir <游戏目录>

- 输出是一段 cmd.exe 批处理（`mklink /J` 建目录联接，`mklink` 建文件符号链接），每条链接前有 `if exist … (跳过) else (mklink)` 保护，开头有 `pause` 让用户再确认一次。脚本**只打印，不执行**。
- 加 `--uninstall` 打印卸载命令（目录联接用 `rmdir`，文件链接用 `del`）。
- 加 `--out <文件.cmd>` 把批处理写到文件；建议用户先读一遍再以管理员身份运行（文件符号链接需要）。
- `--game-dir` 下没有 `BepInEx/` 目录时脚本以退出码 2 结束，不输出命令。

## 提示用户时的固定说法

> 下面是部署命令，需要你自己在 cmd 里执行（文件符号链接要用管理员身份或开开发者模式）。执行前请确认游戏目录路径无误；执行后启动游戏、走到任务区域触发一次、退出游戏，再把 `BepInEx/LogOutput.log` 给我判读。

禁用与卸载只删链接：删掉 `BepInEx/plugins/<包 id>` 这条联接和各落点链接即可，包目录原样保留。
