# 研究：SFM.MoreActions 1.7.1 的动作包 / bundle 发现逻辑（反编译确认）

- **问题**：MoreActions 1.7.1 到底怎么找动作包和 bundle？三个日志计数（packs / bundles / actions·ring·replacements）各数什么？目录联接下能不能工作？"纯配置型动作包"（只有 action.json）会被发现吗？Bicycle 包在社区手工安装下日志应该是什么？
- **日期**：2026-12-09
- **状态**：**已答（主线上，反编译一手证据）**；运行时动态行为（联接实际枚举结果）未进游戏验证，见「未测清单」。
- **检索边界**：仅反编译 `SFM.MoreActions.dll`（SHA-256 ba2dd2d87e64003b32a06e4c4771e834c40e11824907d7059a342de53c47cba5，319488 B）与 `SFM.Bicycle.dll`（136704 B）两个文件；ilspycmd 8.2.0.7535（net6.0）静态反编译，未加载、未执行、未运行游戏。

## 结论（一句话）

**MoreActions 1.7.1 只扫「自身插件目录 + `Actions` 子目录（cfg 可改，默认 `Actions`）」一棵树**——不是 plugins 根、不是父级——所以 `packs=0 bundles=0` 对 Bicycle 包来说是**正常输出**：Bicycle 的两个 action.json 由 `SFM.Bicycle.dll` 自己读（`RideSession.cs:794`），根本不走 MoreActions 的文件发现；旧笔记 §2.3「扫描根为自身目录的父级」的推断**被推翻**。

## 证据表

| 结论 | 证据 | 强度 |
|---|---|---|
| 扫描根 = `Path.GetDirectoryName(Assembly.Location)` + Config`[Actions:Directory]`（默认 `"Actions"`，描述 "Action pack directory relative to this plugin."） | `Plugin.Load` 反编译原文：`string directoryName = Path.GetDirectoryName(typeof(Plugin).Assembly.Location); int num = ActionPackLoader.Load(Path.GetFullPath(Path.Combine(directoryName, val.Value)), "local.sfm.moreactions");` | **反编译确认** |
| 动作包发现：`Directory.GetFiles(root, "*.action.json", SearchOption.AllDirectories)`，任意深度递归，按路径 Ordinal 排序 | `ActionPackLoader.Load` 原文 | 反编译确认 |
| 只有含 `bundle` 或 `clipAsset` 键（大小写不敏感）的 action.json 才会注册；两者皆无则 `ValidateJson` 后 `continue`（**静默跳过，无日志**） | `ActionPackLoader.Load` 分支原文 | 反编译确认 |
| bundle 发现：后台线程 `Directory.EnumerateFiles(root, "*", AllDirectories)`，逐文件读前 8 字节，`UnityFS` 魔数（85 6E 69 74 79 46 53 = "UnityFS"）才算 bundle；被任何 action.json 的 `bundle` 字段引用到的文件排除（已由 ActionPackLoader 同步加载） | `ActionBundleImport.Discover` / `UsedBundles` 原文 | 反编译确认 |
| `MORE_ACTIONS_READY` 在插件 `Load()` 末尾同步打出，`packs=` 是 `ActionPackLoader.Load` 返回值（成功 `ActionRegistry.Register` 的 action.json 数） | `Plugin.Load` 原文 | 反编译确认 |
| `ACTION_BUNDLES_DISCOVERED bundles=` 在 `ActionDriver` 每帧 `Tick()` 里、后台发现任务完成后打出（所以出现在 Chainloader complete 之后）；`ACTION_BUNDLES_READY actions= ring= replacements=` 在队列耗尽时打出一次，`ring=` 重数为该 provider 的 `ShowInRing` 条目，`replacements= registered - ring` | `ActionBundleImport.Tick` 原文、`ActionDriver.cs:173` | 反编译确认 |
| 过滤：除 `*.action.json` / UnityFS 魔数外**无任何属性过滤**——没有 FileAttributes / Hidden / System / ReparsePoint / LinkTarget 检查；路径防护（"escapes"）用 `Path.GetFullPath` + 前缀比较，联接路径按字面保留前缀不会被绕开或拒绝 | `ActionPackLoader`、`ActionDefinitionValidation.ResolveFile`、`UnityActionIdentity.cs:39` 原文中无此类 API；枚举走 `SearchOption.AllDirectories` 默认行为 | 反编译确认（无过滤）+ .NET 6 枚举行为（推断） |
| Bicycle 的 action.json 由 Bicycle 自己读，`staminaPerSecond` 供骑乘耗体力；`nativeKind:"SitDildo"` 对应 Bicycle 自身触发的原版动作名 `EroAction_SitDildo` 系列（`BicycleSeatMotion.cs:90-96`） | `RideSession.cs:794` `ReadStaminaRate`：`Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "Actions", resource, "action.json")`；找不到文件返回 0 且不报错 | 反编译确认 |
| ID 推导：无 `id` 字段时 `UnityActionIdentity.ForClip(root, action.json 所在目录, clip 名)`；无 `displayName` 时用 clip 名；路径防护 "Action folder escapes the Actions directory" 在 `UnityActionIdentity`（要求包目录必须位于扫描根内） | `ActionPackLoader` + `UnityActionIdentity.cs:39` | 反编译确认 |

## Q1：发现算法（反编译确认）

1. **扫描根**：`Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), configValue))`。config 键 `[Actions] Directory`，默认 `"Actions"`，即 **`<SFMMoreActions 目录>/Actions/`**。`Actions` 目录不存在 → `Load` 直接返回 0，`ActionBundleImport.Begin` 的发现任务返回空数组，均无警告日志。旧笔记 §2.3 推断的「自身目录的父级（plugins 根）」**错误**。
2. **动作包**：`*.action.json`（GetFiles 模式通配，即任意文件名只要以此结尾），`SearchOption.AllDirectories` 递归任意深度；按完整路径 Ordinal 排序保证确定性。
3. **bundle**：同一根下 `EnumerateFiles(root, "*", AllDirectories)` 枚举**所有文件**，逐个开流读前 8 字节验 "UnityFS" 魔数 → 内容驱动而非扩展名驱动（`bicycle-original.bundle` 这类名字本身无关紧要）。被某 action.json `bundle` 字段引用过的路径排除。
4. **过滤**：仅上述两种。无隐藏/系统/重解析点属性检查，无「插件目录必须是 plugins 直接子目录」检查，无「按程序集是否已加载」过滤。
5. **去重/排序**：文件序 Ordinal 排序；`ActionRegistry` 按 `Id`（Ordinal 字典）去重，同 Id 后注册者失败（触发 `ACTION_PACK_REJECTED file=… reason=…`）。
6. **日志**：成功无逐条日志（同步部分）；拒绝打 `ACTION_PACK_REJECTED file=<文件名> reason=<异常消息>`（Warning）；bundle 导入每 clip 打 `ACTION_BUNDLE_CLIP_READY id=… clip=… seconds=… humanoid=…`（Info）；导入失败打 `ACTION_BUNDLE_IMPORT_FAILED file=… asset=… <异常>`（Warning）；另有 `ACTION_IKU_ROLE_CONFLICT`、`ACTION_STATS` 等运行期行。

## Q2：三个计数（反编译确认）

- `MORE_ACTIONS_READY … packs=N`：插件 `Load()` 内同步打出。N = 成功 `ActionRegistry.Register` 的 **含 bundle/clipAsset 的 action.json** 数。纯 stats json 被跳过不计数，IKU 冲突跳过不计数。
- `ACTION_BUNDLES_DISCOVERED bundles=N`：`ActionDriver` 首次 `Tick`（Update，Chainloader 之后）时发现任务已完成才打。N = 树内未被引用的 UnityFS 文件数。**异步**：若磁盘慢，可能晚于其他早期日志出现。
- `ACTION_BUNDLES_READY actions=A ring=R replacements=X`：bundle 队列全部处理完后打一次。A = 从这些 bundle 注册的 runtime clip 数（`registered`）；R = 打印时刻该 provider 下 `ShowInRing` 条目数；X = A − R（替换类不进环）。

## Q3：Bicycle 在社区手工安装（真实目录）下的日志（反编译确认 + 与实测日志比对）

**应当与现在两种布局的日志完全一样**：`packs=0`、`bundles=0`、`actions=0 ring=0 replacements=0`。因为：

- Bicycle 的 `SFMBicycle/Actions/` 不在 MoreActions 的扫描根（`SFMMoreActions/Actions/`）内，无论真目录还是联接；
- 两个 action.json 由 `SFM.Bicycle.dll` 自读自用（stamina 调参 + 触发 `EroAction_SitDildo*` 原版动作名），`Actions/Bicycle/action.json` 甚至不含 `bundle`/`clipAsset` 键，即使放进扫描根也会被静默跳过；
- 两个 .bundle 在 `SFMBicycle/` 根，同样不在扫描根——Bicycle 的骑乘动作不经 bundle 发现，而是运行期通过 `ExternalActionApi`（`LayeredMoreActionsSession.TryBegin("local.sfm.bicycle", …)`）注册会话。

**区分「没找到」vs「本来该是 0」的观察方法**（不用进游戏）：
- 把任一含 `bundle`+`clipAsset` 的合法 action.json 及其 bundle 放进 `SFMMoreActions/Actions/<名>/`，再启动一次：日志应出现 `packs=1` 与 `ACTION_BUNDLE_CLIP_READY` 行 → 证明发现机制本身工作、0 是结构性的；
- 反向验证：`ACTION_BUNDLE_IMPORT_FAILED` / `ACTION_PACK_REJECTED` 任何一条出现 = 有包被发现但被拒；日志里两者都没有 = 扫描根内确实没有可发现的包（当前状态）。
- Bicycle 侧就绪信号是它自己的 `BICYCLE_READY …` 行（Bicycle 插件 Load 时，Info），与 MoreActions 三个计数无关。

## Q4：NTFS 目录联接（反编译确认「无拦截」+ .NET 行为推断）

- 代码层面：loader/importer 全部用 `Directory.GetFiles/EnumerateFiles`、`Path.GetFullPath`、`Path.Combine`、`File.OpenRead`、`AssetBundle.LoadFromFile(Async)`——**没有任何一处**读 `FileAttributes`、`LinkTarget`，或做可解析路径前缀检查。`ResolveFile` 的防逃逸用 `Path.GetFullPath` 字面比较，联接路径（`.../plugins/local.sfm.bicycle/...`）按字面保留，不会因联接解析后越界而误拒。
- .NET 6 运行时行为（推断，未在本机实测枚举联接）：`SearchOption.AllDirectories` 会进入联接目标目录；.NET 6 的枚举带环检测，只跳过成环的重解析点，非成环联接正常枚举。两种布局日志一致（联接下 `bundles=0` 与真目录预期一致）是旁证：至少没抛错、没静默空转出不同结果。
- 一个隐患（推断）：若联接目标又含指回扫描根的联接会形成环——.NET 6 会跳过环而不是死循环/报错，无额外日志。

## Q5：纯配置型动作包（反编译确认：不会被经 ActionPackLoader 发现）

- `ActionPackLoader`：root 无 `bundle` 也无 `clipAsset` 键（如 `{"nativeKind":"SitDildo"}` 或 `{"stats":{...}}`）→ 只 `ValidateJson`（校验 stats/events 字段名与类型）然后 `continue`，**不注册、不进环、无任何日志**。所以「只有 action.json 的目录」对 MoreActions 1.7.1 的文件发现而言是空操作。
- 要进动作环，descriptor **必须**：`bundle`（文件须存在于包目录内且为合法路径，`ResolveFile`）+ `clipAsset`；`id`、`displayName` 可省（自动推导）；`nativeKind` 若写必须是 Presets 十枚举之一（None/Interaction/Pose/Onani/Dildo/DildoFella/DildoWait/SitDildo/Sex/Pee）；audio 相关约束见 `ActionDefinitionValidation`（loop 不可配音频、需手动作 BodyMask 等）。
- 结论：**「纯配置动作包」这个档位在 1.7.1 里不成立**——想要 nativeKind 指向原版动作并出现在环里，仍然要带一个 bundle + clipAsset（clip 可为占位或由 runtime source 提供）；无 DLL 无 bundle 的包只能靠别的插件自读（Bicycle 模式），不属于 MoreActions 发现管辖区。规范悬置的档位建议按此收窄。

## Q6：校验脚本判定「已被宿主识别」的正则

- 宿主插件就绪（固定串，`[Info :SFM More Actions]`）：
  ```
  ^MORE_ACTIONS_READY version=(?P<version>\S+) packs=(?P<packs>\d+)
  ```
  （现有写法**成立**，已核实字面量。）
- bundle 发现完成：`^ACTION_BUNDLES_DISCOVERED bundles=(?P<bundles>\d+)`（注意异步，可能晚于 Chainloader complete 行）。
- 终态：`^ACTION_BUNDLES_READY actions=(?P<actions>\d+) ring=(?P<ring>\d+) replacements=(?P<replacements>\d+) playback=avatar-playable`（现在缺 `ring=`、`replacements=` 捕获组，建议补上）。
- 失败信号（任一命中即需人工看 reason）：`^ACTION_PACK_REJECTED file=(?P<file>\S+) reason=(?P<reason>.+)`、`^ACTION_BUNDLE_IMPORT_FAILED file=(?P<file>\S+) asset=(?P<asset>\S+) (?P<detail>.+)`。
- 判定规则建议：`ACTION_BUNDLES_READY` 出现 = 宿主识别流程走完；「包被发现」的正面证据 = `packs>0` 或存在 `ACTION_BUNDLE_CLIP_READY id=<…>`。对 Bicycle 这类 API 注册型包，宿主计数恒为 0，应改匹配包自己的就绪行（Bicycle：`^BICYCLE_READY `，及运行期 `^ACTION_STATS id=… kind=SitDildo …`）。

## 未测清单（都可不进游戏验证）

1. 联接目标被 `AllDirectories` 枚举的实测确认：建一个含 `SFMMoreActions/Actions/Test/<合法包>` 的联接场景跑一次游戏，看 `packs` 与 `ACTION_BUNDLE_CLIP_READY`。Q4 的 .NET 行为一段目前是文档级推断。
2. `[Actions] Directory` cfg 覆盖值非默认时的行为（`get_ConfigPath` 读 `BepInEx/config/local.sfm.moreactions.cfg`；当前副本无此 cfg，全部走默认）——读 cfg 文件即可验证，无需进游戏。
3. 同 Id 重复注册的 `ACTION_PACK_REJECTED` 实际输出样本（反编译已确认代码路径，无真实日志样本）。

## 来源

- `D:/AppPath/sfm2-prototypes/launcher/home/mods/local.sfm.moreactions/1.7.1/plugins/SFMMoreActions/SFM.MoreActions.dll`，SHA-256 `ba2dd2d87e64003b32a06e4c4771e834c40e11824907d7059a342de53c47cba5`；关键类型：`SFM.Actions.Plugin`（Load）、`SFM.Actions.ActionPackLoader`、`SFM.Actions.ActionBundleImport`、`SFM.Actions.ActionConfiguration`、`SFM.Actions.ActionStatsSchema`、`SFM.Actions.ActionDefinitionValidation`、`SFM.Actions.UnityActionIdentity`、`SFM.Actions.ActionDriver.cs:173`、`SFM.Actions.ActionRegistry.cs:97`（另有 `LoadPacks` 公共 API）。
- `D:/AppPath/sfm2-prototypes/launcher/home/mods/local.sfm.bicycle/1.1.0/plugins/SFMBicycle/SFM.Bicycle.dll`；关键位置：`SFM.Bicycle.RideSession.cs:794`（`ReadStaminaRate` 自读 action.json）、`SFM.Bicycle.BicycleSeatMotion.cs:90-96`（`EroAction_SitDildo*`）、`SFM.Bicycle.LayeredMoreActionsSession.cs:40-108`（反射调 `SFM.Actions.ExternalActionApi`）、`SFM.Bicycle.Plugin.cs:57`（`BICYCLE_READY`）。
- 反编译输出（含原文，勿入库）：`D:/AppPath/sfm2-prototypes/probes/moreactions/decomp/`、`.../decomp-bicycle/`；工具与命令见同目录 `RESULT.md`。
- 关联：`host-content-scan-roots.md` §2.3（本笔记推翻其扫描根推断）、`docs/specs/mod-json-v1.md` §4 `more-actions` 行、§10 A9（扫描根悬置项——本笔记直接给出答案）。
