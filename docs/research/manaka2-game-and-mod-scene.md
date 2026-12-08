# 「雷赛卡2」/ SecretFlasherManaka：游戏与 mod 生态调研

- **问题**：见文末各节标题（1 游戏身份；2 引擎；3 现有 mod 生态；4 mod 技术上怎么做；5 同类游戏）。lead 追加：最终版核实、Unity/Mono/IL2CPP/版本、内容存放方式、自带导入 UI、UI 框架、注入器可用性、现有工具、本机是否装有游戏。
- **日期**：2026-12-08
- **状态**：部分回答（主要问题已回答；未答项见文末）
- **检索边界**：DLsite / ci-en（作者官网）/ F95zone / GitHub（API + raw README）/ itch.io / Steam appdetails / Bilibili 专栏 / 搜索引擎快照；时间范围 2023-08（前作发售）至 2026-12-08；语言日/英/中。**最权威来源是本机安装目录的只读检查**（`D:\AppPath\SecretFlasherManaka v1.1.3`，只列目录、读小文本文件与版本信息，未运行任何程序；另用 UnityPy 只读解析了 data.unity3d，见 §6，未导出、未修改）。二手资料（MobyGames、Maniac DB、镜像站）只作线索。
- **证据标记**：【已证实】= 一手来源或本机实测；【推测】= 由已证实事实推出、未直接验证；【未找到】= 查过但没有。
- 内容保持技术性，不摘录成人内容。

---

## 0. 本机实况（最权威，2026-12-08 09:5x 只读检查）

【已证实】游戏已安装：`D:\AppPath\SecretFlasherManaka v1.1.3`，版本 **1.1.3**，构建时间 **2025-10-29 20:56:08**（`BepInEx\LogOutput.log` 首行 `BepInEx 6.0.0-be.793 - SecretFlasherManaka (2025/10/29 20:56:08)`；`SecretFlasherManaka.exe`、`UnityPlayer.dll` 文件时间 2025-10-29 20:56，`GameAssembly.dll` 21:02）。与 DLsite「2025年10月30日 不具合修正」、ci-en 2025-10-30「v1.1.3がリリースされました」一致。

游戏根目录结构（原始文件时间为 2025-10-29，另注者除外）：

```text
SecretFlasherManaka.exe            666,624 B   Unity 播放器（FileVersion 2022.3.62.7762112）
UnityPlayer.dll                 31,006,120 B   ProductVersion 2022.3.62f2 (7670c08855a9)
GameAssembly.dll                51,356,160 B   IL2CPP 编译后的游戏代码
UnityCrashHandler64.exe / baselib.dll
readme.txt                         4,893 B   (c)しーぶるそふと 2025，文件时间 2025-05-26
LICENSES.txt
SecretFlasherManaka_Data/
  data.unity3d               2,444,180,156 B   全部序列化资源打成单一归档
  resources.resource           34,541,696 B   （.resource = 资源的原始字节，如纹理/音频）
  sharedassets0/2/3/4/5/7.resource
  （resources.assets、level0–9、sharedassets0–9、globalgamemanagers* 等 24 个序列化文件 + 45 个 .resS 都打包在 data.unity3d 内，见 §6）
  il2cpp_data/Metadata/global-metadata.dat   9,890,040 B
  il2cpp_data/Resources/
  StreamingAssets/StandaloneWindows64/-265379604   223,101,993 B  （哈希命名的 AssetBundle）
  Resources/unity default resources
  Plugins/x86_64/
  ScriptingAssemblies.json  RuntimeInitializeOnLoads.json  app.info  boot.config
SecretFlasherManaka_Data 无 Managed/ 目录（不是 Mono）
```

`app.info`：公司 `SheableSoft`，产品 `SecretFlasherManaka`。`boot.config`：`build-guid=547db6f372f1424f8f98fec3103e2124`。

`ScriptingAssemblies.json` 列出的程序集（说明用了哪些包）：`Assembly-CSharp`、`Unity.RenderPipelines.Core.Runtime`、`Unity.Postprocessing.Runtime`、`Unity.AI.Navigation`、`Unity.Animation.Rigging`、`Unity.VisualScripting.{Core,Flow,State}`、`UniGLTF`/`VrmLib`/`VRM10`/`UniHumanoid`/`FastSpringBone10`（VRM 运行时）、`IKA9nt.Encrypter(.Demo/.Demo2/.Demo3)`、`Unity.TextMeshPro`、`LeTai.TranslucentImage`、`UnityEngine.UI`（uGUI）、`Unity.InputSystem` + `Unity.InputSystem.ForUI`、`Unity.Splines`、`Unity.Timeline`、`Unity.Burst`、`Unity.Collections`、`ch.sycoforge.{Unity.Runtime,Logging,Decal}`、`Unity.MemoryProfiler`。

游戏自带 `readme.txt` 要点（原文）：存档位置 `C:/Users/xxxx/AppData/LocalLow/SheableSoft/SecretFlasherManaka`；**「本作品に含まれる全てのデータの二次的利用、再配布、無断転載、無断利用、抽出を禁止します」**（禁止提取/再分发游戏数据）；素材致谢含 JINGO CHANNEL 的 3D 模型「セレスティア」「マヌカ」、#ぬんぬん製作所「Trench coat」、#Ene_Collection「Tactical maid」、META TELIER 狐耳等（VRM/VRChat 系素材）。

【已证实】该目录**已被装过 BepInEx 与多个 mod**：
- `winhttp.dll`（UnityDoorstop 4.6.0.0，2026-11-05）、`.doorstop_version`、`doorstop_config.ini`、`dotnet/`（.NET 6.0.7 运行时）、`changelog.txt`（是 BepInEx 的 changelog，不是游戏的）。
- `BepInEx/core/`：`BepInEx.Unity.IL2CPP.dll` 6.0.0-be.793+dbc82f05、`BepInEx.Core.dll`、`0Harmony.dll`（HarmonyX）、`Il2CppInterop.{Runtime,Generator,HarmonySupport,Common}`、`Cpp2IL`、`AssetRipper.CIL`、`AsmResolver`、`Mono.Cecil` 等；`BepInEx/interop/` 已生成 108 个程序集（含 `Assembly-CSharp.dll`、`UnityEngine.UI.dll`、`Unity.TextMeshPro.dll`、`UnityEngine.UIElementsModule.dll`）；`BepInEx/unity-libs/`、`cache/`、`patchers/`（空）、`config/`、`LogOutput.log`、`ErrorLog.log`。
- `BepInEx/plugins/`：`SFM_custom_mission.dll`（Custom Missions 1.x）、`SFM_custom_mission_v2.dll` + 同名目录（含 `Examples.zip`、`CM1 Emulator`、`drop bra and panties`）、`ManakaFramework/`（ManakaFramework、Manaka.Missions、Manaka.Maps 等 DLL + `framework.json`），以及 4 个 **junction 链接** `manaka.font-noto-serif-sc`、`manaka.hellomod`、`manaka.park-night-run`、`manaka.rooftop-run` → `C:\Users\mm-kzl\AppData\Roaming\ManakaModStation\database\Mods\<id>\<ver>`。
- 根目录还有：`CustomMissions/`（`readme.txt` 13.7KB + `testmission*.json`）、`CustomMissions2/`、`NotoSerifSC-Regular.otf`（24.5MB，2026-12-05 放入）、`ManagerData/`（DisabledMissionsStorage、SaveBackups、avatar_cache、cache、config、logs，2026-12-08 09:33–09:37 创建）、`SecretMOD-Client-2.2.1.exe`（103.8MB，2026-12-08 09:33，来源不明的第三方程序，未运行、未核实）。

`LogOutput.log` 里可直接读到游戏内部类名与框架行为（已证实存在这些类）：`StageController.Start/OnChangeTime`、`InGameManager.OnExitInGameEvent/OnLateUpdate`、`StageTransController.TransStage/TransStageIfInCondition`、`InGameEventListener.OnCompleteTransitionStageEvent`、`PortalManager.Initialize`、`MStage.CheckInitialize`、`FastTravelPanelItemView.Initialize`、`MissionMenuPanelView / MissionPanelView / MissionItemPanelView`、「TMP 字体 fallback 表」；日志还警告 Custom Missions 1.x 与 v2「任务文件格式与它同源（顶层 7 键一致）」并「同挂」同一批 UI 类（mod 间会互相覆盖）。

【已证实】本机另有一个相关项目：`D:\Code\DSH\Manaka-MOD-Station`（README 自述「面向 SecretFlasherManaka 的桌面 Mod 管理与任务编辑工具」，Tauri v2 + React + Rust；`framework/ManakaFramework.{Api,Core}`；数据目录 `%APPDATA%\ManakaModStation`；最新提交 2026-12-08；远端 gitea 192.168.2.31:mm-kzl/Manaka-MOD-Station），并已安装到 `D:\Program Files\Manaka MOD Station`（1.1.0）。仅记录事实，不作决策。

---

## 1. 这款游戏是什么

| 项目 | 事实 | 证据 |
|---|---|---|
| 日文官方名 | 【已证实】「秘密のエクスポーズ バレないように露出するマナカさん」 | [DLsite RJ01389782](https://www.dlsite.com/maniax/work/=/product_id/RJ01389782.html) |
| 英文名 | 【已证实】Secret Flasher Manaka（官方话题标签 `#秘密のエクスポーズ #SecretFlasherManaka`；exe/Data 目录同名；MobyGames 条目同名） | 同上；[MobyGames 255334](https://www.mobygames.com/game/255334/secret-flasher-manaka/) |
| 中文官方名 | 【未找到】DLsite 页面无中文标题；游戏内含简/繁中文。社区叫法：塞雷卡2、雷赛卡2（用户）、蕾塞卡、赛雷卡；「塞雷卡」来自前作主角「セレカさん」，本作主角是「マナカ」（真菜香/真奈香） | NGA [tid=46246701](https://bbs.nga.cn/read.php?tid=46246701)（搜索快照）；Bilibili [opus 1079026222922465313](https://www.bilibili.com/opus/1079026222922465313) |
| 两个名字是否同一款 | 【已证实】是。「雷赛卡2」=「塞雷卡2」= 前作「セレカさん」的续作 = SecretFlasherManaka。MobyGames 明写本作是「Seleka-san who Exposes unnoticed with Naked Coat」的续作；GitHub 中文项目（kusadact、DT-DT001）同时写「塞雷卡2」与 SecretFlasherManaka2 | [kusadact/SecretFlasherManaka2_X_DGLAB](https://github.com/kusadact/SecretFlasherManaka2_X_DGLAB) |
| 作者/社团 | 【已证实】しーぶるそふと（英文 SheableSoft / Sheable Soft）；ci-en 23,699 关注、DLsite 15,256 关注；「えっちな3Dゲームを作っています。」 | [ci-en creator/16553](https://ci-en.dlsite.com/creator/16553) |
| 作品序列 | 【已证实】1作目「舞夜ちゃんといっしょ」→ 2作目「セレカさん」（2023-08-09，DLsite [RJ01062825](https://www.dlsite.com/maniax/work/=/product_id/RJ01062825.html)，销量 29,924，评分 4.67/6,313）→ 3作目本作 | ci-en 站内标签 |
| 发布渠道 | 【已证实】DLsite（R18）；FANZA（作者 2025-10 自述「DLsiteとFanzaのみ」）；itch.io 有购买页（评论帖存在，页面 URL 未找到，是否官方未核实）；**Steam 上只有前作**（app [2784180](https://store.steampowered.com/app/2784180)，2026-11-05 发售，「Sheable Soft」，含成就、与其他商店版共享存档） | [ci-en 1626804](https://ci-en.dlsite.com/creator/16553/article/1626804)；[ci-en 2013969](https://ci-en.dlsite.com/creator/16553/article/2013969)；[itch.io post 15270863](https://itch.io/post/15270863) |
| 发布时间 | 【已证实】2025-06-11（DLsite 贩売日） | DLsite |
| 版本与更新 | 【已证实】最终版 **1.1.3**，构建 2025-10-29，DLsite 2025-10-30 上线。DLsite 更新记录：2025-06-20 修正 → 06-25 新功能 → 07-04 修正/改修 → 10-28 修正/平衡 → 10-30 修正。F95 帖 URL 历史出现 v1.0.6 / 1.0.7 / 1.0.8 / 1.1.1 / 1.1.3。作者 2025-10-28：「新規コンテンツの追加予定は今のところございません」；之后至 2026-12-08 无任何更新 → 「已停止更新」成立（但没有找到「开发终结」的正式声明） | [ci-en 1628209](https://ci-en.dlsite.com/creator/16553/article/1628209)；[ci-en 1626804](https://ci-en.dlsite.com/creator/16553/article/1626804)；[F95 主帖](https://f95zone.to/threads/secret-flasher-manaka-v1-1-3-sheablesoft.256682/) |
| 规模 | 【已证实】DLsite 销量 84,285；评分 4.82（11,165 人）；收藏 75,910；评论 432；30 日榜第 1、年间第 4、累计第 11。F95 主帖 290 页、115 评价 4.7。作者 2025-10 称 5 万份、DLsite 累计第 34 | DLsite；F95；ci-en 1626804 |
| 获奖 | 【已证实】DLsite Awards 2025：英语圈金赏、最佳中文同人作品银赏、韩语银赏、台湾铜赏、特别赏 | [ci-en 1745637](https://ci-en.dlsite.com/creator/16553/article/1745637) |
| 平台 | 【已证实】仅 Windows x64（F95 OS: Windows；Maniac DB Windows）；需求 Core i3 4 核 / 4GB / GTX 1060 3GB / 10GB 空间；2.12GB；含 828MB 体验版 | DLsite |
| 语言 | 【已证实】日/英/简中/繁中/韩 5 种（字体 Noto Serif / Noto Sans） | DLsite；[F95 Custom Missions](https://f95zone.to/threads/secret-flasher-manaka-custom-missions-1-2-0-version-2-beta-0-5-5.263276/) |
| 作者近况 | 【已证实】2025-10 作者加入朋友团队做非 R18 的 3D 动作游戏（社区称「上岸」）；2026-11 在 Steam 发售前作 | ci-en 1626804；NGA 快照 |

非官方渠道（不要当证据、不要下载）：`secretflashermanaka.com` 自称「官方 APK」（v1.0.5、830MB、免费），与作者「仅 DLsite/FANZA、付费」矛盾 → 【推测】假冒/盗版；3DM「塞雷卡2手机移植版」、migames、avlang 等为盗版镜像或转载。

---

## 2. 引擎：Unity 2022.3.62f2 + IL2CPP（不是 RPG Maker）

【已证实】
- `UnityPlayer.dll` / `SecretFlasherManaka.exe` ProductVersion **2022.3.62f2 (7670c08855a9)**；BepInEx 日志「Running under Unity 2022.3.62f2」。
- **IL2CPP**：有 `GameAssembly.dll` 与 `il2cpp_data/Metadata/global-metadata.dat`，无 `Managed/`。旧版样本（杀毒网站分析的 exe）版本为 2022.3.40，PDB 路径 `WindowsPlayer_player_Master_il2cpp_x64.pdb` → 不同版本构建的 Unity 小版本不同（[hybrid-analysis 样本](https://hybrid-analysis.com/sample/510def1602ab3696e85980ec26dc2ecf9eb72d18c56dfabd36b8fe3373b903c6/684cce0f760c2eb9a6005883)，二手）。
- 社区所有 mod 都要求 BepInEx **IL2CPP** 版（F95：「The one suited is "BepInEx-Unity.IL2CPP-win-x64-6.0.0"」；[kusadact](https://github.com/kusadact/SecretFlasherManaka2_X_DGLAB)「基于BepInEx开发的Unity MOD」；[LanluZ](https://github.com/LanluZ/manaka-slider-plugin)）。
- 渲染 URP + Postprocessing；输入 New Input System（含 ForUI）+ Legacy；TMP；uGUI；NavMesh（AI Navigation）；VisualScripting 也在包里（【推测】部分逻辑用可视化脚本）；VRM 运行时（【推测】角色按 VRM 装配，与素材致谢一致）；`IKA9nt.Encrypter`（【推测】部分资源加密/混淆；但 Bilibili 作者用 AssetRipper 能看到 Mesh/AnimationClip 等，说明并非全不可读）。

---

## 3. 现有 mod / 补丁 / 二创生态

### 3.1 发生在哪
- **F95zone**（主阵地，英文）：[主帖](https://f95zone.to/threads/secret-flasher-manaka-v1-1-3-sheablesoft.256682/)（2025-05-28 开帖，290 页，OP 汇总 Extras：Cheat Table、SF Mod、BepInEx Install Guide、Custom Missions、Ascension Mod、西/乌/泰/俄翻译、Uncensor Plugin 1/2）；mod 子版块帖子（均带「Unity」前缀）：[Custom Missions 1.2.1 & v2.4.0](https://f95zone.to/threads/secret-flasher-manaka-custom-missions-1-2-0-version-2-beta-0-5-5.263276/)、[Ascension Mod 1.5.3](https://f95zone.to/threads/secret-flasher-manaka-ascension-mod-most-comprehensive-custom-mod-collection-so-far.312261/)、[Cosplay Loader 2.2.1](https://f95zone.to/threads/secret-flasher-manaka-cosplay-loader-mod-2-2-1.273479/)、[Anim Replacer](https://f95zone.to/threads/secret-flasher-manaka-anim-replacer.299100/)、Fluids Mod 0.8、NPC Mod Behavior 1.1.5、Izakaya Map（2026-10）、Cheat Toolkit、Custom Sex Positions（后几项仅见搜索快照，未逐一读）。
- **GitHub**（2026-12-08）：ecyxb/SecretFlasherManakaVR（★53，SteamVR/OpenVR 插件）；felixchaos/…Custom-Missions-Editor-for-1.x（★37，Electron 可视化任务编辑器）；LanluZ/manaka-slider-plugin（★27，Harmony 补丁突破滑条上限）；kusadact/…2_X_DGLAB（★13）、DT-DT001/SLK_MOD（★8）、lincybreeze/…connect-dglab、1zhiguo/manaka-dglab-control-center（郊狼 DG-LAB 硬件联动 + 便携「Mod 一站式加载」管理器）；LuMianJun 的 SaveEditor（Tauri 中文存档编辑器）、-MoreActions（自选动作/动画包/MMD/NPC 围观）、-ForEveryThing、-BooBoopBridge；FlanderDev-NSFW 的 SFM-RestraintHub 及十余个 SFM-* 束缚类插件、SfmKit、SFM-GameRefs（供编译的 API 影子程序集）、sfm-modkit；Solar-CV/ManakaMouseFix（16:10）、20atri/RotorSoundFix、skilldiez/…Rus（俄语）、jack9x1/buttplugmod、tzwgoo/…Link-YOKONEX、AmourLing/SFMEquipmentEditor、b9348/sfmmm-docs（「塞雷卡创意工坊」）、softsuccubus/MankaStaticWeb（「MankaManager」）。
- **中文圈**：NGA 讨论帖（快照：「mod任务又基本是英文，汉化也不好找」）；Bilibili 攻略/修改视频与一篇中文开发记录（见 4）；GitHub 上多个中文项目（见上）。**没有找到中文 mod 发布站/合集**。
- 规模判断（【推测】，按公开指标）：F95 290 页主帖 + 至少十余个独立 mod 帖 + 约 30 个 GitHub 仓库 + 多种硬件联动，属于「活跃的中型单作 mod 社区」，但几乎全英文、以任务/服装/作弊/硬件联动为主。

### 3.2 有哪些类型
| 类型 | 代表 | 安装方式 |
|---|---|---|
| 任务扩展 | Custom Missions v1（JSON）/ v2（`.code` 脚本，Tab 键手机 UI）；Ascension（19 任务 + 17 插件整合包，英/简中） | dll 放 `BepInEx\plugins`，任务放 `CustomMissions\` 或 `CustomMissions2\<名>\` |
| 服装/外观 | Cosplay Loader（把自定义服装部件注入原游戏服装分类，24 个部件，可转换 VRChat 服装；含物理骨） | `SFMCosplayLoaderMod.dll` + `ModMaterials` + `ModCosplays` 放 `BepInEx\plugins\` |
| 贴图/动作 | Texture Replacer（运行时替换贴图）、Anim Replacer、MoreActions（Unity 动画包、VMD） | 同上 |
| 去码/翻译 | Uncensor Plugin（去 NPC 马赛克）、俄/西/乌/泰语插件（替换 5 个语言槽）、补字体 | 插件；字体放游戏根目录 |
| 作弊 | CE 表 4.3.2、SF Mod Menu、Cheat Toolkit | CE / 插件 |
| 硬件联动 | DG-LAB/郊狼、Lovense、buttplug、YOKONEX | 插件 + 外部程序 |
| 地图 | Izakaya Map（未细读）；本机 Manaka Framework 的 map 包（改关卡时间/出生点/传送门） | 插件 + 数据 |
| 存档/工具 | LuMianJun 存档编辑器（无需 BepInEx）、1zhiguo 控制中心（自带 BepInEx 运行时，可导入/启停/查依赖） | 独立 exe |
| 前作 | SF Mod 作者称「Inspired by Kumarin's mod for the first game」；kumarin 的前作去码插件 → 前作也有 mod（【推测】同为 Unity IL2CPP） | — |

### 3.3 已有的「管理器/加载器」
- 【已证实】BepInEx 本身就是加载器（`BepInEx\plugins`、`patchers`、`config`）。
- 【已证实】1zhiguo/manaka-dglab-control-center：「导入、识别、启用、停用并检查第三方 Mod 依赖」，管理 CustomMission 1 & 2，自带 BepInEx 运行时，选 `SecretFlasherManaka.exe` 所在目录即可（[GitHub](https://github.com/1zhiguo/manaka-dglab-control-center)）。
- 【已证实】b9348/sfmmm-docs「Secret Flasher Manaka Mod Manager - 塞雷卡创意工坊」（仅见仓库名，GitHub Pages 404，未读到内容）；softsuccubus「MankaManager」（仅一句描述）。
- 【已证实】本机 Manaka MOD Station（用户另一项目）已实现：从 `%APPDATA%\ManakaModStation\database\Mods` 以 junction 链接到 `BepInEx\plugins`；CustomMissions 同步；任务编辑器。
- 解密/解包工具：AssetRipper（通用，Bilibili 作者用于静态分析；BepInEx core 也带 AssetRipper.CIL 用于生成 interop）。专门针对本作的解密器：【未找到】。

---

### 3.4 2026-10～12 新增 mod（2026-12-08 登录态实读补充）

以下经登录态浏览器抓取 F95 帖子正文核实（出处 = 帖子 URL + 楼层 id；抓取件存 D:\AppPath\sfm2-downloads\pages\，只读）。

| mod | 类型 | 依赖 | 日期/版本 | 链接 |
|---|---|---|---|---|
| Izakaya Map + Map Loader（Althoubuway） | 新地图 + 加载器（SfmPoC 生态） | BepInEx 6 IL2CPP；DLL+文件夹入 plugins | 2026-10-25，v1.0.3 | [帖](https://f95zone.to/threads/secret-flasher-manaka-izakaya-map-map-loader-version-1-0-3.320217/post-22024487) |
| Subway Station（liridia） | 新地图，**自研加载器 SFM_CustomStage**（不依赖 SfmPoC） | BepInEx 6 IL2CPP be.733；155MB | 2026-11-15，v1.0.1 | [帖](https://f95zone.to/threads/subway-station-a-new-custom-map-for-secret-flasher-manaka.323210/post-22248507) |
| Confident's Map Bundle / Sakurabashi Metro（Confident_Reserve） | 新地图 bundle（Sakurabashi ALPHA，站3/海滩未开放） | v1.1.3 + BepInEx 6 IL2CPP + SfmPoC + CMv2；装 plugins/SfmPoC/Maps/ | 2026-11-25 首发，12-06 更新 | [帖](https://f95zone.to/threads/secret-flasher-manaka-confidents-map-bundle.324955/post-22366226) |
| Freer Manaka（cherry_sigma） | QoL：hook `GameStateFacade.IsAttachSomeHandcuffs` 解除手铐动作限制 | BepInEx；Freer.dll 入 plugins；CMv2 检测改用 GameStateData | 2026-03-16 起，v1.1.5 | [帖](https://f95zone.to/threads/secret-flasher-manaka-freer-manaka.291117/post-19779797) |
| Manaka Clones（NipsLover） | NPC 外观替换（Manaka 分身） | BepInEx 6 be.735；CMv2 2.4.0 可选（手机 App） | 2026-11-08，v0.1.0 | [帖](https://f95zone.to/threads/secret-flasher-manaka-manaka-clones-custom-npcs.322064/post-22167499) |
| SFM Bicycle（Lu_Noodles） | 载具：自行车可骑、跨传送区 | BepInEx 6 IL2CPP；捆绑 MoreActions 1.7.1 | 2026-12-03，v1.1.0 | [帖](https://f95zone.to/threads/secret-flasher-manaka-sfm-bicycle-v1-1-0.326378/post-22468927) |
| Earplug（Forest_Still） | 3 个听觉道具（扩音耳机/耳塞/游戏耳机）+ 4 个 CMv2 任务 | BepInEx IL2CPP；英/中/日 | 2026-11-25，v1.1.5 | [帖](https://f95zone.to/threads/secret-flasher-manaka-earplug-mod-1-1-5.324940/post-22365198) |
| minimap（Tsing1925） | 小地图 HUD（F5 显隐/F6 大地图） | BepInEx；DLL 入 plugins | 2026-05-03，v1.0.3 | [帖](https://f95zone.to/threads/secret-flasher-manaka-minimap1-0-0.297020/post-20250289) |
| Imp Sana Mod Collections（Imp Sana） | 道具/服装合集：Leash Collar（含 CMv2 API）+ Exhibitionist Dress + Armbinder；附 Source.zip，明示「Feel free to use and modify」 | BepInEx IL2CPP + Cosplay Loader | 2026-10-04 | [帖](https://f95zone.to/threads/secret-flasher-manaka-sfm-imp-sana-mod-collections.317320/post-21813771) |
| SFM Map Slots（HallumiFriend） | StageType 槽位动态分配器（多图共存基础设施） | BepInEx | 2026-10 下旬，v1.2.1→1.3.0 | [帖](https://f95zone.to/threads/secret-flasher-manaka-izakaya-map-map-loader-version-1-0-3.320217/post-22232300) |

趋势判断（【推测】）：2026-10 起生态从「任务/服装」扩展到「新地图」，且出现两条加载器路线（SfmPoC 生态 vs 自研 SFM_CustomStage）与冲突治理层（Map Slots、cmv2mapfix）；已知冲突：SFM_CustomStage 与 SfmPoC 同装快旅异常（subway 帖 post-22301529/22317319）、Sakurabashi 与 Ascension 同装模块消失（confidents 帖 post-22464187）。

**作者态度 / 许可证据**（补充「仍未回答」第 2 条）：主帖第 1 页与 Ascension 帖内**均无作者 DMCA、反 mod 或 mod 政策声明**（主帖 post-17108307 OP 仅列 SheableSoft 官链；Ascension post-21425002 无许可条款）。作者侧唯一边界仍是游戏 readme「禁止二次利用/再配布/抽出」。mod 作者侧许可：Imp Sana 明示允许使用与修改（post-21813771）；Ascension 随包附全源码但无许可声明；Izakaya 用了找不到作者的他人素材。地图内容红线实证：Office Map 作者自述「Some models come from the game itself」（izakaya 帖 post-22126385），Subway Station 部分物件「rebuilt from the original game's models」自认归开发者所有（post-22248507）——详见 docs/research/new-scene-feasibility.md 补充 §3。

## 4. mod 在技术上怎么做（Unity IL2CPP 版）

### 4a. 引擎与脚本后端
Unity **2022.3.62f2**，**IL2CPP**，x64，Windows only（见 §2）。含义：没有可直接反射的 C# 程序集；游戏代码在 `GameAssembly.dll`（原生），类型信息在 `global-metadata.dat`。

### 4b. 游戏内容怎么存
- 【已证实】游戏本体资源全部在 `SecretFlasherManaka_Data\data.unity3d`（2.44GB 单一归档）+ `.resource` 旁车文件 + `StreamingAssets\StandaloneWindows64\-265379604`（223MB AssetBundle）。静态分析（AssetRipper）可见 Mesh、AnimationClip、AnimatorController、Avatar、GameObject、Material；例如 `resources.assets` 中 AnimationClip `Female_Idle_Base`（PathID 1724）属于 AnimatorController `SimpleManustia`（[Bilibili 零童学 2026-08-11](https://www.bilibili.com/opus/1235309856527745029)）。
- 【已证实】运行时对象：玩家 `InGameManager/Player(Clone)/Manustia`（Avatar `ManustiaAvatar`，Controller `Player`），外套 `…/Manustia/ClothesParent/トレンチコート01`（SkinnedMeshRenderer，RootBone Hips）。关卡/传送相关类：`StageController`、`StageTransController`、`PortalManager`、`MStage`、`InGameEventListener`（本机日志）。
- 【已证实】**原游戏没有官方「自定义内容导入」功能**（DLsite 页面、readme、ci-en 均未提；【未找到】任何官方导入 UI/格式）。所谓「自定义内容」全部来自社区插件：任务（JSON / `.code`）、服装部件（Cosplay Loader 的 `ModCosplays`/`ModMaterials`，内部格式未核实，【推测】Unity AssetBundle + 清单）、贴图（运行时替换）、动画（动画包 / VMD）、字体（根目录放 `NotoSerifSC-Regular.otf` 等，文件名必须精确）、语言包（替换 5 个语言槽）。
- 存档：`%USERPROFILE%\AppData\LocalLow\SheableSoft\SecretFlasherManaka\SaveData\0.sd–19.sd` + `s.sd`（系统存档：设置/教程/存档列表），加密格式（[LuMianJun/SaveEditor](https://github.com/LuMianJun/SecretFlasherManaka-SaveEditor)）。装了自定义服装部件的存档，在删除该 mod 后读档会出问题（Cosplay Loader 已知问题）。

### 4c. 自带的导入界面
【未找到】原游戏自带。社区方案都是在原 UI 上「加挂」：Custom Missions v2 在 Tab 菜单加手机界面；Cosplay Loader 2.0 起「Integrated with costume store, save functionality, and cosplay list」；Ascension 加手机 App「Manaka Hub」。

### 4d. UI 框架
- 【已证实】**uGUI + TextMeshPro**：程序集 `UnityEngine.UI.dll`、`Unity.TextMeshPro.dll`；设置菜单结构 `GameSystemMenu(Clone)/Scroll View/Viewport/Content/MenuItemCheck (n)/Toggle`，文本为 TMP_Text，`Content` 上有 VerticalLayoutGroup + ContentSizeFitter；任务菜单类 `MissionMenuPanelView / MissionPanelView / MissionItemPanelView`（本机日志）。界面类名以 `…View` 结尾。输入走 Input System 的 ForUI 模块。
- `UnityEngine.UIElementsModule` 存在但只是引擎模块（【推测】未用 UIToolkit）。
- 【已证实】与原 UI 兼容的可行做法（Bilibili 作者实测）：用 `Object.Instantiate(模板行, content.transform, false)` 克隆原生设置行 → 继承字体/图片/行高/布局；只替换 `toggle.onValueChanged`，**不要**清理克隆出来的组件（IL2CPP interop 下 `component.GetType()` 会显示成泛型 `UnityEngine.Component`，误删会导致整行空白）；定位用 `FindObjectsOfType<Toggle>(true)` + 已知局部特征再沿父级找，不要依赖完整路径（运行时 Clone 的路径不稳定）；多语言不要猜语言索引，读取一条已本地化的原生设置文本来判断语言；CJK 缺字用 TMP fallback 字体（Custom Missions 1.1.8）。
- 作弊类 mod 常用 IMGUI 叠加层（SF Mod Menu「overlay, draggable, slider」），与原 UI 风格不一致。

### 4e. 注入器
- 【已证实】**BepInEx 6 IL2CPP（Bleeding Edge）可用且是事实标准**：本机 be.793；社区帖要求 `BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.*`（Cosplay Loader 用 be.738；下载页 <https://builds.bepinex.dev/projects/bepinex_be>）。BepInEx 5.x 不支持 IL2CPP（[官方 5.x 文档](https://docs.bepinex.dev/articles/user_guide/installation/index.html)原话）。
- 安装机制（本机已证实）：`winhttp.dll`（UnityDoorstop 4.6）→ `BepInEx\core` + `dotnet\`（.NET 6）→ 首次启动用 Il2CppInterop 从 `GameAssembly.dll` 生成 `BepInEx\interop\*.dll`（本机 108 个，首次「像卡死」1–2 分钟）→ 加载 `BepInEx\plugins\*.dll` → 配置写到 `BepInEx\config\<GUID>.cfg`，日志 `BepInEx\LogOutput.log`。
- 写法（【已证实】多仓库一致）：C# `BasePlugin` + `[BepInPlugin]`，用 Harmony（HarmonyX，`Il2CppInterop.HarmonySupport`）给游戏类打 prefix/postfix 补丁，`AddComponent<T>()` 挂 MonoBehaviour，`Config.Bind` 生成 cfg；编译时引用本机生成的 interop 程序集或 SFM-GameRefs 影子程序集。
- MelonLoader：【未找到】有人在本作上试过。UnityDoorstop：是 BepInEx 的底层，未见单独使用。

### 4f. 现有工具能反推什么
- **CE 表 4.3.2**（NK116，游戏 1.1.3）：改的是内存值——可疑度/被发现风险/RP 倍率/体力/慢动作/体彩时间/心率/高潮值/动画速度/手铐解锁速度/走路与冲刺速度/装备槽上限/滑条范围/隐形/排尿值/商品免费等 → 这些都是运行时字段，不在数据文件里。
- **存档编辑器**（LuMianJun）：RP、成长、任务历史、物品、装备、技能、强化、场景解锁、外观预设、设置、教程已读；存档为加密结构（保留原始类型信息与未知字段）。
- **任务编辑器**（felixchaos）：177+ 条件表达式，节点 MissionInfo/Checkpoint/Zone/Teleport/Condition，动作 ManageCosplay、ManageAdultToy、SetStage、SetVibrator、SetPiston 等 → 说明原游戏有可被脚本调用的「换装/玩具/换关」接口。
- **Ascension 开发者注记**：任务是纯文本 `.code`，游戏内 Alt+F9 热重载；插件是 18 个独立 `dotnet build -c Release` 的 C# 工程；「服装、贴图、声音、姿势都是数据文件」；带 `WIRING.md` 列出引擎陷阱与多个 mod 争用同一游戏状态的情况；依赖特定版本（Custom Missions 2.3.3、MPAsset 0.3.6.35），版本不对会冲突。
- 前作 mod：kumarin 的前作 mod 与去码插件（F95 主帖 #10）。

### 4g. 一个「启动器/管理器」在这款游戏上技术上能做的动作
1. 检测游戏目录与版本：读 `UnityPlayer.dll` 版本（2022.3.62f2 = 1.1.3）、exe 时间戳、`LogOutput.log` 首行。
2. 安装/修复 BepInEx 6 IL2CPP（放 winhttp.dll / doorstop_config.ini / core / dotnet），首次启动生成 interop。
3. 部署与启停插件：复制或 junction 到 `BepInEx\plugins`（本机 MOD Station 用 junction）；禁用=移出目录。
4. 部署数据包：`CustomMissions\*.json`、`CustomMissions2\<名>\`、`ModCosplays\`/`ModMaterials`、字体到根目录。
5. 读写 `BepInEx\config\*.cfg`。
6. 备份/恢复存档（`AppData\LocalLow\…\SaveData`）；卸载服装类 mod 前提示先换回原版部件。
7. 冲突检查：同一 UI 类被多个插件挂载、Custom Missions 1.x 与 v2 并存、整合包依赖特定版本。
8. 「用 AI 生成 mod」的落点：任务 = 纯文本脚本/JSON（有可视化编辑器与文档）；界面/服装/动作 = C# 插件 + 资源包（需编译与 AssetBundle 制作）。

---

## 5. 同类游戏（一句话定位，未深入）
- **Karryn's Prison**（Remtairy，2021，Steam 1619750）：**RPG Maker MV**，官方自 v1.0.6b 起支持 `/mods/` + `mods.txt`，mod 直接改 `www/js/plugins.js`（[公告](https://steamcommunity.com/games/1619750/announcements/detail/3400798954882143324)，[萌娘百科](https://zh.moegirl.org.cn/卡琳监狱)）——与本作技术路线不同，可作「官方支持 mod」的对照。
- **前作「セレカさん」**：同为 3D Unity、同人 R18，已有 mod（见 3.2）。
- 其他 Unity + BepInEx 的同人 3D 游戏（如 Honey Select/恋活 系列、Custom Order Maid）：【未检索】，留给同事。

---

## 6. data.unity3d 只读探测（UnityPy 1.25.4，2026-12-08 10:20）

方法：临时 venv（`%TEMP%\manaka2-unitypy-probe`，Python 3.12.14），只读加载；**未导出、未保存任何资产，未改游戏目录**，用完已删除 venv。lead 给的路径 `D:\AppPath\SecretFlasherManaka2\…` 不存在，实际文件在 `D:\AppPath\SecretFlasherManaka v1.1.3\SecretFlasherManaka_Data\`。

### 6.1 容器格式与顶层条目
- 【已证实】文件头 `UnityFS\0`，格式版本 8，Unity 版本串 `2022.3.62f2` → **标准 UnityFS 归档，能直接打开**（UnityPy 读文件头 29 秒；索引 276,761 个对象 0.5 秒）。
- 【已证实】69 个条目 = 24 个序列化文件 + 45 个 `.resS` 资源旁车：
  - `globalgamemanagers`（18 对象）、`Resources/unity_builtin_extra`、`globalgamemanagers.assets`（3,325）
  - `level0`–`level9`（10 个场景文件；对象数 14–39,498，最大 level4 39,498、level2 35,447、level3 31,847、level7 25,441）
  - `sharedassets0`–`sharedassets9`（1–1,590 对象；对象字节最大 sharedassets8 ≈ 238MB、sharedassets5 ≈ 21.5MB、sharedassets4 ≈ 20MB）
  - `resources.assets`（88,285 对象，≈ 258MB，对象数最多）
  - 24 个文件全部 `enable_type_tree = false`（IL2CPP 构建去掉了类型树）。

### 6.2 资产类型计数（全归档）
| 类型 | 数量 | 对象字节 | 类型 | 数量 | 对象字节 |
|---|---|---|---|---|---|
| GameObject | 65,385 | 4.5MB | Mesh | 1,298 | 270.7MB |
| Transform | 47,749 | 3.8MB | Texture2D | 2,601 | 187.3MB |
| MonoBehaviour | 32,442 | 10.7MB | TerrainData | 3 | 58.8MB |
| MeshFilter / MeshRenderer | 29,428 / 29,416 | 0.7 / 4.7MB | Font | 7 | 48.8MB |
| RectTransform / CanvasRenderer | 17,636 / 14,677 | 2.1 / 0.2MB | OcclusionCullingData | 5 | 21.8MB |
| LODGroup | 9,246 | 0.9MB | AnimationClip | 357 | 9.4MB |
| BoxCollider | 7,196 | 0.5MB | Shader | 155 | 12.6MB |
| MonoScript | 3,320 | 0.4MB | ResourceManager | 1 | 4.9MB |
| Material | 1,304 | 1.8MB | AudioClip | 167 | 0.02MB（音频数据在外部 .resS） |
| Animator | 1,246 | 0.1MB | AnimatorController / OverrideController | 48 / 8 | 0.2MB |
| Sprite | 302 | 0.5MB | Avatar | 11 | 0.4MB |
| SkinnedMeshRenderer | 214 | 0.2MB | TextAsset | 3 | 0.2MB |
| ParticleSystem / ParticleSystemRenderer | 2,357 / 2,357 | 17.4 / 0.7MB | ComputeShader / Cubemap | 12 / 55 | 0.4MB |

其余是少量场景与项目设置对象（Light 1,121、MeshCollider 2,099、LightProbes 13、NavMeshData 12、Canvas 11、Camera 11、PlayerSettings / TagManager / QualitySettings / BuildSettings 等各 1）。

### 6.3 代表性资产名（仅名字）
- 字体（7 个，在 resources.assets）：`NotoSerifSC-Regular`、`NotoSerifTC-Regular`、`NotoSerifKR-Regular`、`MPLUSRounded1m-Regular`、`PerfectDOSVGA437`、`LiberationSans`（第 7 个未列出）
- Avatar：`BaseCharacterAvatar`、`AnimeGirlAvatar`、`NpcMaleConbiniAvatar`、`NpcMaleOjiMomohikiAvatar`、`otinpotp3Avatar`、`escalator-3Avatar`
- AnimatorController：`CommonButton`、`Intro`、`FadeOutPanel`、`WasherMachine`、`ElevatorBox`、`ElevatorEntrance`
- AnimationClip：`NpcTalk2`、`Emit`、`NoEmit`、`HighlightedOn`、`highlightedOff`、`Fadeout`、`Open`
- Mesh：`kyuuban`、`SM_Freezer_02_Shelf_LOD0`、`SM_SockStation_ConvexHulls`、`Dryer_001.001`、`Combined Mesh (root: scene)`
- Material：`MI_Cashregister`、`MI_Hairspray_11`、`toilet01_1`、`Default-Skybox`、`Sprites-Default`、`Default-Translucent`、`NotoSerifJP-Regular SDF Material`
- TerrainData：`New Terrain`、`New Terrain 2`、`Terrain`
- AudioClip：`Social Documentary05`、`Doorbell-Melody01-2`、`CarPass`、`City_Ambi-Street01-1`、`background_room_tone_loop_01`（另有日文命名的 BGM）
- Texture2D：`Splash Screen Unity Logo`、`Ceiling_N`、`frame_iconframe_square_00_frame_WhiteGlow`，以及多张名字含日文游戏标题的 logo 图（控制台编码乱码，未转写）
- TextAsset：`dictionary`（223,572 B）与 TMP 的 `LineBreaking Leading Characters` / `LineBreaking Following Characters` → 全游戏只有这 3 个文本资产；**剧情/界面文本不在 TextAsset 里**（【推测】在 MonoBehaviour 数据或加密包里）
- GameObject：`lamp06`、`Image (10)`、`Detergent_Bag_30 (1)`；MonoScript（类名）：`DecalBase`、`SkinnedMeshLink`、`DynamicMask`、`BasePreset`

### 6.4 是否有读不出 / 疑似加密的条目
- 【已证实】**data.unity3d 内未发现加密**。等距抽样 400 个对象：355 个正常解析；失败的 45 个全是 MonoBehaviour，报错均为「Expected to read N bytes, but only read M bytes」——即没有类型树时解析不了自定义字段，不是加密。全量普查：AnimationClip 357/357、AnimatorController 48/48、Avatar 11/11、Font 7/7、TerrainData 3/3、TextAsset 3/3 全部可读；Texture2D、Mesh、Material、GameObject、ParticleSystem、NavMeshData、Sprite 的抽样也全部可读。
- 【已证实】**疑似加密的是 `StreamingAssets\StandaloneWindows64\-265379604`**（223,101,993 B）：文件头没有任何 Unity 签名（非 UnityFS / UnityRaw / UnityWeb，无 `CAB-`），首尾各 1MB 的熵都是 8.0 bit/byte、256 种字节全部出现、扫不到已知签名串 → 是整体加密（或加密压缩）的二进制；UnityPy 不识别（当成原始字节流，0 个对象）。
- 占比：仅此一个文件，223MB ≈ `data.unity3d + 该文件 + resources.resource` 合计的 **8%**（未计其余 .resource 旁车，真实占比略低）。其余资源（约 92%）明文可读。
- 【推测】文件名是一个负的 32 位整数（形如 C# 字符串 `GetHashCode()` 的返回值），目录名是平台名 → 像是运行时按名字哈希加载的数据包；与 `ScriptingAssemblies.json` 里的 `IKA9nt.Encrypter(.Demo/.Demo2/.Demo3)` 程序集对应（名字暗示资源加密），但**没有找到该程序的说明**，包内内容、是否由它加密均未核实。

### 6.5 能不能改（只查文档，未实测）
- 工具能力：UnityPy 官方 README 写明支持编辑并保存（「modify the objects and save the edited file later」，`f.write(env.file.save())`；对象可用 `.save()` 或 `.set_raw_data()` 修改）——[K0lb3/UnityPy](https://github.com/K0lb3/UnityPy)。UABE / UABEA 等图形工具的保存说明：README 取回 404，未核实。
- 【推测】可行性与风险：
  1. 2.44GB 单一归档，任何修改都要整包重写（解压 → 改 → 重新压缩 → 重算头部），一处出错整个游戏打不开；改前必须整包备份。
  2. 24 个序列化文件共享一个包，对象偏移表要重写；改大对象会牵动同文件内全部偏移。
  3. MonoBehaviour（32,442 个，游戏数值与数据）没有类型树，要先用 IL2CPP 元数据生成类型树（Il2CppDumper / Cpp2IL 一类工具）才能按字段解析；直接改原始字节风险高。
  4. 加密包（223MB）通用工具打不开也写不回。
  5. 游戏逻辑在 `GameAssembly.dll`（IL2CPP 原生代码），改数据文件改不了逻辑。
  6. 游戏自带 readme 明确禁止「抽出 / 再配布 / 二次利用」游戏数据；社区做法一致：**不改游戏文件，用 BepInEx 在运行时打补丁 + 运行时加载自己的 AssetBundle**（Cosplay Loader、Ascension 等都是这样）。
  7. 未找到任何「修改 data.unity3d 后仍可运行」的本作实例或教程。

---

## 仍未回答的问题
1. itch.io 购买页 URL 与是否为官方；FANZA 页面。
2. 游戏是否有官方中文标题。作者对 mod 的态度：已回答（部分）：主帖与 Ascension 帖内无任何 DMCA/反 mod/许可声明，见 §3.4 末段；官方政策声明仍不存在。
3. `StreamingAssets\StandaloneWindows64\-265379604`（223MB，已证实整体加密）包内是什么、由谁加密（`IKA9nt.Encrypter`？无文档）、运行时如何解密加载；data.unity3d 本身已证实未加密、可读（§6）。
4. Cosplay Loader 的 `ModCosplays` 内部格式（AssetBundle？清单？）与 VRChat 服装转换流程。地图 mod 实现方式已回答：见 docs/research/new-scene-feasibility.md 补充 §1–§4（SfmPoC/自研加载器两条路线、StageType 分配与制作红线）。
5. MonoBehaviour（32,442 个）的字段含义：构建无类型树，需用 IL2CPP 元数据生成类型树后才能按字段读写；剧情/界面文本存在哪里（全游戏只有 3 个 TextAsset）。
6. 原游戏是否有可复用的「导入服装/姿势」内部接口（任务动作名暗示有，未验证）。
7. MelonLoader 可行性；Mono 版是否存在（DLsite 仅一个 Windows 包，【推测】无）；用 UnityPy / UABE 实际改写并重打包 data.unity3d 后游戏能否运行（未实测，也不建议实测）；构建为何把数据打成 data.unity3d（构建选项未核实）。
8. F95 各 mod 帖的下载附件与 MEGA 链接内容未取；「SecretMOD Client 2.2.1」是什么。
9. 本作是否允许实况/二创：DLsite 写「動画投稿/配信OK」。mod 侧补充（已回答部分）：Ascension 整合包组成与分发方式见 §3.4 及 docs/research/new-scene-feasibility.md 补充 §6——19 任务+17 插件捆绑 BepInEx/CMv2 2.3.3/Texture Replacer/cosplay loader/uncensor/Manaka Hub，MEGA 整包（mega.nz/folder/isARhSII#Eu08eiosIC8iTfLvuI7NGg），附全源码但**无许可/DMCA 声明**（ascension 帖 post-21425002）；官方对 mod 再分发的边界仍只见 readme 禁止「提取/再分发游戏数据」。

## 需要登录 / 人工处理的链接
- **F95zone**：ego 浏览器里已有登录态（用户 mm-kzl），本次只读未发言；附件/MEGA 下载、部分折叠内容未取。<https://f95zone.to/threads/secret-flasher-manaka-v1-1-3-sheablesoft.256682/>
- **Steam 商店页**：web_fetch 被重定向到登录；已改用 appdetails API 取得事实。<https://store.steampowered.com/app/2784180>
- **NGA 帖子**：只用搜索快照，未打开（可能需登录）。<https://bbs.nga.cn/read.php?tid=46246701>
- **gridinsoft / hybrid-analysis** 的 exe 分析页：403/JS 挑战，仅用搜索快照（二手）。
- **人工确认**：`D:\AppPath\SecretFlasherManaka v1.1.3\SecretMOD-Client-2.2.1.exe`（2026-12-08 09:33 出现的 103MB 第三方程序，来源不明，未运行）与同时间生成的 `ManagerData\`；`secretflashermanaka.com` 自称官方 APK（疑假冒，勿下载）。
- itch.io 购买页未定位（站内搜索无果），需人工确认。
