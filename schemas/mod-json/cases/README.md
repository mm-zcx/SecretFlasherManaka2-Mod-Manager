# schemas/mod-json/cases —— mod-json-v1 用例集

本目录是校验器（`.agents/skills/sfm2-mod-kit/scripts/validate_mod.py`）的回归用例集，覆盖 mod-json-v1 §6 错误清单的每一类、§4 / §7 的结构规则、红线二的可机检部分，以及任务 v1 事实卡的校验点。

## 怎么跑

```bash
python .agents/skills/sfm2-mod-kit/scripts/test_cases.py            # 人读输出，全绿退出码 0
python .agents/skills/sfm2-mod-kit/scripts/test_cases.py --json     # 机器可读摘要
```

需要 Python 3.12 + jsonschema（`doctor.py --tier base` 自检）。

## 结构

- `cases.json`：用例清单（唯一事实来源）。每条：`id`、`kind`（valid / invalid）、`dir`、`purpose`、`covers`、`expect`。
- `valid/<id>/`：合法用例，期望 `ok=true`；`expect.warnings` / `expect.needsInGame` 列出**必须出现**的警告码 / 需进游戏验证的码（允许另有其它项）。
- 可选字段 `expect.notWarnings` / `expect.notNeedsInGame`（valid、invalid 都能写）：列出**不许出现**的码（「不发」方向）。只能写相应级别前缀的码（`W_` / `N_`），不能与同方向的「必须出现」列表同时列一个码；`test_cases.py` 发现其中任何一个码出现就判该用例失败。用来钉住修过的误报（例：1e 的 `W_PLUGIN_DLL_DEP_UNDECLARED`）和「随行文件不该被当成垃圾」这类边界。
- `invalid/<id>/`：非法用例，期望 `ok=false` 且 `errors` **恰好**为列出的错误码（不多不少）。
- 每个用例目录就是一个完整的包目录（`mod.json` + 内容文件）。插件用例里的 DLL 是真实编译的最小插件（见下方「DLL 夹具」）。

## 规则

1. **先加用例，再改实现**：校验器要新增或修改一条规则，先在这里加一个能暴露它的用例（invalid 写预期错误码，valid 写预期警告 / needsInGame 码），再改 `validate_mod.py`，然后跑 `test_cases.py` 到全绿。
2. 用例只针对**一条**规则（错误码）；`warnings` / `needsInGame` 则把这个用例在当前校验器下**实际出现**的码完整列出来（2026-12-08 按校验器 0.2.0 回填，含顺带触发的警告；之后规则有意变更时同步更新，当前对应校验器 0.2.7、110/110）。断言仍是 must-include：少发任何一个列出的码，`test_cases.py` 就变红；多发不会。规则有意变更时期望要跟着更新，更新前先确认变化是有意的。反过来，校验器**多发**了不该发的码时 must-include 发现不了（#19 阶段 1e 的 `W_PLUGIN_DLL_DEP_UNDECLARED` 误报就是这样漏过的）：修这类 bug 时先把受影响用例里不该有的码从期望里删掉，再用逐码精确比对（实际输出 == 期望）取证修复前后。现在这类「不该发」直接钉在 `expect.notWarnings` 里（见上方字段说明）：1e 那 11 条受影响用例都列了 `W_PLUGIN_DLL_DEP_UNDECLARED`，同一个误报再来一次就会变红。
3. 错误码的命名规律与含义见 `.agents/skills/sfm2-mod-kit/references/error-codes.md`。
4. 期望值由实测结果**核对后**写入，不是为了变绿而放宽：若某个用例的实际结果与规范条款不符，先改用例或提疑问，不改期望去迁就实现。

## 用例一览（由 cases.json 生成）

| 用例 | 类型 | 预期 | 覆盖条款 | 说明 |
|---|---|---|---|---|
| `valid/mission-v1-min` | valid | ok=true | 合法边界：只带 content（最小任务包） | §2 最小任务包：只带 content（任务 v1），不声明宿主依赖（规范说可隐式） → W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST；不发：W_COORD_PLACEHOLDER、W_NAME_LANG_MISSING、W_LANG_CASE；不发（needsInGame）：N_COORD_UNTESTED、N_MISSION1_NUMERIC_BOOL |
| `valid/mission-v1-host-dep` | valid | ok=true | 合法边界：depends 显式写宿主插件 | §7 显式声明宿主插件依赖 + README → 需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST；不发：W_DEP_HOST_NOT_DECLARED、W_COORD_PLACEHOLDER；不发（needsInGame）：N_COORD_UNTESTED、N_MISSION1_NUMERIC_BOOL |
| `valid/plugins-only` | valid | ok=true | 合法边界：只带 plugins（单 DLL） | §3 plugins 非空、content 为空数组（边界） → 需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_UNDECLARED_DLL、W_PACK_UNREFERENCED_FILE |
| `valid/plugins-dir` | valid | ok=true | 合法边界：plugins 条目指向目录 | §3 plugins[].path 指向含 DLL 的目录 → 需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL、W_PACK_UNREFERENCED_FILE |
| `valid/ok-plugin-toml` | valid | ok=true | 合法边界：plugins/ 目录含 .toml 随行文件 | §4 plugins/ 目录允许 .toml 随行文件（发现并修正：白名单里的 toml 缺点号） → 需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL、W_PACK_UNREFERENCED_FILE、W_FILETYPE_SYSTEM_JUNK |
| `valid/ok-plugin-pdb` | valid | ok=true | 合法边界：plugins/ 目录含 .pdb 随行文件 | §4 plugins/ 目录允许 .pdb 随行文件（L14：.NET 调试符号，不可执行） → 需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL、W_PACK_UNREFERENCED_FILE、W_FILETYPE_SYSTEM_JUNK |
| `valid/name-64-chars` | valid | ok=true | 合法边界：name 恰好 64 字符 | §3 name 每种语言 1–64 字符（上边界） → W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST；不发：W_NAME_LANG_MISSING、W_LANG_CASE |
| `valid/more-actions-bundle` | valid | ok=true | 合法边界：more-actions 独立动作包（含 bundle + clipAsset） | §4 / L25 more-actions 独立动作包（plugins=[]）：action.json 含有效 bundle + clipAsset，配合法 UnityFS .bundle 与 README → W_REDLINE_ASSETS_PROVENANCE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST；不发：W_REDLINE_NO_README、W_BUNDLE_HEADER_MISMATCH、W_DEP_HOST_NOT_DECLARED |
| `valid/more-actions-with-plugin` | valid | ok=true | 合法边界：more-actions Bicycle 型（带 plugins[] 的包跳过 action.json 内部检查） | L25 Bicycle 型动作包：plugins[] 含真实编译 DLL（hello.dll），同时含仅 stats 的 more-actions action.json（由自带插件自读，跳过 E_MORE_ACTIONS_INERT） → 需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_PLUGIN_DEPS_UNREAD；不发：W_CONTENT_MANUAL_INSTALL、W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_UNDECLARED_DLL、W_PLUGIN_DIR_MULTIPLE_DLL、W_DEP_HOST_NOT_DECLARED |
| `valid/texture-pack` | valid | ok=true | 合法边界：texture-replacer 目录 | §4 texture-replacer：目录 + 子目录 + texture_00_<crc32>_.png → W_REDLINE_ASSETS_PROVENANCE；需进游戏：N_CONTENT_HOST、N_CONTENT_NOT_CHECKED、N_CONTENT_PLAYTEST |
| `valid/anim-replacer-unknown-host` | valid | ok=true | 合法边界：anim-replacer（宿主 GUID 待补，出警告） | §4 anim-replacer：宿主 GUID 规范待补 → 只能给警告 → W_CONTENT_HOST_GUID_UNKNOWN；需进游戏：N_CONTENT_HOST、N_CONTENT_NOT_CHECKED、N_CONTENT_PLAYTEST |
| `valid/sfmpoc-map` | valid | ok=true | 合法边界：sfmpoc-map（map.json id == name） | §4 sfmpoc-map：map.json id == 目录名 == content.name，bundle 头正确 → W_REDLINE_ASSETS_PROVENANCE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-bundle-version-mismatch` | valid | ok=true | §6 警告第 5 条：bundle 格式版本 / 修订号不符（W_BUNDLE_HEADER_MISMATCH） | §4 bundle 头分两档（L13）：UnityFS 签名、size 字段正确，但格式版本 7 + 修订 2021.3.0f1 不在已验证列表（警告档） → W_REDLINE_ASSETS_PROVENANCE、W_REDLINE_NO_README、W_BUNDLE_HEADER_MISMATCH；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/custom-missions-v2` | valid | ok=true | 合法边界：custom-missions-v2 目录（本原型不检查内容） | §4 custom-missions-v2：目录 + .code + meta.json（原型期不深检内容） → 需进游戏：N_CONTENT_HOST、N_CONTENT_NOT_CHECKED、N_CONTENT_PLAYTEST |
| `valid/mixed-plugins-and-content` | valid | ok=true | 合法边界：plugins 与 content 同时非空 | §3 plugins 与 content 同时非空 → W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL |
| `valid/warn-name-lang-missing` | valid | ok=true | §6 警告：name 缺界面语言 | 警告：name 没有 zh-CN / en → W_DEP_HOST_NOT_DECLARED、W_NAME_LANG_MISSING；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-lang-case` | valid | ok=true | §6 警告/规范化：语言代码大小写 | 警告：语言代码大小写不规范（规范：地区大写） → W_DEP_HOST_NOT_DECLARED、W_LANG_CASE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-gameversion` | valid | ok=true | §6 警告：gameVersions 缺本地版本 | 警告：gameVersions 不含本机 1.1.3 → W_DEP_HOST_NOT_DECLARED、W_GAMEVERSIONS_LACKS_LOCAL；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-saverisk-false` | valid | ok=true | 红线二：任务包 saveRisk=false 出警告 | 红线：任务包 saveRisk 应为 true → false 时警告 → W_DEP_HOST_NOT_DECLARED、W_REDLINE_SAVERISK_FALSE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-explicit-suspect` | valid | ok=true | 红线二：成人状态名但 explicitContent=false 出警告 | 红线：条件里出现暴露 / 成人玩具状态但 explicitContent=false → W_DEP_HOST_NOT_DECLARED、W_MISSION1_NO_DESCRIPTION、W_REDLINE_EXPLICIT_SUSPECT；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-v1-v2-both` | valid | ok=true | 红线/事实卡：v1 与 v2 任务同包出警告 | §6：v1 / v2 插件同挂互相覆盖 → 同包两种任务格式时警告 → W_CONTENT_NAME_DIFFERS、W_DEP_HOST_NOT_DECLARED、W_MISSION_V1_V2_BOTH；需进游戏：N_CONTENT_HOST、N_CONTENT_NOT_CHECKED、N_CONTENT_PLAYTEST |
| `valid/warn-unreferenced-file` | valid | ok=true | 包内未被引用的文件出警告 | 包根多了没人引用的文件 → W_DEP_HOST_NOT_DECLARED、W_PACK_UNREFERENCED_FILE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-system-junk` | valid | ok=true | 系统垃圾文件出警告 | 内容目录里有系统垃圾文件（Thumbs.db） → W_DEP_HOST_NOT_DECLARED、W_FILETYPE_SYSTEM_JUNK；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-unknown-field` | valid | ok=true | §6 警告：未知字段（保留） | §6 警告：未知字段（保留） → W_DEP_HOST_NOT_DECLARED、W_MANIFEST_UNKNOWN_FIELD；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-icon-size` | valid | ok=true | §2 icon.png 非 256×256 出警告 | §2 icon.png 建议 256×256 → W_DEP_HOST_NOT_DECLARED、W_ICON_SIZE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-plugin-dir-multiple-dll` | valid | ok=true | plugins 目录含多个 DLL 出警告 | §6：plugins[].path 目录里有多个 DLL（声明的是哪一个？） → W_PLUGIN_DIR_MULTIPLE_DLL；需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED |
| `valid/warn-plugin-undeclared-dll` | valid | ok=true | plugins/ 下有未声明的 DLL 出警告 | plugins/ 里有未在 plugins[] 声明的 DLL → W_PLUGIN_UNDECLARED_DLL；需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL |
| `valid/warn-plugin-dll-dep-undeclared` | valid | ok=true | §6 第 7 条的 Python 侧近似：DLL 字节含别的已知插件 GUID 而 depends 没写 → 警告（W_PLUGIN_DLL_DEP_UNDECLARED；字节扫描分不清硬 / 软依赖，硬、软都报。启动器读 DLL 元数据：软依赖没声明才发同名警告，硬依赖没声明报 E_PLUGIN_HARD_DEP_UNDECLARED） | §6 第 7 条：depends-soft.dll 的 DLL 字节里出现本包另一个插件 com.example.hello 的 GUID（[BepInDependency(..., SoftDependency)] 软依赖），depends 没写 → W_PLUGIN_DLL_DEP_UNDECLARED；需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL、W_PACK_UNREFERENCED_FILE |
| `valid/warn-content-name-differs` | valid | ok=true | content[].name 与文件名不同出警告 | v1 文件名与 content.name 不同（落点名以 name 为准） → W_CONTENT_NAME_DIFFERS、W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-mission-no-description` | valid | ok=true | 事实卡 任务 v1：condition 缺 description 出警告 | 任务 v1：条件没有 description → W_DEP_HOST_NOT_DECLARED、W_MISSION1_NO_DESCRIPTION；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-mission-travel-first` | valid | ok=true | 事实卡 任务 v1：首个 checkpoint 带 travelcondition 出警告 | 任务 v1：第一个检查点带 travelcondition（readme：第一个不可用） → W_DEP_HOST_NOT_DECLARED、W_MISSION1_NO_DESCRIPTION、W_MISSION1_TRAVEL_ON_FIRST；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-mission-script-param-unknown` | valid | ok=true | 事实卡 任务 v1：脚本未知参数出警告 | 任务 v1：脚本参数不在 readme 里 → W_DEP_HOST_NOT_DECLARED、W_MISSION1_NO_DESCRIPTION、W_MISSION1_SCRIPT_PARAM_UNKNOWN；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-mission-travel-ignored` | valid | ok=true | 事实卡 任务 v1：travelcondition 里 duration/reset 无效出警告 | 任务 v1：travelcondition 里写了 duration / reset（readme：不适用） → W_DEP_HOST_NOT_DECLARED、W_MISSION1_NO_DESCRIPTION、W_MISSION1_TRAVEL_IGNORED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-mission-selector-extra` | valid | ok=true | 事实卡 任务 v1：nextcheckpoint 多余字段出警告 | 任务 v1：NextIndex 多余 id → W_DEP_HOST_NOT_DECLARED、W_MISSION1_NO_DESCRIPTION、W_MISSION1_SELECTOR_EXTRA；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-mission-unknown-field` | valid | ok=true | 事实卡 任务 v1：未知字段出警告 | 任务 v1：检查点上有未知字段 → W_DEP_HOST_NOT_DECLARED、W_MISSION1_NO_DESCRIPTION、W_MISSION1_UNKNOWN_FIELD；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/bundle-not-unityfs` | invalid | ok=false | §6 错误第 8 条：bundle 文件头签名不是 UnityFS | §4 bundle 头分两档（L13）：签名不是 UnityFS（写成 UnityWeb）→ 错误 → E_BUNDLE_HEADER；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/bundle-size-mismatch` | invalid | ok=false | §6 错误第 8 条：bundle 头部 size 字段 ≠ 文件实际大小 | §4 bundle 头分两档（L13）：签名、格式版本 8、修订都对，size 字段写成 999 ≠ 文件大小 → 错误 → E_BUNDLE_HEADER；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/json-syntax` | invalid | ok=false | §6.1 JSON 语法错误 | §6.1 JSON 语法错误 → E_MANIFEST_JSON |
| `invalid/utf8-bom` | invalid | ok=false | §6.1 带 BOM 的 UTF-8 | §6.1 带 BOM → E_MANIFEST_ENCODING |
| `invalid/encoding-gbk` | invalid | ok=false | §6.1 非 UTF-8 编码 | §6.1 非 UTF-8（GBK） → E_MANIFEST_ENCODING |
| `invalid/over-64kb` | invalid | ok=false | §6.1 mod.json 超过 64KB | §6.1 mod.json 超过 64KB → E_MANIFEST_SIZE |
| `invalid/duplicate-json-key` | invalid | ok=false | §6.1 JSON 重复键（解析歧义） | §6.1 同名键重复 → E_MANIFEST_DUP_KEY；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/missing-id` | invalid | ok=false | §6.2 缺必填字段 id | §6.2 缺必填 id → E_SCHEMA_REQUIRED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/missing-required-content` | invalid | ok=false | §6.2 缺必填字段 content | §6.2 缺必填 content → E_SCHEMA_REQUIRED |
| `invalid/bad-enum-tag` | invalid | ok=false | §6.2 枚举值非法（tags） | §6.2 tags 不在封闭集合 → E_SCHEMA_ENUM；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/bad-lang-code` | invalid | ok=false | §6.2 语言代码非法 | §6.2 语言代码不合法 → E_SCHEMA_PATTERN；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/bad-version` | invalid | ok=false | §6.2 版本号非法（非 semver） | §6.2 version 不是 semver → E_SCHEMA_PATTERN；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/bad-gameversion` | invalid | ok=false | §6.2 gameVersions 条目不是 x.y.z | §6.2 gameVersions 项不是 x.y.z → E_SCHEMA_PATTERN；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/bad-path-backslash` | invalid | ok=false | §6.2 路径含反斜杠 | §6.2 路径含反斜杠 → E_SCHEMA_PATTERN；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/bad-path-dotdot` | invalid | ok=false | §6.2 路径含 .. | §6.2 路径含 .. → E_CONTENT_PATH_MISSING、E_SCHEMA_PATTERN |
| `invalid/bad-plugin-path-prefix` | invalid | ok=false |  | §6.2 plugins[].path 不以 plugins/ 开头 → E_PLUGIN_PATH_MISSING、E_SCHEMA_PATTERN |
| `invalid/primary-tag-not-in-tags` | invalid | ok=false | §6.3 primaryTag 不在 tags 里 | §6.3 primaryTag 不在 tags 里 → E_TAG_PRIMARY_NOT_IN_TAGS；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/duplicate-tags` | invalid | ok=false | §6.3 tags 重复 | §6.3 tags 重复 → E_MANIFEST_DUPLICATE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/duplicate-authors` | invalid | ok=false | §6.3 authors 重复 | §6.3 authors 重复（schema 无 uniqueItems，靠人工条款） → E_MANIFEST_DUPLICATE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/duplicate-languages` | invalid | ok=false | §6.3 languages 重复（含大小写） | §6.3 languages 重复 → E_MANIFEST_DUPLICATE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/duplicate-depends` | invalid | ok=false | §6.3 depends 重复（同 guid） | §6.3 depends 重复 → E_MANIFEST_DUPLICATE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_DEP_EXTERNAL |
| `invalid/both-empty` | invalid | ok=false | §6.4 plugins 与 content 同时为空 | §6.4 plugins 与 content 都为空 → E_EMPTY_NO_PLUGIN_NO_CONTENT |
| `invalid/plugin-path-not-dll` | invalid | ok=false | §6.5 plugins[].path 不是 DLL | §6.5 plugins[].path 不是 DLL → E_PLUGIN_PATH_NOT_DLL |
| `invalid/plugin-path-dir-no-dll` | invalid | ok=false | §6.5 plugins[].path 目录下没有 DLL | §6.5 plugins[].path 目录里没有 DLL → E_PLUGIN_PATH_NOT_DLL |
| `invalid/plugin-path-missing` | invalid | ok=false | §6.5 plugins[].path 不存在 | §6.5 plugins[].path 不存在 → E_PLUGIN_PATH_MISSING |
| `invalid/plugin-guid-mismatch` | invalid | ok=false | §6.5 DLL 内 GUID 与声明不一致 | §6.5 DLL 里的 GUID 与声明不一致 → E_PLUGIN_GUID_MISMATCH；需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL |
| `invalid/plugin-version-mismatch` | invalid | ok=false | §6.5 DLL 内版本与声明不一致 | §6.5 DLL 里的版本与声明不一致 → E_PLUGIN_VERSION_MISMATCH；需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL |
| `invalid/content-path-missing` | invalid | ok=false | §6.5 content[].path 不存在 | §6.5 content[].path 不存在 → E_CONTENT_PATH_MISSING |
| `invalid/dep-cycle` | invalid | ok=false | §6.6 依赖成环（自环） | §6.6 depends 指向包内自己的插件（自环） → E_DEP_CYCLE；需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL |
| `invalid/dep-range-invalid` | invalid | ok=false | §7 depends.version 不是合法版本范围 | §6.6/§7 版本范围写法不合法 → E_DEP_VERSION_RANGE_INVALID；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_DEP_EXTERNAL |
| `invalid/content-under-plugins` | invalid | ok=false | §4 非 more-actions 的 content.path 不得在 plugins/ 下 | §3 非 more-actions 的 content 不能放在 plugins/ 下 → E_SCHEMA_PATTERN；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/format-type-mismatch` | invalid | ok=false | §4 format 与 type 不对应 | §4 format 与 type 不对应 → E_SCHEMA_CONST；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/missing-explicit-content` | invalid | ok=false | 红线二 explicitContent 必填 | 红线 2 explicitContent 必填 → E_REDLINE_EXPLICIT_MISSING；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/missing-save-risk` | invalid | ok=false | 红线二 saveRisk 必填 | 红线 2 saveRisk 必填 → E_REDLINE_SAVERISK_MISSING；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/filetype-not-allowed` | invalid | ok=false | 红线三/§4 content 目录含 §4 未列出的文件类型 | 红线机检：内容目录里出现白名单之外的文件类型 → E_FILETYPE_NOT_ALLOWED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/plugin-filetype-not-allowed` | invalid | ok=false | §4 plugins/ 目录含不允许的文件类型 | 红线机检：plugins/ 里出现白名单之外的文件类型 → E_FILETYPE_NOT_ALLOWED；需进游戏：N_PLUGIN_DEPS_UNREAD；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL |
| `invalid/filetype-bytes-not-allowed` | invalid | ok=false | §4 plugins/ 目录含不允许的文件类型（.bytes） | A5 定案：plugins/ 目录里出现 .bytes（白名单不含 .bytes） → E_FILETYPE_NOT_ALLOWED；需进游戏：N_PLUGIN_DEPS_UNREAD、N_CONTENT_HOST、N_CONTENT_PLAYTEST；不发：W_PLUGIN_DLL_DEP_UNDECLARED、W_PLUGIN_DIR_MULTIPLE_DLL、W_PLUGIN_UNDECLARED_DLL |
| `invalid/icon-not-png` | invalid | ok=false | §2 icon.png 不是合法 PNG | §2 icon.png 不是 PNG → E_ICON_INVALID；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/name-too-long` | invalid | ok=false | §3 name 单项超过 64 字符 | §3 name 每种语言不超过 64 字符（规范文字；schema 允许 500，见疑问） → E_MANIFEST_NAME_LENGTH；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/map-name-mismatch` | invalid | ok=false | §4 sfmpoc-map 的 map.json id 必须等于 content[].name | §4 sfmpoc-map：map.json 的 id 必须等于 content.name → E_CONTENT_NAME_MISMATCH；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/map-file-missing` | invalid | ok=false | §4 sfmpoc-map 缺 map.json | §4 sfmpoc-map：缺 map.json → E_CONTENT_FILE_MISSING；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/more-actions-inert` | invalid | ok=false | L25 more-actions 独立包无 bundle/clipAsset 报错 E_MORE_ACTIONS_INERT | L25 独立动作包（plugins=[]）的 action.json 只有 stats、无 bundle/clipAsset，会被 MoreActions 宿主静默跳过（原 valid/more-actions-config 订正） → E_MORE_ACTIONS_INERT；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/more-actions-inert-empty` | invalid | ok=false | L25 边界：bundle/clipAsset 值为 null 或纯空白时仍报 E_MORE_ACTIONS_INERT | L25 独立动作包（plugins=[]）的 action.json 虽有键但值为 null / 纯空白（bundle: null, clipAsset: "   "）→ 同样惰性报错 → E_MORE_ACTIONS_INERT；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/content-conflict-key` | invalid | ok=false | §4 同包内冲突键重复（同落点） | §4 冲突键：两条 content 落到同一个落点 → E_CONTENT_CONFLICT_KEY；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/content-name-bad-chars` | invalid | ok=false | §3 content[].name 含非法字符 | §6.2 content.name 只允许 [A-Za-z0-9 ._()-] → E_SCHEMA_PATTERN；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/manifest-not-object` | invalid | ok=false | §6.1/§6.2 根不是对象 | §6.2 mod.json 顶层不是对象 → E_MANIFEST_ROOT |
| `invalid/mission-v1-json` | invalid | ok=false | 事实卡 任务 v1：JSON 语法 | 任务 v1：JSON 语法错误 → E_MISSION1_JSON；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-root` | invalid | ok=false | 事实卡 任务 v1：根不是对象 | 任务 v1：顶层不是对象 → E_MISSION1_ROOT；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-no-title` | invalid | ok=false | 事实卡 任务 v1：缺 title | 任务 v1：缺 title → E_MISSION1_FIELD；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-zones-empty` | invalid | ok=false | 事实卡 任务 v1：zones 为空 | 任务 v1：zones 为空 → E_MISSION1_ZONES_EMPTY、E_MISSION1_ZONE_REF；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-stage-unknown` | invalid | ok=false | 事实卡 任务 v1：stage 不在 readme 列表 | 任务 v1：舞台名不在 readme 列表 → E_MISSION1_STAGE_UNKNOWN；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-zone-ref` | invalid | ok=false | 事实卡 任务 v1：checkpoint 引用不存在的 zone | 任务 v1：检查点引用不存在的 zone → E_MISSION1_ZONE_REF；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-area-type` | invalid | ok=false | 事实卡 任务 v1：area.type 非法 | 任务 v1：area.type 非法 → E_MISSION1_AREA_TYPE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-expr-syntax` | invalid | ok=false | 事实卡 任务 v1：条件表达式语法错误 | 任务 v1：表达式语法（状态必须在左侧） → E_MISSION1_EXPR_SYNTAX；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-expr-unknown-state` | invalid | ok=false | 事实卡 任务 v1：未知状态名 | 任务 v1：状态名不在 readme 列表 → E_MISSION1_EXPR_UNKNOWN_STATE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-expr-not-comparable` | invalid | ok=false | 事实卡 任务 v1：不可比较的状态用了比较运算符 | 任务 v1：非数值状态做比较 → E_MISSION1_EXPR_NOT_COMPARABLE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-expr-exposed-type` | invalid | ok=false | 事实卡 任务 v1：Exposed_ 类型非法 | 任务 v1：Exposed_ 后缀不合法 → E_MISSION1_EXPR_EXPOSED_TYPE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-expr-subcond-unknown` | invalid | ok=false | 事实卡 任务 v1：SubCondition_ 引用不存在 | 任务 v1：SubCondition_ 引用不存在的 id → E_MISSION1_EXPR_SUBCOND_UNKNOWN；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-script-type` | invalid | ok=false | 事实卡 任务 v1：未知脚本类型 | 任务 v1：脚本类型不在 readme 列表 → E_MISSION1_SCRIPT_TYPE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-script-param` | invalid | ok=false | 事实卡 任务 v1：脚本参数值非法 | 任务 v1：脚本参数值不在枚举内 → E_MISSION1_SCRIPT_PARAM；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-script-context` | invalid | ok=false | 事实卡 任务 v1：setCheckpoint 写在 oncomplete（只能 onviolatecondition） | 任务 v1：setCheckpoint 只能写在 onviolatecondition 里 → E_MISSION1_SCRIPT_CONTEXT；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-rp-exclusive` | invalid | ok=false | 事实卡 任务 v1：rp 与 rppersec 同用 | 任务 v1：rp 与 rppersec 互斥 → E_MISSION1_RP_EXCLUSIVE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-travel-rppersec` | invalid | ok=false | 事实卡 任务 v1：travelcondition 用 rppersec | 任务 v1：travelcondition 不能用 rppersec → E_MISSION1_TRAVEL_RPPERSEC；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-selector-ref` | invalid | ok=false | 事实卡 任务 v1：nextcheckpoint 引用不存在的 checkpoint | 任务 v1：nextcheckpoint 引用不存在的检查点 → E_MISSION1_CP_REF；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-selector-type` | invalid | ok=false | 事实卡 任务 v1：selectortype 非法 | 任务 v1：selectortype 非法 → E_MISSION1_SELECTOR_TYPE；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-dup-id` | invalid | ok=false | 事实卡 任务 v1：id 重复 | 任务 v1：zone id 重复 → E_MISSION1_DUP_ID；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-subcond-id-space` | invalid | ok=false | 事实卡 任务 v1：subconditions.id 含空格 | 任务 v1：subconditions.id 含空格 → E_MISSION1_SUBCOND_ID；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `invalid/mission-v1-checkpoints-empty` | invalid | ok=false | 事实卡 任务 v1：checkpoints 为空 | 任务 v1：checkpoints 为空 → E_MISSION1_CHECKPOINTS_EMPTY；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST |
| `valid/warn-coord-placeholder-sphere` | valid | ok=true | 阶段 2：占位坐标（sphere）出警告 | 阶段 2：球形区域坐标全 0（占位）出警告并进 needsInGame → W_COORD_PLACEHOLDER、W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_COORD_UNTESTED |
| `valid/warn-coord-placeholder-cylinder` | valid | ok=true | 阶段 2：占位坐标（cylinder）出警告 | 阶段 2：圆柱区域坐标全 0（占位）出警告并进 needsInGame → W_COORD_PLACEHOLDER、W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_COORD_UNTESTED |
| `valid/warn-coord-placeholder-cuboid` | valid | ok=true | 阶段 2：占位坐标（cuboid）出警告 | 阶段 2：长方体区域坐标全 0（占位）出警告并进 needsInGame → W_COORD_PLACEHOLDER、W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_COORD_UNTESTED |
| `valid/warn-coord-placeholder-script` | valid | ok=true | 阶段 2：占位坐标（脚本）出警告 | 阶段 2：dropItem 脚本坐标全 0（占位）出警告并进 needsInGame（区域坐标是真实值） → W_COORD_PLACEHOLDER、W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_COORD_UNTESTED |
| `valid/needs-numeric-bool` | valid | ok=true | 阶段 2：数值状态当布尔用进 needsInGame | 阶段 2：数值状态 Detection 直接当布尔用 → needsInGame（推荐写 Detection<阈值） → W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_MISSION1_NUMERIC_BOOL |
| `valid/needs-numeric-bool-negated` | valid | ok=true | 阶段 2：取反的数值状态进 needsInGame | 阶段 2：数值状态取反 !Detection → needsInGame（布尔形式是否生效未实测） → W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST、N_MISSION1_NUMERIC_BOOL |
| `valid/ok-numeric-compare` | valid | ok=true | 阶段 2：数值状态的比较写法是干净的正例 | 阶段 2：数值状态用比较写法 Detection<0.5，不出 numeric-bool 提示 → W_DEP_HOST_NOT_DECLARED；需进游戏：N_CONTENT_HOST、N_CONTENT_PLAYTEST；不发：W_COORD_PLACEHOLDER；不发（needsInGame）：N_MISSION1_NUMERIC_BOOL |

## DLL 夹具

带插件的用例里的 `hello.dll` / `other.dll` 是真实编译的最小 BepInEx 6 IL2CPP 插件（2026-12-08 起替换了原先的伪造字节），
由 examples/plugin-hello/src/ 的 MIT 源码改常量编译：A = `com.example.hello` / "SFM2 Hello" / 1.0.0（AssemblyName `hello`），
B = `com.example.other` / "Other" / 1.0.0（AssemblyName `other`）。重建方法与 SHA-256 见 [`_fixtures/README.md`](_fixtures/README.md)；
构建产物（bin/obj）不入库——build.ps1 在仓库外的临时目录构建，只把最终 DLL 字节写进用例目录。
