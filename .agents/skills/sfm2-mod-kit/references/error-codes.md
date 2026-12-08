# 错误码登记表（skill 校验器与启动器共用）

命名规律：`<级别>_<区域>_<具体问题>`。
- 级别：`E_` 错误（阻断：不修到 0 错误不算生成完成）、`W_` 警告（需人看一眼，不阻断）、`N_` 需进游戏验证（needsInGame）。
- 区域：`MANIFEST`（mod.json 文件与 §6 条款）、`SCHEMA`（JSON Schema，后接 jsonschema 的验证器名，如 `E_SCHEMA_PATTERN`）、`TAG`、`EMPTY`、`DEP`（依赖）、`PLUGIN`（plugins 条目）、`CONTENT`（content 条目）、`FILETYPE`（文件类型白名单）、`BUNDLE`（bundle 文件头）、`ICON`、`REDLINE`（红线机检）、`MISSION1`（任务 v1 内容）、`TOOL`（校验器自身/环境）、`LOG`（日志判读）。
- 同一问题在不同级别出现时保持同名，只换前缀（如 `W_DEP_EXTERNAL` / `N_DEP_EXTERNAL`）。
- 退出码：`validate_mod.py` 0 = ok，1 = 有错误，2 = 工具自身失败（参数错、报告目录在包内、jsonschema 缺失、schema 读不到）。

**登记规则（#3 负责人定案 L15）**：skill 校验器（`validate_mod.py` / `mission_v1.py` / `judge_log.py`）会发出的每一个码都必须列在本表里，发出方写 `skill` 或 `两边`（码名、档位、触发条件、修法；一码一行，同族可以并在一格、用 `/` 分开，但同一格里的码发出方必须相同）；加新码先补这张表再改实现，删码同步删表。`scripts/test_cases.py` 每次运行都机检这三头：skill 脚本会发、表里没登记 → 红；表里登记为 skill 发、skill 脚本却不发 → 红；skill 脚本会发、却登记成只由启动器发 → 红。

**「发出方」一列**：`skill` = 只有 skill 校验器发；`启动器` = 只有启动器导入时发；`两边` = 两边同名、同级别都发（判定依据不同的在该行「含义」里写明）。启动器独有的码以启动器原型的源码与它 README 的「错误码对照」为准，这项机检不核对它们。启用期 / 规则表的码（`LANDING_*`、`LOADER_MUTEX*` 等）不进这张表，见启动器需求（`docs/specs/launcher-requirements-v1.md`）与参考实现 README（`prototypes/launcher/README.md`）。

## 看到某个码时怎么修（按区域）

### MANIFEST —— mod.json 文件本身
| 码 | 级别 | 发出方 | 含义 | 怎么修 |
|---|---|---|---|---|
| E_MANIFEST_MISSING | 错误 | 两边 | 包目录里没有 mod.json | 从 assets/mod.json 样板生成 |
| E_MANIFEST_SIZE | 错误 | 两边 | mod.json 超过 64KB（§6.1） | 精简 description，不要把别的东西塞进 mod.json |
| E_MANIFEST_ENCODING | 错误 | 两边 | 不是 UTF-8 或带 BOM（§6.1） | 另存为 UTF-8 无 BOM |
| E_MANIFEST_JSON | 错误 | 两边 | JSON 语法错误（§6.1） | 按提示的行列修 |
| E_MANIFEST_DUP_KEY | 错误 | 两边 | JSON 里同一个对象出现重复键 | 删掉重复的键 |
| E_MANIFEST_ROOT | 错误 | 两边 | 根不是 JSON 对象 | 最外层必须是 {…} |
| E_MANIFEST_DUPLICATE | 错误 | 两边 | 数组里有重复项（authors / tags / languages / gameVersions / depends，§6.3） | 去重；语言代码按大小写不敏感比较 |
| E_MANIFEST_NAME_LENGTH | 错误 | 两边 | name 的某个语言超过 64 字符（§3） | 缩短；每个语言单独算 |
| W_MANIFEST_UNKNOWN_FIELD | 警告 | 两边 | mod.json 里有规范没列的字段（§6：保留不报错） | 确认不是拼写错误，否则删掉 |
| W_NAME_LANG_MISSING | 警告 | 两边 | name 里既没有 zh-CN 也没有 en（§6 警告第 2 条：缺界面语言，显示时会退回别的语言） | 给 zh-CN 与 en 各写一个 name |
| W_LANG_CASE | 警告 | 两边 | languages 里的语言码不是规范写法（§3：比较不分大小写，规范写法是地区码大写，如 `zh-CN`）；message 里给出规范形式 | 改成 message 里的规范写法 |
| W_GAMEVERSIONS_LACKS_LOCAL | 警告 | 两边 | gameVersions 不含本机游戏版本（§6 警告第 2 条；本机版本取不到时不比对；本机版本来自 `--game-version` / 环境变量，默认 1.1.3） | 确认这个包支持的本机版本并写进 gameVersions |

### SCHEMA / TAG / EMPTY / REDLINE —— JSON Schema 与 §6 条款
| 码 | 级别 | 发出方 | 含义 | 怎么修 |
|---|---|---|---|---|
| E_SCHEMA_REQUIRED | 错误 | 两边 | 缺必填字段（§6.2；message 里写明缺哪个） | 对照 assets/mod.json 补上 |
| E_SCHEMA_PATTERN | 错误 | 两边 | 字符串不满足正则（id、语言代码、版本、路径、name，§6.2） | 看 message 里的字段路径，对照规范 §3 |
| E_SCHEMA_ENUM / E_SCHEMA_CONST | 错误 | 两边 | 枚举值不在集合里 / 与规定值不符（tags、format、type，§6.2、§4） | 换成规范里的值；format 与 type 要按 §4 对照表配对 |
| E_SCHEMA_TYPE / E_SCHEMA_MINLENGTH / E_SCHEMA_MAXLENGTH / E_SCHEMA_MINITEMS / E_SCHEMA_MAXITEMS / E_SCHEMA_MINPROPERTIES | 错误 | 两边 | 类型、长度、数组条目数不符 | 按 message 改 |
| E_TAG_PRIMARY_NOT_IN_TAGS | 错误 | 两边 | primaryTag 不在 tags 里（§6.3） | 把 primaryTag 加进 tags 或换一个 |
| E_EMPTY_NO_PLUGIN_NO_CONTENT | 错误 | 两边 | plugins 与 content 都为空（§6.4） | 至少放一个插件或一条内容 |
| E_REDLINE_EXPLICIT_MISSING | 错误 | 两边 | 缺 explicitContent（红线二机检） | 如实写 true/false |
| E_REDLINE_SAVERISK_MISSING | 错误 | 两边 | 缺 saveRisk（红线二机检） | 如实写；任务包、服装包默认 true |
| W_REDLINE_SAVERISK_FALSE | 警告 | 两边 | 任务/服装包 saveRisk=false | 和用户确认这个包真的不动存档 |
| W_REDLINE_EXPLICIT_SUSPECT | 警告 | skill | explicitContent=false 但任务里出现了成人状态名（Naked / Orgasm / Exposed_* / AdultToy_* 等） | 与用户核对后改 explicitContent 或改任务 |
| W_REDLINE_ASSETS_PROVENANCE | 警告 | 两边 | 包里有贴图/模型/音频/字体文件但 README 没写来源 | README 与 CREDITS.txt 写明来源与许可（红线三） |
| W_REDLINE_NO_README | 警告 | 两边 | 包里没有 README.md | 用 assets/README.md 样板写一份 |

### DEP —— depends / conflicts（§6.6、§7）
| 码 | 级别 | 发出方 | 含义 | 怎么修 |
|---|---|---|---|---|
| E_DEP_VERSION_RANGE_INVALID | 错误 | 两边 | depends[].version 不是合法版本范围 | 用 ">=1.2.1 <2.0.0" / ^ / ~ / x 这类 BepInEx 6 SemVer Range 写法 |
| E_DEP_CYCLE | 错误 | 两边 | 依赖成环（depends 指向自己的插件，或两个 DLL 互相含对方 GUID） | 去掉一边 |
| E_PLUGIN_HARD_DEP_UNDECLARED | 错误 | 启动器 | DLL 元数据里的硬依赖（`BepInDependency` 的 `HardDependency = 1`，不写 flags 也是它）没写进 depends（以 DLL 为准；#6 补充决定、mod-json-v1 §6.7）。依赖目标是同包里的插件时不算 | 用启动器的 `dllinfo` 确认后，把这条依赖写进 depends（guid + version 范围），范围要盖得住 DLL 里写的最低版本。skill 校验器分不清硬 / 软，同一个问题离线只报 `W_PLUGIN_DLL_DEP_UNDECLARED` |
| E_DEP_RANGE_EXCLUDES_DLL_MIN | 错误 | 启动器 | depends[].version 的范围不包含 DLL 里写明的最低版本（以 DLL 为准） | 放宽这条 depends 的 version 下限（不高于 `dllinfo` 显示的 minVersion），改完重新导入 |
| W_DEP_CONFLICT_SELF | 警告 | 两边 | conflicts 指向自己的插件 | 删掉 |
| W_DEP_EXTERNAL | 警告 | 两边 | depends 指向一个不在本包里的插件（需用户确认已装） | 确认宿主插件已装，或把插件打进本包 |
| W_DEP_HOST_NOT_DECLARED | 警告 | 两边 | 声明了内容格式但 depends 没写该格式的宿主插件 | 建议显式写上，便于启动器检查 |
| N_DEP_EXTERNAL | 进游戏 | skill | 外部依赖是否真的装了，离线查不到 | 用户确认 BepInEx/plugins 里有它 |
| W_PLUGIN_DLL_DEP_UNDECLARED | 警告 | 两边 | DLL 字节里出现**别的**已知插件的 GUID（宿主插件，或本包里的另一个插件；不含它自己的 GUID）但 depends 没写。skill 校验器是字节扫描，分不清硬 / 软依赖，所以两种都报（正向用例 `valid/warn-plugin-dll-dep-undeclared`，用的是软依赖夹具）；启动器读 DLL 元数据，只对**软依赖**没写进 depends 时发这个码，硬依赖没写发 `E_PLUGIN_HARD_DEP_UNDECLARED`（错误，拒绝导入） | 用启动器的 `dllinfo` 看这条依赖是硬还是软。**硬依赖必须写进 depends**（否则启动器拒绝导入），版本范围要盖得住 DLL 里写的最低版本。**软依赖不必写进 depends**：depends 一律按硬依赖处理（§7），写了就变成必装项；保留这条警告，并向用户说明「对方不在也能加载」 |

### PLUGIN —— plugins 条目（§6.5、§6.7）
| 码 | 级别 | 发出方 | 含义 | 怎么修 |
|---|---|---|---|---|
| E_PLUGIN_PATH_MISSING | 错误 | 两边 | plugins[].path 不存在 | 修正路径或把文件放进 plugins/ |
| E_PLUGIN_PATH_NOT_DLL | 错误 | 两边 | path 不是 .dll、文件没有 MZ 头、或目录里找不到 DLL | plugins[].path 只能是 DLL 或含 DLL 的目录 |
| E_PLUGIN_GUID_MISMATCH | 错误 | 两边 | DLL 字节里找不到声明的 GUID（§6.5） | 以 DLL 为准改声明 |
| E_PLUGIN_VERSION_MISMATCH | 错误 | 两边 | DLL 字节里找不到声明的版本字符串（§6.5） | 以 DLL 为准改声明 |
| E_PLUGIN_GUID_DUP | 错误 | 启动器 | 同一个插件 GUID 出现在多个 DLL 里，启动器无法判断该用哪个 | 只保留一个带该 GUID 的 DLL：删掉多余的 DLL，或换掉重复编译的那一份 |
| W_PLUGIN_DIR_MULTIPLE_DLL | 警告 | 两边 | plugins[].path 是目录且里面有多个 DLL | 确认每个 DLL 都要在包里；否则改成单文件条目 |
| W_PLUGIN_UNDECLARED_DLL | 警告 | 两边 | plugins/ 下有 DLL 没有对应的 plugins 条目 | 补条目或删文件 |
| W_PLUGIN_DLL_UNREADABLE | 警告 | 启动器 | plugins[] 声明过的 DLL 读不出 .NET 元数据（不是托管程序集，或文件损坏）；启动器没法以 DLL 为准核对 GUID、版本与依赖 | 换一份完好的 .NET DLL 重新打包；进游戏看 Chainloader 日志能否加载 |
| N_PLUGIN_DEPS_UNREAD | 进游戏 | skill | DLL 里真实的 BepInDependency 列表离线读不到（§6.7 未能机检） | 进游戏看 Chainloader 日志里有没有 missing dependency |

### CONTENT —— content 条目（§4、§6.5）
| 码 | 级别 | 发出方 | 含义 | 怎么修 |
|---|---|---|---|---|
| E_CONTENT_PATH_MISSING | 错误 | 两边 | content[].path 不存在 | 修正路径 |
| E_CONTENT_PATH_KIND | 错误 | 两边 | 该格式要求单文件却给了目录（或反之） | 按 §4 改 path |
| E_CONTENT_FILE_MISSING | 错误 | 两边 | 目录里缺该格式的必备文件（sfmpoc-map 缺 map.json、more-actions 缺 action.json） | 补上 |
| E_CONTENT_NAME_MISMATCH | 错误 | 两边 | 名字不一致：sfmpoc-map 的 map.json id ≠ name；more-actions 的目录名 ≠ name | 改 name 或改文件 |
| E_CONTENT_CONFLICT_KEY | 错误 | 两边 | 同包两条内容落到同一个位置 / sfmpoc-map stageType 重复 | 改名或去重 |
| E_CONTENT_JSON / E_CONTENT_ENCODING | 错误 | 两边 | 内容里的 JSON 解析失败 / 不是 UTF-8 | 修文件 |
| W_CONTENT_NAME_DIFFERS | 警告 | 两边 | content.name 与文件名/目录名不同（任务 v1 习惯上同名） | 建议改成同名，便于排查 |
| W_CONTENT_HOST_GUID_UNKNOWN | 警告 | 两边 | anim-replacer 的宿主 GUID 规范尚未给出 | 在 README 写明依赖 AnimReplacer |
| W_MISSION_V1_V2_BOTH | 警告 | 两边 | 同一个包里同时有 v1 与 v2 任务（两个插件互斥） | 拆成两个包，或只留一种 |
| W_CONTENT_GATE_UNVERIFIED | 警告 | 启动器 | 该内容格式的闸门没通过（每种格式只报一次）：本版启动器只导入、不部署（部署层的概念，不属于包校验规范） | 按启动器给出的闸门说明先补齐条件（如装好并启用宿主插件），再部署 |
| N_CONTENT_HOST | 进游戏 | skill | 宿主插件是否已装、已启用 | 用户确认 |
| N_CONTENT_NOT_CHECKED | 进游戏 | skill | 该格式的内容校验器本原型未实现，只查了结构 | 进游戏验证 |
| N_CONTENT_PLAYTEST | 进游戏 | skill | 任务能否加载、能否完成 | 进游戏验证并看日志 |

### FILETYPE / BUNDLE / ICON
| 码 | 级别 | 发出方 | 含义 | 怎么修 |
|---|---|---|---|---|
| E_FILETYPE_NOT_ALLOWED | 错误 | 两边 | 包里有 §4 未列出的文件类型（红线三机检：只用列出的类型） | 删掉或移出包 |
| W_FILETYPE_SYSTEM_JUNK | 警告 | 两边 | Thumbs.db / .DS_Store / desktop.ini 之类 | 删掉 |
| W_PACK_UNREFERENCED_FILE | 警告 | 两边 | 包里有没被 mod.json 引用的文件 | 补 content/plugins 条目，或删掉 |
| E_BUNDLE_HEADER | 错误 | 两边 | bundle 文件头签名不是 `UnityFS`，或头部 size 字段 ≠ 文件实际大小；头解析不了也按错误档报（负责人定案）；size 与版本 / 修订号同时不符时只报这一条错误、不再叠 `W_BUNDLE_HEADER_MISMATCH`（负责人定案）；§4 静态检查，#3 定案 L13 | 用 UnityFS 格式重新打包；不要手工拼接或截断 bundle |
| W_BUNDLE_HEADER_MISMATCH | 警告 | 两边 | 签名是 `UnityFS`、size 字段正确，但格式版本 ≠ 8，或引擎修订不在已验证列表（2022.3.62f2 / 2022.3.62f2c1）；#3 定案 L13 | 未在该版本上实测：进游戏确认能加载；不能就用 Unity 2022.3.62f2 重新打包 |
| E_ICON_INVALID | 错误 | 两边 | icon.png 不是合法 PNG | 换文件 |
| W_ICON_SIZE | 警告 | 两边 | icon.png 不是 256×256 | 缩放 |

### MISSION1 —— 任务 v1 内容（事实卡 references/custom-missions-v1.md 第 5 节）
| 码 | 级别 | 发出方 | 含义 |
|---|---|---|---|
| E_MISSION1_IO / E_MISSION1_ENCODING / E_MISSION1_SIZE / E_MISSION1_JSON / E_MISSION1_DUP_KEY / E_MISSION1_ROOT | 错误 | 两边 | 文件读不了 / 非 UTF-8 或 BOM / 超 64KB / JSON 语法 / 重复键 / 根不是对象 |
| E_MISSION1_FIELD / E_MISSION1_FIELD_TYPE | 错误 | skill | 缺必填字段（title、zones、checkpoints、zone、condition…）/ 字段类型错 |
| E_MISSION1_ZONES_EMPTY / E_MISSION1_CHECKPOINTS_EMPTY | 错误 | skill | zones / checkpoints 为空 |
| E_MISSION1_ZONE_ID / E_MISSION1_DUP_ID | 错误 | skill | zone 缺 id 或 id 为空 / id 重复 |
| E_MISSION1_AREA_TYPE / E_MISSION1_AREA_FIELD | 错误 | skill | area.type 不是 sphere/cylinder/cuboid / 缺该类型的坐标字段或数值 ≤ 0 |
| E_MISSION1_STAGE_UNKNOWN | 错误 | skill | stage 不在 readme 列表里 |
| E_MISSION1_ZONE_REF | 错误 | skill | checkpoint / itemconditions 引用了不存在的 zone |
| E_MISSION1_SUBCOND_ID | 错误 | skill | subconditions.id 含空格或为空 |
| E_MISSION1_CP_REF / E_MISSION1_SELECTOR_TYPE | 错误 | skill | nextcheckpoint / setCheckpoint 引用了不存在的 checkpoint id / selectortype 非法 |
| E_MISSION1_RP_EXCLUSIVE / E_MISSION1_TRAVEL_RPPERSEC | 错误 | skill | rp 与 rppersec 同用 / travelcondition 用了 rppersec |
| E_MISSION1_EXPR_SYNTAX | 错误 | skill | 表达式括号不配对、逗号位置不对、裸 token |
| E_MISSION1_EXPR_UNKNOWN_STATE | 错误 | skill | 裸状态名不在 readme 列表 |
| E_MISSION1_EXPR_CATEGORY_NO_SUFFIX | 错误 | skill | 只写了类别前缀没有后缀（如 `Action_`） |
| E_MISSION1_EXPR_NOT_COMPARABLE | 错误 | skill | 对不可比较的状态用了比较运算符，或状态不在左边 |
| E_MISSION1_EXPR_EXPOSED_TYPE | 错误 | skill | Exposed_ 后缀不是 None/Front/Upper/Hip/HipCrouch/All |
| E_MISSION1_EXPR_SUBCOND_UNKNOWN | 错误 | skill | SubCondition_ 引用的 id 不存在 |
| E_MISSION1_SCRIPT_TYPE / E_MISSION1_SCRIPT_PARAM / E_MISSION1_SCRIPT_CONTEXT | 错误 | skill | 未知脚本类型 / 缺必填参数或参数值非法 / setCheckpoint 写在 onviolatecondition 之外 |
| W_MISSION1_EXPR_WHITESPACE | 警告 | skill | 表达式里有空白字符 |
| W_MISSION1_SCRIPT_PARAM_UNKNOWN | 警告 | skill | 脚本里有 readme 没列的参数 |
| W_MISSION1_SELECTOR_EXTRA | 警告 | skill | nextcheckpoint 带了与 selectortype 无关的字段 |
| W_MISSION1_TRAVEL_IGNORED | 警告 | skill | travelcondition 里写了 duration / reset（无效） |
| W_MISSION1_TRAVEL_ON_FIRST | 警告 | skill | 第一个 checkpoint 带 travelcondition（不适用） |
| W_MISSION1_NO_DESCRIPTION | 警告 | skill | condition 没写 description，玩家看不到任务文字 |
| W_MISSION1_UNKNOWN_FIELD | 警告 | skill | 出现 readme 没列的字段（可能是拼写错误或写错了位置） |
| W_COORD_PLACEHOLDER | 警告 | skill | 区域（sphere / cylinder / cuboid）或带坐标的脚本（dropItem / collectItem / setPlayerPosition）的坐标全是 0 —— 这是占位值；每个全 0 的位置各出一条 |

### COORD / NUMERIC —— 占位坐标与数值状态（阶段 2 新增；只出警告和 needsInGame，不拦）
| 码 | 级别 | 发出方 | 含义 |
|---|---|---|---|
| N_COORD_UNTESTED | 进游戏 | skill | 任务文件里有占位坐标（对应 W_COORD_PLACEHOLDER）：进游戏前用 F9 读取真实坐标并替换，否则区域 / 掉落物会落在舞台原点 |
| N_MISSION1_NUMERIC_BOOL | 进游戏 | skill | 数值状态（Detection、Rank、Stamina、HeartRate、Moisture、Ecstasy 等）被直接当布尔条件用（不带比较运算符，含 `!` 取反，如 `Detection`、`!Detection`）；这种写法是否生效未实测，推荐写成 `Detection<阈值` |

### TOOL / LOG —— 校验器与日志判读
| 码 | 级别 | 发出方 | 含义 |
|---|---|---|---|
| E_TOOL_PACK_DIR | 工具 | skill | 包目录不存在或不是目录 |
| E_TOOL_IO | 工具 | 两边 | 读 mod.json 时系统 I/O 失败（skill 把它记进 errors，退出码 1） |
| E_TOOL_SCHEMA / E_TOOL_ENV / E_TOOL_JSONSCHEMA | 工具 | skill | schema 文件读不到 / 环境变量值非法 / 没装 jsonschema（先跑 doctor.py） |
| E_TOOL_REPORT_DIR / E_TOOL_REPORT_WRITE | 工具 | skill | 报告目录在包目录里面（不允许）/ 报告写不进去 |
| N_LOG_NO_EVIDENCE / N_LOG_INCOMPLETE / N_LOG_LINES_UNVERIFIED | 进游戏 | skill | 日志里没有该格式的特征行 / 日志没有 Chainloader 完成行（没跑到最后） / 结论依赖未实测的特征行 |
