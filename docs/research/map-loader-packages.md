# 地图包与加载器实读（SfmPoC v1.0.2 / office_final / campus / SubwayStation 1.0.1）

- **日期**：2026-12-08；**方法**：只读实读本地解包（UnityPy 解析 bundle；DLL 仅 ASCII/UTF-16LE 可打印字符串扫描，长度≥5；大 bundle 只读文件头）。未运行游戏、未打开 Unity。
- **输入**：D:\AppPath\sfm2-downloads\extract\{SfmPoC_v1.0.2, office_final, campus, SubwayStation_1.0.1}；分析脚本在 D:\\AppPath\\sfm2-downloads\\scripts\\（hdr.py / unitypy2.py / scene_count.py / mscripts.py / dllstr.py）。
- **检索边界**：只读任务指定的 4 个地图包与 2 个加载器；extract 目录另有 Collectibles / Bicycle / cosplay / ThaiMod 等包未纳入。campus scene.bundle（852MB）只读文件头，未解析对象。引用均 ≤3 行。

## 1. 包布局对比表

| 包 | 布局 | 清单 | map 配置 | 加载器 |
| --- | --- | --- | --- | --- |
| SfmPoC izakaya | SfmPoC/Maps/izakaya/ | map.json, scene.bundle(83MB), mission.bundle(5KB), scene_text.json, thumb.png | map.json（stageType="TokyoStreet"） | SfmPoC.dll（Maps/ 扫描器） |
| SfmPoC office | office/office/（与 SfmPoC.dll、pocfx.bundle 平级） | map.json, scene.bundle(160MB), mission.bundle(8KB), scene_text.json, thumb.png | map.json（stageType="City"） | SfmPoC.dll |
| campus | campus/campus/ | map.json, scene.bundle(852MB), scene_text.json, campus_thumb.png（无 mission.bundle） | map.json（stageType="16" 数字串！） | SfmPoC.dll |
| SubwayStation | BepInEx/plugins/SFM_CustomStage/{stages/Subway/, assets/props/} | stage.json, subway.bundle(163MB), CREDITS.txt, cover.jpg；props/*.mesh|*.json|*.png | stage.json（**数字 id: 19** + templateStage="Residence"） | SFM_CustomStage.dll（stages/*/stage.json 扫描器） |

共同点：每图一目录 + JSON 清单 + UnityFS 场景包 + 多语文本 + 缩略/封面图。两个加载器互不兼容（SfmPoC 读 Maps/*/map.json，SFM_CustomStage 读 stages/*/stage.json；F95 已报同装冲突）。

## 2. .bundle 真实格式（问题 1）

### 2.1 文件头（7 个 bundle 实测）

| 字段 | 值 |
| --- | --- |
| 签名 | **UnityFS**（55 6e 69 74 79 46 53 00） |
| 格式版本 | 8（全部） |
| unityVersion 字符串 | "5.x.x" |
| unityRevision | **2022.3.62f2c1**（SfmPoC izakaya scene/mission/pocfx，中国版 c1）／ **2022.3.62f2**（office、campus、subway） |
| size(int64) | 与实际文件大小一致（izakaya scene=0x053044D6=87,049,430 ✓；office=0x09FEA431=167,683,121 ✓）→ 可作完整性校验 |
| blocksInfo 压缩/解压后 | izakaya scene 106/179；office scene 11,965/30,332 |
| flags=0x243（全包同值） | 低 6 位=3 → **LZ4HC**；bit9(0x200)=blocksInfo 起始需对齐填充 |

要点：**未 DisableWriteTypeTree**（0x40 未置位）、**未 strip Unity 版本**、UnityFS 头无平台字段（平台在 AssetBundle 对象/SerializedFile 层）。SfmPoC 用 2022.3.62f2c1（中国版）打样，游戏是 2022.3.62f2，实测可玩 → **修订号后缀 c1 不构成兼容障碍**。

### 2.2 mission.bundle（5KB，UnityPy 全量解析）

- 对象类型：**MonoScript×4 + MonoBehaviour×68 + AssetBundle×1**；无场景、无纹理网格。
- MonoScript 按名匹配游戏类（包内不含代码）：MMissionArea / MMissionRecord / MMissionOverrideRecord / RAchievement（ExposureUnnoticed2.Scripts.Mission、Master.Mission）。
- MonoBehaviour 即任务实例：MMissionRecordIzakayaSit、MMissionRecordIzakayaRiseStrangeNaked、MMissionOverrideRecordIzakayaVibe、RAchievementIzakayaStage、MMissionAreaOffice 等；AssetBundle 名 izakaya_mission.bundle / office_mission。
- 结论：mission.bundle = 纯数据包（游戏类资产的序列化），不是场景。

### 2.3 scene.bundle 对象类型计数（izakaya 87MB 耗时 8 秒；subway 163MB 耗时 1.4 秒）

| 类型 | izakaya | subway |
| --- | --- | --- |
| GameObject/Transform | 4672/4672 | 2249/2249 |
| Mesh / MeshRenderer / MeshCollider / BoxCollider | 126/3869/149/792 | 2049/2053/1334/52 |
| Material / Texture2D / Shader | 190/229/5 | 61/206/2 |
| AudioClip / AudioMixerController | 4/1 | 2/0 |
| ParticleSystem(+Renderer) | 244 | 0 |
| Light | 84 | 34 |
| **NavMeshData** | **1**（"NavMesh-NavMesh Surface1"） | **1**（"SFM_Subway_NavMesh"） |
| LightmapSettings / LightingSettings | 1(None) / 1（izakayaLighting Settings） | 1(None) / 0 |
| LightProbes / OcclusionCullingData | 2/1 | 0/0 |
| MonoScript / MonoBehaviour | 32/376 | 10/29 |
| **SceneAsset** | **0**（场景以 serialized level 内嵌，非独立资产） | 0 |

izakaya 的 32 个 MonoScript 全部是**游戏真实类**：StageController、MissionAreaManager、StrangeAreaManager、SitNpcManager、TalkNpcManager、PortalManager/PortalController、ChairSitController、BuyMachineController、ToiletManager、RouteBuilderPark、RoutePoint、NpcRouteAreaManager、PlayerEnterAreaChecker、CommonDoorController、Unity.AI.Navigation.NavMeshSurface 等（ExposureUnnoticed2.*，与 new-scene-feasibility.md §1.1 一致）。→ **证实**：包内场景直接引用游戏脚本组件（同名匹配 + TypeTree），作者用 AssetRipper 导出工程搭场景（MAP_DEV_GUIDE §1.2 明说）。

pocfx.bundle（375KB）：GameObject×10 + ParticleSystem×10 + Shader×1 + Material×4 + Mesh×1 + Texture2D×3，无 MonoScript（纯特效 prefab）。campus scene.bundle 只读头：UnityFS 8 / 2022.3.62f2 / LZ4HC。

## 3. map.json / stage.json / scene_text.json 字段表（问题 2）

### 3.1 SfmPoC map.json（izakaya/office/campus 三份实测 + 指南 §3）

| 字段 | 类型 | 含义 | 示例（izakaya） |
| --- | --- | --- | --- |
| id | string | 地图 id，默认=文件夹名 | "izakaya" |
| enabled | bool | 停用时扫描器忽略 | true |
| stageType | string | 游戏 StageType 枚举名（或数字串，campus="16"），**全库唯一** | "TokyoStreet" |
| sceneName | string | Unity 场景名，须与包内场景名精确一致 | "PoCScene" |
| sceneBundle / missionBundle / thumbnail | string | 包文件名（默认 scene.bundle / mission.bundle / thumb.png） | "scene.bundle" |
| entrances[].scene | string | 源场景（StageType 名） | "StationFront" |
| entrances[].x/y/z, radius | number | 入口触发点世界坐标 + 水平半径(m) | -278.2 / 0.29 / -24.4 / 0.43 |
| entrances[].target | string | 目标地图 stageType（可读性） | "TokyoStreet" |
| entrances[].locked | bool | true=永久红圈禁入 | false |
| returnX/Y/Z, returnRadius | number | 插件自带返回触发区（成品图置 returnY=-999 作废，改用场景内官方 PortalController） | 0 / 0.1 / -7.15 / 0.4 |
| entryX/Y/Z | number | 进入后玩家落点（脚底，Y 略高于地面） | 1.2 / 0 / -5.23 |
| exitStage / exitX,Y,Z / exitRotY | string/number | 返回目的地 + 坐标 + 朝向 | "StationFront" / -87.9 |
| enterRankLimit | int | 等级门槛 0=无限制（低等级=红圈+快旅隐藏） | 4 |
| portalYRange | number | 传送/返回触发垂直容差 | 1.5 |
| npcNum / npcNumNight | int | 白天/夜间行走+站立 NPC 数 | 7 / 7 |
| npcNumRandom | bool | 随机 NPC 数（TokyoStreet 图上与 random 同用会永不刷人，指南 §3.8） | false |
| npcTalkNumDaytime/Night | int | 可对话 NPC 数 | 2 / 2 |
| npcFixSitNumDaytime/Night | int | 固定坐 NPC 数 | 5 / 6 |
| fearLevelPenalty | int | 恐惧惩罚 0–5 | 2 |
| stageRpBonus100 | int | RP 加成，100=+100% | 40 |
| lightBareyasusaScale100 | int | 曝光尺度（官方 50/70/100） | 100 |
| startSightScaleReduceDist | int | 起始视线缩短距离 | 4 |
| isProhibitedWaitArea / isGoalTarget | bool | 禁止等待区 / 可为随机任务目标 | false / true |
| isUseDrone / droneMissionRpBonus / isNoRandomStartDroneMission | bool/number/bool | 无人机任务三件套 | true / 1 / false |
| isNightSpermDecal | bool | 夜间地面贴图 | false |
| enableCrouchShrink / crouchHeight / crouchBlockTriggers / closeToiletDoorsOnStart | 可选 | 蹲伏收缩/高度/触发阻断/自动开门 | crouchHeight=0.45 |

指南 §3.8 明说这些 NPC/数值字段「become the MStageRecord」——**MStageRecord 字段清单缺口由此补齐**。

### 3.2 SFM_CustomStage stage.json（subway 实测，文件带 // 注释）

| 字段 | 类型 | 含义 | 示例 |
| --- | --- | --- | --- |
| id | **int** | 自定义 StageType 数值 id（避开 0–15 枚举） | 19 |
| nameKey / name | string | 本地化键 / 显示名 | "m_stage_custom_subway" / "Subway Station" |
| sceneName / bundle | string | 场景名 / 包文件 | "SFM_Subway" / "subway.bundle" |
| templateStage | string | **模板 StageType**：复制原版图（Residence）的 MStageRecord 再覆盖字段 | "Residence" |
| enterRankLimit | int | 等级门槛 | 0 |
| npcNum / npcNumNight / npcSitDaytime / npcSitNight / npcSitChance | int/float | NPC 数与坐下率 | 10 / 5 / 0 / 0 / 0.35 |
| entryPortal.inStage / clonePortalTo / position / facingY | — | 在 StationFront 放入口传送门并克隆到 Residence 图 | [-232.16,-0.01,-40.72], 270 |
| fastTravel / fastTravelImage | bool/string | 进快旅菜单 + 封面 | true / "cover.jpg" |
| missions.enabled | bool | 开任务 tab（17 个自制任务） | true |
| redWalls[].from/to | array | 红色边界发光点线段 | 1 条 |
| vendingLightIntensity | number | 售货机灯亮度（原版 1.2） | 0.3 |
| vendingMachines[].kind/at/wallDir | — | 售货机摆位（pair/wall） | 2 台 |
| seats[].pos/facingY | — | 玩家可坐点位 | 13 条 |

### 3.3 scene_text.json

扁平字典 key → {ja,en,sc,tc,ko}；标题键 scene_<id>，任务键 m_mission_<id>_<mission>；{0} 由游戏替换。

### 3.4 流程要点（Maps/README.md + MAP_DEV_GUIDE_EN.md 1584 行）

- **StageType 分配**：须全库唯一，重复时加载器禁用一个（优先带 mission.bundle 的）；指南列 0–15 枚举（禁 None=2），未用的 1/3/4/5/8/9/13 是空位；campus 证明**数字串（"16"）也被接受**；SFM_CustomStage 走数字 id 19 + templateStage 复制；社区另有 SFM Map Slots 动态分配（见 new-scene-feasibility.md 补充 §2）。
- **任务 ID 规则**：mission ID = StageType×10000 + MMissionArea.records[] 序号；**只追加不插删**，否则存档损坏（指南 §6.2）。
- **工具链**：AssetRipper 导出游戏工程 → Unity 2022.3.62f2c1 + AI Navigation + AssetBundle Browser，Built-in RP；场景须含 Level 根 + StageController（Stage Type=map.json.stageType）+ 地面碰撞 + 烘焙 NavMesh Surface；管理器运行时自动收集子物体。
- **打包**：BuildPipeline.BuildAssetBundles("Build", ChunkBasedCompression, StandaloneWindows64)，场景单独赋 bundle 名后改名 scene.bundle；**场景与任务资产必须分两个 bundle**（Unity 禁止场景与普通资产同包）。
- **限制**：包内不能有脚本；不随包发 SfmPoC.dll/pocfx.bundle/其他图/.manifest/工程；RouteBuilderXXX 引用原版场景对象不能单拷；多图时 enabled 要刻意设（扫描器按文件夹名排序取第一个 enabled 的）；性能红线见指南 §7.3。

## 4. 加载器画像（问题 3，DLL 字符串扫描）

### 4.1 SfmPoC.dll（103,936B，实际路径 SfmPoC_v1.0.2/SfmPoC.dll）

- 命名空间/类名：SfmPoC（字符串 "SfmPoC"、"SFM Stage PoC"、"com.sfm.poc"、"[PoC] 发现地图包/已注册地图"、"SfmPoC_Dumper"、"PoC_FallbackSpawn"）。
- Harmony 目标（全名串）：ExposureUnnoticed2.Scripts.Mission.MissionManager、ExposureUnnoticed2.Scripts.InGame.RandomMissionManager、ExposureUnnoticed2.ObjectUI.MissionMenuPanel.MissionMenuPanelView、ExposureUnnoticed2.ObjectUI.DroneMissionPanel.{DroneMissionPanelView,RandomMissionPanelView}；方法名 PreTransStage / PreLoadScene / PostMissionAll / LoadMissionAreaFromBundle / InitializeMissionAreaFor / EnsureMissionArea / WrapMissionTabsInScroll。
- 加载痕迹：UnityEngine.AssetBundleModule + AssetBundle + LoadFromFile + SceneManager + LoadScene + LoadSceneMode；RegisterTypeInIl2Cpp（Il2CppInterop 注入）。
- StageType/MStageRecord 字面量：fromStageType、get/set_StageType、MStageRecord/MMission/MMissionArea/MMissionRecord/MMissionOverrideRecord/RAchievement、MissionBundleMapId、HiddenRandomMission。
- **无 license 字符串**（仅标准 AssemblyCopyrightAttribute 属性名）；加载 pocfx.bundle（"[PoC] pocfx"）。

### 4.2 SFM_CustomStage.dll（117,760B）

- 命名空间/类名：SFM_CustomStage；子组件 RedWallLineDef、VendingDef、BuildVending、AvoidPlayerAtVending、LoadMeshFile、ReadJson。
- Harmony 目标：MStageRecord、TransStage、RedWallController（ExposureUnnoticed2.Object3D.ScenePlops.RedWall）、CvtStageTypeArray（MissionMenuPanelView）、NavMeshSurface。
- 加载痕迹：AssetBundle + LoadFromFile + SceneManager + LoadSceneMode；JSON 用 System.Text.Json（JsonCommentHandling → stage.json 允许注释，实测带 //）。
- 关键字面量："No stage defined in stages/*/stage.json"、"stage.json"、\'MStageRecord \'\' -> StageController.StageType \'\'\'。
- **DLL 内无 license 字符串**；许可落点是 stage 包内 CREDITS.txt（CC BY 4.0 + 游戏模型重建件归属声明）；README.txt 含完整安装/兼容说明（BepInEx 6.0.0-be.733 IL2CPP、F9/F10 DevTools、cfg 路径、兼容清单）。

## 5. SFM_CustomStage 的 props（问题 4）

- *.mesh 是**自定义二进制格式**：头魔数 **"SFMM"**（53 46 4D 4D）+ 2 字节版本（02 05）+ float32 顶点流（bench.mesh 74KB，第 8 字节起即坐标浮点）。不是 Unity/obj/glTF。
- 同名 *.json：materials[]（shader "Standard"/UnityChanToonShader、queue、keywords、floats/colors、textures{file,scale,offset,normal}）、boxColliders[]、nodes[]（命名挂点 InteractArea / SitHeightPosition / RoutePoint / DildoParent / RidePosition / RideArea，含触发球/盒）、csc（整体 pos/rot）；redwall.json 定义红墙发光半透明材质。
- 运行时佐证（DLL 字符串）：LoadMeshFile、bench.mesh/bench.json/vending.json/redwall.json、[props] missing file / missing texture、subMeshCount/MeshTopology/set_sharedMesh；纹理取同目录 PNG。售货机不自建 mesh：字符串 SM_vendingmachine_tokyo、\'Original vending machine cached (from \'\'\'、\'Vending machines: ... placed from stage.json\' → 实例化**游戏自带售货机 prefab** 再摆位调灯。
- 含义：「程序化组装」路线——bundle 装场景壳与素材，玩法道具由插件按 JSON 运行时搭建，挂点名直接对齐游戏类（ChairSitController 子结构、RoutePoint、BuyMachine）。

## 6. Document.zip（问题 5）

仅 2 个文件：MAP_DEV_GUIDE_EN.md（40,790B）+ MAP_DEV_GUIDE_ZH.md（46,089B），与包内散装指南内容一致（v1.0，适用 v1.1.3 + BepInEx 6 IL2CPP x64），无其他文档。

## 7. 给 mod 规范的启示

1. **「每图一目录 + JSON 清单 + UnityFS 包」已是两种独立实现的事实标准**：管理器把「地图包」抽象为目录内任一清单（map.json / stage.json）+ *.bundle + 可选文本/缩略图；安装前校验 bundle 头（UnityFS、version 8、revision 2022.3.62f2 或 .62f2c1、flags 低 6 位=3、size 字段=文件大小）即可识别合法/损坏包，无需解析全包。
2. **StageType 冲突可静态检测**：清单 stageType（枚举名或数字）跨包去重即能提前告警；mission ID=StageType×10000+序号使冲突升级为存档互污——是冲突检测的最高优先级规则。数字写法（campus "16"、subway 19）说明枚举名不是唯一形态，规范须两种都收。
3. **包体与许可**：852MB 包要求下载/解压支持流式大文件；CREDITS.txt + README.txt 是许可与兼容声明的实际落点（SFM_CustomStage 把 CC BY 4.0 放 stage 目录），管理器应原样保留并在安装摘要展示；两个 DLL 均无 license 字符串、SfmPoC 无源码链接——规范不能假设加载器可再分发。
4. 两种加载器互不兼容且已知同装冲突（F95 post-22301529 等）——管理器应把「加载器家族」作为包元数据（SfmPoC / SFM_CustomStage / 其他）并在安装时提示互斥。

## 8. 仍未回答

- SfmPoC.dll 无源码、无许可声明：完整加载流程（Map Slots 接口、同 StageType 禁用细节）只能靠 Harmony 目标串与作者描述推断。
- additive 加载在 1.1.3 + be.793 上零补丁可用性仍未实测（不运行 exe）——但两个在市加载器（SfmPoC v1.0.2、SFM_CustomStage v1.0.1）在玩家环境跑通是该路径的强先例。
- 包内场景与内置场景同名时的行为：实测包全部避开内置名（PoCScene/OfficeMap/SFM_Subway），作者显然靠命名约定规避，规则本身未测。
- Shader：izakaya 带 5 个、subway 带 2 个 Shader，未逐个核对许可来源；两图 LightmapSettings 均 None → 无随包 lightmap 纹理（实时光 + LightProbes），NavMeshData 确认随包——修正旧笔记「光照随包」的笼统推断。

## 补充（2026-12-08 落点核实）

### A. sfmpoc-map 落点

**结论：地图目录 = `BepInEx/plugins/SfmPoC/Maps/<mapId>/`，即插件目录（SfmPoC.dll 所在目录）下的 `Maps/` 子目录；加载器不写死 BepInEx 绝对路径。**【文档明示 + DLL 字符串佐证】

- 指南原文（MAP_DEV_GUIDE_EN.md:62-65）："Install by placing the whole folder at: `BepInEx/plugins/SfmPoC/Maps/<mapId>/`"；EN.md:70 "The loader scans `Maps/*/map.json`"；EN.md:361-375 同样写 `BepInEx/plugins/SfmPoC/Maps/mymap/`。【文档明示】
- DLL 字符串佐证：SfmPoC.dll 含 `Maps`、`map.json`、`MapDirectory`、`Combine`（路径拼接），**不含** `BepInEx\\plugins` 拼接串，也没有任何固定绝对路径字面量 → 相对自身目录解析；与包内实际布局一致（SfmPoC_v1.0.2 里 SfmPoC.dll 与 Maps/ 同级）。【DLL 字符串：'Maps'、'map.json'、'MapDirectory'】
- map.json 必填与最小字段（Maps/README.md + EN.md:377-385 最小示例）：必填 `id`（须等于目录名，EN.md:473）、`enabled`、`stageType`（全游戏唯一，重复则加载器禁用一个，EN.md:266-268）、`sceneName`（须与场景资源名完全一致，EN.md:236/359）、`sceneBundle`；可选 `missionBundle`、`thumbnail`、entrances[]、return*、entry*/exit*、npcNum* 等（EN.md:471 起字段表）。
- 三种包形态落点差异：
  - SfmPoC_v1.0.2：插件+地图一体分发，dll 在 `SfmPoC/SfmPoC.dll`，地图在 `SfmPoC/Maps/izakaya/`（带 mission.bundle + thumb.png，全量形态）。
  - office_final：裸地图包 `office/`，按指南放进上述 Maps/ 下即可；带 mission.bundle；`returnY: -999.0` 表示禁用返回区。
  - campus：裸地图包且**无 mission.bundle**（该文件可选，EN.md:40）；缩略图用自定义文件名 `campus_thumb.png`（经 map.json `thumbnail` 字段指定，不叫 thumb.png 也可）。

### B. more-actions（SFMMoreActions）包内结构

- 实测文件树：`SFM-Bicycle/BepInEx/plugins/SFMMoreActions/` 只有 `SFM.MoreActions.dll`、`body-bones.json`、`THIRD_PARTY_NOTICES.md`——**SFMMoreActions 目录本身没有 Actions/**；动作内容包在**另一个插件目录** `SFMBicycle/Actions/<动作名>/`（`Bicycle/action.json`、`BicycleSeatUse/action.json`；bundle 为 `bicycle-original.bundle`、`bicycle-sounds.bundle`，放 SFMBicycle 包根）。→ 加载器按各插件目录下的 `Actions` 子目录扫描，不限定宿主插件自己的目录（SFM.MoreActions.dll 无 'SFMBicycle' 字面量）。修正本笔记上文 §2 "路径 = `BepInEx/plugins/SFMMoreActions/Actions/<包名>`"：那只是 MoreActions 自带目录的惯例，实测任意 `BepInEx/plugins/<插件>/Actions/` 均被扫描。
- action.json 实测最小形态：`Bicycle/action.json` = `{"stats":{"staminaPerSecond":0.05}}`（只写与默认不同的字段）；`BicycleSeatUse/action.json` = `{"nativeKind":"SitDildo"}`（nativeKind 实测值为游戏原版动作枚举名字符串，此前无实测样例）。两包均无 expression.json、无 bundle 引用字段 → 纯配置型动作包成立。
  - 【修订 2026-12-08】上面「纯配置型动作包成立」的推断偏强：两个样本（自行车包的 `Bicycle/action.json`、`BicycleSeatUse/action.json`）是自行车插件自己动作的调参覆盖，动作本体由 `SFM.Bicycle.dll` 与 `bicycle-original.bundle` 提供。证据只支持「MoreActions 接受只有 action.json 的描述符」，不支持「没有插件的动作包也能被发现并生效」；目前没有可测样本。定案需要的事实：在一个没有 DLL 的插件目录下放 `Actions/<名>/action.json`，进游戏看日志里是 `ACTION_BUNDLES_DISCOVERED` / `MORE_ACTIONS_READY packs=` 的计数里出现，还是 `ACTION_PACK_REJECTED file=`（见 #3、docs/specs/crosscheck-v1.md N-04）。
- DLL 字符串佐证（SFM.MoreActions.dll）：`'*.action.json'` 与 `'.action.json'` 并存 → 除目录内 `action.json` 外还接受 `<名>.action.json` 单文件形态；`'Action folder escapes the Actions directory'` → Actions 下有路径逃逸防护；启动日志 `MORE_ACTIONS_READY version=1.7.1 packs=`、`ACTION_BUNDLES_READY actions=`。【DLL 字符串】
  - 【修订 2026-12-08】「发现行」的关键字两份笔记说法不一：本行写 `ACTION_BUNDLES_READY`，docs/research/host-content-scan-roots.md 写 `ACTION_BUNDLES_DISCOVERED`。两个字符串都在 DLL 里，哪一行是发现行以进游戏的真实日志为准（见 docs/specs/crosscheck-v1.md N-01）。
- README 原句（SFMBicycle/README.zh-CN.md:13）："确认 `BepInEx/plugins/SFMBicycle/` 下有 `SFM.Bicycle.dll`、`bicycle-original.bundle`、`bicycle-sounds.bundle` 和 `Actions/`，再启动游戏。"；README.zh-CN.md:11-12：更新 MoreActions 时只需替换 `SFMMoreActions/` 下 dll 与 body-bones.json，插件目录里只留一份 dll。

### D. customstage 顺带核对（只补笔记缺的）

- DLL 字符串新增两条（§4.2 未记）：`'collides with the original stages (use >= 16)'` → stage.json 的 `id` 必须 ≥16 以避开原版舞台（实测 subway id=19 为数字；campus 走 SfmPoC 的 stageType "16" 同理）；`'[fast travel] cover not found: '` / `'[fast travel] cover: '` → fastTravelImage 缺失有运行时告警。【DLL 字符串：SFM_CustomStage.dll】
- stage 目录文件清单实测：`stages/Subway/` = stage.json（含 // 注释）+ subway.bundle + cover.jpg + CREDITS.txt，与 §3.2 字段表吻合，无新增必填字段。
- DLL 无 'CREDITS'、无 'plugins' 字面量 → 许可文件纯由包作者附上，加载器不校验；`'No stage defined in stages/*/stage.json'` 复确认 stages/*/stage.json 通配扫描。

### E. 宿主加载器 GUID 核实（DLL 字符串只读扫描，8 个样本 DLL）

| DLL（均在 `D:\AppPath\sfm2-downloads\extract\` 下） | 读到的 GUID 字符串 | 备注 |
|---|---|---|
| `SfmPoC_v1.0.2/SfmPoC.dll` | `com.sfm.poc` | 与 §4.1 一致 |
| `SubwayStation_1.0.1/BepInEx/plugins/SFM_CustomStage/SFM_CustomStage.dll` | `local.sfm.customstage` | §4.2 原缺，补 |
| `SFM-Bicycle/.../SFMBicycle/SFM.Bicycle.dll` | `local.sfm.bicycle`、`local.sfm.moreactions` | 后者是它依赖的宿主 |
| `SFM-Bicycle/.../SFMMoreActions/SFM.MoreActions.dll` | `local.sfm.moreactions`、`local.sfm.vmdprobe` | `vmdprobe` 用途未查 |
| `Collectibles/.../CollectiblesMenu.dll` | `local.gpt.collectibles` | 与 function-plugin-packages.md 一致 |
| `cosplay/SFMCosplayLoaderMod.dll` | `com.TetoraFetora.SFMCosplayLoaderMod`（另有 `.harmony`） | 与 cosplay-loader-format.md 一致 |
| `ManakaHubnyiUkrainian/.../Texture_Replacer_BE_il2cpp.dll` | `com.kumarin.Texture_Replacer`（另有 `.patch`） | |
| `ManakaThaiLocalization.dll`、`HubnyiUkrainian.dll` | `com.secretflashermanaka.thailocalization`、`com.secretflashermanaka.uilocalization` | 与 translation-anim-texture-formats.md 一致 |

- 方法：把 DLL 分别按 UTF-16LE（.NET 的 #US 用户字符串堆）与 Latin-1 解码后匹配点分标识符，再按主题词筛选；只读，不加载、不执行。
- AnimReplacer 没有本地 DLL（帖内附件需登录下载），GUID 仍未核实。
