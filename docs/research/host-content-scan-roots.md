# 研究：各社区 mod 加载器「从哪个目录扫描内容」（只读 DLL 字符串证据）

- **问题**：每个宿主加载器把「内容目录」解析到哪个根？是固定根（游戏根 / BepInEx/plugins），还是「自身 DLL 所在目录 + 相对路径」？若后者，受管部署（目录联接）时落点会随 DLL 位移。
- **日期**：2026-12-08；**方法**：只读字符串扫描，不加载/不执行 DLL、不运行游戏、不改游戏副本。每个 DLL 分别按 `latin1`（.NET #Strings 元数据堆，含成员名）与 `utf16le`（#US 用户字符串堆，含路径/日志）解码，正则取可打印串后按主题词筛。未调用反编译器。
- **证据分级**：【已核实】= 文档或 DLL 内日志/用户字符串明示落点；【推断】= 只有成员名（API 引用）证据；【未知】= 无 DLL 或无证据。
- **检索边界**：仅任务列出的 8 个 DLL + 两个包内文档（SfmPoC 指南、SubwayStation README）。未反编译、未跑 `strings` 之外的动态手段；未读任何 cfg 运行时值。字符串总量级：Bicycle/MoreActions/CMv2 约 13–32 万字节，其余 2.5–13 万字节。

## 1. 结论速览表

| 宿主 | 内容目录 | 扫描根（级别） | 受管部署时落点怎么解析 | 信心 |
|---|---|---|---|---|
| SfmPoC v1.0.2 | `Maps/*/map.json` | `BepInEx/plugins`（`Paths.PluginPath` + `Maps`，推断） | 落点固定在 plugins 根，**不随 DLL 位移**；DLL 与 Maps 同目录只是分发巧合 | 中高 |
| SFM_CustomStage 1.0.1 | `stages/*/stage.json`（+ `assets/`） | `BepInEx/plugins`（`Paths.PluginPath` + 包目录，推断；文档落点 `plugins/SFM_CustomStage/stages`） | 同上，固定 plugins 根 | 中高 |
| SFM.MoreActions 1.7.1 | 任意 `BepInEx/plugins/<插件>/Actions/*.action.json` | **自身插件目录 + `Actions` 子目录**（反编译已核实，推翻本表原「父级」推断；见 [moreactions-discovery-logic.md](moreactions-discovery-logic.md)） | 只扫 `plugins/SFMMoreActions/Actions/`（cfg `[Actions] Directory` 可改默认 `"Actions"`）；不扫其他插件目录 | 高 |
| SFM.Bicycle 1.1.0 | 无自有扫描根（`Actions/` 由 MoreActions 扫） | — | 不适用；靠宿主插件发现 | 推断 |
| SFMCosplayLoaderMod | `plugins/ModCosplays`、`plugins/ModMaterials` | `Paths.PluginPath`（推断，强） | 固定 plugins 根；目录名不可改 | 中高 |
| Texture_Replacer（kumarin） | `plugins/ModImages`、`plugins/ModImagesDump` | `Paths.PluginPath`（推断） | 固定 plugins 根 | 中 |
| Custom Missions v1（1.2.1） | 游戏根 `CustomMissions/*.json` | `Paths.GameRootPath`（已核实成员名 + readme/实测） | 固定游戏根，与 DLL 完全无关 | 高 |
| Custom Missions v2（2.4.0） | 游戏根 `CustomMissions2/<项目>/` | 游戏根（推断；`PluginPath` 只见于 config/文档侧） | 固定游戏根 | 中高 |
| AnimReplacer | `plugins/AnimReplacer/`（F95 文档） | **未知**（本机无 DLL） | 未知，不猜 | 未知 |

## 2. 逐宿主

### 2.1 SfmPoC v1.0.2（地图）

- 证据（#US 原样）：`Maps`、`map.json`、`[PoC] 扫描 Maps 目录失败: `、`[PoC] Maps 目录里没有找到任何 map.json`、`[PoC] 发现地图包: `、`[PoC] 任务栏已按 Maps 目录追加 `；成员名：`get_PluginPath`、`Combine`、`GetDirectories`、`MapsRoot`、`get_EnabledMaps`；**没有** `GetDirectoryName`、`get_Location`、`GetExecutingAssembly`、`GetCurrentDirectory`。
- 证据（文档，MAP_DEV_GUIDE_EN.md:34-35 / 62-65 / 70）：安装到 `BepInEx/plugins/SfmPoC/Maps/<mapId>/`，加载器「scans `Maps/*/map.json`，按文件夹名排序取第一个 enabled」。
- 推理：根由 `Paths.PluginPath`（BepInEx 静态属性，值 = 游戏根/BepInEx/plugins）拼接而来，再枚举子目录找 `map.json`（`GetDirectories` 而非 `GetFiles`，与「一图一目录」吻合）。**这条与任务背景里「Maps/*/map.json 相对 SfmPoC.dll」的说法不一致**：DLL 里没有任何取自身位置的成员；之所以看起来「相对 DLL」，是因为分发时 SfmPoC.dll 与 `Maps/` 同在 `plugins/SfmPoC/`。无法从字符串判定 `SfmPoC` 段是否硬拼（该字面量同时是插件名，与路径字面量不可区分），但「拼上包目录名」比「直接 plugins/Maps」更符合指南落点。
- 对链接部署的含义：只要把内容接进 `<游戏>/BepInEx/plugins/SfmPoC/Maps/<id>`，把 SfmPoC.dll 放到 plugins 下别处（甚至 `plugins/Tools/`）仍应能扫到——扫的是 plugins 根，不是 DLL 目录。反之，把 `Maps` 跟着 DLL 挪出 plugins 会失效（推断）。
- 未能确认：运行时实际打印的根路径（日志 `扫描 Maps 目录失败: <path>` 才会露真值，需跑游戏）；`SfmPoC` 段是否硬编码。

### 2.2 SFM_CustomStage 1.0.1（地图）

- 证据（#US 原样）：`stages`、`stage.json`、`No stage defined in stages/*/stage.json`、` collides with the original stages (use >= 16)`、`Stage defined: `；成员名：`get_PluginPath`、`GetDirectoryName`、`Combine`、`GetFiles`。
- 证据（README.txt:44-47）：`BepInEx\\plugins\\SFM_CustomStage\\SFM_CustomStage.dll` + `...\\stages\\Subway\\...` + `...\\assets\\...`；README.txt:63 也写 `BepInEx\\plugins\\SFM_CustomStage\\stages\\Subway\\stage.json`。
- 推理：与 SfmPoC 同型——`Paths.PluginPath`（`get_PluginPath`）拼包目录再拼 `stages`，`GetFiles` 通配 `*/stage.json`。`GetDirectoryName` 更可能用于逐个文件路径求目录（stage 目录内含 `*.mesh`/`*.json`/`*.png`，`props` 取同目录纹理）。
- 对链接部署的含义：落点固定 `plugins/SFM_CustomStage/stages/<名>`；嫁接 `stages` 子树即可，DLL 位置不参与解析。
- 未能确认：`assets/` 是否也走同一根（DLL 里无 `assets` 用户字符串，只有包内实测目录存在）。

### 2.3 SFM.MoreActions 1.7.1（动作，宿主）

- 证据（#US 原样）：`*.action.json`、`.action.json`、`ACTION_BUNDLES_DISCOVERED bundles=`、`ACTION_PACK_REJECTED file=`、`Action folder escapes the Actions directory`、`File escapes its pack directory`、`Pack files must use relative paths`；成员名：`get_Location`、`GetDirectoryName`、`get_Assembly`、`EnumerateFiles`、`get_ConfigPath`；**没有** `get_PluginPath`。
- 推理：唯一一个走「自身程序集位置」的宿主——典型 `Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)`。配合实测行为（`SFMMoreActions/` 目录里没有 `Actions/`，而 `SFMBicycle/Actions/` 被扫到），根应为其目录的父级（即 `BepInEx/plugins`），再逐插件子目录找 `Actions`。两处「escapes」防护说明它在包目录内做相对路径校验。**更正（2026-12-09 反编译核实，推翻本段）**：扫描根是自身插件目录拼 cfg `[Actions] Directory`（默认 `"Actions"`），即 `plugins/SFMMoreActions/Actions/`，不扫其他插件目录；`SFMBicycle/Actions/` 实际由 `SFM.Bicycle.dll` 自读自用，不被 MoreActions 扫描——证据见 [moreactions-discovery-logic.md](moreactions-discovery-logic.md)。
- 对链接部署的含义：**这个宿主的内容落点会跟随 DLL**：DLL 住在 `plugins/X/`，扫描根就是 `plugins/`（推断）；把 DLL 连同其目录搬到 plugins 以外，扫描根变成新父级，`Actions/` 全部失效。嫁接内容时不能只挪内容、把 DLL 留原位（或反之）。
- 未能确认：是只扫 plugins 一级子目录还是递归；父级是「自己目录的上一级」还是 cfg 可覆盖（`get_ConfigPath` 存在，配置项未读）。

### 2.4 SFM.Bicycle 1.1.0（动作包，非宿主）

- 证据：`SFM.Actions.ExternalActionApi`、`LayeredMoreActionsSession`、`local.sfm.moreactions`、`SFM.MoreActions`；成员名 `get_Location`/`GetDirectoryName` 存在但无 `GetFiles`/目录枚举；构建期 PDB 路径 `D:\\Reverse\\Seleka2\\UnityProject\\Mods\\Bicycle\\obj\\Release\\net6.0\\SFM.Bicycle.pdb`（**编译机路径，非运行期扫描根**）。
- 推理：本包不扫描内容目录，它通过 MoreActions 的 API 注册动作；`Actions/Bicycle/`、`Actions/BicycleSeatUse/` 是被 MoreActions 扫到的数据。自身 `get_Location` 只用于加载随包 bundle/配置。
- 含义：对启动器而言它不是「内容宿主」，包内 `Actions/` 的落点由 MoreActions 决定。

### 2.5 SFMCosplayLoaderMod（服装）

- 证据（#US 原样）：`ModCosplays`、`ModMaterials`、`[GLTF] Scanning root: `、`[GLTF] 'ModCosplays' folder not found at: `、`[MAT] 'ModMaterials' folder not found at: `、`[GLTF] Subfolders found: `、`*.cosplay.json`、`*.mat.json`；成员名：`get_PluginPath`、`Combine`、`GetDirectories`、`GetFiles`。
- 推理：根 = `Paths.PluginPath`，再拼常量目录名 `ModCosplays`/`ModMaterials`，逐子目录读 descriptor。官方安装说明也是「DLL + 两个目录都进 `BepInEx\\plugins\\`」（见 cosplay-loader-format.md §补充 1），与成员名一致。
- 对链接部署的含义：落点固定 `plugins/ModCosplays`、`plugins/ModMaterials`，与 DLL 位置无关；两个目录名是硬编码常量，不能改名分流。
- 未能确认：是否有 cfg 覆盖根（未读到配置项字符串）。

### 2.6 Texture_Replacer_BE_il2cpp（贴图，kumarin）

- 证据（#US）：`ModImages`、`ModImagesDump`；成员名：`get_PluginPath`、`Combine`、`GetFiles`。
- 推理：`Paths.PluginPath` + `ModImages`（dump 目录为其同级 `ModImagesDump`），与 F95 安装说明「贴图放 ModImages」一致（translation-anim-texture-formats.md §3）。
- 含义：固定 plugins 根，联接 `plugins/ModImages`（或套装子目录）即可。
- 未能确认：`Select/<套装>` 子目录层级在 DLL 字符串里没直接出现（只在文档/实测），是否支持任意深度未验证。

### 2.7 Custom Missions v1 1.2.1

- 证据（#US）：`CustomMissions`、`*.json`、`Found ` / ` files in `、`Ignored `；成员名：`get_GameRootPath`、`GetFiles`；**无** `get_PluginPath`。
- 推理：根 = `Paths.GameRootPath`（游戏根，含 exe 那层）+`CustomMissions`，`GetFiles` 扫 `*.json`。与既有笔记（custom-missions-format.md §1-2：readme 与 4 个示例 json 就在游戏根 `CustomMissions/`）互相印证。
- 含义：**与 DLL 位置完全无关**；联接游戏根 `CustomMissions` 即可。若启动器只接管 plugins，此目录是唯一需要落到游戏根的例外族之一。
- 未能确认：是否递归子目录（v1 是平面 json，readme 未提子目录）。

### 2.8 Custom Missions v2 2.4.0

- 证据（#US）：`CustomMissions2`、`meta.json`、`config.json`、`Mission folder can not be a number`、`subfolders`；成员名同时有 `get_GameRootPath` 与 `get_PluginPath`、`GetDirectoryName`、`GetExecutingAssembly`、`GetDirectories`。
- 推理：两个根并存——插件根用于随包资源（`SFM_custom_mission_v2/` 下的 config.json、documentation.html、GUI/Save/Snapshots，实测目录见 custom-missions-format.md §1），游戏根用于 `CustomMissions2/` 项目目录（实测两个已装项目都在游戏根）。故内容落点=游戏根（推断），与 v1 同族。
- 含义：联接游戏根 `CustomMissions2`；DLL 位置不影响内容，但插件根下那份 config/资源随 DLL 走。
- 未能确认：`CustomMissions2` 是否逐项目一级子目录（`subfolders` 字面量存在，具体层级未验证）。

### 2.9 AnimReplacer（无本地 DLL）

- 本机未安装，任务也未给样本；F95 帖（translation-anim-texture-formats.md §2）只说数据放 `BepInEx\\plugins\\AnimReplacer\\`（与 dll 同目录）。扫描根是 `PluginPath` 还是 DLL 目录**未知**，不做推断。

## 3. 对规范与启动器需求的启示

1. **事实**：9 个宿主里只有 1 个（MoreActions）取自身程序集位置；SfmPoC / CustomStage / Cosplay / Texture_Replacer 用 `Paths.PluginPath`，两个 Custom Missions 用 `Paths.GameRootPath`。**含义**：规范 §4 的「固定落点」不应建模成「相对加载器 DLL」，而应建模成「根类别 + 相对子路径」四类：`gameRoot` / `pluginsRoot` / `pluginSelfDir` / `pluginParentDir`。
2. **事实**：多数加载器把包目录名写成常量（`SfmPoC`、`ModCosplays`、`ModImages`、`CustomMissions2`、`Actions`）。**含义**：联接目标的**末级目录名不可改**，启动器只能用联接改变其父级位置；规范应把「目录名」列为不可变字段，改名分流会直接失效。
3. **事实**：任务背景里「SfmPoC 相对自身 DLL」在 DLL 字符串层面不成立（无 `Location`/`GetDirectoryName`，只有 `get_PluginPath`）。**含义**：把 SfmPoC.dll 移出 `plugins/SfmPoC/`（但仍在 plugins 下）预计不影响地图发现；这条需要一次运行时确认后才能写进规范正文。
4. **事实**：MoreActions 是唯一「DLL 位置即扫描根父级」的宿主（推断）。**含义**：启动器对它做目录联接时，必须把 DLL 与 `Actions/` 的相对关系一并保持；若引入「一个 mod 一个目录」布局，也需保持其目录仍在 plugins 下。
5. **事实**：Custom Missions v1/v2 的内容在游戏根，不在 plugins。**含义**：启动器的联接目标表必须允许「游戏根级落点」，否则任务类内容无法纳入受管部署。
6. **事实**：证据强度不均——SfmPoC/CustomStage 有文档 + 成员名，Cosplay/Texture_Replacer/CMv2 只有成员名，AnimReplacer 无 DLL。**含义**：规范里每条落点应带「证据等级」字段；不要把「推断」写成硬约束，尤其 MoreActions 与 CMv2。

## 4. 仍未回答

- SfmPoC 是否硬拼 `SfmPoC` 段（字面量与插件名重叠，无法区分）；DLL 移出 plugins 后的行为未做运行时验证（约束：不运行游戏）。
- MoreActions 的扫描是 plugins 一级子目录还是更深递归；`get_ConfigPath` 是否存在可改根的配置键（未读 cfg）。
- Custom Missions v2 的内容根是否确实为 `GameRootPath`（两成员并存，无日志字符串明示）；`CustomMissions2` 下项目层级是否只允许一级。
- Texture_Replacer 的 `Select/` 套装层级与 cfg 是否可改 `ModImages` 名。
- AnimReplacer 的扫描根完全未知（本机无 DLL）。
- 所有宿主的「运行时实际根路径」都缺一条日志实证（如 `[GLTF] Scanning root:` 后面的值），本次只读约束下不可得。

## 5. 参考来源

- `D:/AppPath/sfm2-downloads/extract/SfmPoC_v1.0.2/SfmPoC.dll`（103,936 B）；指南 `SfmPoC/MAP_DEV_GUIDE_EN.md:34-35, 62-65, 70`，中文版 `MAP_DEV_GUIDE_ZH.md` 同内容。
- `D:/AppPath/sfm2-downloads/extract/SubwayStation_1.0.1/BepInEx/plugins/SFM_CustomStage/SFM_CustomStage.dll`（117,760 B）；`SubwayStation_1.0.1/README.txt:44-47, 63`。
- `D:/AppPath/sfm2-downloads/extract/SFM-Bicycle/BepInEx/plugins/SFMMoreActions/SFM.MoreActions.dll`（319,488 B）；`.../SFMBicycle/SFM.Bicycle.dll`（136,704 B）。
- `D:/AppPath/sfm2-downloads/extract/cosplay/SFMCosplayLoaderMod.dll`（137,728 B）。
- `D:/AppPath/sfm2-downloads/extract/ManakaHubnyiUkrainian/BepInEx/plugins/Texture_Replacer_BE_il2cpp.dll`（24,576 B）。
- `D:/AppPath/SecretFlasherManaka v1.1.3/BepInEx/plugins/SFM_custom_mission.dll`（78,336 B）、`SFM_custom_mission_v2.dll`（303,104 B）。
- 既有笔记：`docs/research/map-loader-packages.md`（§4、补充 A/B）、`cosplay-loader-format.md`（§1、补充 1）、`translation-anim-texture-formats.md`（§2-3）、`custom-missions-format.md`（§1-2）、`function-plugin-packages.md`（包布局）。
