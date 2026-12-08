# 新地图/场景在 BepInEx 6 IL2CPP 上的承载可行性

- **问题**：为一个没有官方导入功能、所有场景都在 `data.unity3d`（Unity 2022.3.62f2 + IL2CPP，终版 1.1.3）的游戏，添加「新地图/场景」有哪些可行路径？各自的证据、工作量、对 AI 生成的要求是什么？
- **日期**：2026-12-08
- **状态**：部分回答（路径 (a)(b)(d) 有一手证据与同类先例；Izakaya/SfmPoC 的地图包格式、以及「AssetBundle 场景在本游戏上 additive 加载」均未实测，见文末）

调查方法：仓内既有笔记 → 本机游戏文件只读核查（UnityPy 1.25.4，仅读取不导出；临时 venv 已删除）→ Unity 2022.3 / Unity 6 官方文档 → Il2CppInterop 文档与 issue → GitHub 同类 IL2CPP mod 源码 → F95zone Izakaya Map 线程 7 页全量阅读（只读，未下载任何附件）。无法核实的条目一律标「未核实」。

## 0. 仓内既有笔记（路径 + 一句话结论）

| 路径 | 一句话结论 |
| --- | --- |
| docs/research/manaka2-game-and-mod-scene.md | 游戏为 Unity 2022.3.62f2 IL2CPP，`data.unity3d` 内含 level0–level9 十个场景，readme 明令禁止二次利用/再配布/抽取，生态事实标准是 BepInEx 6.0.0-be.793。 |
| docs/research/manaka-mod-station-inventory.md | 旧项目 ManakaFramework.Maps 只通过 map.json 改现有关卡的时间/出生点/传送门/快旅/小地图，不新增场景；7 个 dll 走 BepInEx/plugins。 |
| docs/research/mod-manager-prior-art.md | Illusion 系（KK/Sideloader）用 zipmod/AssetBundle 承载 Maps 类内容，UI 做法「实例化游戏自带 prefab」可借鉴。 |
| docs/research/mod-taxonomy-survey.md | Nexus/Thunderstore 的 Maps 分类只是分发分类法，与承载机制无关。 |
| docs/research/agent-skill-format-and-hosts.md | Agent Skills 格式（SKILL.md + scripts/references/assets），与本票只在「知识库如何交付给 AI」处相关。 |
| GLOSSARY.md | 注入层必须「原版文件一字节不变」；改 `data.unity3d` 不属于注入层；升级包不得含游戏数据；互操作程序集能否再分发待定。 |

## 1. 游戏侧硬事实（本次只读核查）

### 1.1 场景与资源布局（UnityPy 读取 `BuildSettings.scenes`、`ResourceManager.m_Container`）

| 索引 | 场景路径 | 根对象（level 文件） |
| --- | --- | --- |
| 0 | Assets/ExposureUnnoticed2/Scenes/Title.unity | Audio Source / Directional Light / InGameGraphicsOptionApplyer / EventSystem / Main Camera / Canvas… |
| 1 | …/ZZZ-ExternalAsset/MapAsset/JP_Apartment/Scenes/Apartment.unity | **Level / NavMesh Surface / InGameManager / SystemManager** |
| 2 | …/Nimikko_ConvenienceStore/Konbini.unity | Level / BakeEnvironmentDirectionalLight |
| 3 | …/Anime Tokyo/Demo Scenes/StationFront.unity | Level / BgmAreaController ×2 |
| 4 | …/Nimikko_Mall/Mall.unity | Level / ElevatorController / Occlusion / CanselDynamicBoneInertCanselArea |
| 5 | …/MyPark/MyPark.unity | Level |
| 6 | …/Fashion shop - interior and props/Scenes/Fashion_shop.unity | Level |
| 7 | …/Mansion/Mansion.unity | Level / 两个 BakeEnvironmentDirectionalLight / CanselDynamicBoneInertCanselArea / 楼体 ×6 |
| 8 | …/Tokyo_Street/Scenes/Night_Demo 1.unity | Level |
| 9 | Assets/ExposureUnnoticed2/Scenes/SpringboardLoadEmpty.unity | Directional Light / Main Camera / SceneController |

要点：

- 9 个游戏关卡全部是 Asset Store 风格的第三方商城素材包（Nimikko、Anime Tokyo、MyPark、JP Apartment、Fashion shop、Mansion、Tokyo Street），每个关卡 = 一个 `Level` 地图根 + 场景内摆放的管理器（`PortalManager`、`MissionAreaManager`、`NpcRouteAreaManager`、`ReflectionProbeManager`、`ObjectCullerManager`、`TalkNpcManager`、`BgmAreaController`、`ElevatorController`）+ 玩法触发器（`PlayerEnterAreaChecker`、`ColliderTriggerController`、`NpcCullArea`、`ObjectCullCollider`、`RedWallController`、`WallFogController`、`BuyMachineController`、`InSidePlayerChecker`、`NpcStandSmartphoneTokenPublisher`）。脚本命名空间统一为 `ExposureUnnoticed2.*`（Scripts.InGame / Object3D.ScenePlops / Object3D.RoutePoint / Object3D.NPC.Script / Object3D.Sound / Scripts.OtherScene）。
- `resources.assets` 88,285 个对象，但 `ResourceManager.m_Container` 只有 82 条（popups/*、字体材质、unigltf、es3、几个 shader、prefabs/skyboxcapture、systemmanager 等）——**Resources 里没有任何地图/关卡 prefab**，无法用 `Resources.Load` 覆盖法换地图。
- 关卡内有 `NavMesh Surface`（NavMeshSurface 组件，Unity.AI.Navigation 在游戏里，见 1.2），没有 Terrain（关卡全为网格）。
- 渲染管线：`GraphicsSettings.m_CustomRenderPipeline` 为空指针 → **游戏使用内置渲染管线（Built-in RP）**，不是 URP/HDRP；资源里 Shader 71 个（resources.assets）。这决定了模板工程必须用 Built-in RP 的 shader 做材质。

### 1.2 运行时可用 API

- `SecretFlasherManaka_Data/ScriptingAssemblies.json`（原版/改装版 sha256 相同）含 `UnityEngine.AssetBundleModule.dll`、`UnityEngine.ContentLoadModule.dll`、`UnityEngine.CoreModule.dll`、`UnityEngine.StreamingModule.dll`、`UnityEngine.UnityWebRequestAssetBundleModule.dll`、`Unity.AI.Navigation.dll`、`Unity.RenderPipelines.Core.Runtime`、`Unity.Postprocessing.Runtime`、`Unity.TextMeshPro`、`Unity.InputSystem`、`Unity.Timeline`、`Unity.Splines`、`Unity.Burst` 等；**不含 `Unity.Addressables` / `Unity.ResourceManager`** → Addressables 路径确认缺席，只剩原生 AssetBundle API。
- 改装版 `BepInEx/interop`（108 个程序集）含 `UnityEngine.AssetBundleModule.dll`、`UnityEngine.ContentLoadModule.dll`、`UnityEngine.CoreModule.dll`、`Unity.AI.Navigation.dll`、`UnityEngine.UnityWebRequestAssetBundleModule.dll` → 插件层可调用 `AssetBundle.LoadFromFile*Async`、`SceneManager.*`、`NavMeshBuilder`。`LogOutput.log` 首行：BepInEx 6.0.0-be.793（commit dbc82f0…），.NET 6.0.7，Running under Unity 2022.3.62f2。
- `Assembly-CSharp` 里没有 `LoadScene/LoadSceneAsync/AssetBundle` 标识符（旧项目元数据导出，未由本次复核）→ 游戏自己的关卡切换不是通过场景名字符串，而是 `MStageRecord.SceneName` 驱动（见 1.3）。

### 1.3 游戏的「关卡」模型（来自 F95 一线 mod 作者的逆向，源码不可得）

- `StageType` 是编译期枚举白名单；内置已用 0 Apart、6 Convenience、7 FashionShop、10 Residence、11 ShoppingMall、12 StationFront、14 Park、15 Mansion；**未用** 1 TokyoStreet、3 Suburbs、4 Street、5 City、8 BarberShop、9 Laundry、13 Underpass（Izakaya 首帖表格 https://f95zone.to/threads/secret-flasher-manaka-izakaya-map-map-loader-version-1-0-3.320217/post-22024487 ，与旧项目 documentation.html 的 StageType 节一致）。
- 游戏把 `StageType` 当字典键裸索引 `MStage.dict`（`Il2CppSystem.Collections.Generic.Dictionary<StageType, MStageRecord>`），自定义 stage id 不在其中就 `KeyNotFoundException`；`MStageRecord` 有 SceneName、StageNameKey、NpcNum、NpcNumNight、FearLevelPenalty、StageRpBonus100、EnterRankLimit、IsNightSpermDecal 等约 19 个字段（cmv2mapfix 作者报告，https://f95zone.to/threads/secret-flasher-manaka-izakaya-map-map-loader-version-1-0-3.320217/post-22060588 ）。
- 场景切换入口 `StageTransController.TransStage(from, to, onStartFadeIn, waitTimeAfterSceneLoad, onPureBlack)`；自定义加载器用 Harmony 补丁这一方法，在场景加载后把玩家 warp 到地图的 entry 坐标；游戏自己的「事后场景重载」会调用 `TransStage(X, X)`（ch4nge 的 bug 报告，https://f95zone.to/threads/secret-flasher-manaka-izakaya-map-map-loader-version-1-0-3.320217/post-22205625 ）。
- `MFastTravel.dict`（`Dictionary<int, RFastTravel>`）按整数 id 索引、快旅面板遍历 `records` 数组 → 自定义 stage 默认不进快旅面板；`MissionMenuPanelView.CvtStageTypeArray` 是全库唯一的 `StageType[]`，由 UI tab 驱动（同上 post-22060588）。
- 作者 Althoubuway 原话："The game's author set a lot of map properties, and many of them aren't written in the map itself. I have to slowly go through these properties and supplement the missing ones via scripts… I don't actually have the game source code, so all the settings can only be inferred"（https://f95zone.to/threads/secret-flasher-manaka-izakaya-map-map-loader-version-1-0-3.320217/post-22034491 ）→ **新地图不只是美术场景，还要补齐一整套「关卡属性」**。

## 2. Unity / BepInEx 侧的官方规则（一手文档）

| 规则 | 出处 |
| --- | --- |
| AssetBundle 可以装「entire scenes」，按 BuildTarget 平台专用；**AssetBundle 不能含程序集/脚本**；Unity 按「程序集名+命名空间+类名」匹配对象，并用 TypeTree 调整不同版本的字段映射 | Unity 6 Introduction to AssetBundles https://docs.unity.com/en-us/engine/6000.6/manual/assets-and-media/assets-managing-runtime/assetbundles-section/asset-bundles-intro |
| **版本兼容**："Any AssetBundles you create with older versions of Unity are usually compatible with newer versions of Unity… Unity doesn't support forward-compatibility of AssetBundles"（旧版编辑器打的包通常能在新版播放器加载，反之不行）；无 TypeTree 的包（`DisableWriteTypeTree`）在版本不一致时可能加载失败甚至崩溃 | 同上 |
| 限制表：场景和资源不能混在同一个 AssetBundle；不能放 StreamingAssets；名字统一小写；只能在构建它的平台加载 | Unity 6 Organizing assets into AssetBundles https://docs.unity.com/en-us/engine/6000.6/manual/assets-and-media/assets-managing-runtime/assetbundles-section/creating/asset-bundles-preparing |
| TypeTree 默认写入 AssetBundle；关闭后只能在「与构建完全一致的 runtime」加载 | TypeTrees in content builds https://docs.unity3d.com/Manual/assets-typetrees.html |
| 原生加载 API 四种：`AssetBundle.LoadFromMemoryAsync / LoadFromFile / WWW.LoadfromCacheOrDownload / UnityWebRequestAssetBundle`；`LoadFromFile` 最快，未压缩/LZ4 包直接 mmap，LZMA 需先解压；官方建议用 Addressables 而不是自己管 AssetBundle（本游戏无 Addressables） | 2022.3 Using AssetBundles Natively https://docs.unity3d.com/2022.3/Documentation/Manual/AssetBundles-Native.html ；AssetBundle.LoadFromFile https://docs.unity3d.com/2022.3/Documentation/ScriptReference/AssetBundle.LoadFromFile.html |
| 依赖包必须先手动加载，Unity 不自动加载依赖；未单独分包的公共依赖会被复制进每个包 | 2022.3 AssetBundle Dependencies https://docs.unity3d.com/2022.3/Documentation/Manual/AssetBundles-Dependencies.html |
| 独立构建管线各自编 shader：要么随包带 ShaderVariantCollection，要么列入 Always Included Shaders | 2022.3 AssetBundle Troubleshooting https://docs.unity3d.com/2022.3/Documentation/Manual/AssetBundles-Troubleshooting.html |
| `BuildPipeline.BuildAssetBundles`：`BuildAssetBundlesParameters{outputPath, options, bundleDefinitions, target, subtarget}`；`AssetBundleBuild.assetNames` 可收 *.unity；示例注释 "Scripts are not supported in AssetBundles"、"Scenes cannot be mixed with other file types in a bundle" | https://docs.unity3d.com/2022.3/Documentation/ScriptReference/BuildPipeline.BuildAssetBundles.html |
| `BuildAssetBundleOptions`：`ChunkBasedCompression`=LZ4；`DisableWriteTypeTree`；`AssetBundleStripUnityVersion`（包头默认含 Unity 版本） | https://docs.unity3d.com/2022.3/Documentation/ScriptReference/BuildAssetBundleOptions.html |
| `SceneManager.LoadSceneAsync(string sceneName, LoadSceneMode mode = Single)`，sceneName 为「名或路径」，无效名抛异常；`LoadSceneMode.Additive` 让新场景叠在当前场景上 | https://docs.unity3d.com/2022.3/Documentation/ScriptReference/SceneManagement.SceneManager.LoadSceneAsync.html ；https://docs.unity3d.com/2022.3/Documentation/ScriptReference/SceneManagement.LoadSceneMode.html |
| `SceneManager.CreateScene(string sceneName)`：运行时新建空场景（additive 加入层级，path 为空） | https://docs.unity3d.com/2022.3/Documentation/ScriptReference/SceneManagement.SceneManager.CreateScene.html |
| `SceneManager.UnloadSceneAsync`：销毁场景内所有 GameObject；**资产不会卸载**，需 `Resources.UnloadUnusedAssets` | https://docs.unity3d.com/2022.3/Documentation/ScriptReference/SceneManagement.SceneManager.UnloadSceneAsync.html |
| `AssetBundle.isStreamedSceneAssetBundle`：标识「流式场景包」 | https://docs.unity3d.com/2022.3/Documentation/ScriptReference/AssetBundle-isStreamedSceneAssetBundle.html |
| IL2CPP 注入类可用在 AssetBundle 里：在 Unity 工程放一个**同名空壳脚本**（无方法/构造/属性），挂到对象上打包；运行时先 `ClassInjector.RegisterTypeInIl2Cpp<T>()` 再加载包；**限制：组件字段反序列化不支持** | Il2CppInterop Documentation/Injected-Components-In-Asset-Bundles.md https://github.com/BepInEx/Il2CppInterop/blob/master/Documentation/Injected-Components-In-Asset-Bundles.md ；Class-Injection.md https://github.com/BepInEx/Il2CppInterop/blob/master/Documentation/Class-Injection.md |
| 不要在插件 `Load()` 里加载 AssetBundle：BepInEx 6 be.697 下 `AssetBundle.LoadFromMemory` 抛 ` ArgumentNullException (Parameter 'meth')`（Il2CppObjectBase.InitializerStore），维护者称已修、需较新 Interop | https://github.com/BepInEx/Il2CppInterop/issues/140 |
| Unity 2022.3.62f2 编辑器可获取：2025-10-03 发布，Windows x64 安装器 https://download.unity3d.com/download_unity/7670c08855a9/Windows64EditorInstaller/UnitySetup64-2022.3.62f2.exe（3.70 GB 下载 / 6.47 GB 安装后） | https://services.api.unity.com/unity/editor/release/v1/releases?version=2022.3.62f2 |
| BepInEx 6 IL2CPP 没有官方插件教程：docs.bepinex.dev 是 v5.4.21（installation 页写 IL2CPP 不支持），v6.0.0-pre.1 文档标 WIP，`plugin_tutorial/il2cpp_plugin.html` 404 | https://docs.bepinex.dev/ ；http://docs.bepinex.dev/v6.0.0-pre.1/ |

## 3. 路径逐条分析

### (a) AssetBundle 场景包 + BepInEx 插件 additive 加载

**机制**：Unity 2022.3.62f2 工程里搭场景 → `BuildPipeline.BuildAssetBundles`（`target=StandaloneWindows64`，场景单独成包，`ChunkBasedCompression`）→ 插件在首个场景加载后 `AssetBundle.LoadFromFileAsync`（或先 `LoadAllAssets` 的依赖包）→ `SceneManager.LoadSceneAsync(场景路径, LoadSceneMode.Additive)` → 自己把玩家/相机/管理器搬进去，退出时 `UnloadSceneAsync` + `bundle.Unload(true)`。

**一手证据**

- 官方：AssetBundle 可装整场景、不可含脚本、版本不向前兼容、场景须单独成包（见 §2）。
- 同类先例（BepInEx 6 IL2CPP，源码可读）：**Sprocket Battle Editor / Map Framework**（https://github.com/Hans21223/Sprocket-Battle-Editor ，README 明示 "BepInEx 6 IL2CPP mod"）。README 要求 "Use a Windows scene bundle built for Unity 6000.3.21f1"（与该游戏一致的编辑器版本）、"Custom environment bundles cannot contain scripts or replace native game controllers"；源码 `SprocketMaps/CustomMapBridge.cs` 用 `SceneManager.LoadSceneAsync(Definition.ScenePath, LoadSceneMode.Additive)` 加载，逐根对象检查「含脚本的地图直接拒绝」、禁用包内 Camera/AudioListener、`MoveGameObjectToScene` 归并、克隆材质/套用游戏光照、`NavMeshBuilder.CollectSources + UpdateNavMeshDataAsync` 在运行时重建导航，`UnloadSceneAsync` 卸载；注释 "Unity cannot cancel an additive scene load"。（Sprocket 的游戏版本/Unity 版本与本游戏不同，但同为 BepInEx 6 IL2CPP + AssetBundle 场景。）
- FM26 的 https://github.com/huwie3d/SceneLoader （BepInEx.Unity.IL2CPP）：用反射 `Type.GetType("UnityEngine.AssetBundle, UnityEngine.AssetBundleModule")` 调 `LoadFromFileAsync`——印证 IL2CPP 下 AssetBundle 在 forwarded assembly 里、强类型 interop 可直接 `AssetBundle.LoadFromFile`（本游戏 interop 目录已有 `UnityEngine.AssetBundleModule.dll`）。
- 本游戏：Izakaya Map 线程已有多张第三方地图（Izakaya、Office、University Campus、Metro/Onsen 在研）运行在 1.1.3 + BepInEx 6 IL2CPP 上，入口/快旅/任务都能接（见 (b)）。**但线程内没有任何帖子说明包是 AssetBundle 场景还是 prefab 实例化**（未核实；包在 MEGA，未下载）。

**工具链**

- Unity Editor **2022.3.62f2**（有官方归档安装器，见 §2）；模板工程必须是 Built-in RP（§1.1），并复现游戏的包集合中与场景有关的项（Unity.AI.Navigation、TextMeshPro、PostProcessing、InputSystem、Timeline、Splines 等），shader 用游戏里已有的 71 个（不能重新分发）或自带可再分发的 shader + ShaderVariantCollection。
- 构建脚本：`BuildAssetBundlesParameters` 场景单独成包、`StandaloneWindows64`、LZ4、**保留 TypeTree**（不要 `DisableWriteTypeTree`，否则版本必须严格一致）。
- 插件：BepInEx 6.0.0-be.793（与改装版一致）+ Il2CppInterop 强类型引用；Harmony 补丁 `StageTransController.TransStage` 等钩点（旧项目 ManakaFramework.Maps 的 12 个钩点可直接复用，见 docs/research/manaka-mod-station-inventory.md）。

**是否触及「不可再分发游戏数据」边界**

- 不触及——前提是包内只放自制/可再分发的模型、贴图、材质、NavMesh 数据、光照贴图；**不得**把从 `data.unity3d` 抽出的网格/贴图/材质打进包里（GLOSSARY：知识库只含知识）。F95 Office Map 作者 "Some models come from the game itself"（https://f95zone.to/threads/secret-flasher-manaka-izakaya-map-map-loader-version-1-0-3.320217/post-22126385 ）正是本项目要禁止的做法。
- 灰色地带：若包里要引用**游戏自己的脚本组件**（如 `PortalManager`、`NpcRouteAreaController`）以便新地图有传送门/NPC 路线，模板工程就得有「同名空壳程序集」`Assembly-CSharp`（命名空间/类名/字段名与游戏一致，无方法体）。Unity 按「程序集名+命名空间+类名」匹配，TypeTree 按字段名对齐。这些空壳只含类名与字段签名——属于「知识」而非「游戏数据」，但与 GLOSSARY 中「互操作程序集能否再分发待定」是同一类问题，**待拍板**。
- 新增玩法脚本：只能走 Il2CppInterop `ClassInjector.RegisterTypeInIl2Cpp`（空壳脚本进包，字段反序列化不支持，数据须由插件代码写入）。

**工作量（估计）**：模板工程 + 构建脚本 2–4 人日；加载器（bundle 加载、additive 场景、玩家/相机/管理器搬运、StageType/MStageRecord 补齐、传送门、退出卸载、存档兼容）5–10 人日；首张样板地图 3–7 人日（Izakaya 作者："most of the time I spent on this project went into building and decorating the map"，post-22044186）。

**AI 生成难度**：中等。需要知识库：① 2022.3.62f2 Built-in RP 模板工程（空壳 Assembly-CSharp + 地图根 prefab 约定 + 导出脚本）；② 关卡属性清单（MStageRecord 19 字段、PortalManager/NpcRouteArea/MissionArea 等组件的字段名与摆放约定，如 waypoint 离 NavMesh 面 0.1、每条路线 ≥4 个首尾相接，post-22128044 / post-22130532）；③ 构建参数与校验脚本（平台、版本、无脚本、无游戏资产哈希）。AI 能可靠产出「布局 + 组件配置 + 插件代码」，3D 美术资源本身（"even slightly polished 3D modeling assets cost a lot"）不是 AI 文本生成的强项，需要素材库/程序化几何。

### (b) 复用/改造现有关卡（不新增场景）

**机制 b1：map.json 改参**（旧项目 ManakaFramework.Maps）：只改现有 StageType 的昼夜、出生点、传送门开关、规则数值、小地图图——不新增场景，只是「同一地图的新玩法」。证据：样例 `BepInEx/plugins/manaka.rooftop-run/map.json`（schemaVersion 1；stage ShoppingMall、time night、spawn/rotation、rules、portal.enabled、fastTravel、minimap png）；12/12 钩点与日志 "StageChanged None → Apart（宿主报 Night）"（docs/research/manaka-mod-station-inventory.md）。工作量最低（1–2 人日/张），AI 可直接从模板生成 JSON；不触碰游戏数据（只带 png）。

**机制 b2：在现有场景里叠加/改造几何**——用 AssetBundle 装 **prefab/网格**（不是场景），插件在 `StageController.Start` 后按 StageType 实例化到现有 `Level` 下（加楼层、封路、改门、加房间）。先例：Monke Map Loader（https://github.com/HuskyGT/MonkeMapLoader ，README："Custom maps are loaded in different location from the original map, so it stays intact"；地图用预置 Unity 工程 https://github.com/legoandmars/GorillaTagMapProject 自动导出，ProjectVersion.txt 为 2019.3.15f1——说明模板工程版本必须匹配游戏；Gorilla Tag 是否 IL2CPP：未核实）。工作量 2–5 人日；AI 难度低–中（prefab 摆放数据可用 JSON 描述）。限制：Izakaya 作者指出游戏的大量地图属性「不在地图本身」里，叠加几何不改关卡模型，所以任务/快旅/NPC 路线仍受原关卡约束；Office Map 作者 copying 售货机后 "its model kept drawing at its original position in the park"（post-22128547）说明合并网格类的对象不能简单复制。

**机制 b3：借用未用 StageType 承载「换皮关」**——Izakaya 作者 "I chose to set my map's stage to Tokyo_street to reduce development difficulty—so the loader doesn't support an unlimited number of maps"（post-22034491）；SFM Map Slots 1.2.1 "reassigns on the fly the new map slots… tested with 7 new barebone maps loaded on top of Izakaya"（post-22242315）；University Campus 因与地铁冲突把 stage 改为 16（post-22370659）。这其实是 (a)/(b2) 的「关卡身份」层：**StageType 必须是游戏枚举里存在但未用的值**（7 个）或靠 Map Slots 动态分配，并由 cmv2mapfix 式补丁向 `MStage.dict` 注入记录（以 `MStage.Get(StageType.None)` 为模板，post-22060588）。工作量 2–3 人日；AI 难度中（需要枚举表 + 字段模板）。

### (c) 运行时替换现有场景资源

**机制**：不新增场景名，而是 Harmony 钩住场景加载（`StageController.Start` / `StageTransController.TransStage` / `MStage.CheckInitialize`），在原关卡加载后把 `Level` 根禁用或删除、换成包里的 prefab/场景，或只换材质/光照贴图（游戏自带 `Corevale_SwapLightmap.SwapLightmapData(bool,bool)`、`MStageRecord.SceneName` 可写 → 旧项目笔记称之为「场景重映射」并标为高风险）。

**证据**：游戏内部本就有昼夜换光照贴图的机制（docs/research/manaka-mod-station-inventory.md 的 ManakaFramework 钩点 + 旧项目 map-scene-mod-feasibility 笔记）；Sprocket Map Framework 的做法是保留宿主场景、把包里的场景内容`MoveGameObjectToScene`进宿主并克隆材质/套用游戏光照（https://github.com/Hans21223/Sprocket-Battle-Editor ）。**同名场景冲突规则（包里场景与内置场景同名时 `LoadSceneAsync` 加载哪个）：未核实**，应避免同名。

**边界**：替换所用的资源必须自制；若用「抽取游戏贴图再改」即违规。**工作量**：3–6 人日；**AI 难度**：中–高（要精确知道每个关卡的根对象、管理器依赖和重载流程 `TransStage(X,X)`，否则重载后玩家回到 0,0,0——post-22205625）。

### (d) 其他

- **运行时 `SceneManager.CreateScene` + 程序化搭建**：官方 API 存在（§2），插件用代码/JSON 生成几何与组件，不需要 Unity 编辑器，完全不含游戏数据。代价：无法用美术管线，光照贴图/烘焙质量差；适合「程序化/随机地图」。工作量 3–6 人日做生成器；AI 难度中（纯代码，知识库只需组件字段）。
- **重打包 `data.unity3d`（UABE/UnityPy/AssetRipper 把新场景塞进 level 文件）**：技术上是「官方场景同构」的最终形态，但直接修改原版文件、且必须随包分发游戏数据 → **违反 GLOSSARY 注入层定义，排除**。
- **Addressables**：游戏未装 Addressables/ResourceManager 程序集（§1.2）→ 不可用。
- **SfmPoC / SFM_StagePacker 等社区加载器**：已成为事实上的「地图包格式」（`BepInEx/plugins/SfmPoC/Maps/<folder>` + DLL；CMv2 脚本用 `GetMapStage("izakaya")` 取得 stage）。格式细节未核实（包未下载、无源码链接）。本项目若自建加载器，需考虑与它们的 StageType 冲突（SFM Map Slots 就是为解决这个而生）。

## 4. 对比表

| 路径 | 新场景？ | 一手证据强度 | 工具链 | 碰游戏数据？ | 工作量（估） | AI 难度 |
| --- | --- | --- | --- | --- | --- | --- |
| (a) AssetBundle 场景 additive | 是 | Unity 官方 + Sprocket（IL2CPP）源码 + 本游戏社区已有多图（格式未核实） | Unity 2022.3.62f2、StandaloneWindows64、LZ4、保留 TypeTree、BepInEx 6 be.793 | 否（包内只用自制/可再分发资源；空壳脚本是灰区） | 10–20 人日 | 中 |
| (b1) map.json 改参 | 否（同图新玩法） | 旧项目 ManakaFramework.Maps 已跑通 | 无需 Unity | 否 | 1–2 人日/张 | 低 |
| (b2) 现有场景叠加 prefab | 否（改造） | Monke Map Loader 先例（IL2CPP 未核实） | Unity 2022.3.62f2 | 否 | 2–5 人日 | 低–中 |
| (b3) 未用 StageType 承载 | 身份层 | F95 三位作者帖 | 同 (a) | 否 | 2–3 人日 | 中 |
| (c) 运行时替换原关卡资源 | 换皮 | 游戏自带 SwapLightmap + Sprocket 做法 | Unity 2022.3.62f2 | 否（替换资源须自制） | 3–6 人日 | 中–高 |
| (d) CreateScene 程序化 | 是 | Unity 官方 API | 无需 Unity | 否 | 3–6 人日 | 中 |
| 重打包 data.unity3d | 是 | — | — | **是** | — | 排除 |

## 5. 推荐路径 + 待验证点

**推荐**：以 **(a) AssetBundle 场景包 + 自研 BepInEx 6 IL2CPP 加载器 additive 加载**为主干，叠加 **(b3) 的关卡身份层**（未用 StageType + `MStage.dict` 补齐 + 传送门/快旅接入），用 **(b1) map.json** 做「现有关卡改参」的轻量档，(b2)/(c) 作为同一加载器的小功能（叠加 prefab、换皮）。理由：① 是唯一既能「新场景」又不改原版文件的 Unity 官方路径（Addressables 缺席）；② BepInEx 6 IL2CPP 上已有可读源码的同类实现（Sprocket）与本游戏社区的多张运行中地图；③ 本游戏 interop 已含 AssetBundle/SceneManager/NavMesh 类型；④ 编辑器 2022.3.62f2 可从官方归档获得，版本可严格匹配。

**待验证点**（按风险排序）

1. 本游戏上 `AssetBundle.LoadFromFileAsync` → `LoadSceneAsync(path, Additive)` 实测（含不在 `Load()` 里加载，推迟到首个场景后；参考 Il2CppInterop issue #140）。
2. 包内引用游戏脚本组件的可行性：模板工程放同名空壳 `Assembly-CSharp`（命名空间 `ExposureUnnoticed2.*`）后，TypeTree 按字段名对齐是否正确；空壳程序集的再分界定性。
3. StageType 分配策略：固定用 1 TokyoStreet（Izakaya 已占）还是接 SFM Map Slots 的动态分配；`MStageRecord` 19 字段的完整清单与取值模板。
4. 场景重载流程：游戏 `TransStage(X,X)` / 事后重载后自定义地图的玩家位置、管理器（InGameManager/SystemManager 在 Apartment 场景里，应为 DontDestroyOnLoad）是否仍在。
5. shader：Built-in RP 下新地图材质的 shader 来源（游戏 71 个不可再分发 → 用可再分发 shader + ShaderVariantCollection）。
6. SfmPoC 地图包格式（是否 AssetBundle 场景）、以及其文档（"written by AI"）能否作为本项目的知识库蓝本。
7. 快旅面板（`MFastTravel.dict` / `records`）与任务菜单（`CvtStageTypeArray`）对自定义 stage 的支持方式。

## 补充（2026-12-08 登录态实读）

以下来自登录态浏览器抓取的 F95 帖子正文 Markdown（存于 D:\AppPath\sfm2-downloads\pages\，只读）。每条带帖子 URL + 楼层 id。

### §1 SfmPoC 地图包的分发结构与依赖（格式仍未知，但机制轮廓已证实）

- Izakaya Map（Althoubuway，2026-10-25，v1.0.3）安装方式：「Install BepInEx」，再把「DLL file and SfmPoC folders」放进 `BepInEx/plugins`（https://f95zone.to/threads/secret-flasher-manaka-izakaya-map-map-loader-version-1-0-3.320217/post-22024487 ）。
- Confident 的 Sakurabashi Metro（2026-11-25）落在 `BepInEx/plugins/SfmPoC/Maps/sakurabashi_metro/`，首帖要求 v1.1.3 + BepInEx 6 IL2CPP + SfmPoC（包内自带 SfmPoC 所需文件但不含 SfmPoC 本体）+ SFM_custom_mission_v2（https://f95zone.to/threads/secret-flasher-manaka-confidents-map-bundle.324955/post-22366226 ）。
- **结论**：SfmPoC 生态的地图包 = `plugins/SfmPoC/Maps/<folder>` 数据 + DLL 的文件夹分发机制已由两帖独立证实；但包内是「AssetBundle 场景」还是「prefab 实例化」**两帖正文均未说明**——原「仍未回答」第 1 条的格式部分仍无答案，只有 MEGA 包内实际文件才能定论。SfmPoC 无源码链接、无许可声明（仍无答案）。
- 12-06 起 Sakurabashi 已把 DLL/音频收进 sakurabashimetro 文件夹、不再散落 plugins 根（post-22504777，应用户 useruser9527 post-22468557 要求）——说明社区也在向「每图一个文件夹」收敛，与本管理器的目录化部署方向一致。

### §2 StageType 分配现状与冲突治理

- 实际占用：Izakaya→TokyoStreet(1)；Office Map→City(5)（作者 ev3ning，post-22126385）；Confident 在研：Metro 用 13、Onsen 用 3、Beach 未分配（post-22184671）。与 §1.3 的「未用值」表吻合。
- 同 StageType 的代价：mission ID = StageType 值×10000 + 地图任务数组序号，同 StageType 会让任务记录与存档互相污染/损坏（post-22209020 / post-22209449）。
- 治理方案：**SFM Map Slots 1.2.1** 动态重分配新地图槽位，实测 7 张 barebone 地图并发加载，上限约 21 万；CMv2 脚本必须用 `GetMapStage("izakaya")` 查询实际槽位而不是写死枚举；1.3.0 起保留成就 id（HallumiFriend post-22232300 、post-22251495）。这回答了原推荐路径里「StageType 分配策略」的问题：**应接 Map Slots 的动态分配，不要固定占用某个未用值**。
- 配套补丁 cmv2mapfix v1.1.0（BepInEx 6 IL2CPP + HarmonyX，软依赖 CMv2）：`MStage.dict` 缺键会 `KeyNotFoundException`，它以 `MStage.Get(StageType.None)` 为模板 CreateInstance 新 `MStageRecord`（EnterRankLimit=0、SceneName=当前场景、其余约 18 字段照抄），五层守卫（post-22060588）。

### §3 作者如何制作新地图（红线判断的实证）

- Office Map（ev3ning，post-22126385）：「Some models come from the game itself, and some are free models from the Unity Asset Store」——**直接复用游戏模型**，正是本项目 GLOSSARY 红线要禁止的做法；同一作者提到用 Claude 辅助开发。
- Subway Station（liridia，2026-11-15，https://f95zone.to/threads/subway-station-a-new-custom-map-for-secret-flasher-manaka.323210/post-22248507 ）：车站/列车来自 Sketchfab「FREE // Subway Station & R46 Subway」by Xlay3D，**CC BY 4.0**（许可合规正面例）；长椅/售货机/边界点自述「rebuilt from the original game's models and textures; they belong to the game's developer」——灰色地带且作者自己声明了。要求 BepInEx 6 IL2CPP be.733；155MB。
- Sakurabashi Metro（Confident_Reserve，post-22316705）：「There is almost no free assets in my maps...lots of stuff is generated with ai」——大量 AI 生成 + 自制，几乎不引第三方素材；漫画封面目录提醒「don't redistribute other artists' artwork without permission」。
- Izakaya 作者自认无游戏源码、属性靠推断，开发用 AI 加速（post-22034491 / post-22044186）。未见任何作者描述用 AssetRipper 抽取 data.unity3d 打包（Imp Sana 合集帖讨论串出现 AssetRipper，语境是 BepInEx 安装/资源提取排错，与地图制作无关，未深究）。

### §4 第二条路径实证：自研加载器（不依赖 SfmPoC）

- Subway Station 用**自研插件 SFM_CustomStage**（`BepInEx/plugins/SFM_CustomStage`），配置在 `stages/Subway/stage.json`（带注释，可调 NPC 数、座位、传送门位置）——证明「自研 BepInEx 加载器 + 数据文件夹」路线已在社区跑通，且**不依赖 SfmPoC/Map Loader**（post-22248507）。这直接支持本笔记 §5 的推荐路径 (a)+(b3)。
- 已知兼容性事实（管理器需做冲突检测的输入）：SFM_CustomStage 与 SfmPoC 同装时快旅行为异常（useruser9527 post-22301529/post-22317518；Omega_17 post-22317319）；Sakurabashi 与 Ascension 整合包同装时 hunter/fanschat 模块消失（post-22464187）；Sakurabashi 的 MetroRuntimeRepair183.dll 与旧版 Texture_Replacer 冲突，换修复版 DLL 解决（Verdda post-22485674，修复版在 texture-edits 帖 page-5#post-20391867）。

### §5 NavMesh 随包的旁证

- Izakaya 作者教学「waypoint 离蓝色 NavMesh 面上方 0.1、每条路线 ≥4 点首尾成环」（post-22128044 / post-22130532）——作者能在自己打的包里看到「蓝色 NavMesh 面」，佐证 §仍未回答第 6 条的推断：烘焙 NavMesh 随作者包分发，而非运行时重建（Sprocket 式运行时重建在本文献中无人使用）。

### §6 社区附件清单与作用（原「需要登录」清单的注解）

- `SfmPoC.dll`：SfmPoC 加载器本体，多图共用的地图加载插件；1.0.3 修复缩略图同名 bug、可只换 DLL（post-22152625）。
- `SFM Map Slots`（1.2.1/1.3.0）：StageType 槽位动态分配器，解决多图 StageType 冲突与 mission id 互串（§2）。
- `cmv2mapfix`：给 `MStage.dict` 注入自定义 stage 记录的补丁（§2）。
- 附带证据：Ascension 整合包（v1.5.3）把 BepInEx、CMv2 2.3.3、Texture Replacer、cosplay loader、uncensor、Manaka Hub 等 17 插件捆绑为一个 MEGA 整包分发（https://f95zone.to/threads/secret-flasher-manaka-ascension-mod-most-comprehensive-custom-mod-collection-so-far.312261/post-21425002 ）——「整合包 bundling」是本社区另一条成熟分发模式。

## 补充（2026-12-08 包实读）

以下来自对本地解包的实际读盘（SfmPoC_v1.0.2 / office_final / campus / SubwayStation_1.0.1），方法与全部字段表见 docs/research/map-loader-packages.md。旧「待验证点」逐条回应：

- **待验证点 1（additive 零补丁可用）**：仍未实测（本研究不运行 exe）；但 SfmPoC v1.0.2 与 SFM_CustomStage v1.0.1 两个在市加载器都在玩家环境用「AssetBundle.LoadFromFile + 场景加载」跑通（DLL 字符串均含 AssetBundleModule/LoadFromFile/SceneManager/LoadScene），可视为强先例，风险下调。
- **待验证点 2（包内引用游戏脚本）**：**已证实**。izakaya scene.bundle 含 32 个游戏 MonoScript 引用（StageController、MissionAreaManager、PortalController、ChairSitController、Unity.AI.Navigation.NavMeshSurface 等，ExposureUnnoticed2.*）；任务 bundle 以 MonoBehaviour 数据 + 按名匹配实现。SfmPoC.dll 字符串含 RegisterTypeInIl2Cpp。
- **待验证点 3（StageType 分配 / MStageRecord）**：**已答**。SfmPoC：stageType 须全库唯一、重复即禁用（带 mission.bundle 者优先）；接受枚举名或数字串（campus 用 "16"）；MStageRecord 镜像为 map.json 的约 25 个字段（npcNum/fearLevelPenalty/stageRpBonus100/…），字段表见新笔记 §3.1。SFM_CustomStage：数字 id 19 + templateStage="Residence" 复制原版记录再覆盖。Map Slots 动态分配仍见补充（登录态实读）§2。
- **待验证点 6（SfmPoC 地图包格式）**：**已答**：包格式 = 目录 map.json + scene_text.json + UnityFS 2022.3.62f2(LZ4HC) scene.bundle + 可选 mission.bundle/thumb.png；场景与任务分两个 bundle。其文档（MAP_DEV_GUIDE 1584 行）质量高、可作知识库蓝本；但 SfmPoC.dll 本身无源码、无 license 字符串（仍无答案）。
- **待验证点 7（快旅/任务菜单支持）**：部分佐证：SfmPoC.dll 补丁 MissionMenuPanelView/DroneMissionPanelView/RandomMissionManager 并有 MissionBundleMapId/_missionStageTypes；SFM_CustomStage 补丁 CvtStageTypeArray 且 stage.json 有 fastTravel/fastTravelImage 字段。MFastTravel.dict 内部仍未用 interop 复核。
- **许可（旧补充 §1/§3 的悬置项）**：**部分已答**。SFM_CustomStage 把素材许可放在包内 CREDITS.txt（Sketchfab CC BY 4.0 + 自述游戏模型重建件归属游戏开发者），README.txt 带兼容性声明；两个加载器 DLL 内均无 license 文本，SfmPoC 无源码链接——加载器可再分发性仍无答案。
- **光照/NavMesh 随包（旧补充 §5 的推断）**：**已细化**：izakaya 与 subway 的 scene.bundle 各含 1 个 NavMeshData（随包证实）；但两者 LightmapSettings 均为 None、包内无 lightmap 纹理——两图用实时光 + LightProbes，不依赖烘焙 lightmap。

## 仍未回答的问题

- 已答：见补充（2026-12-08 包实读）——包内确认是 AssetBundle 整场景（非 prefab），map.json/scene.bundle 格式与加载器画像见 docs/research/map-loader-packages.md；SfmPoC.dll 无源码/许可一项仍无答案。
- 「AssetBundle 场景 additive 加载」在 SecretFlasherManaka 1.1.3 + BepInEx 6.0.0-be.793 上是否零补丁可用：仍未实测；已答（间接）：见补充——两个在市加载器同路径跑通，强先例。
- 同名场景冲突规则：仍无答案；已观察（见补充）：现有包全部避开内置场景名（PoCScene/OfficeMap/SFM_Subway），作者靠命名约定规避。
- MStageRecord 全部字段名/类型：已答：见补充——map.json 字段表即其镜像（docs/research/map-loader-packages.md §3.1）；RouteBuilder/ItemRandomPositionManager 接口仍未用 interop 复核。
- 2022.3 手册中 AssetBundle 版本兼容性的原文页（2022.3 的 `AssetBundles-Compatibility.html` / `AssetBundleFAQ.html` 均 404），本次引用的是 Unity 6 当前版手册的同一规则。
- 光照贴图/NavMesh 是否随包：已答：见补充——NavMeshData 确认随包（izakaya/subway 各 1）；lightmap 未使用（LightmapSettings=None，实时光+LightProbes）；本游戏上的实际加载仍未实测。

## 需要登录或人工处理的链接

- https://mega.nz/file/6y5wDR7K#a32BsXsDE2Qn1YSaw_yeK-xTifIeEHGyPsw4Yda9WIs （Izakaya Map & Map Loader v1.0.2 完整包，首帖说 1.0.3 只需替换 DLL；人工下载后才能核实地图包格式与文档）
- https://mega.nz/file/A0N0zJDb#9j95uFPGc51QN-s6entV3CvWKa_Qxws4cbZY_nZtk0E （Office Map final）
- https://mega.nz/file/lxkk1ACQ#HIkRGajH9ixJSFP_a2-08VGpu_NdZzVW1lIK2QmnEdo （University Campus v1.0）
- F95zone 附件区（SfmPoC.dll、SFM Map Slots、cmv2mapfix 等）需要登录态才能看到下载项；本次只读正文，未点任何附件。
- Unity 2022.3.62f2 编辑器安装器需人工安装并登录 Unity Hub 许可（3.70 GB），用于建模板工程与打样包。
