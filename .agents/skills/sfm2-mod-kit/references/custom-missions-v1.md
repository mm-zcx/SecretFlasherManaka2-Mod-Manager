# 事实卡：custom-missions-v1（任务 v1）

| 项 | 值 |
|---|---|
| 内容类型 type | `mission` |
| 格式代码 format | `custom-missions-v1` |
| 宿主插件 | Custom Missions 1.x —— `BepInEx/plugins/SFM_custom_mission.dll`，GUID `SFM_custom_mission`（已知样本版本 1.2.1） |
| 包内路径形态 | 单个 `.json` 文件（纯数据，没有子目录和脚本文件） |
| 落点 | 游戏根目录 `CustomMissions/<content.name>.json`（单文件 → 文件符号链接） |
| 冲突键 | 同名文件 |
| 校验器 | `scripts/mission_v1.py`（由 `validate_mod.py` 自动调用），错误码前缀 `E_MISSION1_*` / `W_MISSION1_*`；只进 needsInGame 的 `N_MISSION1_*` / `N_COORD_UNTESTED` |

- 同步日期：2026-12-08
- 本卡自足：生成任务文件需要的字段、舞台名、状态名、脚本名都在本卡里，不需要读任何外部文档。内容出处集中在卡末"维护者出处（生成时不读）"。
- 知识边界：本卡只收录插件 readme 公开写出的字段名、状态名、舞台名、脚本名与参数名。动作名（`Action_*`）、服装名（`Cosplay_*` / `OwnsCosplay_*`）、道具名（`AdultToy_*` / `OwnsAdultToy_*` / `Item_*`）、技能名（`Skill_*`）等**后缀来自游戏内部**，不打包进 skill；需要时请用户在游戏里按 Ctrl+F9 查看后提供，skill 只做形式检查。

## 1. 文件形态

- 一个 UTF-8 编码的 JSON 对象，纯数据：没有子目录、没有脚本文件。
- 放在游戏根目录的 `CustomMissions/` 下；把扩展名改掉或删掉文件即不加载。
- 插件启动时逐个加载并打印文件名（见第 7 节日志行）。
- 调试键：F9 在 BepInEx 控制台打印当前位置与状态；Ctrl+F9 列出官方任务名与服装名；Alt+F9 重新加载任务（会重置进度）。

## 2. 字段表

### 2.1 顶层

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `title` | string | 是（校验器要求；四个官方示例都有） | 任务标题，显示在列表与进度面板 |
| `listmission` | bool | 否 | true 时与官方任务一起显示在任务列表里 |
| `addtitleinlist` | bool | 否 | 自动把标题加到任务列表的描述前面 |
| `addtitleinpanel` | bool | 否 | 自动把标题加到进度面板的描述前面 |
| `zones` | array | 是 | 区域列表，见 2.2；至少一个 |
| `subconditions` | array | 否 | 可复用的条件表达式，见 2.3 |
| `checkpoints` | array | 是 | 检查点列表，见 2.4；至少一个 |

readme 没有给 `listmission` / `addtitleinlist` / `addtitleinpanel` 的默认值；官方示例 `testmissiondog.json` 省略了 `listmission`。要出现在任务列表里就显式写 `"listmission": true`。

### 2.2 zones

每个 zone 是一个对象：`id`（任意字符串，应当唯一；被 checkpoint 的 `zone` 和 itemconditions 的 `zone` 引用）+ `areas`（数组，至少一个 area）。同一个 zone 的多个 area 合起来算一个区域（示例 `testmissiondog.json` 的 "vending machine" 用两个球）。

每个 area：

| 字段 | 适用 | 类型 | 说明 |
|---|---|---|---|
| `type` | 全部 | string | `sphere` / `cylinder` / `cuboid` |
| `stage` | 全部 | string | 舞台名，见第 3 节列表（"name as used in the game code"） |
| `outlinehidden` | sphere、cylinder | bool | true 隐藏发光圈 |
| `compasshidden` | 全部 | bool | true 隐藏罗盘指示 |
| `x` `y` `z` | sphere | number | 球心坐标 |
| `r` | sphere、cylinder | number | 半径（米，大致） |
| `x` `y` `z` | cylinder | number | **底面**圆心坐标；要稍微放进地面 |
| `h` | cylinder | number | 高度 |
| `x1` `y1` `z1` `x2` `y2` `z2` | cuboid | number | 两条平行底边中点的坐标；y1≠y2 会变成斜坡；两点不要上下叠放 |
| `w` | cuboid | number | 总宽度（进深 = 两点距离） |
| `h` | cuboid | number | 总高度 |

坐标用 F9 在 BepInEx 控制台读取。**x、y、z 全是 0 的坐标是占位**（校验器报 `W_COORD_PLACEHOLDER` 并列入 needsInGame `N_COORD_UNTESTED`），必须等用户用 F9 实测后替换。

### 2.3 subconditions

| 字段 | 类型 | 说明 |
|---|---|---|
| `id` | string | 被 `SubCondition_<id>` 引用；**不能含空格**（readme 原话 "DO NOT USE spaces in the id"） |
| `condition` | string | 条件表达式，语法同第 4 节 |

### 2.4 checkpoints

按数组顺序即默认推进顺序。每个 checkpoint：

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `id` | string | 被 `nextcheckpoint` / `setCheckpoint` 引用时才需要 | 官方示例里未被引用的 checkpoint 都没有 id |
| `zone` | string | 是 | zone 的 `id` |
| `condition` | object | 是（校验器要求） | 到达区域后要满足的条件，见 2.5 |
| `travelcondition` | object | 否 | 前往此点途中的条件；**不适用于第一个 checkpoint**；同 condition 但 `duration` 与 `reset` 无效；违反则回到上一个 checkpoint；可另加 `faildescription` |
| `nextcheckpoint` | object | 否 | 缺省 = 数组里的下一个；`selectortype` ∈ NextIndex / SpecificId / RandomId，`id`（SpecificId）、`ids`（RandomId） |

### 2.5 condition / travelcondition 对象

| 字段 | 类型 | 说明 |
|---|---|---|
| `condition` | string | 条件表达式，语法见第 4 节 |
| `rp` | number | 完成时一次性奖励的 RP |
| `rppersec` | number | 持续奖励 RP/秒；**不能与 `rp` 同用；不能用于 travelcondition** |
| `duration` | number | 条件需持续满足的秒数（travelcondition 里无效） |
| `description` | string | 显示给玩家的文字；readme 要求写得准确、简短 |
| `reset` | bool | 踏出区域 / 条件不满足时进度是否清零；**默认 true** |
| `hideprogress` | bool | 隐藏进度条 |
| `hidepanel` | false / true / "IfNotCondition" | 隐藏进度面板；"IfNotCondition" = 条件未满足时隐藏 |
| `itemconditions` | array | 道具条件，每项 `{type, zone}`，type ∈ Coat、HandcuffKey、VibeRemocon、DildoFloor、DildoWall、DildoAny（Floor 或 Wall） |
| `oncomplete` | array | 条件完成时执行的脚本（见 2.6） |
| `onmetcondition` | array | 条件由不满足变为满足时执行，可多次 |
| `onviolatecondition` | array | 条件由满足变为不满足时执行，可多次；可额外使用 `setCheckpoint` |

`faildescription` 只在 travelcondition 里有。检查点的条件挂在该检查点的区域上（踏出区域进度清零）。

### 2.6 oncomplete / onmetcondition / onviolatecondition 脚本

每项 `{"type": <脚本名>, ...参数}`。readme 里脚本名大小写不统一（写成 `dropitem`、`setCheckpoint`），官方示例一律用驼峰（`dropItem`、`setCheckpoint`）；**照官方示例写**。校验器对脚本名不区分大小写。

| 脚本（官方示例拼法） | 必填参数 | 可选参数 | 说明 |
|---|---|---|---|
| `dropItem` | `itemtype`（VibeRemocon / HandcuffKey / Coat / DildoFloor / DildoWall）、`stage`、`x`、`y`、`z` | `compasshidden`（默认 false） | 在指定位置掉落道具 |
| `collectItem` | `itemtype`（同上 5 种） | `stage`、`x`、`y`、`z` | 收走道具（示例只给 itemtype） |
| `setVibrator` | `level`（Off / Low / High / Random） | — | |
| `setPiston` | `level`（Off / Low / Medium / High / Random） | — | |
| `lockHandcuffs` | `handcuffstype`（Handcuff / KeyHandcuff / TimerHandcuff） | `attachtoobject`（默认 false）、`duration`（秒；TimerHandcuff 应给） | |
| `unlockHandcuffs` | — | — | |
| `setPlayerPosition` | —（至少给一个） | `x`、`y`、`z`、`rx`、`ry`、`rz`、`rw` | 传送玩家；没有舞台参数 |
| `setStage` | `stage` | `daytime`（bool；false = 夜晚） | 切换舞台 |
| `setAction` | `action`（动作名） | — | 动作名是游戏内部名字，由用户提供 |
| `equipCosplay` | `parts`（名字数组） | — | |
| `unequipCosplay` | `parts` | — | |
| `unequipAllCosplay` | — | — | |
| `equipAdultToy` | `parts`（如 EyeMask、KuriRotor） | — | **不要**用来戴手铐 |
| `unequipAdultToy` | `parts` | — | |
| `setCheckpoint`（只能在 onviolatecondition） | `selectortype` | `id`（SpecificId）、`ids`（RandomId） | 改变下一步走向 |

脚本里的坐标（`dropItem` / `collectItem` / `setPlayerPosition`）同样：全是 0 视为占位，报 `W_COORD_PLACEHOLDER`。

## 3. 舞台列表（插件 1.0.9 时的列表）

`Apart`（自己家）、`Convenience`（便利店）、`FashionShop`（服装店）、`Residence`（住宅区，出门第一个舞台）、`ShoppingMall`、`StationFront`（市中心）、`Park`（中央公园）、`Mansion`（公寓楼）。

readme 称这是"当前列表"，游戏更新后可能增加；校验器只认这 8 个，出现新舞台名属于"事实卡未更新"，记入报告而不是改用别的名字。

## 4. 条件表达式语法

- 最小单元是**状态名**：`Naked`、`Crouching`…
- 可比较的状态（见 4.2）可以写成 `状态 运算符 数字`，运算符 ∈ `== != > < >= <=`；**状态必须在左边**（`2<Item_Dildo` 不工作）。
- 逻辑：`[a,b]` = 且；`(a,b)` = 或；`!` 取反；可任意嵌套。
- 示例（readme 原文）：`(FrontOpen1,FrontOpen2)`、`[(FrontOpen1,FrontOpen2),BackOpen]`、`[Naked,(VibrationLow,VibrationHigh,VibrationRandom),(Action_UseDildoWallPussy1,Action_UseDildoWallAnal1,Action_UseDildoWallFella1)]`。
- 不可能同时成立的组合插件不会警告，生成前自己推一遍。

### 4.1 布尔状态名（拼写照抄）

Naked, FrontClosed, FrontOpen1, FrontOpen2, BackClosed, BackOpen, Blindfolded, NoHandcuffs, HandcuffsBack, HandcuffsObject, NormalHandcuffs, KeyedHandcuffs, TimedHandcuffs, Crouching, Peeing, InLight, Sitting, Dashing, Orgasm, Ecstasy, Futanari, Detection, Rank, HeartRate, Stamina, StaminaMax, Moisture, Invisible, NearNPC, InOpenToilet, NPCArea, Bodypaint, VibrationOff, VibrationLow, VibrationHigh, VibrationRandom, PistonOff, PistonLow, PistonMedium, PistonHigh, PistonRandom, Watched, ShowingOff, IsDayTime, FPCamera, MissionCompleted, DroneMissionCompleted

注意 `InOpenToilet` 是 readme 的拼写（少一个 o），照抄。

### 4.2 可比较的数值状态

| 状态 | 范围 |
|---|---|
| Ecstasy | 0..1 |
| Detection | 1 = 100% |
| Item（须带后缀 `Item_<名>`） | 数量 |
| MissionCompleted / DroneMissionCompleted（须带后缀 `_<任务id>`） | 已完成次数 |
| MissionCurrCompleted`_<任务id>` | 0..1 |
| Rank | 0..7 整数 |
| HeartRate | 浮点 |
| Stamina | 0..1（+加成） |
| StaminaMax | 1（+加成） |
| Moisture | 0..1 |

**推荐写法**：数值状态一律用可比较形式（`Detection<0.5`、`Rank>=3`）。readme 把 Detection、Ecstasy、Rank、HeartRate、Stamina、StaminaMax、Moisture 同时列在 4.1 的状态名表里，所以裸写（`Detection`）或取反（`!Detection`）语法上也合法；但**这种布尔形式是否生效未实测**——写了校验器会列入 needsInGame（`N_MISSION1_NUMERIC_BOOL`），要进游戏确认。"不被发现"推荐 `Detection<阈值`。

### 4.3 带后缀的状态类别

| 前缀 | 后缀来源 | readme 示例 | 备注 |
|---|---|---|---|
| `Action_` | 当前动作名（控制台可查） | `Action_HipShake` | 示例里还出现 `Action_None`（readme 未写） |
| `Cosplay_` | 服装名（仅 Inventory→Costume，不含成人玩具） | `Cosplay_m_cosplay_general_upper_kubiwa` | |
| `OwnsCosplay_` | 服装名 | | |
| `AdultToy_` | 道具名 | `AdultToy_Vibrator` | |
| `OwnsAdultToy_` | 道具名 | | |
| `Item_` | 道具名 | `Item_HandcuffKey` | 背包里至少 1 个 |
| `SubCondition_` | subconditions 的 id | `SubCondition_c` | |
| `MissionCompleted_` / `DroneMissionCompleted_` | 任务 id | | 可比较 |
| `MissionCurrCompleted_` | 任务 id | | 可比较 |
| `Skill_` | 技能名 | `Skill_FixFps` | |
| `Exposed_` | 固定 6 种：None、Front、Upper、Hip、HipCrouch、All | `[Exposed_Front,Exposed_Hip,!Exposed_All]` | Upper 蕴含 Front，Hip 蕴含 HipCrouch |

后缀里除 `Exposed_` 的 6 种和 `SubCondition_` 之外都是游戏内部名字：**不要凭空编造**，让用户用 Ctrl+F9 查后给出，或在用户给的素材里查找。

## 5. 常见需求 → v1 能否做到 → 推荐近似写法 → 对用户的标准说法

用户的需求落在下表时按表处理；"标准说法"原话告诉用户，"未实测"的写进 README"已知问题"和报告。v1 是纯数据文件：只有检查点条件 + 三类脚本时机，没有事件系统。

| 用户要 | v1 能否做到 | 推荐近似写法 | 对用户的标准说法 |
|---|---|---|---|
| 任务一开始（接任务 / 进游戏）就自动执行脚本，如自动戴眼罩、传送到起点 | **做不到**：没有"任务开始"事件，脚本只挂在检查点条件的 oncomplete / onmetcondition / onviolatecondition 上 | 让玩家自己做：条件里要求对应状态（如 `Blindfolded`），不满足进度不走。或放进第一个检查点的 `onmetcondition`（玩家进入第一个区域、条件首次成立时执行；会多次触发，时机是否够早未实测） | "v1 任务没有'开始'这一刻，插件不会在你接到任务时执行任何动作。可以改成你走进第一个区域、条件成立时自动执行，或者由你先自己完成这一步。" |
| 任务失败并重开（被发现就失败、回到开头、弹失败提示） | **部分做到**：没有失败事件，不会弹失败提示；能做的是条件被打破时退回某个检查点 | 条件里加 `Detection<阈值`，在 `onviolatecondition` 里 `setCheckpoint`（SpecificId → 第一个检查点的 `id`，被引用的检查点要写 id）。要显示一句失败文字：给后续检查点加 `travelcondition` + `faildescription`（违反时退回上一个检查点） | "v1 没有'任务失败'，只能做成'条件被打破就悄悄退回某个检查点'，没有失败提示；要提示的那一段可以用路上条件的失败说明。" |
| 昼夜 / 时间（"晚上做"、"白天做"、某个时刻） | **部分做到**：只有 `IsDayTime` 一个布尔状态，没有具体时刻 | 条件里写 `IsDayTime`（白天）或 `!IsDayTime`（非白天）。要让舞台变成夜晚：脚本 `setStage`（`daytime: false`，会同时切换舞台）。`!IsDayTime` 和游戏里"夜晚"的对应关系未实测 | "只能区分白天和非白天，没有具体钟点；'晚上'按'非白天'处理。" |
| 传送回某地 / 换舞台 | **能做到**（只能作为检查点脚本） | `setPlayerPosition`（x y z，可选 rx ry rz rw；没有舞台参数）；去别的舞台再加 `setStage`（stage，可选 daytime）。两者写在同一个 oncomplete 里时的先后与效果未实测 | "完成后可以传送；跨舞台传送的表现要进游戏确认。" |
| 脱下 / 收走某件物品 | **部分做到**：只能收走插件认识的几种道具，或脱服装 / 成人玩具 | 外套等道具：`collectItem`（itemtype ∈ Coat / HandcuffKey / VibeRemocon / DildoFloor / DildoWall，可给 stage x y z）；服装：`unequipCosplay`（parts）或 `unequipAllCosplay`；成人玩具：`unequipAdultToy`（parts）；手铐：`unlockHandcuffs`。其它物品没有对应脚本 | "只能收走插件认识的那几种道具和服装，别的物品做不到。" |
| 分支 / 顺序（先 A 后 B、随机路线、回到某一步） | **能做到** | 默认按数组顺序；`nextcheckpoint`：NextIndex（下一个）/ SpecificId（指定 `id`）/ RandomId（`ids` 里随机）；回退用 `onviolatecondition` 里的 `setCheckpoint`。被引用的检查点要写 `id` | "可以。" |
| 完成时给奖励 / 执行脚本 | **能做到** | `rp`（一次性）或 `rppersec`（每秒，不能与 rp 同用）；`oncomplete` 脚本数组 | "可以。" |
| 持续 N 秒；离开区域清零 / 不清零 | **能做到** | `duration`（秒）；`reset` 默认 true，要不清零显式写 `false` | "可以。" |
| 对话、剧情文本、过场动画、按键触发、自定义界面 | **做不到**：只有 `description` / `faildescription` 两段显示文字 | 把要交代的文字写进 `description`（准确、简短） | "v1 任务文件做不了对话和演出，只能显示一段任务说明。" |
| 计数类要求（"做满 N 次"、"累计 N 个"） | **基本做不到**：条件只有"持续秒数"，没有计数器 | 只能借可比较状态间接表达：`Item_<名>>=N`（持有数量）、`MissionCompleted_<任务id>>=N`（已完成次数） | "v1 没有'做 N 次'的计数，只能用持有数量或任务完成次数间接表达。" |

## 6. 校验点（校验器做什么、不做什么）

校验器（`scripts/validate_mod.py` → `mission_v1.py`）能查：

| 检查 | 错误码 |
|---|---|
| 文件可读、UTF-8 无 BOM、JSON 可解析、根是对象 | E_MISSION1_IO / _ENCODING / _JSON / _DUP_KEY / _ROOT |
| 顶层 title、zones 非空、checkpoints 非空 | E_MISSION1_FIELD / _ZONES_EMPTY / _CHECKPOINTS_EMPTY |
| 字段类型（布尔/数组/对象/数字）与未知字段（未知字段只警告） | E_MISSION1_FIELD_TYPE / _FIELD；W_MISSION1_UNKNOWN_FIELD |
| zone.id 非空、id 唯一、area.type 与各类型必填数字字段、stage 在第 3 节列表 | E_MISSION1_ZONE_ID / _DUP_ID / _AREA_TYPE / _AREA_FIELD / _STAGE_UNKNOWN |
| subconditions.id 无空格、表达式合法 | E_MISSION1_SUBCOND_ID；E_MISSION1_EXPR_* |
| checkpoint.zone、nextcheckpoint/setCheckpoint 的 id/ids 引用存在；selectortype 合法 | E_MISSION1_ZONE_REF / _CP_REF / _SELECTOR_TYPE |
| condition 对象字段、rp 与 rppersec 互斥、travelcondition 不用 rppersec | E_MISSION1_FIELD_TYPE / _FIELD / _RP_EXCLUSIVE / _TRAVEL_RPPERSEC |
| 表达式语法：括号配对、状态名在 readme 集合内、比较只用于可比较状态且状态在左、Exposed_ 类型、SubCondition_ 引用 | E_MISSION1_EXPR_SYNTAX / _UNKNOWN_STATE / _NOT_COMPARABLE / _EXPOSED_TYPE / _SUBCOND_UNKNOWN / _CATEGORY_NO_SUFFIX |
| 脚本：类型在 readme 列表内、必填参数、参数值（枚举/数字/布尔/舞台名）、setCheckpoint 的位置 | E_MISSION1_SCRIPT_TYPE / _SCRIPT_PARAM / _SCRIPT_CONTEXT |
| 警告：表达式含多余空白、缺 description、首个 checkpoint 带 travelcondition、travelcondition 里写了 duration/reset、脚本未知参数、选择器多余字段 | W_MISSION1_* |
| 警告：区域坐标或脚本坐标全是 0（占位） | W_COORD_PLACEHOLDER（每处一条） |
| needsInGame：文件里有占位坐标；数值状态用了布尔形式 | N_COORD_UNTESTED；N_MISSION1_NUMERIC_BOOL |

校验器**不查**（进游戏验证或问用户）：坐标是否落在该舞台且可达（只按"全 0"认占位，非零坐标同样未实测）；状态在游戏里是否真能同时成立；`Action_*` / `Cosplay_*` / `Item_*` 等后缀是否存在；脚本的参数拼写是否被插件接受（只做形式检查）；任务能否被加载（看日志）。

## 7. 日志关键行

见 `references/log-lines.json` 的 `custom-missions-v1` 段；判读用 `scripts/judge_log.py`。已从一份真实日志核对过的行标 verified，其余标 unverified（实测后回填）。

## 8. 已知坑

1. **`reset` 默认 true**：玩家踏出区域进度就清零。要"走出区域也不清零"必须显式写 `"reset": false`；示例里凡是持续型条件都显式写了。
2. **cylinder 比 sphere 贵，cuboid 更贵**：能用一个球就用一个球。
3. **cylinder 的 x,y,z 是底面中心**，要稍微放进地面；cuboid 的两个点不要上下叠放，y 不同会变斜坡。
4. **v1 与 v2 互斥**：两个插件的 DLL 引用同一批任务 UI 类，同装会"同挂互相覆盖"（具体症状未实测）。社区路线"只装 v2 + CM1 Emulator 跑 v1 任务"未验证。一个包里同时放 v1 与 v2 任务只会得到警告 `W_MISSION_V1_V2_BOTH`，但部署前要和用户确认只装一个插件。
5. `rppersec` 不能与 `rp` 同用，也不能用于 travelcondition。
6. 比较运算符的状态必须在左边。
7. subconditions 的 id 不能含空格。zone 的 id 官方示例里有带空格的（`"front yard"`），能用，但建议不用空格。
8. 第一个 checkpoint 不能有 travelcondition。
9. 不可能的状态组合不会被警告。
10. `equipAdultToy` 不要用来戴手铐。
11. 脚本写在 condition / travelcondition 对象**里面**，写在 checkpoint 层会被插件忽略（校验器报未知字段）。
12. 官方示例出现、readme 没写的用法（用到时提示用户"未在文档中保证"）：`Action_None`；`nextcheckpoint` 为 `{"selectortype":"SpecificId","id":""}`（空 id，疑似表示任务结束）；没有被引用的 checkpoint 不写 `id`；`duration` 为 0。
13. 任务标题与描述用游戏字体能显示的文字（游戏用 Noto Serif）；特殊字符进游戏看一眼。
14. 没有坐标就写 (0,0,0) 占位，并在 README 里写明"坐标未实测，需用 F9 读真实坐标后替换"；校验器的 `W_COORD_PLACEHOLDER` 就是提醒这一条，不要随手填一个非零数字把它消掉。
15. v1 没有"任务开始"和"任务失败"事件（见第 5 节）；`onmetcondition` / `onviolatecondition` 都可能多次触发。`setStage` 与 `setPlayerPosition` 写在同一个脚本数组里时的先后与效果未实测。

## 9. 维护者出处（生成时不读）

一手文档：`D:\AppPath\SecretFlasherManaka v1.1.3\CustomMissions\readme.txt`（插件作者随插件分发；下列行号均指它，对应 1.1.3 副本里的版本）；同目录官方示例 `testmission.json`、`testmission2.json`、`testmission3.json`、`testmissiondog.json`。

| 卡内小节 | 出处 |
|---|---|
| 1 文件形态 | readme.txt:1-3（建文件、改名即隐藏）、:5-7（调试键） |
| 2.1 顶层 | readme.txt:9-15（title / listmission / addtitle*）、:16、:51、:55 |
| 2.2 zones / areas | readme.txt:16-50（:36-38 sphere，:39-42 cylinder，:43-50 cuboid 与性能提醒） |
| 2.3 subconditions | readme.txt:51-54 |
| 2.4 checkpoints | readme.txt:55-59、:254-262 |
| 2.5 condition 对象 | readme.txt:60-70（rp / rppersec / duration / description / reset 默认 true / hideprogress / hidepanel）、:191-199（itemconditions）、:243-253（onmet / onviolate / setCheckpoint）、:258（faildescription） |
| 2.6 脚本 | readme.txt:200-242（oncomplete 脚本表）、:247-253（setCheckpoint） |
| 3 舞台列表 | readme.txt:35-42 |
| 4 表达式 | readme.txt:71-72、:73-117（状态名）、:118-159（带后缀类别）、:160-172（可比较）、:173-180（运算符、状态在左）、:181-190（逻辑与示例） |
| 5 需求对照表 | 由 2.5 / 2.6 / 4 推出（没有的事件与状态 = readme 未提供）；onmetcondition 可多次触发见 :243-246 |
| 8 已知坑 | 1 ← :66；2 ← :43-50；3 ← :39-42；5 ← :60-64、:254-258；6 ← :173-180；7 ← :53；8 ← :255；9 ← :181-190；10 ← :230-235；11 ← :60、:200-253；12 ← 官方示例；13 ← 研究笔记 :87 |

仓库文档（维护者同步用）：`docs/research/custom-missions-format.md:13-29`（插件与内容目录、与 v2 同挂任务 UI、纯 JSON、调试键）、`:43-58`（v2）、`:64`、`:83-87`；`docs/specs/mod-json-v1.md` §4（落点、冲突键）、§5（部署）、§6（校验规则）；`docs/specs/skill-toolchain-v1.md` §6（任务默认 v1）、§8（事实卡模板）；`BepInEx/LogOutput.log` 实样（2026-12-08，1.1.3 副本）：插件加载行与文件列表行。
