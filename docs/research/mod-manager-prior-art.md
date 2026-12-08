# 先例调研：游戏启动器 / mod 管理器的同类做法

- **问题**：为「雷赛卡2」做启动器 / mod 管理器之前，查清四件事——(1) RPG Maker MV/MZ 同人游戏的 mod 加载器怎么工作；(2) 通用 mod 管理器（MO2 / Vortex / r2modman·Thunderstore / BepInEx / MelonLoader / Illusion 系 Sideloader·KKManager）的架构模式；(3) 「启动器」在技术上意味着什么；(4) 可供选择的架构选项与清单字段。
- **日期**：2026-12-08
- **状态**：部分回答（通用管理器与 Illusion 系先例已回到一手来源；BepInEx 加载顺序算法、MelonLoader 加载顺序、Sideloader Modpack 分类目录名、Unity UI 做法等仍有缺口，见文末）
- **阅读约定**：每条结论后的方括号是出处。标「二手」的是搜索摘要或社区 wiki，未回到一手来源；标「未核实」的是本次没有查到来源的说法。本笔记只查事实、列选项，不替用户做决定。

## 0. 前提（来自并行调研，本笔记未独立核实）

- 雷赛卡2 = Secret Flasher Manaka 2 = 日文名「秘密のエクスポーズ」，是成人向 **3D** 游戏，支持第一人称与自定义内容，**不是 RPG Maker**；社区目前只见 Cheat Engine 改数值与存档。
- 引擎**很可能是 Unity，但未证实**（由另一位同事在查）。本文第 4 节按「Unity」与「非 Unity / 自研」两种假设分别给方案，并写明各自依赖哪个待确认事实。
- 游戏已停止更新，最终版 1.1.3。因此「游戏更新冲掉 mod」只在第 3 节末留一句备注，不再当作主要风险。
- 用户的 mod 将由 AI 编码代理按自然语言描述生成，我们提供一套 Agent Skill（SKILL.md + 脚本 + 模板）。第 4.4、4.5 节据此补充。

## 1. 同类先例：RPG Maker MV/MZ（NW.js）的 mod 加载器

> 这一节按 lead 指示只作「同人游戏的最小元数据集」参考。雷赛卡2 若不是 RPG Maker，下面的注入手法不能直接照搬，但清单字段与依赖做法可借鉴。

### 1.1 前置加载器怎么被注入（三种手法）

| 先例 | 注入手法 | 出处 |
|---|---|---|
| jokerBBC「RMMZ ModLoader」 | 改 index.html：在 js/main.js 的 script 标签之前插入一行 js/mods/ModLoader.js；仓库里的生成脚本用正则定位 main.js 标签并插入，取消注入时删掉注释行与该 script 标签 | [README](https://github.com/jokerBBC/rpg-maker-mz-mod-loader)、[gen_inject_bat.py](https://github.com/jokerBBC/rpg-maker-mz-mod-loader/blob/HEAD/js/mods/tools/modpack/gen_inject_bat.py) |
| 同上，模式 2（作者不推荐） | 把 ModLoader.js 当作普通 RPG Maker MZ 插件加进编辑器的插件管理器 | [README](https://github.com/jokerBBC/rpg-maker-mz-mod-loader) |
| 1d51「MV Mod Loader」 | 本身就是一个 RPG Maker MV 插件（www/js/plugins/1d51ModLoader.js），需要进 plugins.js | [源码](https://github.com/1d51/mv-mod-loader/blob/HEAD/www/js/plugins/1d51ModLoader.js) |
| FHMM（Fear & Hunger） | 用仓库自带的 index.html **整个替换**游戏原版 index.html | [README](https://github.com/mattieFM/FearAndHungerModManager) |
| Karryn's Prison 的 mod-manager | 自称「Plugin to manage mods」，即一个游戏内插件 | [README](https://gitgud.io/karryn-prison-mods/mod-manager) |
| RPGModder | 不注入游戏内加载器，由外部管理器在「部署」时把 mod 内容写进游戏目录 | [README](https://github.com/Zorkats/RPGModder) |

### 1.2 目录结构与清单格式

**jokerBBC（MZ，游戏内管理器 V4.5.5）**
- 所有 mod 放在 js/mods/ 下，自称对游戏代码/数据/资源「0 污染」，游戏或 mod 更新后不用重新打包。[README](https://github.com/jokerBBC/rpg-maker-mz-mod-loader)
- 开关、参数、顺序保存在 js/mods/mod_config.json；单机包放 js/mods/_localmods/<包名>/，创意工坊包在 steamapps/workshop/content/<AppID>/<fileId>/。[README](https://github.com/jokerBBC/rpg-maker-mz-mod-loader)
- 单个 mod 的清单 modloader.json，实样：`{"name":"ModDataLoader","version":"V2.0.2","description":"…","entries":["ModDataLoader.js"]}`；带数据合并时多出 `schemaVersion` 与 `data:{enabled,records:[{file,type,format}],patches:[{target,index,merge}]}`。[ModDataLoader/modloader.json](https://github.com/jokerBBC/rpg-maker-mz-mod-loader/blob/HEAD/js/mods/_localmods/ModDataLoader/modloader.json)、[TestMDL-V2/modloader.json](https://github.com/jokerBBC/rpg-maker-mz-mod-loader/blob/HEAD/js/mods/_localmods/TestMDL-V2/modloader.json)
- 依赖与顺序写在脚本头部注释里：@base（前置）、@orderAfter / @orderBefore；缺 @base 则自动跳过不加载。[README](https://github.com/jokerBBC/rpg-maker-mz-mod-loader)
- 参数沿用 RPG Maker 插件注释标签（@param/@type/@default/@option 等），类型含 number、boolean、string、select、color、各类数据库引用、struct/table。[README](https://github.com/jokerBBC/rpg-maker-mz-mod-loader)
- 线上分发用目录文件：`{schema, sourceId, sourceName, updatedAt, mods:[{id, packageName, version, downloadUrl, sha256, size, summary, changelogUrl, hosts}]}`。[modstore-catalog.template.json](https://github.com/jokerBBC/rpg-maker-mz-mod-loader/blob/HEAD/js/mods/tools/modstore/modstore-catalog.template.json)

**RPGModder（MV/MZ，外部事务式管理器）**
- 清单 mod.json 顶层字段：`schema_version`（缺省视为 1）、`metadata{id,name,author,version}`、`file_ops[{source,target}]`、`json_patches[]`、`plugins_registry[]`；本版本不认识的字段原样保留并写回；比本版本新的清单只读不改写。[ModManifest.cs](https://github.com/Zorkats/RPGModder/blob/HEAD/RPGModder.Core/Models/ModManifest.cs)
- 清单描述「要改什么」而不是整文件覆盖，例如两个 mod 同时改 System.json 里不同字段可以共存；合并测试场景有：不相交字段、相同编辑、值冲突（未解/已解）、删除对编辑、ID 冲突、易变字段忽略、未触碰文件省略、地图不同事件、同新增文件（含冲突）、插件参数编辑、插件顺序。[测试夹具目录](https://github.com/Zorkats/RPGModder/tree/HEAD/RPGModder.Tests/Merge/Golden)
- 作者工具 Auto-Packer：选「工作目录 + 干净原版目录」→ Analyze → Generate mod.json。[README](https://github.com/Zorkats/RPGModder)

**1d51（MV）**
- 清单 metadata.json：`name`、`version`、`dependencies[{name,version?}]`、`incompatible[{name,version?}]`、`overrides{<相对路径>: true | ID | [ID…]}`、`randomize`、`track`；没有清单的 mod 以文件夹名称呼。[README](https://github.com/1d51/mv-mod-loader)
- 运行时把原版文件备份到 backups/，启动时用三方 diff（xdiff.diff3）把 mod 的改动合到原版上。[源码 L274-303、L445-457、L531-532](https://github.com/1d51/mv-mod-loader/blob/HEAD/www/js/plugins/1d51ModLoader.js)
- 作者自己承认的局限：改完后首次启动慢到一分钟、不解决 ID 冲突（作者要自己商量 ID）、只在部署版游戏上可用。[README](https://github.com/1d51/mv-mod-loader)

**FHMM（MV）**
- 一个 mod = 一个 .js + 一个 .json；json 必填 `name`、`status`（默认关）、`parameters`（配置字典）、`danger`（是否危及存档），可选 `dependencies`（必须先加载的文件名数组）。[README](https://github.com/mattieFM/FearAndHungerModManager)
- 存档保护：标了危险的 mod 会另开一套存档，原版存档不受影响。[README](https://github.com/mattieFM/FearAndHungerModManager)

**Karryn's Prison（MV，成人向，社区最活跃的 RPG Maker 先例之一）**
- 游戏内 mod 管理器从 www/mods（本地）和 Steam 创意工坊加载；允许在 www/js/loaders 放自定义加载器；源码含拓扑排序模块与虚拟文件系统模块。[README](https://gitgud.io/karryn-prison-mods/mod-manager)、[仓库文件树](https://gitgud.io/karryn-prison-mods/mod-manager/-/tree/master/module)
- 官方推荐用 Vortex 安装，MO2 仅维护，手动安装「不推荐」。[社区 wiki Installation](https://gitgud.io/karryn-prison-mods/modding-wiki/-/wikis/Installation)
- 有专门的 Vortex 扩展：GitGud Mods 列表页、安装时抽取 mod 元数据（名称、版本、URL、分类、依赖等）、一键更新、依赖自动装并「嵌套」在父 mod 下、游戏版本不兼容告警。[README](https://gitgud.io/karryn-prison-mods/karryns-prison-vortex-extension)
- 扩展把 KP 描述为：可执行文件 nw.exe、Steam AppId 1619750、`mergeMods: true`、`modPath: '.'`、游戏版本号从 www/js/plugins/RemtairyTextManager.js 里的 RemGameVersion 正则读出。[gameSpec.ts](https://gitgud.io/karryn-prison-mods/karryns-prison-vortex-extension/-/blob/master/src/gameSpec.ts)
- 社区组 karryn-prison-mods 在 GitGud 约有 50 个仓库，含 mod-manager、modding-wiki、mod-publish（打包发布的 CI 模板）、karryns-prison-vortex-extension 及大量单个体 mod。[GitLab API 列表](https://gitgud.io/api/v4/groups/karryn-prison-mods/projects)

**小结：同人圈最小元数据集** = 标识（id / 包名）、名称、版本、说明、入口（脚本或文件清单）、依赖（可带版本）、不兼容、加载顺序、用户可调参数、存档风险标记、预览图。

## 2. 通用 mod 管理器的架构模式

### 2.1 Mod Organizer 2 —— 虚拟文件系统（VFS）

- 核心组件 USVFS：用 API 钩子让被选中的进程「看到」别处的文件，从而把多个 mod 目录叠加到同一个目标目录上；链接只对指定进程可见、会话结束即消失、不需要管理员权限、不依赖文件系统类型、可虚拟删除文件。[USVFS README](https://github.com/ModOrganizer2/usvfs)
- 代价（README 自述）：内存与 CPU 开销、只在进程初始化时生效、带来一类难诊断的新 bug、容易招来杀毒软件误报。[USVFS README](https://github.com/ModOrganizer2/usvfs)
- MO2 的优先级/冲突规则页本次没有读到一手文档（见「仍未回答」）。

### 2.2 Vortex —— 暂存目录 + 部署（硬链接 / 符号链接）

- 「部署方式」指 Vortex 怎样把 mod 装进游戏：默认硬链接——mod 存在自己的暂存目录，部署时在游戏 mod 目录建硬链接，每次部署检查并重建全部链接，「清理」即删链接；要求 NTFS、暂存目录与游戏同分区。[Vortex wiki：Deployment Methods](https://github.com/Nexus-Mods/Vortex/wiki/MODDINGWIKI-Users-General-Deployment-Methods)
- 同页给出不默认用 VFS 的理由：没有许可宽松且高质量的可复用 VFS、VFS 要针对每款游戏和工具大量定制、排错难、USVFS 仅 Windows、易触发杀软误报、文件访问更慢。[同上](https://github.com/Nexus-Mods/Vortex/wiki/MODDINGWIKI-Users-General-Deployment-Methods)
- 游戏支持靠「游戏扩展」声明：可执行文件、必需文件、mod 目录、是否合并 mod 等；KP 扩展还用 stopPatterns 把 www/ 排除在 mod 目录之外。[gameSpec.ts](https://gitgud.io/karryn-prison-mods/karryns-prison-vortex-extension/-/blob/master/src/gameSpec.ts)
- 「mod types」与「外部加载顺序工具」本次未读到一手文档。

### 2.3 r2modman / Thunderstore —— profile + 包格式

- 包 = 一个 zip，根目录必须有 icon.png（256×256）、README.md、manifest.json，可选 CHANGELOG.md，文件名区分大小写。[Thunderstore wiki](https://wiki.thunderstore.io/mods/creating-a-package/)
- manifest 字段：`name`（仅 a-z A-Z 0-9 _，≤128）、`description`（≤250）、`version_number`（三段 Major.Minor.Patch）、`dependencies`（字符串列表，格式「团队名-包名-版本」，管理器自动安装）、`website_url`（可为空串但必填）；作者不在清单里，而在包的命名空间里。同包永远展示最高版本。[同上](https://wiki.thunderstore.io/mods/creating-a-package/)
- 「Manifest v2」只有一份 WIP 规格草案（issue #93），本次未读全文；二手说法是 V2 曾拟接替 V1、后被弃用。[issue #93](https://github.com/thunderstore-io/Thunderstore/issues/93)、（二手）[r2modman.site](https://www.r2modman.site/guides/install-local-mod)
- r2modman：多游戏、profile 切换、导入导出 profile（mod + 配置）、管理器内下载/更新/改配置、「更安全的安装方式，可照常从 Steam 启动游戏」。[README](https://github.com/ebkr/r2modmanPlus)
- 二手：r2modman 把每个 profile 的 mod 放在 r2modmanPlus-local\<游戏>\profiles\<profile>\ 下，再链接到游戏目录；开发时把 DLL 换成符号链接即可热改。（二手）[r2modmanplus.org](https://www.r2modmanplus.org/)、[r2modman.site](https://www.r2modman.site/guides/install-local-mod)
- 官方命令行 tcli：NuGet 包，`dotnet tool install -g tcli`，用于构建、上传 mod 包与命令行安装；子命令见其 wiki（本次未读）。[README](https://github.com/thunderstore-io/thunderstore-cli)

### 2.4 BepInEx（Unity 最常见的前置）

- 安装：把 BepInExPack 解压进游戏目录，使 winhttp.dll 与游戏 exe 同级；由 Doorstop 引导加载；目录 BepInEx/plugins（普通插件 DLL）、patchers（Mono.Cecil 补丁器）、config、core。[README（RoR2 打包版）](https://github.com/risk-of-thunder/BepInEx)
- 路径常量（v5.4.23 源码）：GameRootPath、ManagedPath、BepInExRootPath、BepInExConfigPath、PluginPath、PatcherPluginPath、ConfigPath、CachePath。[Paths.cs](https://github.com/BepInEx/BepInEx/blob/v5.4.23/BepInEx/Paths.cs)
- 插件 = 继承 BaseUnityPlugin（即 MonoBehaviour）的类 + `[BepInPlugin(GUID, 名称, 版本)]`。[官方文档 5.4.21](https://docs.bepinex.dev/v5.4.21/articles/dev_guide/plugin_tutorial/2_plugin_start.html)
- 依赖：`[BepInDependency(DependencyGUID, Flags, VersionRange)]`，可写多次；Flags 分 SoftDependency（缺了也加载）与 HardDependency（缺了跳过并报错）；VersionRange 用 node 版本范围语法。[同上](https://docs.bepinex.dev/v5.4.21/articles/dev_guide/plugin_tutorial/2_plugin_start.html)
- 加载顺序：v5.0 更新日志称「所有插件按 GUID 确定性加载，放进不同文件夹也不变」——本次读到的是镜像页，未读 GitHub Release 原文；「按依赖做拓扑排序」只见于 AI 生成的 DeepWiki 摘要，**未核实**。（二手）[newreleases.io 镜像](https://newreleases.io/project/github/BepInEx/BepInEx/release/v5.0)、[deepwiki](https://deepwiki.com/BepInEx/BepInEx/5.5-utility-systems)
- 现成的配置界面：BepInEx.ConfigurationManager 让插件不写 GUI 就能给用户改设置，游戏内按 F1 打开（基于 IMGUI）。[README](https://github.com/BepInEx/BepInEx.ConfigurationManager)
- 模板：`dotnet new bepinex5plugin -n <名> -T <TFM> -U <Unity版本>`；目标框架按游戏 Managed 目录判断（有 netstandard.dll → netstandard2.0；mscorlib ≥ 4.0.0.0 → net46；否则 net35）。[官方文档 5.4.21](https://docs.bepinex.dev/v5.4.21/articles/dev_guide/plugin_tutorial/2_plugin_start.html)
- 引用游戏 dll：NuGet 上 BepInEx 社区源里的 `*.GameLibs` 包（`dotnet add package <游戏>.GameLibs -v *-*`），或在 csproj 里用 HintPath 直接指向游戏目录的 dll。[同上](https://docs.bepinex.dev/v5.4.21/articles/dev_guide/plugin_tutorial/2_plugin_start.html)

### 2.5 MelonLoader

- Mods/ 放 mod、Plugins/ 放插件，日志在 MelonLoader/Logs；带安装器；Il2Cpp 游戏需要 .NET 6 Desktop Runtime。[README](https://github.com/LavaGang/MelonLoader)
- 元数据全是 C# 特性：`MelonInfo(type, name, version, author, downloadLink = null)`（另有按 major/minor/revision 的重载）、`MelonGame(developer, name)`、`MelonAdditionalDependencies(params 程序集名)`、`MelonOptionalDependencies(params 程序集名)`、`MelonIncompatibleAssemblies(params 程序集名)`。[MelonInfoAttribute.cs](https://github.com/LavaGang/MelonLoader/blob/HEAD/MelonLoader/Attributes/MelonInfoAttribute.cs)、[MelonAdditionalDependenciesAttribute.cs](https://github.com/LavaGang/MelonLoader/blob/HEAD/MelonLoader/Attributes/MelonAdditionalDependenciesAttribute.cs)、[MelonOptionalDependenciesAttribute.cs](https://github.com/LavaGang/MelonLoader/blob/HEAD/MelonLoader/Attributes/MelonOptionalDependenciesAttribute.cs)、[MelonIncompatibleAssembliesAttribute.cs](https://github.com/LavaGang/MelonLoader/blob/HEAD/MelonLoader/Attributes/MelonIncompatibleAssembliesAttribute.cs)
- 加载顺序的算法本次没有查到一手说明。

### 2.6 Illusion 系（Honey Select 2 / Koikatsu / AI Shoujo）：Sideloader + zipmod + KKManager

> 与雷赛卡2 同属「3D 成人向 + 自定义内容」，是最贴近的对标。

- **zipmod 是什么**：内容 mod（不是代码），本质是不压缩的 zip，扩展名 .zipmod，放进游戏根目录的 mods/（子目录也会被加载），用户永远不要解压；由 Sideloader 插件加载，没有它 zipmod 不生效。[zipmod 格式说明](https://github.com/IllusionMods/BepisPlugins/wiki/1-Introduction-to-zipmod-format)
- **好处**（同页自述）：清单标准化使 mod 管理器很容易做；缺 mod 时能按 GUID 提示；可以只覆盖某个资源包里的一部分资源且**原文件从不被替换**；去中心化的自动 ID 解析器让 ID 冲突的 mod 也能共存。[同上](https://github.com/IllusionMods/BepisPlugins/wiki/1-Introduction-to-zipmod-format)
- **约束**（同页）：manifest 的 GUID 一旦发布不能改；mod 内条目 ID 不能改；ID 必须小于 1 亿；unity3d 的 CAB 字符串必须唯一。[同上](https://github.com/IllusionMods/BepisPlugins/wiki/1-Introduction-to-zipmod-format)
- **manifest.xml**（放在 zip 根目录，缺了不加载）：`<manifest schema-ver="1">` + `guid`（必填，建议 com.作者.包名）、`name`、`version`（建议 major.minor[.revision]；同 GUID 多份时只加载最高版本，缺省或同版本则随机取一）、`author`、`description`、`website`、`game`（限定在哪些游戏加载）。最小模板只有 guid。[同上](https://github.com/IllusionMods/BepisPlugins/wiki/1-Introduction-to-zipmod-format)
- **Sideloader 源码**：mods 目录 = 游戏根目录/mods，可配「Additional mods directory」；递归扫描所有子目录，取 .zipmod 扩展名；默认缓存 zipmod 元数据以加快启动；按 manifest GUID 分组去重；有开关可按 manifest.xml 改写旧 mod 的 GUID/ID 以保持兼容。[Core.Sideloader.cs](https://github.com/IllusionMods/BepisPlugins/blob/HEAD/src/Core_Sideloader/Core.Sideloader.cs)
- **Sideloader Modpack**：社区维护的公开可分发 zipmod 合集；装好的游戏里 mods/ 下有多个「Sideloader Modpack - 某」子目录，由更新工具管理，**不要把自己的 mod 放进这些目录**（更新时会被清掉）。（二手）[HS2 Hgames Wiki](https://wiki.anime-sharing.com/hgames/index.php?title=Honey_Select_2/Modding/Installing_Mods)
- HF Patch 的「轻量版」不含 Sideloader Modpack；Modpack - Studio 是可选项；可用启动器里的更新按钮或 KKManager 的「查找更新」升级。[KK-HF_Patch README](https://github.com/ManlyMarco/KK-HF_Patch)
- Modpack 按内容分成 Accessories / Clothes / Hair / Maps / Pose / Studio / Cheat Tools 等目录——**除 Studio 外本次未逐一核实目录名**。
- **KKManager**：Illusion 系游戏的「mod、插件与卡片管理器」，可浏览已安装的 zipmod 与插件及其信息、自动查找并安装 mod 更新、浏览卡片场景、代装插件与 mod、修复常见问题；发布在游戏目录内。[README](https://github.com/IllusionMods/KKManager)、[KK-HF_Patch README](https://github.com/ManlyMarco/KK-HF_Patch)
- KKManager 会把「被禁用的插件和 zipmod」与「缺失」区分开（提交记录：修复被禁用的插件与 zipmod 被更新器误判为缺失）；它读取 zipmod 清单的代码在 src/KKManager.Core/Data/Zipmods/Manifest.cs。（二手：镜像站上的提交页）[gitgoon 镜像](https://gitgoon.dev/IllusionMods/KKManager/commits/commit/79dd1efe77ad07bae6faaf02d8981e2516b57d66/src/KKManager.Updater)
- **XUnity.AutoTranslator 的定位**：Unity 游戏的实时/手动翻译插件，可作为 BepInEx（推荐）、MelonLoader、IPA 或 UnityInjector 插件安装；支持 UGUI、NGUI、IMGUI、TextMeshPro、TextMesh、FairyGUI、Utage 等文本框架；配置为 INI（翻译端点、目标语言、原文语言、缓存目录 Translation\{Lang}\Text）。它是「翻译类前置」的典型，装在 BepInEx/plugins 下。[README](https://github.com/bbepis/XUnity.AutoTranslator)

### 2.7 横向对比

| 管理器 / 前置 | 安装模型 | 冲突处理 | 依赖表达 | 元数据 | 优点 | 缺点 |
|---|---|---|---|---|---|---|
| MO2 | VFS 叠加，游戏目录不动 | 按优先级覆盖（规则未核实） | 无标准清单 | 无标准清单 | 原版零改动、可随时还原 | Windows only、杀软误报、排错难 |
| Vortex | 暂存目录 + 硬链接/符号链接部署 | 同名文件按加载顺序取胜（KP 扩展语义） | 由各游戏扩展自行解析 | 各游戏自定义 | 通用、跨平台 | 硬链接受 NTFS/同分区限制 |
| r2modman | profile 目录 + 链接进游戏 | 后装覆盖（未核实） | 清单内精确版本三元组 | manifest.json（小而硬） | profile 可导出分享 | 版本必须精确匹配、字段少 |
| BepInEx | DLL 放 plugins/ | 由插件代码自行 Hook | GUID + 软/硬依赖 + 版本范围 | C# 特性 | 生态最大、工具链成熟 | 清单与代码绑死、无内容包概念 |
| MelonLoader | Mods/ Plugins/ | 同上 | 程序集名声明 | C# 特性 | 同时支持 Mono 与 Il2Cpp | 文档较散 |
| Sideloader + zipmod | 单文件放 mods/ | 同 GUID 取最高版本；同资源随机取一；ID 自动错开 | 无（靠 GUID 提示缺失） | manifest.xml（XML） | 原文件从不替换、装几百个不冲突 | 只装内容不装逻辑 |

## 3. 「启动器」对 NW.js / RPG Maker 游戏在技术上意味着什么

> 若雷赛卡2 是 Unity，本节只作背景；但「备份还原」「资源加密」两条对任何引擎都有参考价值。

- **启动**：NW.js 游戏的 Game.exe 就是运行时，行为由同目录 package.json 决定；必填 `main`（启动时打开的页面或 JS）与 `name`（NW.js 据此命名应用数据目录）；常用项有 nodejs、node-main（首个窗口前运行的 Node 脚本）、window（宽高、标题、是否显示边框等）、chromium-args、js-flags、inject_js_start / inject_js_end。外部启动器即「以游戏目录为工作目录拉起 Game.exe」，命令行参数页本次未读。[NW.js Manifest Format](https://nwjs.readthedocs.io/en/nw22/References/Manifest%20Format/)
- **能改什么**：部署版 MV/MZ 游戏的可改内容都在游戏资源目录（KP 的扩展明确把 www/ 视为游戏本体而非 mod 目录）：index.html（脚本加载顺序）、js/plugins.js（插件表）、data/*.json（数据库）、img/audio 资源。各类加载器的注入点见 1.1。[gameSpec.ts](https://gitgud.io/karryn-prison-mods/karryns-prison-vortex-extension/-/blob/master/src/gameSpec.ts)
- **备份与还原的常见做法**：1d51 首次运行把原版文件拷到 backups/，之后每次启动先还原再合并；RPGModder 用「原版快照 + 事务日志」并在失败或中断时自动回滚；FHMM 要求先解密再装；jokerBBC 用注入/取消注入脚本改 index.html 一行。[1d51 源码](https://github.com/1d51/mv-mod-loader/blob/HEAD/www/js/plugins/1d51ModLoader.js)、[RPGModder README](https://github.com/Zorkats/RPGModder)、[FHMM README](https://github.com/mattieFM/FearAndHungerModManager)、[gen_inject_bat.py](https://github.com/jokerBBC/rpg-maker-mz-mod-loader/blob/HEAD/js/mods/tools/modpack/gen_inject_bat.py)
- **加密资源**：MV/MZ 部署时可加密图片音频为 .rpgmvp / .png_ 等格式，密钥在 data/System.json 的 encryptionKey；社区有多个解密工具，密钥探测顺序通常是 System.json → rpg_core.js → 加密 PNG 文件头。（二手：工具 README 的搜索摘要）[rpgm-asset-decrypter-rs](https://github.com/RPG-Maker-Translation-Tools/rpgm-asset-decrypter-rs)、[LynxShu/RPGMakerDecrypter](https://github.com/LynxShu/RPGMakerDecrypter)。引擎源码中的 Decrypter 本次未读到（镜像 404）。
- **法律/伦理边界（判断，非出处事实）**：加密是作者设的保护；同人圈普遍接受「为打 mod 在本地解密、不传播解密后的原版资源」。可参考的社区信号：FHMM 把「先解密」写成安装前提；jokerBBC 的资源前置提供「可选加密绕过」，并附带 piracyGate.js（存在即生效）。[FHMM README](https://github.com/mattieFM/FearAndHungerModManager)、[jokerBBC README](https://github.com/jokerBBC/rpg-maker-mz-mod-loader)
- **备注（因游戏已停更）**：原方案要考虑的「游戏更新后 index.html / plugins.js 被覆盖、mod 失效」，在 1.1.3 终版下基本不存在；只需一次性记录游戏版本并校验。

## 4. 可供选择的启动器架构（按引擎假设分两套）

**先确认的事实（人工 5 分钟）**：打开游戏安装目录，看是否存在 `<游戏名>_Data\Managed\Assembly-CSharp.dll`（Unity + Mono）或 `<游戏名>_Data\il2cpp_data`（Unity + IL2CPP）。这一个事实决定选 A 套还是 B 套。

### 4.1 若引擎是 Unity

**选项 A1：外部管理器 + BepInEx 前置 + 插件型 mod（DLL）+ 内容包**
- 能做：功能 mod（改逻辑、加 UI、翻译）、内容 mod（服装/地图/姿势，用自定义内容包或 AssetBundle）、每个 mod 有清单与依赖、配置界面复用 ConfigurationManager、存档风险标记。
- 做不到：不写 C# 的纯数据 mod 需要我们另定内容包格式；IL2CPP 下 BepInEx 5 不可用，要走 BepInEx 6。
- 风险：前置本身可能被游戏的完整性检查拦（本游戏未知）；插件间 Hook 冲突要靠加载顺序与日志排查。
- 难度：中。BepInEx 负责注入与插件加载，我们只做清单、依赖校验、安装与启动。
- 对作者要求：会用 C# 与 Unity；我们的 skill 可以把项目模板、dll 引用、构建脚本全部包掉（见 4.4）。
- 依据：[BepInEx 文档](https://docs.bepinex.dev/v5.4.21/articles/dev_guide/plugin_tutorial/2_plugin_start.html)、[ConfigurationManager](https://github.com/BepInEx/BepInEx.ConfigurationManager)

**选项 A2：外部管理器 + 只做文件替换/叠加（不引入前置）**
- 能做：替换 StreamingAssets 里的松散资源（若有）、换配置文件、装翻译包。
- 做不到：Unity 的资源大多打在 resources.assets / sharedassets 里，单文件替换粒度粗且与版本强绑定；改不了代码。
- 风险：改坏即崩，回滚靠备份。
- 难度：低到中。对作者要求：高（要懂 Unity 资源序列化）。

### 4.2 若为其他引擎 / 自研

**选项 B：外部管理器 + 「备份原版 → 写入 mod 文件 → 可一键还原」**
- 能做：资源替换、配置合并、翻译；按清单声明要覆盖的文件，冲突按加载顺序取胜（同 Vortex / MO2 的做法）。
- 做不到：没有运行时加载器，每个 mod 都是「终态文件」，不能在游戏里开关；内容与逻辑 mod 的界限模糊。
- 风险：还原必须可靠——可借鉴 RPGModder 的「原版快照 + 事务日志 + 失败回滚」与「清单路径不得逃出声明根目录」的校验；或借鉴 1d51 的三方合并思路给 JSON 配置做合并。[RPGModder README](https://github.com/Zorkats/RPGModder)、[ModManifest.cs](https://github.com/Zorkats/RPGModder/blob/HEAD/RPGModder.Core/Models/ModManifest.cs)
- 难度：中（难点在还原与合并，而非安装）。对作者要求：中（按目录镜像布局交文件，工具生成清单——即 RPGModder 的 Auto-Packer 思路）。

**选项 B'（可选增强）**：若引擎资源可由外部目录覆盖，可加一层「软叠加」——像 MO2/USVFS 那样做虚拟文件系统，或像 Vortex 那样硬链接部署；前者零污染但实现与排错成本高，后者要求 NTFS 与同分区。[USVFS README](https://github.com/ModOrganizer2/usvfs)、[Vortex wiki](https://github.com/Nexus-Mods/Vortex/wiki/MODDINGWIKI-Users-General-Deployment-Methods)

### 4.3 两套方案共同的部分（与引擎无关）

- 清单 + 校验器 + 依赖解析（第 5 节）；每 mod 一个目录或一个包；用户侧开关、排序、预览图、日志面板（jokerBBC 与 KKManager 的功能集）。[jokerBBC README](https://github.com/jokerBBC/rpg-maker-mz-mod-loader)、[KKManager README](https://github.com/IllusionMods/KKManager)
- 存档保护：清单里一个「是否危及存档」的布尔位，危险的 mod 另开一套存档（FHMM 的做法）。[FHMM README](https://github.com/mattieFM/FearAndHungerModManager)

### 4.4 现有生态给 mod 作者的工具链（可被我们的 skill 复用）

| 工具 | 它做什么 | 怎么用 | 出处 |
|---|---|---|---|
| BepInEx 插件模板 | 生成带 dll 引用的 C# 项目骨架 | `dotnet new bepinex5plugin` | [文档](https://docs.bepinex.dev/v5.4.21/articles/dev_guide/plugin_tutorial/2_plugin_start.html) |
| BepInEx NuGet 源的 *.GameLibs；IllusionLibs | 把游戏 dll 做成 NuGet 包，免手配 HintPath | `dotnet add package <游戏>.GameLibs`；IllusionLibs 需在 nuget.config 加 BepInEx 与 IllusionMods 两个源 | [文档](https://docs.bepinex.dev/v5.4.21/articles/dev_guide/plugin_tutorial/2_plugin_start.html)、[IllusionLibs README](https://github.com/IllusionMods/IllusionLibs) |
| tcli（Thunderstore CLI） | 构建、上传 mod 包 | `dotnet tool install -g tcli` | [README](https://github.com/thunderstore-io/thunderstore-cli) |
| Fabric example mod | Minecraft Fabric 的模板 mod（CC0）；Loom 构建配置见 Fabric 文档 | 见 Fabric 文档 | [README](https://github.com/FabricMC/fabric-example-mod) |
| RPGModder Auto-Packer | 对比「工作目录 vs 干净原版」自动生成清单 | 管理器内按钮 | [README](https://github.com/Zorkats/RPGModder) |
| jokerBBC modStorePublishCore.js | 打 zip、算 sha256、生成目录条目 | Node 脚本 | [文件](https://github.com/jokerBBC/rpg-maker-mz-mod-loader/blob/HEAD/js/mods/tools/modstore) |
| KP mod-publish | GitLab CI 模板：构建模块 → 打包 → 发布 → 更新 mod 列表 | CI 模板 | [仓库](https://gitgud.io/karryn-prison-mods/mod-publish) |
| Thunderstore 校验接口 | 服务端校验 manifest-v1 | POST /api/experimental/submission/validate/manifest-v1/ | [API 文档](https://thunderstore.io/api/docs/) |
| FOMOD 包装脚本 | 为 Nexus mod 生成 FOMOD 安装器 | **未核实**（PyPI 查询失败） | — |

**skill 如何携带这些工具（综合判断）**
- 脚本随 skill 分发：SKILL.md 旁放 scripts/（清单校验、打包、sha256）与 templates/（项目骨架），代理按说明调用；先例是 jokerBBC 把发布工具直接放在加载器目录的 tools/ 下。
- 依赖预编译二进制：BepInEx 发行包、模板包、tcli 等**固定版本并校验哈希**后随 skill 附带或在首次运行时下载，避免代理临场上网找。
- 把「游戏 dll 引用」做成 skill 的一步脚本：自动在游戏目录找 Managed/*.dll 并生成 csproj 的 HintPath，或生成 nuget.config 走 GameLibs/IllusionLibs 式的包。
- 把「清单 → 包 → 校验」做成一条命令，等价于 KP 的 mod-publish 流水线。

### 4.5 Unity 游戏：mod 给原版 UI 加界面并保持风格一致的做法

> 以下是基于 Unity 文档与通用插件实践的**综合判断**，未逐个核对具体 mod 的源码，列出来供选型时验证。

1. **实例化游戏自带的 prefab**：用 Object.Instantiate 复制游戏现有界面元素（按钮、面板），改文字与回调，风格天然一致；前提是能在运行时拿到 prefab（从已加载场景里找，或游戏用 Resources.Load 时按路径取）。[Unity 文档 Object.Instantiate](https://docs.unity3d.com/ScriptReference/Object.Instantiate.html)
2. **自建 uGUI 界面但复用游戏的字体与图集**：在游戏已有 Canvas 下新建 UI，显式引用游戏用的 Font / TMP 字体资源与 Sprite，并用 Rect Transform + Layout Group 做自适应；要搞清游戏 Canvas 的渲染模式（Overlay / Camera / World Space），否则层级与分辨率会错。[Unity 文档 Canvas](https://docs.unity3d.com/Manual/class-Canvas.html)、[UIBasicLayout](https://docs.unity3d.com/Manual/UIBasicLayout.html)
3. **IMGUI 覆盖层**：OnGUI 里立刻画一个窗口，开发最快、与游戏 UI 框架解耦；代价是用 GUISkin 而不是游戏的 uGUI 资源，风格很难一致，适合调试菜单与「工具型」面板。现成例子是 ConfigurationManager 的 F1 设置窗，以及 XUnity 把 IMGUI 列为可挂钩的文本框架之一。[Unity 文档 IMGUI](https://docs.unity3d.com/Manual/gui-Basics.html)、[ConfigurationManager](https://github.com/BepInEx/BepInEx.ConfigurationManager)、[XUnity README](https://github.com/bbepis/XUnity.AutoTranslator)
- **取舍**：用户要求「mod 必须与原 UI 兼容」→ 默认走 1/2；把「找到游戏字体与图集」做成 skill 里的探测脚本（枚举场景里的 Canvas、字体、Sprite），代理生成 UI 代码时直接引用探测结果。翻译类 mod 额外注意 TMP 字体图集缺字问题（XUnity 专有一节 UI Font Resizing）。[XUnity README](https://github.com/bbepis/XUnity.AutoTranslator)

## 5. 元数据清单（manifest）候选字段

| 字段 | 先例 | 说明 |
|---|---|---|
| schema_version | RPGModder、zipmod(schema-ver)、Thunderstore（隐含 v1） | 缺省视为 1；比工具新的版本只读不改写 |
| id / guid | BepInPlugin GUID、zipmod guid、Thunderstore 命名空间+name | **发布后不可改**；建议 com.作者.包名 |
| name | 全部 | 显示名 |
| version | 全部 | 建议 semver 三段；同 id 取最高 |
| author / authors | RPGModder、Thunderstore（命名空间） | zipmod 的 author 仅展示用 |
| description、website_url | Thunderstore、zipmod | 纯文本/链接 |
| icon、preview | Thunderstore（256×256 icon.png）、jokerBBC（preview.png） | 包内文件 |
| kind / type（功能 / 内容 / 翻译 / UI） | Modpack 分类目录（未核实） | 便于筛选与分组 |
| entry（入口） | jokerBBC entries[]、BepInEx plugins/ 约定 | DLL 路径或脚本列表 |
| files[{source,target}] / overrides | RPGModder file_ops、1d51 overrides | 只在「文件替换型」方案需要 |
| json_patches | RPGModder | 对配置的声明式修改 |
| dependencies[{id, version_range, hard/soft}] | BepInDependency（Flags + VersionRange）、Thunderstore 三元组、1d51 dependencies | 软依赖缺了照常加载 |
| incompatibilities[] | MelonIncompatibleAssemblies、1d51 incompatible | 命中即警告或禁用 |
| load_after / load_before / priority | @orderAfter/@orderBefore（jokerBBC）、Vortex 加载顺序 | 多数场景可由依赖推导 |
| game compatibility（游戏 id + 版本范围） | zipmod `game`、KP 扩展的版本不兼容告警 | 终版游戏只需记录 1.1.3 |
| settings / params（类型、默认值、范围、说明） | RPG Maker 插件注释标签、FHMM parameters | 可映射到 ConfigurationManager |
| save_risk（布尔） | FHMM danger | 危险 mod 另开存档 |
| assets（内容包路径 / 资源清单） | zipmod 的目录镜像 + CSV 列表 | 内容 mod 用 |
| i18n{zh,en,…} | jokerBBC 语言文件 | 名称与说明的多语言 |

**设计要点（来自先例的教训）**：未知字段原样保留（RPGModder）；路径不得逃出声明的根目录（RPGModder）；GUID 与条目 ID 不可变（zipmod）；依赖尽量用版本范围而非精确版本，否则像 Thunderstore 那样一升级就全线失配；缺前置时跳过并提示，而不是崩溃（jokerBBC、BepInEx 硬依赖）。[RPGModder README](https://github.com/Zorkats/RPGModder)、[zipmod 说明](https://github.com/IllusionMods/BepisPlugins/wiki/1-Introduction-to-zipmod-format)、[BepInEx 文档](https://docs.bepinex.dev/v5.4.21/articles/dev_guide/plugin_tutorial/2_plugin_start.html)

## 仍未回答的问题

- **引擎**：雷赛卡2 是否 Unity、Mono 还是 IL2CPP、有无资源加密——决定第 4 节选 A 还是 B（由另一位同事在查）。
- **BepInEx 5 的加载顺序算法**：只确认「按 GUID 确定性」与软/硬依赖语义，拓扑排序的细节未读源码（v5 源码文件路径与 master 不同，多次 404）。
- **MelonLoader 的加载顺序与优先级**：未查到一手说明。
- **Sideloader Modpack 的分类目录全名**：只核实到「Sideloader Modpack - Studio」；Accessories / Clothes / Hair / Maps / Pose / Cheat Tools 等未逐一核实。
- **KKManager 管理 zipmod 与插件的具体操作**（禁用方式、缺失提示界面）：只读了 README 与一条提交记录，未读 wiki 与源码。
- **Unity UI 一致性做法**：第 4.5 节是综合判断，未对照具体 mod 源码。
- **Vortex 的 mod types 与外部加载顺序工具**、**MO2 的优先级与冲突规则**：未读到一手文档。
- **Thunderstore manifest v2 的最终状态**、**tcli 的具体构建命令**：未读 issue 全文与 wiki。
- **FOMOD 包装脚本**：PyPI 查询失败，未核实。
- **NW.js 命令行参数**、**RPG Maker Decrypter 源码**：页面/镜像未读到。
- **XUnity 在中文圈的普及程度**：圈内常识，未找来源。

## 需要登录 / 人工处理的链接

- 本次访问的页面（GitHub 公开仓库与 wiki、GitGud 公开 API、官方文档站）**均未遇到登录墙**，不需要用户代登录。
- **未访问、若要查看可能需要登录/年龄确认的页面**：F95zone 的游戏与 mod 帖子（成人内容年龄门）、Steam 创意工坊页面、Nexus Mods 的 RPGModder 页面（https://www.nexusmods.com/fearandhunger/mods/161 ）。
- **GitHub API 限额**：未登录限额 60 次/小时，调研中两次触顶；若后续要批量读 GitHub，需用户在 gh CLI 登录或提供 token。
- **需要用户亲手做的一次性确认**：打开游戏目录确认是否存在 `<游戏名>_Data\Managed\Assembly-CSharp.dll` 或 `il2cpp_data`（见第 4 节开头）。
