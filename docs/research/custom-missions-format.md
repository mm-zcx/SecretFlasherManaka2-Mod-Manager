# 调研笔记：Custom Missions 内容包格式（v1 JSON / v2 .code）

- **问题**：任务内容包的精确格式——目录结构、文件命名、必填/可选字段、脚本语法与可用 API、示例与校验方式；v1↔v2 差异；已知坑（两版本同挂时 UI 互相覆盖）；哪些是纯数据包、哪些需要插件。
- **日期**：2026-12-08
- **状态**：部分回答（v1 字段、v2 语言与 API、包结构、示例均已回到一手来源；F95 帖正文未重读，部分坑的成因是推测）

## 检索边界

- 本机只读检查（本次最权威来源）：已改装副本 `D:/AppPath/SecretFlasherManaka v1.1.3` 下的 `CustomMissions/`、`CustomMissions2/`、`BepInEx/plugins/SFM_custom_mission*.dll`。只读文件、用 python zipfile 在内存中列出并读取 Examples.zip 成员（未解压到游戏目录）、对 DLL 做字节级字符串提取；未运行任何 exe，未修改/移动任何游戏文件。
- 网络线索：F95 CM 帖 URL 取自 docs/research/manaka2-game-and-mod-scene.md（本次未重读帖子正文）；GitHub 源码未抓取（本机 DLL 与文档已是一手来源，优先级更高）。
- 证据标记：【已证实】= 本机一手文件实测或文件内容直接可读；【推测】= 由已证实事实推出。

## 1. 两个插件（一手：DLL 版本字符串）

| | v1 | v2 |
|---|---|---|
| DLL | `BepInEx/plugins/SFM_custom_mission.dll` | `SFM_custom_mission.dll` + `SFM_custom_mission_v2/`（含 config.json、documentation.html、GUI、Save、Snapshots）+ `SFM_custom_mission_v2.dll` |
| 版本 | 1.2.1（AssemblyInformationalVersion） | 2.4.0 |
| BepInEx 插件 GUID/名 | `SFM_custom_mission` / "Custom Missions" | `SFM_custom_mission_v2` / "Custom Missions v2" |
| 内容目录 | 游戏根目录 `CustomMissions/` | 游戏根目录 `CustomMissions2/` |

两者 GUID 不同，不是插件 GUID 冲突；但两者的字符串里都引用了同一批游戏 UI 类（`ExposureUnnoticed2.ObjectUI.InGame.MissionPanel.MissionPanelView`、`ExposureUnnoticed2.ObjectUI.MissionMenuPanel.MissionMenuPanelView`；v2 另引用 `ResultPanelView`）——两个版本同时启用时都会挂接/替换同一套任务面板与任务菜单 UI，这是「同挂互相覆盖」坑的机制。【已证实】共同引用的类名来自 DLL 字符串；【推测】覆盖的具体表现（谁后加载谁赢、任务列表重复等）本次未实测。

## 2. v1：CustomMissions/（纯 JSON 数据包）

一手来源：`CustomMissions/readme.txt`（13,761 B，全文即官方格式文档）与 4 个自带示例（`testmission.json`、`testmission2/3.json`、`testmissiondog.json`）。

- **包形态**：一个任务 = 一个 `.json` 文件，直接丢进游戏根目录的 `CustomMissions/` 文件夹；**无 meta.json、无子目录约定、无脚本**——v1 任务是纯数据包，由插件解释。改扩展名或删文件即不再加载。
- **调试/校验方式**（readme）：游戏内按 **F9** 在 BepInEx 控制台看当前坐标等状态；**Ctrl+F9** 列出官方任务与 cosplay 物品名（写 condition 要用）；**Alt+F9** 重载自定义任务（进度清零）。没有独立 schema 校验器；合法性靠加载时与运行时报错。【已证实】
- **顶层字段**（readme + testmission.json 实测键）：
  - `title`（任务名）、`listmission`（bool：是否显示在官方任务列表中）、`addtitleinlist` / `addtitleinpanel`（把标题自动加进描述）
  - `zones`：数组，每项 `{id, areas:[...]}`；area `type` ∈ sphere / cylinder / cuboid，`stage` 为游戏舞台名（readme 列出 1.0.9 的 8 个：Apart、Convenience、FashionShop、Residence、ShoppingMall、StationFront、Park、Mansion）；sphere/cylinder 用 `x,y,z,r`（cylinder 加 `h`），cuboid 用 `x1..z2,w,h`；可选 `outlinehidden`、`compasshidden`。cylinder/cuboid 计算更贵，能用一个 sphere 就别用。【已证实】
  - `subconditions`：`{id, condition}`，id 不能含空格，供复用。
  - `checkpoints`：数组，每项 `{id, zone, condition, travelcondition?, nextcheckpoint?}`：
    - `condition` 对象：`rp`（一次性 RP）或 `rppersec`（与 rp 互斥）、`duration`（需持续秒数）、`description`、`reset`（默认 true！离开区域即清进度）、`hideprogress`、`hidepanel`（false/true/"IfNotCondition"）、`itemconditions`、`oncomplete` / `onmetcondition` / `onviolatecondition`（脚本数组）。
    - `condition.condition` 字符串：状态表达式语言。裸状态（Naked、Blindfolded、VibrationHigh、Exposed_Front…，readme 列了 50+ 个）+ 可比较数值的状态（Ecstasy、Detection、Item_x>=1、Rank、HeartRate 等，11 个）+ 运算符 == != > < >= <=（**状态必须在左边**）+ 逻辑组合：`[a,b]`=AND、`(a,b)`=OR、`!`=NOT，可嵌套（readme 给 4 个例子）。类别条件带前缀：`Action_名`、`Cosplay_ID`、`OwnsCosplay_ID`、`AdultToy_名`、`OwnsAdultToy_名`、`Item_名`、`SubCondition_id`、`MissionCompleted_任务id`、`Skill_名`、`Exposed_部位`（None/Front/Upper/Hip/HipCrouch/All，含隐含关系 Upper→Front、Hip→HipCrouch）。不会警告不可能达成的组合。【已证实】
    - `travelcondition`：路途条件（同 condition 但无 duration/reset；违约须回上一 checkpoint；多一个 `faildescription`）。
    - `nextcheckpoint`：`{selectortype: NextIndex|SpecificId|RandomId, id?/ids?}`。
  - **oncomplete 脚本**（v1 全部脚本类型，readme 列全）：dropitem、collectItem、setVibrator、setPiston、lockHandcuffs、unlockHandcuffs、setPlayerPosition、setStage、setAction、equipCosplay、unequipCosplay、unequipAllCosplay、equipAdultToy、unequipAdultToy；`onviolatecondition` 额外有 setCheckpoint（NextIndex/SpecificId/RandomId）。每个脚本的参数表见 readme（如 dropitem: itemtype, stage, x, y, z, compasshidden?）。
- **最小可用示例**：readme 与插件自带的 `testmission.json`（5.7KB，含 title/listmission/zones/checkpoints/rp/oncomplete/nextcheckpoint 全链路）即官方示例，此处只引用不粘贴全文。
- 示例任务清单：本机 `CustomMissions/` 下 4 个 json【已证实】。

## 3. v2：CustomMissions2/（文件夹项目 + 自有脚本语言）

一手来源：`BepInEx/plugins/SFM_custom_mission_v2/documentation.html`（243KB 官方 API 文档，随插件分发；本次全文转文本提取）+ `CustomMissions2/Examples.zip` + 已安装的两个 v2 项目（"drop bra and panties"、"CM1 Emulator"）。

- **包结构**【已证实，doc "File Structure"】：每个内容包 = `CustomMissions2/` 下**一个自己的文件夹**（项目）。项目内：
  - 若干 `.code` 文件（可拆多文件，**加载时全部合并为一个**；合并顺序"大概按字母序但别依赖"——文件必须能以任意顺序运作）；编码必须 UTF-8。
  - 可选 `meta.json`：多语言 `title`/`description`（字符串或按语言代码的对象，缺省回落到列表第一个语言）+ 可选 `settings` 数组（类型 Label / Integer / Float / Boolean / String / Enum；Integer/Float 需 minvalue/maxvalue；Enum 的 `default` 是索引、`_settings` 里读出的是数字；设置按存档保存），代码里通过内置全局 `_settings.名字` 读取。示例：本机 "drop bra and panties/meta.json"（仅 title/description/defaultactive）与 Examples.zip 里 Test/meta.json（全类型 settings + En/Ja 双语）。
  - 其他资源可放子文件夹（如 MessengerExample/Images/test.png，代码用 `GetImageReference("Images/test.png")` 引用）。
  - 可选 `defaultactive`（meta.json，false 时不自动启用）。
- **脚本语言**（doc "General/Control Structures"）：类 Python 的缩进敏感语言但**标签/函数定义用 `label:`**；if/elseif/else、while、for in Range(...)、break、return；类型 Number/String/Boolean/List/Object；常量 true/false/null；函数返回 `_result`（或 `return 表达式` 隐式赋值）；位置参数读 `_args[0]`，命名参数直接作变量；作用域：函数/线程各有局部作用域，可读外层，命名参数会遮蔽；线程标签 `label:` 顶部可写 `thread = _this`。性能提示（doc Tips）：`if value == 0` 比 `if (value == 0)` 快；`list["0"]` 比 `list[0]` 慢、`list.arg1` 比 `list["arg1"]` 快。【已证实】
- **可用 API**（doc Functions/Objects 章）：Log/Warning/Error、Global/Local/FindVariable 等；游戏函数（含 DropItem、LockHandcuffs、ShowBlackscreen、PlaySoundEffect 等，与 v1 的 oncomplete 脚本对应）；Graphics/Audio/Math(向量)/Strings/Files（GetFiles、GetFileExtension、CreateListFromJson 等）；对象类：List、Thread（CreateThread、Goto）、Listener/EventListener、MissionPanel、MissionMenuItem、Area/Zone（CreateArea(type="sphere",stage=...,x,y,z,r)、CreateZone、Inside()、SetColor 等）、Condition（CreateCondition("[Exposed_Front,Exposed_Hip,!Exposed_All]")——**v1 的条件表达式语言原样保留**）、ItemCondition、InteractArea、Text、Messenger Chat（CreateMessengerChat/Add/SetButtons/Clicked，可插图）、Audio、Gallery、Snapshot、NPC（CreateNPC）、Input（CreateInput("<Keyboard>/space", interaction="hold(duration=0.5)")）。
- **内置全局**：`_state`（玩家状态，doc 附录含 Position.stage 等）、`_save`（按任务名存取的持久数据）、`_settings`、`_stagechanged`、`_timediff` 等（doc "Built-In Global/Local Variables" 章）。
- **附录常量**：SoundEffect、StageType、Action、AdultToy、Skill、Item、DropItemType、AvatarType 等游戏常量全表（doc 明确警告"并非全部可用，有的会报错"）。
- **任务形态**：v2 没有声明式任务格式——任务就是运行脚本的线程；任务菜单项用 `CreateMissionMenuItem()`（Tab 菜单的 Missions 页）、进度用 `CreateMissionPanel()` 自行驱动。参考实现：Examples.zip `Test/testmission.code`（用 common.code 里的 generic_listener 通用检查器串起多 checkpoint 任务）。
- **校验方式**：无离线校验器；Log/Warning/Error 进 BepInEx 控制台；v1 的 F9/Ctrl+F9 调试法对应游戏本体（是否 v2 仍绑定同样热键：未核实）。
- **最小可用示例**：Examples.zip 中各项目（引用不粘贴）；"drop bra and panties/main.code"（5.9KB）是本机可直接参照的最小真实包。

## 4. 纯数据包 vs 需要插件

- **v1 JSON 任务 = 纯数据**：只依赖 v1 插件的解释器，无任何用户代码；管理器只需搬运/增删 json 文件。
- **v2 .code 项目 = 图灵完备脚本包**：需要 v2 插件的完整运行时（含虚拟机、UI、存档 `_save`）；`meta.json` + 静态资源本身是数据，但没有 .code 就什么也不做。
- **桥接**：本机装有 **CM1 Emulator**（`CustomMissions2/CM1 Emulator/`，4 个 .code 文件）——它是一个 v2 项目，`missions.code` 扫描 `Missions` 子文件夹里的 **v1 .json**（`GetFiles("Missions", subfolders=true)`，扩展名 .json 才加载），把 v1 数据翻译成 v2 线程运行；加载时给 subcondition id 加随机数字前缀"避免与其他任务的 subcondition 名冲突"。即：装了 CM1 Emulator 后，v1 数据包也可以只在 CustomMissions2 下分发。运行细节（覆盖度、兼容性）未实测。【已证实：文件与代码片段；未核实：运行兼容性】

## 5. v1↔v2 差异速查

| 维度 | v1 (1.2.1) | v2 (2.4.0) |
|---|---|---|
| 包形态 | 单个 .json 文件 | 一个文件夹项目（多个 .code + meta.json + 资源） |
| 内容 | 纯声明式数据（zones/checkpoints/条件表达式/oncomplete 脚本） | 自有编程语言，全 API 驱动 |
| 条件表达式 | 有（readme 定义） | 原样保留在 CreateCondition() 里，且状态表更长（加 Bukkake、Moving、GameOver、SexMode、Action_Sex 等） |
| UI | 使用游戏任务面板/菜单 | 自建 UI（ messenger/gallery/settings 假手机 App、config.json 可改配色/缩放） |
| 设置/多语言 | 无 | meta.json settings + 多语言 title/description |
| 存档 | 插件内部（Alt+F9 重载清进度） | `_save` 全局按存档保存 |
| 与 v1 互操作 | — | CM1 Emulator 可跑 v1 JSON |

## 补充（2026-12-08 登录态实读）

来源：登录态实读 F95 Custom Missions 帖第 1 页（OP post-17601844，Crisp2002）与第 252 页（2026-12 楼层）。

1. **版本现状与笔记一致【已核实】**：OP 显示 v1 = 1.2.1、v2 = 2.4.0（\"Mod Version: 1.2.1 / Mod Version: 2.4.0\"，Updated 2026-10-08），与本机 DLL 的 AssemblyInformationalVersion 完全吻合；v1 兼容游戏 1.1.1（也兼容 1.1.3）。
2. **v1 调试热键证实（部分回答原缺口）**：changelog 原文——1.0.2 \"Added reloading of missions by pressing Alt+F9\"；1.0.6 \"moved some of the information displayed when pressing F9 to Ctrl+F9 and added information about mission and cosplay ids\"；1.1.3 F9 加坐标输出。即 F9=状态/坐标、Ctrl+F9=任务与 cosplay 物品 id、Alt+F9=热重载，均为 **v1** 功能；OP 与抓取页均未提 v2 是否绑定这些热键——v2 侧仍无答案。
3. **两版同挂 UI 覆盖（缺口未解决）**：抓取的两页（1/252）没有讨论同挂表现或官方二选一建议，缺口保留。但间接相关：第 252 页 Manaka Hub 作者帖（post-22516982，Imp Sana，2026-12-07）明确其 \"Persistent Mode that support vanilla mission and other Persistent custom mission type including **v1 (through v2 emulator)** and v2\"——证实 CM1 Emulator 是社区生态里跑 v1 任务的既定桥接路线（规避同挂的一种实际做法：只装 v2 + Emulator）。
4. **官方离线校验器/linter：仍无证据**。OP 只指向随插件分发的文档（\"A documentation for the used script language is in BepInEx\\plugins\\SFM_custom_mission_v2\"）与 .code 示例；两页帖内无 linter/校验器提及。属\"未找到\"而非\"确认不存在\"。
5. **CM 插件源码仓库：帖内无 GitHub**。OP 仅有外部链接\"List of mods for Custom Missions 1&2 and other mods by apels12\"；社区仓库只有任务集合（drchainchair2 post-17608093：https://gitgud.io/chainchariot/secretflashermanaka-custom-missions ，是 JSON 任务不是插件源码）。插件仍疑似闭源，仅 DLL 随帖分发。
6. **字体机制补充**（详见 translation-anim-texture-formats.md 补充 §5）：OP 原文确认游戏用 Noto Serif 字体，亚洲字符缺失时下载对应 Noto 字体放游戏根目录；v2 要求精确文件名（如 NotoSerifSC-Regular.ttf / NotoSansKR-Regular.otf），Sans 用于手机 UI、Serif 用于字幕及其余。

## 仍未回答的问题

- 两版本同挂时 UI 覆盖的实际表现与官方建议——已读 OP 与第 252 页仍未找到；规避路径之一见补充 §3（v2+CM1 Emulator）。
- v2 的完整 API 逐条清单（documentation.html 有 17 万字符，本笔记只摘结构与常用面；生成器/校验器如需逐函数表，直接转读该文件即可）。
- v2 是否仍支持 F9/Ctrl+F9/Alt+F9 调试热键（v1 热键已证实：见补充 §2）；是否有官方离线校验器/linter（帖内未找到，见补充 §4）。
- GitHub 上是否有 CM 插件源码仓库——帖内仅任务集合仓库（gitgud.io，见补充 §5），插件源码仍未见公开。

## 需要登录或人工处理的链接

- （无新增）F95 CM 帖 <https://f95zone.to/threads/secret-flasher-manaka-custom-missions-1-2-0-version-2-beta-0-5-5.263276/> 可用已有登录态只读访问，本次未读取正文。
