# Mod 分类方式调研（wayfinder 查事实笔记）

- **问题**：mod 该怎么分类？「前置 / 剧情 / 功能」三分法是否成立？「地图、服装」如何安放？
- **日期**：2026-12-08
- **状态**：**部分回答**（平台分类体系与元数据字段已从一手来源核实；本游戏自身的 mod 生态未找到系统资料）
- **检索边界**：web_search（Google）+ ego 浏览器实访 Nexus Mods 浏览页；直接抓取 GitHub README / Forge 模板 / Fabric Wiki / Thunderstore Wiki 与分类 API / Steamworks 文档 / RimWorld Wiki（中文镜像）。**未访问**：CurseForge API（需 key）、Factorio Mod Portal API（404）、Vortex 官方文档（只找到二手描述）、中文帖子只读了搜索摘要未翻页。约 30 分钟，广度优先。

---

## 0. 游戏身份核实

- 「雷赛卡2」（也写作**塞雷卡2**）＝ **Secret Flasher Manaka 2**：NGA 帖标题直接并写「SecretFlasherManaka/塞雷卡二代」；B站帖子给出日文原名「秘密のエクスポーズ（バレないように）」、俗称「真菜香/真奈香」。NGA 评测确认其为**成人向（露出题材）3D 游戏**，支持第一人称、自定义内容、CE 修改。
  - https://ngabbs.com/read.php?tid=44751663
  - https://www.bilibili.com/opus/1079026222922465313
- **注意**：该游戏的 mod 采用什么加载器 / 文件结构，**本次检索未找到一手资料**（NGA/B站只见 CE 改数值与存档）。启动器立项前需先确认 mod 生态是否存在、引擎是什么。**这是未回答的核心事实。**

---

## 1. 各平台的分类维度（一手来源）

### 1.1 Nexus Mods
- **内容分类（CATEGORY）**：ego 浏览器实访 https://www.nexusmods.com/skyrimspecialedition/mods/ 的筛选面板，SSE 全部分类（截至 2026-12-08）：Alchemy、Animation、Armour（及 Armour - Shields）、Audio、Body, Face, and Hair、**Bug Fixes**、Buildings、Cheats and God items、Cities/Towns/Villages/Hamlets、**Clothing and Accessories**、Collectables/Treasure Hunts/Puzzles、Combat、Crafting、Creatures and Mounts、Dungeons、Environmental、Followers & Companions、**Gameplay**、Guilds/Factions、Immersion、Items and Objects - Player / - World、**Locations - New / - Vanilla**（即「地图」类）、Magic - Gameplay、Magic - Spells & Enchantments、Miscellaneous、Modders Resources、Models and Textures、NPC、Overhauls、**Patches（10,523 个，全站最大类）**、Player homes、Presets - ENB and ReShade、**Quests and Adventures**、Races/Classes/Birthsigns、Save Games、Shouts、Skills and Leveling、Stealth、User Interface（面板截断于此，其后 Visuals and Graphics、Weapons 等未逐一抄录）。
  - 特点：**纯内容轴**，单个一维列表；平台本身**不表达依赖/冲突**——兼容性靠「Patches」分类社会化解决。
- **文件分类（file category）**：MAIN / OLD_VERSION / OPTIONAL / MISCELLANEOUS——同一 mod 的不同安装包形态。出处（二手 API 笔记）：https://github.com/olegbl/d2rmm/blob/master/.claude/nexus-mods-api.md
- **FOMOD 安装器格式**：zip/rar/7z + 脚本描述安装选项，安装时形态的行业标准。出处：https://nexus-mods.github.io/NexusMods.App/developers/misc/AboutFomod/

### 1.2 Steam 创意工坊
- **自由标签（Tags）**：由**上传者自定**的字符串数组（SetItemTags，每条 ≤255 字符，禁逗号），平台不做强制词表。出处：https://partner.steamgames.com/doc/api/ISteamUGC?l=schinese#4
- 中文圈在工坊上用「整合包/必备前置」当排序与提示手段（用户自建整合包页原话「必备前置，同时被5个以上MOD列为前置或知名度很高的前置都可以归为必备前置」）：https://steamcommunity.com/sharedfiles/filedetails?id=3717694913

### 1.3 Thunderstore
- **manifest.json**：``dependencies`` 为 `TeamName-PackageName-Version` 字符串数组，**安装时由 mod 管理器自动装齐**。出处：https://wiki.thunderstore.io/mods/creating-a-package/
- **分类**：按社区各自定义，API 可枚举。实拉 Risk of Rain 2 社区：AI Generated、Audio、Client-side、Server-side、Emotes、Items、Skills、Gamemodes、Maps、Skins、Language、Tweaks、Player Characters、Enemies、Artifacts、NSFW、Modpacks、**Libraries**、**Tools**、Mods 等。出处：https://thunderstore.io/api/experimental/community/riskofrain2/category/ （2026-12-08 实测）
  - 注意：**Client-side / Server-side（运行位置轴）**、**Libraries / Tools / Mods / Modpacks（技术形态轴）** 与内容类（Maps/Skins/Items）**混在同一列表**——平台自己也没分轴。
- **NSFW、AI Generated 是独立标记位**：受众/合规轴。

### 1.4 Minecraft：Forge / Fabric（「前置」概念最成体系的地方）
- **Fabric fabric.mod.json**：``depends``（缺失则**不加载**，硬依赖）、``breaks``（**冲突**：共存即坏）、``provides``（别名/替代）、``environment``（client/server）。出处：https://wiki.fabricmc.net/documentation:fabric_mod_json （新文档 https://docs.fabricmc.net/develop/loader/fabric-mod-json ）
- **Forge mods.toml**：依赖条目带 ``mandatory=true/false``（前置是否存在才可运行）、``ordering=BEFORE/AFTER/NONE``（**加载顺序**）、``side=BOTH/CLIENT/SERVER``。出处：https://raw.githubusercontent.com/MinecraftForge/MinecraftForge/1.20.1/mdk/src/main/resources/META-INF/mods.toml （官方模板实测抓取）
- 中文 MC 圈的「**前置 mod**」＝ depends 的口语说法；「必备前置」＝ 被大量其他 mod depends 的基础库（如 Fabric API / BepInEx）。

### 1.5 RimWorld（加载顺序敏感型）
- **About.xml**：packageId 唯一标识 + loadAfter / loadBefore / forceLoadAfter（带版本变体）——**平台按声明警告甚至强制排序**；modDependencies 声明依赖。出处：https://rimworld.huijiwiki.com/wiki/Mod_制作_-_About.xml （官方 Wiki 中文镜像）

### 1.6 RPG Maker MV 社区加载器（对雷赛卡2同类同人游戏最相关）
- **1d51/mv-mod-loader**：mod 放入 www/mods/<名>/；可选 metadata.json：name/version/**dependencies（前置）**/**incompatible（显式冲突）**/**overrides（指定整文件或按 ID 强制替换，解决合并冲突）**/randomize/track。加载顺序由用户在游戏菜单 PageUp/PageDown **手动重排**；对 JSON 数据文件做 xdiff 三方合并，两个 mod 给同一事件 ID 加内容会撞——用 overrides 或 randomize（新地图事件随机 ID，按依赖避撞）解决。出处：https://github.com/1d51/mv-mod-loader （README 全文已读）
- **这是本仓库最值得对标的机制**：同人游戏 mod 管理器需要的最小元数据集 = 名称/版本/依赖/冲突/覆写/顺序。

### 1.7 Vortex（Nexus 官方管理器）
- 每游戏由社区扩展提供支持，mod type 与安装器按游戏定义；面向 Nexus 生态与 FOMOD。只找到二手描述，未核对官方原文。出处（二手）：https://github.com/modcommunity/how-to-install-mods-in-gta-v

### 1.8 CurseForge / Factorio
- CurseForge Minecraft 有分类筛选（如 world-structures，mods 与 modpacks 区分），但完整分类表需 API key，未取到。出处：https://www.curseforge.com/minecraft
- Factorio Mod Portal API 返回 404，未取得分类数据。**未找到**。

---

## 2. 中文社区口头分类的语境

| 词 | 语境与例证 | 性质 |
|---|---|---|
| 前置 | MC 圈基础库、Thunderstore 依赖、Steam 工坊「必备前置」、3DM 巫师3 帖「需要MCM前置」 | **相对关系**：我依赖谁 |
| 汉化 | Skyrim 整合指南（ANK/重光二选一、MO2 安装） | 内容作用对象＝文本；典型**二选一冲突** |
| 剧情 | 「超136个大中型剧情模组」（整合帖）、Nexus Quests and Adventures | 内容作用对象 |
| 立绘/服装/换装 | 3DM「包括换装」、整合帖「上千件服装」、Nexus Clothing / Body, Face, and Hair | 内容作用对象 |
| 地图 | Nexus Locations - New/Vanilla、Thunderstore Maps | 内容作用对象 |
| 功能/玩法 | Nexus Gameplay、整合帖「功能复杂」 | 内容作用对象 |
| 作弊 | Nexus Cheats and God items | 内容作用对象（受众向） |
| 整合包 | Steam 工坊、Thunderstore Modpacks、CurseForge modpacks、Skyrim「一键端」 | **技术形态**：多 mod 打包分发 |
| 修复/Patch | Nexus Bug Fixes + Patches（10k+）、整合帖「前置修复」 | 内容作用对象兼**依赖关系的产物** |

出处：https://bbs.3dmgame.com/forum.php?mod=viewthread&tid=6719217 、https://game.ali213.net/thread-7046937-1-3.html 、https://steamcommunity.com/sharedfiles/filedetails?id=3717694913 、https://www.vgover.com/news/113297

**结论**：这些词**不在同一层次**。「前置」说 mod 之间的关系；「剧情/服装/地图/功能」说改了游戏的什么；「整合包」说以什么方式安装。口语可以混说，启动器数据模型必须分轴。

---

## 3. 归纳：分类天然存在的「轴」

1. **内容轴（改了什么）**：Nexus 分类、Thunderstore 内容类、Steam 标签。→ **浏览筛选**。
2. **形态轴（怎么进来）**：FOMOD 安装包 vs 零散文件替换 vs 加载器插件；Thunderstore Mods/Libraries/Tools/Modpacks；Nexus MAIN/OPTIONAL。→ **安装管线**（解包到哪、要不要装向导）。
3. **依赖轴（谁依赖谁、谁先加载）**：Fabric depends/breaks、Forge mandatory/ordering、RimWorld loadAfter、Thunderstore dependencies、MV loader dependencies/incompatible + 手动排序。→ **加载顺序**与**冲突检测**。
4. **合规轴（给谁看）**：Thunderstore NSFW / AI Generated 标记。→ **分级过滤**。

**「前置」属于第 3 轴，「剧情/功能」属于第 1 轴，不能并列**：「前置」是 mod 之间的**相对角色**（同一 mod 对 A 是前置、本身又是功能 mod）；「剧情 mod」是**绝对内容角色**。并列会导致每 mod 强制二选一，而现实中一 mod 多标签、跨轴才正常。

---

## 4. 候选多维分类框架（给启动器）

| 轴 | 字段建议 | 启动器职责 |
|---|---|---|
| A. 内容标签（多选） | tags: [剧情, 服装, 地图, 功能, 立绘, 汉化, 作弊, 修复…] | 浏览/筛选/搜索 |
| B. 安装形态（单选） | install: file-replace / loader-plugin / installer-fomod / patch | 安装管线 |
| C. 依赖与顺序 | requires, conflicts, loadAfter/loadBefore | 自动装前置、拓扑排序、冲突提示 |
| D. 分级标记 | nsfw: bool | 分级开关 |

- **冲突表达**：机器可读的只有 breaks（Fabric）、incompatible（MV loader）、ordering（Forge，弱）；Nexus 不表达，靠「Patches」分类让社区手写兼容补丁（10,523 个 patch 即证据：**冲突的解法是「第三种 mod」，不是标记**）。启动器最低可行做法：requires + conflicts + 同目标文件检测（两个 mod 都改同一文件/同一张立绘 → 警告 + 让用户排序/选择）。
- **天然冲突点**：同改一张立绘/贴图（整文件覆盖，后者胜）、同段剧情文本（汉化 vs 剧情扩展必撞）、同 JSON 数据文件（MV loader 用 xdiff 合并 + overrides 兜底）、加载顺序敏感的 overhaul 类（RimWorld 用 loadAfter 声明解决）。

---

## 5. 与用户设想不一致 / 需特别注意

1. **「前置 mod」不是类别，是依赖关系**。启动器里体现为「装 A 时自动勾选 B」，不是 A/B 的分类标签。三分法来自 MC/Skyrim 口语，不是任何平台正式体系。
2. **「地图」「服装」完全成立**——Nexus（Locations / Clothing）、Thunderstore（Maps / Skins）都有官方对应类；但应做成**可多选标签**。
3. **本游戏的 mod 技术形态未查到**：NGA/B站只见 CE 修改与存档，未见公开 mod 生态。启动器假设「有 mod 可管」之前需先确认引擎与社区（MV Mod Loader 只是同类同人游戏的通用方案，未证实适用于本游戏）。
4. **Nexus 单维分类连自己都觉得不够用**（Gameplay / Magic - Gameplay / Immersion 重叠）；自建分类不要追求单一列表完备，直接上多轴标签。
5. **冲突检测是启动器真正的硬功能**，平台都不代劳；同文件覆盖检测 + 用户手动排序（MV loader 的 PageUp/Down 模式）是同人圈验证过的最小方案。
6. **内容分级从第一天设计进去**：Thunderstore 已把 NSFW 做成一级标记；本游戏是成人向，分发渠道（LL/F95）会有分级要求。

---

## 补充（2026-12-08 登录态实读：本游戏功能类 mod 的口头分类实例）

只写与分类轴相关的观察。各 mod 帖全文已实读。

1. **F95 英文社区（首帖自述，无平台正式分类）**：
   - Freer Manaka（cherry_sigma, post-19779797, 2026-03-16, https://f95zone.to/threads/secret-flasher-manaka-freer-manaka.291117/）自称 “**Quality of Life mod**”（QoL＝内容轴口语类目）；首帖用整节警告 Custom Mission V2 脚本作者：本 mod hook 了 `ExposureUnnoticed2.Scripts.InGame.GameStateFacade.IsAttachSomeHandcuffs`，依赖它的脚本会坏，应改读 `GameState.GameStateData.PlayerIsAttachHandcuffs`——**功能 mod 之间的隐式冲突靠作者发帖文字说明，无机器可读 conflicts 字段**（依赖轴的社区现状）。
   - SFM Bicycle（Lu_Noodles, post-22468927, 2026-12-03, https://f95zone.to/threads/secret-flasher-manaka-sfm-bicycle-v1-1-0.326378/）：安装 = zip 内 BepInEx 文件夹**整体合并**到游戏目录（“Copy the ZIP's BepInEx folder into the folder containing the game EXE, merge matching folders”）；声明 “Requires 64-bit Windows game with BepInEx 6 IL2CPP installed”，并**捆绑打包 MoreActions 1.7.1**（“No separate download is needed. Already have a newer version? Copy only SFMBicycle into BepInEx/plugins/”）——把前置依赖整合进包的「整合包」形态（形态轴 + 依赖轴混合）。
   - Earplug Mod（Forest_Still, post-22365198, 2026-11-25, https://f95zone.to/threads/secret-flasher-manaka-earplug-mod-1-1-5.324940/）：加道具的功能 mod（内容轴），“Powered by BepInEx IL2CPP and a custom DLL, **with 4 optional CMv2 missions**”——插件本体 + 可选任务内容包的软分层；changelog 把“规范 zip 布局（正斜杠 + 顶层目录）+ 英文 README”当修复项，说明分发包结构本身是社区质量关注点（形态轴）。
   - minimap（Tsing1925, post-20250289, 2026-05-03, https://f95zone.to/threads/secret-flasher-manaka-minimap1-0-0.297020/）：最简形态——单 DLL 放 `BepInEx/plugins/MinimapPlugin.dll`，选项走 cfg 文件，F5/F6 热键（UI/功能类，无内容包）。
2. **中文社区（NGA tid 46246701，2026-02-23 前后）**：帖子只谈玩法体验与“玩家自制的任务”（楼中楼：“有玩家自制mod，不過只有固定的場景”），**未出现任何分类词表**；玩家口语把自制内容归为「任务/场景」，与启动器内容轴（剧情-任务、地图-场景）天然对应，无依赖/形态意识。
3. **小结**：两个社区都没有正式分类体系；实际可机器化的轴仍是——依赖（BepInEx 前置、捆绑 MoreActions、CMv2 兼容声明）、安装形态（BepInEx 目录合并 / 单 DLL 入 plugins / PNG 入 ModImages）、内容（QoL / 道具 / 载具 / UI / 任务）。与第 3、4 节的多轴框架吻合。

## 补充（2026-12-08 包实读）：整合包形态实例

实读本机功能插件包（详见 docs/research/function-plugin-packages.md）：Collectibles v2.6.5——分发形态为「BepInEx 目录合并 + 根级 README」：plugins/Collectibles/ 下放 DLL、8 张地图的收藏品 json（位置/朝向/稀有度/拾取半径，合计 51 条）与 51 个 AssetBundle 模型；进度写 BepInEx/config/CollectiblesMenu/slot-N.json；GUID local.gpt.collectibles、版本 2.6.5 只在程序集里，无机器可读清单；扩展走外部 Creator Kit 与 CollectiblesApi。印证本文「目录合并安装、无依赖清单」的现实基线。另实读 SFM-Bicycle v1.1.0 整包：一个 zip 捆装两个插件目录（SFMBicycle + 前置 SFMMoreActions 1.7.1），依赖为「README 文字声明 + 运行期 GUID/接口调用」，用户配置走 BepInEx/config/local.sfm.bicycle.cfg，数据走 action.json/body-bones.json，双语 README 随包——详见 docs/research/function-plugin-packages.md。

## 仍未回答的问题


- Secret Flasher Manaka 2 的引擎（Unity? RPG Maker? 自研?）与现有 mod 生态、mod 分发渠道。—— **已回答：见补充 §1**（Unity IL2CPP + BepInEx 6 生态，分发在 F95 + PIXEL 网盘）。
- 该游戏是否有类似 MV Mod Loader 的加载器，或 mod 是否纯文件替换。—— **部分回答：见补充 §1**（事实标准加载器是 BepInEx 6 IL2CPP；内容包走 plugins 目录约定，无独立 mod loader）。
- CurseForge 完整分类表（需 API key）、Vortex mod types 官方文档原文、Factorio Mod Portal 分类。

## 需要登录 / 人工处理的链接

- 本次**没有**遇到需要登录的页面（Nexus 匿名可浏览；NGA/B站/3DM/Thunderstore/Fabric/Forge/RimWorld Wiki 均匿名可读）。
- CurseForge API 需要开发者 key（非登录，是申请 key）——完整分类表由用户申请或放弃。
- F95zone 有该游戏版块，本次为控制范围未深入；如需 F95 社区 mod 线索，可后续用已登录浏览器查看。