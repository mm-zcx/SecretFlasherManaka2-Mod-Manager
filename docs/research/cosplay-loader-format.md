# 研究：服装内容包格式（Cosplay Loader 的 ModCosplays / ModMaterials）

- **问题**：Cosplay Loader 2.2.1 的服装包内部格式与制作流程——AssetBundle 规格、部件命名（24 个部件）、物理骨、清单文件、放置路径、与服装店/存档的集成方式？
- **日期**：2026-12-08
- **状态**：回答（含一处重要修正：**不是 AssetBundle**，此前推测被证伪；另有一个子问题证据缺口，见文末）

## 检索边界

- 来源：F95 帖 [Cosplay Loader Mod 2.2.1](https://f95zone.to/threads/secret-flasher-manaka-cosplay-loader-mod-2-2-1.273479/)（作者 TetoraFetora；读 OP 全文 + 展开 5 个 spoiler + 前 6 楼 + 物理相关楼）；作者的一手制作指南 [Converting Selestia VRChat Outfits（Google Doc，updated for 2.0.0, 2025-10-16）](https://docs.google.com/document/d/12g6YVT94Evvb9YM_5rF1Z4ZyPf8XAUGzotfhfKb-mCw/edit?tab=t.0)（约 18.7KB 纯文本全文已读）；GitHub 检索（API 搜索 manaka / cosplay / SFMCosplayLoader，均 0 结果）；本机游戏安装目录只读检查。
- 时间范围：2025-10（mod 1.0.0 发布）至 2026-12-08。
- 排除：Mega 网盘示例服装包（按任务要求**未下载、未检查任何服装资产**）；Google Doc 内嵌截图（CosplayType 枚举清单为图片，文字未提取——见证据缺口）。
- 本机核实：已改装副本 `D:\AppPath\SecretFlasherManaka v1.1.3\BepInEx\plugins\` **未安装** Cosplay Loader（全目录递归搜索无任何 cosplay 相关文件；票面所引的 `SFM CosplayLoaderMod.dll` 本机不存在）；原版副本同样没有。DLL 的 API 面无法只读分析，本笔记全部依据 F95 帖与作者文档两个一手来源。

## 1. 核心结论：包格式不是 AssetBundle，而是「GLB 网格 + PNG 贴图 + descriptor.json」运行时加载

【已证实，一手：作者 Google Doc + F95 OP】Cosplay Loader **不使用 Unity AssetBundle**。服装包就是普通文件夹，插件运行时解析 GLB（glTF binary）网格、PNG 贴图和 JSON 清单，动态创建 SkinnedMeshRenderer 注入游戏。制作流程**完全不需要 Unity 编辑器**：

```
BepInEx\plugins\
├── SFMCosplayLoaderMod.dll
├── ModMaterials\                  ← 材质包
│   ├── halloween_hat_material\
│   │   ├── descriptor.json        ← 材质清单
│   │   └── halloween_hat_tex.png  ← 贴图与清单同目录
│   └── halloween_top_material\ ...
└── ModCosplays\                   ← 服装部件包
    ├── halloween_hat\
    │   ├── descriptor.json        ← 部件清单
    │   └── mesh.glb               ← Blender 导出的单部件网格
    └── halloween_top\ ...
```

来源：[Google Doc 步骤 9–13](https://docs.google.com/document/d/12g6YVT94Evvb9YM_5rF1Z4ZyPf8XAUGzotfhfKb-mCw/edit?tab=t.0)。docs/research/manaka2-game-and-mod-scene.md §4 的旧推测「【推测】Unity AssetBundle + 清单」**前半被证伪**：有清单，但资产是 GLB+PNG 而非 AssetBundle。

### 材质 descriptor.json（ModMaterials/<名>/descriptor.json）

【已证实，清单原文】关键字段：

- `name`：材质名，如 `"Halloween.Hat.Mat"`——被部件经 `materialRef` 引用。
- `shader`：如 `"UnityChanToonShader/Toon_ShadingGradeMap"`（UTS2 卡通着色器，`_utsVersion`: 2.09）。
- `textures`：字典，至少 `_MainTex`（贴图文件名，不含路径）；支持 `_BumpMap`/`_NormalMap`/`_MatCap_Sampler`/`_1st_ShadeMap`/`_2nd_ShadeMap`/`_Emissive_Tex`/`_OutlineTex` 等。
- `colors`：`_BaseColor`、`_Color`、`_1st_ShadeColor`、`_2nd_ShadeColor`、`_HighColor`、`_RimLightColor` 等 RGBA 数组。
- `floats`：完整 UTS2 参数面（`_BaseColor_Step`、`_RimLight`、`_CullMode`、`_BumpScale`、`_Smoothness` 等）。
- `keywords`（如 `["_EMISSIVE_SIMPLE"]`）、`doubleSided`（bool）、`transparent`（bool）。

### 部件 descriptor.json（ModCosplays/<名>/descriptor.json）

必需字段（【已证实，清单原文】）：

- `modelName`（string）：唯一 ID，成为网格/资产名与 bank 查找键。
- `displayName`（string）：商店 UI 显示名（作者注：用作 `RCosplayParts.NameKey` 本地化键）。
- `categoryType`（string，枚举名大小写不敏感，或数字）：映射游戏 `CosplayType` 枚举，决定注入哪个服装店分类；**目前不能新建分类**（计划功能）。
- `glb`（string）：GLB 相对本 JSON 的路径，通常 `"mesh.glb"`。
- `materialRef`（string）：ModMaterials 里已加载的共享材质名；设置后 SMR 用该共享材质。

可选字段直接对接游戏原生字段（作者列了完整枚举与默认值）：

- `shrinkTypes`：`ShrinkType[]` 枚举（Shoulder…Toe 共 19 项），控制身体收缩防穿模。
- 商店字段：`price`、`releaseRank`（PC 商店解锁 rank）、`dokidokiBonus`、`strangeBonus`（默认 1 = 1% 检测风险加成，作者注明是笔误待修）、`rpBonus`。
- 行为开关：`isHat`、`isStocking`（大腿挤压 blendshape）、`isCorset`、`isFlattenTit`、`isHideHair`、`isHideInmou`（阴毛）、`isHideFuta`、`isEyeMaskEffect`、`hideCensorPussy`/`hideCensorAnal`（默认 true）、`offHipDynamicBone`、`heelSize`/`isNotHeelToe`/`heelToeShapeScale`（鞋跟）。
- 枚举映射：`discomfortDirect`（Forward/Back/Left/Right 位标志）、`equipMotionType`（Common/AnalPlug/Vibrator/Handcuff/EyeMask/Pants/Bra/NoMotion）、`costumeCategory`（Default/Shoes/Bra——Bra 抑制胸部物理）、`effectType`（None/Heel/Sneaker）、`hiddenPartsType`（NPC 可见性位标志）。
- 占位未实现：`isShowCustomizeButton`、`canChangeColor`、`changeMaterialNum(Text)`、`changeBoolOption1/2(Text)`、`discomfort`、`minBreastSize`、`lookHiddenPartMaxStrange`、`slideManko`、`slideAnal`。

## 2. 「24 个部件」含义修正

【已证实，F95 OP 原文】"Currently **24 parts are available**" 指 Mega 网盘示例包里**已转换好的 24 个示例服装部件**（作者 + 社区贡献：Loose Cloth、bikini、Maid Bikini、Tatsumaki Dress、Reverse Bunny Suit、Witch Skirt with Physics 等），**不是 24 个部件槽位/部件类**。游戏内分类由 `CosplayType` 枚举决定（清单在 Doc 中为图片，未提取——证据缺口）。命名无强制规范，示例是 `小写名_material` / `小写名` 文件夹 + `名称.部件.Mat` 材质名 + `名称.部件` modelName 的点号约定。

## 3. 物理骨

【已证实，F95 Change-Log】2.2.0："**Implemented more flexible bone handling** - No more having to manually repaint or associate skirt/auxiliary bones to game bones; **Integrated cloth physics/dynamic bones into the loader**"。插件运行时重建骨骼绑定时自动关联裙摆等辅助骨，并接入布料物理/动态骨（示例：Reverse Bunny Suit、Tatsumaki 套装、Witch Skirt with Physics，CornyCollins 导入）。制作侧无需特殊物理组件——GLB 里带辅助骨即可。局限（OP Known Issues）：臀/裆/大腿根变形仍 janky、肘部变形"completely fucked"（作者原话，仍在修）。

## 4. 与服装店/存档的集成方式

【已证实】2.0.0 changelog："Integrated with **costume store, save functionality, and cosplay list**"——部件作为全新 equip part 注入 PC 商店与 cosplay 列表，购买/穿戴走游戏原生流程并写入存档（`releaseRank` 控制商店解锁 rank，`price` 控制价格）。

**存档耦合风险【已证实，曾出过真实事故】**：

- OP Known Issues（2.2.1 时仍保留）："Your game will bug out on load if you **remove this mod** and have any custom parts equipped or try to load a registered set that contains a part. **KEEP A BACKUP OF YOUR SAVE**"
- 2.2.1 changelog："**Fixed a game breaking bug** that occurs if you load a save with a modded part after **deleting the mod files**"——删 mod 后读含 mod 部件的存档会游戏级损坏，2.2.1 已修（修复机制未公布，【未核实】具体方式）。
- 对 mod 管理器的含义：卸载/禁用 Cosplay Loader 或其服装包前，必须保证存档里没有已装备/已注册的自定义部件；管理器做「一键清理」时应先检测存档引用或强制提示备份。

## 5. 构建工具链（制作侧）与 AI 生成难度评估

【已证实，Google Doc】工具：**Blender 4.3.0**（FBX/.blend 导入、拆件、贴图、权重）+ glTF 2.0 导出（严格设置：仅部件网格 + Armature 同选导出 .glb）+ JSON 编辑器。**不需要 Unity**，无 Unity 版本/AssetBundle 目标平台要求（问题中该子项不适用——设计上就是用运行时 GLB 加载绕开 Unity 工具链）。VRChat 服装（.unitypackage）需先解包取 FBX/贴图。

骨骼与形态键约束：部件顶点组必须绑定到 Selestia 基础体骨骼（游戏用改造版 Selestia 身体 + Manuka 头）；多余裙摆骨 2.2.0 起插件自动处理。要随滑条缩放必须有 `Breast_Big`/`Breast_Small` 形态键（对齐基础体），乳头用 `Chikubi`；缺形态键不会加载失败，但滑条不生效/穿模。

**AI 生成难度评估【推测，基于上述一手约束】**：中低。纯几何部件（无滑条、无裙摆物理）可 Blender 脚本化：导入→绑 Selestia 骨架→拆件→贴图→GLB + 两个 JSON，难度低。难点：① 形态键对齐（需 Selestia 基础体 blendshape 名单，官方未公开完整清单）；② GLB 导出参数严格、多材质网格必须清洗为单材质（作者反复踩坑）；③ 游戏骨名清单散在文档枚举/FAQ，需从游戏资产或示例 GLB 提取。整体比 AssetBundle 类 mod 门槛低得多。

## 6. 来源证据分级

| 来源 | 类型 | 证据层级 | 权重 |
|---|---|---|---|
| Google Doc《Converting Selestia VRChat Outfits》（TetoraFetora，2025-10-16 更新） | 作者一手文档（完整 JSON 示例与枚举） | 一手 | 高 |
| [F95 Cosplay Loader 帖](https://f95zone.to/threads/secret-flasher-manaka-cosplay-loader-mod-2-2-1.273479/) OP + changelog | 作者一手发布帖 | 一手 | 高 |
| GitHub 检索 | 检索结果 | — | 插件**疑似闭源**：无公开仓库，帖内亦无 GitHub 链接，仅 7z 附件（SFMCosplayLoaderMod_2.2.1.7z，49.6KB）【已证实：前 6 楼无 github 引用；仓库检索 0 结果】 |
| 本机 DLL 分析 | 计划的一手来源 | — | **不可用**：本机未安装该插件（见检索边界） |

## 补充（2026-12-08 登录态实读）

来源：F95 帖第 1 页与第 48 页全文实读（此前缺口的帖子正文）。第 48 页（2026-12 楼层）内容为 FlanderDev 的束缚类 mod 与贴图包讨论，与 Cosplay Loader 本体无关，未提供格式新证据。

1. **安装步骤/目录结构与笔记一致【已核实，OP post-18343950】**：装 BepInEx (be.738 IL2CPP)，把 `SFMCosplayLoaderMod.dll` + `ModMaterials` + `ModCosplays` 三个东西解压到 `[SFM Root]\BepInEx\plugins\`，"The full path to the DLL should be \"[SFM Root]\\BepInEx\\plugins\\SFMCosplayLoaderMod.dll\""。与笔记 §1 目录树完全一致。
2. **descriptor 字段名的旧样例与笔记不一致（待解释，未定论）**：OP 楼层 post-18349445（2025-10-12，作者 TetoraFetora 排查用户报错）给出的部件 descriptor 示例用的是 `"cosplayName": "Jacket"`、`"categoryName": "SuitLuxe"`，而笔记 §1 的字段表（出处 Google Doc，2025-10-16 更新版）写的是 `displayName`/`categoryType`。两个一手来源字段名不同：可能是早期版本字段名后来改名、也可能两套字段并存。**修正（标注不确定性）**：笔记 §1 部件 descriptor 的 `displayName`/`categoryType` 字段名仅以 Google Doc 为准；对 10-12 帖样例的兼容性存疑，做生成器时两种字段名都应测试。该帖还确认了最小五字段样例：modelName/cosplayName/categoryName/glb/materialRef。
3. **材质映射的行为语义补充【post-18349705，作者】**：贴图放进材质文件夹后"put the file names in the corresponding fields"，如 \""Daru_indoorTex\" to _MainTex and \"Daru_indoor Normal\" to _NormalMap\"；且"Materials can get pretty complicated depending on what shader"，作者策略是\"Can I see the main texture and maybe a normal map? Good enough.\"——印证笔记的 `textures` 字典机制，并说明作者只保证 _MainTex/_NormalMap 两条主路径可用，其余 UTS2 槽位不保证生效。
4. **OP Known Issues 再确认存档耦合（与笔记 §4 一致）**：post-18343950 原文 \"Your game will bug out on load if you remove this mod and have any custom parts equipped... KEEP A BACKUP OF YOUR SAVE JUST IN CASE\"。2.2.1 修复机制仍未公布。
5. **源码/许可证：仍无新证据**。第 1、48 页均无 GitHub/源码/许可证链接，仅 7z 附件（SFMCosplayLoaderMod_2.2.1.7z）与 Mega 示例包；\"疑似闭源\"结论维持。
6. CosplayType 枚举清单、GLB 加载运行时库、2.2.1 修复机制、物理实现（FastSpringBone 还是自建）、存档字段：抓取页均未涉及，缺口保留。

## 补充（2026-12-08 包实读）

> 证据等级：【直接】= 文档/文件实读；【间接】= DLL 字节扫描字符串（方法名、日志格式串、错误消息），无源码，逻辑未核实。

### 1. 插件身份【直接+间接】

- BepInPlugin GUID：`com.TetoraFetora.SFMCosplayLoaderMod`，名称 "Secret Flasher Manaka Cosplay Loader Mod"，版本字符串 **2.2.1**（属性相邻字符串实读）。Harmony 实例 ID：`com.TetoraFetora.SFMCosplayLoaderMod.harmony`。目标框架 .NET 6。
- DLL 内**无任何 http/仓库/license 字符串**——"疑似闭源、无公开仓库"维持（仍无直接声明）。

### 2. GLB 运行时库 = 插件自建解析器【间接】

- 旧缺口（"glTFast？自定义解析？"）**已答：自建**。DLL 含 `SFMCosplayLoaderMod.Parsers` 命名空间、`MinimalJson`、`GltfBank`、日志串 "First GLB chunk is not JSON" / "Second GLB chunk is not BIN" / "Unsupported GLB version" / "Missing or mismatched InverseBindMatrices"——插件按 glTF 2.0 binary 容器规范逐 chunk 自行解析。
- **零第三方 glTF 库痕迹**：无 UnityGLTF / glTFast / Draco / KtxUnity / SiegeUP 字符串。依赖面仅 0Harmony + BepInEx + Assembly-CSharp。
- 附带发现：插件内置 **GLB 导出器**（asset 字段 `"generator":"SFMCosplayLoaderMod-Exporter"`，[GLB Export] 系列，Skinned/Rigid 两条烘焙路径）——可作管理器"从游戏资产反推服装包"的工具入口。

### 3. descriptor 字段名之争解决【间接】

- 旧歧义（F95 帖样例 `cosplayName`/`categoryName` vs Google Doc `displayName`/`categoryType`）**已解决**：2.2.1 DLL 字符串里只存在 `displayName`、`categoryType`、`modelName`、`glb`、`materialRef`、`isHat`、`isStocking`、`price`、`releaseRank`、`dokidokiBonus`、`equipMotionType`、`offHipDynamicBone`、`shrinkTypes` 等，**完全没有** `cosplayName`/`categoryName` 字面量。结论：那是早期版本（≤1.x）旧字段名，2.2.1 不再支持；生成器只需实现 Doc 字段名。`Missing 'displayName' / 'categoryType' / 'glb' / 'modelName'` 四条错误串 = 当前必需字段清单。
- `CosplayType` 枚举成员清单**仍无答案**：DLL 不嵌入枚举名表，只有 `ResolveCosplayType` + 日志 "Using default CosplayType=0"——运行时从游戏 Assembly-CSharp 反射解析（补丁目标 `ExposureUnnoticed2.Object3D.Player.Scripts.Costume.CosplayController`、`ExposureUnnoticed2.Object3D.Player.Scripts.PlayerCosplayManager` 为字符串实名）。完整清单需从游戏程序集提取，Google Doc 截图途径可弃。

### 4. 2.2.1 存档修复机制已答【间接】

- 旧缺口"修复机制未核实"**已答：加载时消毒（sanitize）**。DLL 含独立类 `CosplaySanitizer` 与 `PCM_SetupCostumeFromGameState_SanitizeOnly`，日志串 `[CosplaySanitizer] PlayerCosplayPartsDict is null/not a Dictionary<,>/Removed ...`、`GameStateData is null; skip.`。机制 = 在 `SetupCostumeFromGameState`（存档穿戴恢复路径）挂补丁，遍历 `GameStateData.PlayerCosplayPartsDict`，**移除指向不存在 RCosplay 的部件 id**——删 mod 后读档时把孤儿自定义部件从存档字典剔除，而非写存档兼容层。管理器含义：2.2.1+ 卸载相对安全，但孤儿 id 在下次加载才被清除；降级到 <2.2.1 仍会崩。

### 5. 物理实现已答【间接】

- 旧缺口"FastSpringBone 还是自建"**已答：游戏自带 DynamicBone**。DLL 含 `DynamicBoneBuilder`、`AttachDynamicBones`、`DynamicBoneColliderBase`、`DynamicBoneCancerInertController`，日志 `[DB] Installed DynamicBone on '`。**无** Cloth / ConfigurableJoint / Rigidbody / FastSpringBone 字符串（仅 GLB 蒙皮自带 JointNodeIndices/ReadJoints）。与 §3 互证：制作侧只需 GLB 辅助骨，物理由插件用游戏 DynamicBone 组件运行时挂接。

### 6. Harmony 补丁目标【间接】

- `PatchAll` + 补丁类（DLL 实名）：`InGameManager_Start_Patch`（InGameManager.Start postfix）、CosplayController 换装路径（`CosplayController_SetActiveParts_Patch` / SwapHook prefix / `SetupCostumeFromGameState`）、`CosplayPartInjector`（descriptor 注册为 `RCosplay`/`RCosplayParts` 记录）、`MeshReplacer`（SMR 替换）、`CosplaySanitizer`、`BoneMapping`（`CoreAliases`/`SideVariants`/`EnumerateAliases` = 部件骨→游戏骨别名映射）。

## 仍未回答的问题

1. `CosplayType` 分类枚举完整清单（Google Doc 中为图片，未提取文字）——决定部件能注入哪些商店分类。
2. 插件加载 GLB 的具体运行时库（glTFast？自定义解析？）及材质 descriptor 到 UnityEngine.Material 的完整映射——DLL 无公开源码、本机未安装，无法核实。
3. 2.2.1 存档损坏修复的具体机制（存档兼容兜底还是加载容错）。
4. 动态骨/布料物理的具体实现（游戏自带 FastSpringBone 还是插件自建）。
5. 管理器视角：存档中自定义部件的具体存储字段（存档格式未解析）。

## 需要登录或人工处理的链接

-（无。本次所有页面均可匿名或以已有登录态只读访问；Google Doc 为公开可读。Mega 服装资产包按任务要求未访问。）
