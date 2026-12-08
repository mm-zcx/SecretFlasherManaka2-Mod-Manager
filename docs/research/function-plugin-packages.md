# 功能插件包实读（Collectibles v2.6.5 + SFM-Bicycle v1.1.0 整包，n=2 实读）

- **问题**：本游戏的「功能插件」mod 实际以什么形态分发？目录布局、依赖声明、配置、语言文件、纯数据扩展点各是什么样？
- **日期**：2026-12-08
- **状态**：**已答（主线上）**（Collectibles 与 SFM-Bicycle 两个包均完整实读；遗留：CollectiblesApi 具体签名需反编译）
- **检索边界**：仅本机 D:\AppPath\sfm2-downloads\extract\ 下的文件实读（SFM-Bicycle 目录实读，含其 Actions/ 子目录）；DLL 用字节扫描提取 ASCII/UTF-16LE 字符串（长度≥5）归类，**未反编译**。字符串证据标注「(字符串)」。

## 包布局对比表

| 维度 | Collectibles v2.6.5 | SFM-Bicycle v1.1.0（捆绑 MoreActions 1.7.1） |
|---|---|---|
| 布局 | 镜像游戏树：BepInEx/plugins/Collectibles/{CollectiblesMenu.dll, 8×地图.json, Models/51×at###.bundle} + 根级 README - Install.txt | BepInEx/plugins/SFMBicycle/{SFM.Bicycle.dll, bicycle-original.bundle, bicycle-sounds.bundle, Actions/Bicycle/action.json, Actions/BicycleSeatUse/action.json, README.en.md, README.zh-CN.md} + BepInEx/plugins/SFMMoreActions/{SFM.MoreActions.dll, body-bones.json, THIRD_PARTY_NOTICES.md} |
| 安装方式 | README：复制 BepInEx/ 到游戏 EXE 目录合并 | README 同式；并明示「已有更新版 MoreActions 时只复制 SFMBicycle/」——捆绑前置可拆装 |
| 数据文件 | plugins 下 8×收藏品 json；进度在 BepInEx/config/CollectiblesMenu/slot-N.json | Actions/*/action.json（功能调参：staminaPerSecond、nativeKind）；body-bones.json（骨骼映射：Path/Required/Source，Source 为日文骨骼名「下半身」「頭」等）；配置 cfg 在 BepInEx/config/local.sfm.bicycle.cfg（道具 ID 等可改，DLL 字符串+README） |
| [BepInPlugin] | GUID local.gpt.collectibles，名 Collectibles Menu? 版本 2.6.5（字符串） | GUID local.sfm.bicycle，名 SFM Bicycle，版本 1.1.0（字符串相邻同现） |
| Harmony 目标（字符串） | InGameMenu、Object3D.InteractArea、MessagePanel、MissionPanel、Scripts.InGame | FPCameraController.OnLateUpdate、PlayerController.OnUpdate、PlayerLocomotion.OnFixedUpdate、PlayerLocomotion、DroppedItemManager、Object3D.InteractArea、Master.Item/Action/Mission/Clothes、多个 UI Panel（均 ExposureUnnoticed2.* 字符串） |
| 多语言 | 单语（README 英文）；DLL 内嵌图标 | README.en.md + README.zh-CN.md 双语随包；游戏内文案走游戏 Localizer（DLL 引用 ExposureUnnoticed2.Scripts.Base.Localizer）；**未发现 per-language 资源文件**（任务预设的「5 种语言文件」不在包内） |
| interop/依赖 DLL | 无——只带自家 DLL+数据，依赖宿主 BepInEx interop | 无——两包均不含 interop；引用 0Harmony、Il2CppInterop.Runtime、System.Text.Json（字符串），TFM net6.0（MA 字符串 .NETCoreApp,Version=v6.0） |
| 依赖声明方式 | 无外部插件依赖 | README 文字声明「MoreActions 1.7.1 is included」+ 版本兼容提示（1.6.4 缺接口）；代码级：Bicycle.dll 引用 local.sfm.moreactions GUID 字符串与 MoreActions 类型（LayeredMoreActionsSession 等，字符串）——运行期类型/接口调用，无强版本清单 |

## Collectibles 字段表（collectibles/*.json：顶层数组，每元素=1 个收藏品）

| 字段 | 类型 | 含义 | 示例 |
|---|---|---|---|
| Id | string | 物品 ID，对应 Models/at###.bundle 与内嵌图标（DLL 字符串明示 AT###/LG### 保留给内置品） | "AT075" |
| Name | string | 显示名 | "Carrot" |
| Rarity | string | 稀有度，全集 5 档 | Common / Uncommon / Rare / Legendary / Exotic |
| Stage | string | 所属地图（内部名），全集 8 值 | Convenience / FashionShop / ShoppingMall / Mansion / Underpass / Park / Residence / StationFront |
| X / Y / Z | float | 世界坐标 | -2.345246 |
| Yaw / Pitch / Roll | float | 朝向欧拉角 | 0 / 90 / 0 |
| Radius | float | 拾取判定半径 | 1.2 |
| Note | string | 备注文本 | "" |

**每图条目数**（合计 51）：Konbini 2、FashionShop 6、Mall 7、Mansion 7、Metro 8、Park 7、Residence 7、StationFront 7。

**模型资源**：内置——Models/ 下 51 个 at###.bundle（Unity AssetBundle，约 0.7–2.6 MB/个）；DLL 字符串含 AssetBundle 加载报错文案「built with Unity 2022.3」。图标为 DLL 内嵌 PNG（字符串 GptCollectibles.Art.AT###.png ×51）。README 另指路单独的「Collectibles - Map Creator Kit」ZIP（含示例与 Unity 工具，玩家不需要）。

**README 的扩展方式**：地图作者用 Creator Kit 向自己的地图加收藏品；DLL 字符串另见「Add-on collectible …」「Spot not added: unknown collectible …」与 CollectiblesApi (字符串) → 存在给其他插件的 C# API / 加载外部收藏品定义的通道，具体签名未核实（未反编译）。

**DLL 字符串要点**：GUID local.gpt.collectibles、版本 2.6.5、插件类 CollectiblesPlugin、BepInPlugin 属性 (字符串)；Harmony 目标（游戏类，均 (字符串)）：ExposureUnnoticed2.ObjectUI.InGameMenu（Tab 菜单注入）、ExposureUnnoticed2.Object3D.InteractArea、ExposureUnnoticed2.ObjectUI.InGame.MessagePanel、ExposureUnnoticed2.ObjectUI.InGame.MissionPanel、ExposureUnnoticed2.Scripts.InGame 等；引用 0Harmony、BepInEx.Unity.IL2CPP、UnityEngine.AssetBundleModule、System.Text.Json。**StageType/地图名硬编码未见于字符串**——地图名单在 json 的 Stage 字段；DLL 只有格式化文案「Stage 」；"Silk Small"/"Luxury High Fashion" 疑为时装店物品名。

## SFM-Bicycle 包补充实读

- **捆绑前置（dependency bundling）**：一个 zip 同时装 SFMBicycle/ 与 SFMMoreActions/ 两个插件目录；README 明示捆绑且给出「已有更新版前置时只装本插件」的拆装规则、以及更新时要成对替换 dll+body-bones.json、全 plugins 只留一份前置 DLL——即**人工管理的版本冲突点**。
- **代码级引用 MoreActions**：Bicycle.dll 字符串含 local.sfm.moreactions（GUID）与 LayeredMoreActionsSession 等 MoreActions 类型名；README 说 1.6.4「缺少上车所需接口」→ 依赖是运行期接口调用 + GUID 字符串，无机器可读版本约束。
- **配置/数据**：Actions/<名>/action.json 是 MoreActions 的动作描述符（Bicycle: {stats:{staminaPerSecond:0.05}}；BicycleSeatUse: {nativeKind:"SitDildo"}）；body-bones.json 是骨骼映射表（Schema/Bones[]/Path/Required/Source，Source 引游戏日文骨骼名）；用户配置走 BepInEx cfg：BepInEx/config/local.sfm.bicycle.cfg（道具 ID 默认 0x53460001/1397096449 可改，README）。
- **模型**：bicycle-original.bundle + bicycle-sounds.bundle（AssetBundle，随包内置）。
- **DLL 内嵌资源**：SFM.Bicycle.station-parts.tsv（字符串资源名，包内无此文件）；station 网格解析报错文案（字符串）表明运行时解析 mesh。
- **THIRD_PARTY_NOTICES.md**：SFMMoreActions 携带第三方行为参考声明（nanoem 半标准骨、AnimReplacer）——合规文件开始出现在包里。

## 分发形态归纳（n=2 实读 + README）

1. **目录合并即安装**：整包就是一个（或数个）镜像游戏目录树的子树（这里只有 BepInEx/），解压进游戏根合并。无安装器、无 mod.json。
2. **内容与代码同包**：插件 DLL、数据 json、AssetBundle 模型、内嵌图标打在同一个插件子目录；「版本」只出现在 README 与程序集版本，无机器可读清单。
3. **状态与设置分离**：进度写 BepInEx/config/<插件名>/slot-N.json，设置走 BepInEx Configuration——卸载 mod 不动 config（进度保留）。
4. **扩展靠约定而非清单**：地图作者用外部 Creator Kit；跨插件 API（CollectiblesApi / MoreActions 动作接口）以类型名形式存在，供其他 DLL 引用；依赖捆绑+版本兼容靠 README 文字而非清单。

## 给启动器规范（一个 mod = 带 mod.json 的包目录）的启示

- **依赖/元数据必须由 mod.json 补位**：现实包只有 README + 程序集版本；启动器要做版本对比、更新卸载，需自定 mod.json 记录 GUID（如 local.gpt.collectibles）、版本、目标游戏版本。
- **冲突/旧版检测点**：README 的「旧版住在 plugins/CollectiblesMenu.dll，更新要手删」是真实脏迁移场景——启动器应扫 plugins 下同 GUID 程序集/同目录名的旧位置；卸载时提示 config 进度文件保留与否。
- **纯 JSON 可以当内容包**：Collectibles 的 json+bundle 是被宿主 DLL 读取的数据，理论上「无 DLL 纯数据包」可行——但需宿主插件提供加载通道（CollectiblesApi / Creator Kit 产物）；规范可引入「content 数据包」类型，声明挂靠哪个功能插件。目录合并式安装与「包目录」模型兼容：mod.json 声明子树应合并到游戏根哪一层。

## 仍未回答

- CollectiblesApi 与 MoreActions 动作接口的具体签名（需反编译，本次按约束未做）。
- Bicycle 的 GUID/版本仅由字符串相邻性推断（local.sfm.bicycle / SFM Bicycle / 1.1.0），未做属性 blob 解析。
- 「5 种语言文件」预设不成立：两个包内均无 per-language 资源文件，游戏内文案疑似走游戏自带 Localizer；是否存在官方语言包机制未核实。
