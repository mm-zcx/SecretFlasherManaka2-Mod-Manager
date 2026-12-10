# 启动器原型（issue #10）：部署 + 依赖冲突检测 + 还原纯原版

> 这是一次性原型（HITL），用来回答：**用已选定的技术栈，能不能做出「部署（链接）+ 依赖冲突检测 + 从原版基线还原」的最小可用闭环。**
> 技术栈按 #12 决策：C# 10 / net6.0 / 三层结构里的前两层（核心类库 + 命令行），只读 DLL 元数据，目录联接 + 文件符号链接部署，状态是 JSON 文件，构建只用 dotnet CLI。
> NuGet 依赖只有一个：**JsonSchema.Net 6.0.3**（MIT，仍以 net6.0 为目标），用来按仓库里的 `schemas/mod-json/v1.schema.json` 校验 mod.json；选择理由见 §2。
> 规格出处：`docs/specs/launcher-requirements-v1.md`（M1、M4、M5、M6、M7、M12、M13、M16）、`docs/specs/mod-json-v1.md`（§3 字段、§4 文件类型白名单、§6 校验分工）、issue #16 的规则表决策、issue #3 交叉核对。
> 验收记录见仓库外的 `RESULT.md`（路径见文末）。

## 1. 结构

```
prototypes/launcher/
├─ Sfm2.Launcher.Core/            核心类库（纯逻辑，不依赖控制台）
│  ├─ ModManifest.cs              mod.json 的模型 + ManifestLoader（导入校验的顺序：预检 → Schema → 清单层条款）
│  ├─ ValidationSupport.cs        严格 JSON 读取（UTF-8 / 拒绝 BOM / 重复键）、文件类型白名单表、bundle 文件头、PNG 结构、版本范围写法
│  ├─ SchemaValidator.cs          调 JsonSchema.Net 按 v1.schema.json 校验；把库的判定过滤成与 skill 校验器同名的 E_SCHEMA_* 错误码
│  ├─ ManifestRules.cs            清单层里 Schema 表达不了的条款（mod-json-v1 §3 / §6）
│  ├─ PackageInspector.cs         文件层：plugins 与 DLL 元数据核对、content 路径 / 文件类型 / bundle / icon / 落点
│  ├─ Findings.cs                 校验结论：错误 / 警告 / 备注 + 稳定错误码（与 skill 校验器同名，见 §6）
│  ├─ SemVer.cs                   SemVer 2.0 解析 / 比较 / 版本范围（^ ~ >= > <= < = 精确 通配）
│  ├─ SrmMetadataReader.cs        只读 DLL 元数据：BepInPlugin(GUID/名称/版本)、BepInDependency(GUID/最低版本/硬软)
│  ├─ ContentFormats.cs           mod-json-v1 §4 内容格式对照表（落点 / 粒度 / 宿主 GUID / 冲突键）
│  ├─ rules.json                  内置规则表（#16：通用规则 + 已知冲突对，附来源）
│  ├─ Rules.cs                    规则表加载与匹配
│  ├─ GameScanner.cs              扫描游戏副本：非受管插件 / 内容 / 外来链接（只读）
│  ├─ DependencyChecker.cs        全量依赖与冲突检查（#16 三档规则的判定）
│  ├─ Deployer.cs                 建链接（mklink）、特权探测、落点被占拒绝、撤下链接
│  ├─ PristineRestore.cs          对照基线列出多余条目、逐项确认删除、独立复核清单与哈希
│  ├─ LauncherHome.cs             目录约定、settings / 台账 / 状态文件的读写
│  └─ LauncherService.cs          命令编排：导入 / 启用 / 禁用 / 卸载 / 撤下全部 / 还原
└─ Sfm2.Launcher.Cli/
   ├─ Program.cs                  命令行入口（薄）：参数解析、调用核心类库、打印、退出码
└─ README.md
```

Schema 文件不在本目录复制一份：构建时从仓库 `schemas/mod-json/v1.schema.json` 拷到输出目录 `schemas/mod-json/v1.schema.json`（`Sfm2.Launcher.Core.csproj` 里的 `None Include … Link … CopyToOutputDirectory`），运行时默认读程序目录下这一份。

没有第三层界面：本原型不做 WPF，命令行就是界面。

## 2. 构建

需要 .NET SDK 6（本机 6.0.428）。第一次构建要联网还原 NuGet 包（之后走本机缓存）。

```bash
dotnet build prototypes/launcher/Sfm2.Launcher.Cli/Sfm2.Launcher.Cli.csproj -c Release -o <BUILD>
# 产物：<BUILD>/sfm2-launcher.exe、Sfm2.Launcher.Core.dll、rules.json、schemas/mod-json/v1.schema.json，
#       以及 JsonSchema.Net 6.0.3 及其传递依赖（Json.More.Net 2.0.0、JsonPointer.Net 4.0.0、Humanizer.Core 2.14.1、System.Text.Json 8.0.0）
dotnet list <BUILD 所在工程> package --vulnerable    # 验收时跑过：没有易受攻击的包
```

不要在仓库里留 `bin/`、`obj/`（已加进 .gitignore）。原型验收时把产物放到仓库外。

**为什么是这个包**（#12 决策：先尽量零依赖；避不开时只允许仍支持 net6.0、MIT 的包）：

- 规格要求按 `v1.schema.json` 校验（draft 2020-12，含 `$defs`、`allOf` + `if/then/else`、`uniqueItems`、`propertyNames`、`anyOf`），.NET 6 自带的 System.Text.Json 没有校验器；第一版手写的等价检查已经和 Schema 漂移过（#3 交叉核对第二轮 B12、第三轮核对）。
- JsonSchema.Net 6.0.3（json-everything，MIT）是仍以 net6.0 为目标的最后一个大版本，对 draft 2020-12 全支持；探针记录见 `docs/research/probe-jsonschema-net.md`（纯 Schema 判定与 Python jsonschema 98/101 一致，3 条差异全在解析层，由三项预检补上）。最新的 9.7.1 的传递依赖（System.Collections.Immutable 11 等）面向 net10，net6.0 上有「doesn't support net6.0」官方警告，不采用。

## 3. 目录约定

| 占位符 | 含义 | 原型验收时的实际位置 |
|---|---|---|
| `<HOME>` | 启动器安装位置：mod 库 + 状态 | `<工作目录>/home` |
| `<GAME>` | 一次性游戏副本（已改装） | `<工作目录>/game/SecretFlasherManaka v1.1.3` |
| `<BASELINE>` | 原版基线目录（只读，永不写） | 原版安装目录 |
| `<PKG>` | `<工作目录>/packages/<包名>`（标准包目录，含 mod.json） |
| `<BUILD>` | 构建输出目录 | `<工作目录>/build` |

`<HOME>` 里的内容（M13：每个 mod 一个状态文件 + 一份台账，不设数据库）：

```
<HOME>/
├─ settings.json          记住 <GAME>、界面语言（原型只有 zh-CN 文案）
├─ mods/<id>/<version>/   导入时整包拷贝入库（包原目录之后可以删）
└─ state/
   ├─ <id>.json           该 mod 的状态：disabled / enabled / blocked、被阻断原因、一键启用提示、声明摘要、内容事实、导入时的警告
   └─ ledger.json         部署台账：每条 = 类型(junction|symlink|directory) + 路径 + 目标 + 所属 mod + 创建时间
```

启动器只会往 `<GAME>` 的三个根写入：`BepInEx/plugins/`、`CustomMissions/`、`CustomMissions2/`。

## 4. 命令

```
sfm2-launcher [--home <HOME>] [--game <GAME>] [--game-version <版本>] [--rules <rules.json>] [--schema <v1.schema.json>] <命令> [参数]
```

- `--game` 给一次后会记在 `settings.json`。
- `--game-version <版本>`：本机游戏版本，只用于 `gameVersions` 的警告（`W_GAMEVERSIONS_LACKS_LOCAL`）；也可以用环境变量 `SFM2_GAME_VERSION`（与 skill 校验器同名），`--game-version` 优先。默认空 = 不比对 `gameVersions`、不发这条警告（#3 定案 L4：启动器不内置任何游戏版本，也不自动探测）；不记进 `settings.json`。
- `--schema` 指定 mod.json 的 JSON Schema；不写时依次找：环境变量 `SFM2_LAUNCHER_SCHEMA` → 程序目录下 `schemas/mod-json/v1.schema.json`。都找不到或读不出 → 工具自身失败（`E_TOOL_SCHEMA`，退出码 2），不会退回手写检查。
- 所有命令：简体中文输出 + 证据友好的稳定关键字（如 `LINK_CREATED`、`LANDING_DUP`、`REJECTED`），校验结论每行带错误码（§6），末行 `RESULT: OK | BLOCKED | FAIL | TOOL_FAIL`。

退出码（按 #3 交叉核对的定案）：

| 退出码 | 含义 | 例子 |
|---|---|---|
| 0 | 成功（含「只报告」的命令） | 导入成功、检查完成 |
| 1 | 有错误：校验不过、操作被拒绝 | mod.json 有错误、启用时依赖冲突、还原时仍有待确认条目 |
| 2 | 工具自身失败（`RESULT: TOOL_FAIL`，每条带 `E_TOOL_*` 码） | 用法错（`E_TOOL_ARGS`：没给命令、缺 `--home`、选项缺少值、未知命令）、`--game` 给的游戏目录不存在（`E_TOOL_ENV`）、Schema 找不到或读不出（`E_TOOL_SCHEMA`）、读 mod.json 时系统 I/O 失败（`E_TOOL_IO`）；只有内部异常不带码 |
| 3 | 阻断：命令没做成，但不是校验错误 | 启用时依赖缺失或未启用 → 未部署、标「无法生效」 |

| 命令 | 做什么 | 关键输出 |
|---|---|---|
| `doctor` | 体检（只读）：运行时、是否提权、能否建文件符号链接、三个根、BepInEx 6/5、库里与非受管数量、本机游戏版本（取自 `--game-version`） | `PRIVILEGE file-symlink=yes/no` / `GAME_VERSION` |
| `import <PKG> [--yes]` | 校验（§5、§6）→ 拷贝入库 → 写状态文件（`disabled`）→ 全量检查（只报告） | `IMPORTED` / `IMPORT_SKIPPED` / `REPLACE` / `STATE_WRITTEN` |
| `enable <id> [--with-deps]` | 全量检查；有「错误」→ 拒绝本次操作、启用集合不变；通过 → 建链接、写台账。被依赖阻断 → 不部署、标 `blocked`（无法生效，退出码 3）。`--with-deps` = 一键启用库里已导入但未启用的依赖 | `REJECTED` / `ENABLED` / `LINK_CREATED` / `DEPS_ENABLED` |
| `disable <id>` | 撤下该 mod 的链接并从启用集合移除（检查有错只报告，不拒绝） | `DISABLED` / `LINK_REMOVED` |
| `uninstall <id> [--yes]` | 撤下 + 删库里的目录 + 删状态文件 | `UNINSTALLED` |
| `list` | 受管 mod：版本、状态、部署时间、被阻断原因与提示、链接 | `MOD id= … status=` |
| `unmanaged` | 未接管清单：GUID / DLL 文件名 / 版本 / 路径（副本里原本就有的） | `UNMANAGED kind= guid= dll= version= path=` |
| `check` | 全量依赖与冲突检查（只报告，并刷新状态文件里的被阻断原因） | `[错误]/[警告]/[提示] <代码> mods=…` |
| `dllinfo <dll>...` | 诊断：只读打印 DLL 里的 BepInPlugin / BepInDependency（不需要 --home） | `PLUGIN guid= version=` / `DEPENDS_ON` |
| `schemadump <mod.json>...` | 诊断：打印 Schema 库对某个 mod.json 的原始判定（实例位置 / schema 内位置 / 关键字）与过滤后的错误码；用来核对 Schema 文件改版后的影响（不需要 --home，只读） | `DETAIL inst= eval= kw=` / `FINDING <错误码>` |
| `remove-all [--yes]` | 撤下全部 mod：只删台账里的自建链接与自建目录；所有状态置 `disabled` | `REMOVE_ALL removed= ledgerEntries=` |
| `restore-pristine --baseline <BASELINE> [--yes] [--verify-hashes]` | 还原纯原版：先撤下全部 mod → 对照基线清单列出多出来的条目 → 逐项确认后删除（不拷贝、不覆盖）→ 复核；`--verify-hashes` 再对基线内每个文件算 SHA-256 比对 | `MANIFEST` / `[待确认] EXTRA` / `REMOVED` / `VERIFY` / `RESTORED` |

## 5. 导入校验（M1、M16；mod-json-v1 §6）

导入时按下面的顺序查，**任一层有错误就拒绝导入**；警告不拦，写进状态文件，`list` 能看到。清单层有错时文件层照样查完，一次给全问题（与 skill 校验器一致）。

1. **找文件**：包目录里没有 `mod.json` → `E_MANIFEST_MISSING`。
2. **三项预检 + 大小 + 语法**（`ValidationSupport.cs`，调 Schema 库之前）：严格 UTF-8 解码、无效字节报错；拒绝 BOM（`E_MANIFEST_ENCODING`）；> 64 KB（`E_MANIFEST_SIZE`）；JSON 语法（`E_MANIFEST_JSON`）；重复键（`E_MANIFEST_DUP_KEY`，报了继续查，重复键按「后者覆盖」理解，与 Python `json.loads` 一致）；根不是对象（`E_MANIFEST_ROOT`）。系统 I/O 失败不是包的问题 → `E_TOOL_IO`（工具自损，退出码 2）。
3. **Schema**（`SchemaValidator.cs`，JsonSchema.Net 6.0.3 + `v1.schema.json`）：错误码 = `E_SCHEMA_` + 关键字大写（`E_SCHEMA_REQUIRED` / `PATTERN` / `ENUM` / `CONST` / `TYPE` / `MINLENGTH` / `MAXLENGTH` / `MINITEMS` / `MAXITEMS` / `MINPROPERTIES`）。与参考实现（Python jsonschema）一样：根级 `required` / `anyOf` 与所有 `uniqueItems` 不在这里报（由第 4 步报更准的码），`anyOf` 子模式不下钻；另外 JsonSchema.Net 会把「条件不成立」的 `if` 内部失败也列出来，这里按 Python 的语义把它们滤掉，只保留 `then` / `else` 里的错误。
4. **清单层条款**（`ManifestRules.cs`，Schema 表达不了的）：根级必填分三档（缺 `explicitContent` / `saveRisk` 单独报红线码；其它缺 → `E_SCHEMA_REQUIRED`）；未知字段；四个字符串数组与 depends / conflicts 的 GUID 不重复；`primaryTag ∈ tags`；`plugins` 与 `content` 不能都是空数组；name 每语言 ≤ 64 字符、要有 zh-CN 或 en；语言码规范写法；gameVersions 含本机版本（版本来自 `--game-version` / `SFM2_GAME_VERSION`，没给就不查）；depends 的版本范围写法；单包自环；conflicts 自相矛盾；depends 指向包外插件。
5. **文件层**（`PackageInspector.cs`）：
   - `plugins[]`：`path` 必须指到 DLL（文件，或含 DLL 的目录）；**以 DLL 为准**：声明的 GUID 与版本必须与 DLL 元数据里的 BepInPlugin 一致；DLL 的每个**硬依赖**必须出现在 `depends` 且版本范围盖得住最低版本（软依赖只警告）；同一 GUID 出现在多个 DLL → 错误；包内插件互相硬依赖成环 → 错误。
   - `content[]`：`path` 存在、文件 / 目录种类与格式相符；`sfmpoc-map` 的 `map.json` 必须有且 `id = name`，`more-actions` 必须有 `action.json` 且目录名 = `name`；**独立动作包**（声明了 `more-actions` 内容且 `plugins[]` 为空，L25）的 `action.json` 顶层必须是非空字符串键 `bundle` 或 `clipAsset`（键名不分大小写），否则 MoreActions 宿主静默跳过、报 `E_MORE_ACTIONS_INERT` 拒绝导入（自带插件 DLL 的 Bicycle 型包不查 `action.json` 内部）；包内落点（§4 对照表）不重复。
   - 文件：文件名不在该格式的白名单里 → 错误（`plugins/` 下另有插件目录白名单，含 `.dll` `.pdb` `.toml` 等，`.bytes` 不在清单里）；`.bundle` 文件头：签名不是 `UnityFS`、头解析不了、size 字段 ≠ 文件大小 → 错误，格式版本 ≠ 8 或修订号不在已知列表 → 警告；`.json` 必须可解析；`icon.png` 必须是结构完好的 PNG。
   - 警告：`plugins.path` 目录里有多个 DLL、`plugins/` 下有未声明的 DLL（导入照常成功，BepInEx 会加载它）、系统垃圾文件、包里未被引用的文件、带资源却无 README、目录名 / 文件名与 `name` 不同、v1 与 v2 同时存在、声明了内容格式却没在 depends 里写宿主、独立动作包（`more-actions` 且 `plugins[]` 为空，L26）带 `W_CONTENT_MANUAL_INSTALL`。

**不查的**（M16：只由 skill 校验器查）：任务 v1 JSON 的字段级规则（`E_MISSION1_FIELD` 等）、坐标占位（`W_COORD_*`）、任务文本里的成人状态词（`W_REDLINE_EXPLICIT_SUSPECT`）。启动器对任务 v1 文件只查文件层（编码 / 大小 / 语法 / 重复键 / 根是对象），码名与参考实现相同（`E_MISSION1_JSON` 等）。

其它导入规则不变：只支持目录形式的包，不支持 zip。同 id 更低版本直接拒绝；同版本已在库 → 跳过；更高版本 → 需确认后替换。

## 6. 错误码对照（启动器 ↔ skill 校验器）

码名与 `.agents/skills/sfm2-mod-kit/references/error-codes.md` 同名，两边的判定按 mod-json-v1 §6 对齐。对齐程度用仓库的用例集核对过七轮：第六轮（定稿 107 条，skill 0.2.5）为 **MATCH 76 / MISMATCH 0 / NO_CHECK 31**（NO_CHECK 全是 M16 规定只由 skill 查的内容内部规则；valid 41/41 导入成功，invalid 46 条拒绝且错误码恰好相等，另 20 条只因为任务 v1 字段级规则而 invalid），当时 75 个启动器码在登记表全部已列（含义 / 发出方有出入 3 处记在仓库外 `cases-check6/registry-gap.md`，记录见 `cases-check6/RESULT.md`，`cases-check3\`–`cases-check5\` 保留作对照）。第七轮实现定案 L25/L26 后的正式核对结果为：107 条用例 **MATCH 75 / MISMATCH 1（仅 `valid/more-actions-config`，因 skill 侧 `#19` 阶段 1d 尚未同步）/ NO_CHECK 31 / 0 notWarnings 违规**；登记表核对 **77 个启动器码 vs 122 登记码**，仅缺新增的 `E_MORE_ACTIONS_INERT` 与 `W_CONTENT_MANUAL_INSTALL`（待 `#19` 1d 补表），0 级别/发出方冲突（记录见仓库外 `cases-check7/RESULT.md` 与 `cases-check7/registry-gap.md`）。

**两边同名、同级别**（启动器按这些码发，判定与参考实现一致）：

| 层 | 错误（拒绝导入 / 拒绝操作） | 警告（导入成功，记进状态文件） |
|---|---|---|
| 文件 | `E_MANIFEST_MISSING` `E_MANIFEST_ENCODING` `E_MANIFEST_SIZE` `E_MANIFEST_JSON` `E_MANIFEST_DUP_KEY` `E_MANIFEST_ROOT` `E_MANIFEST_DUPLICATE` `E_MANIFEST_NAME_LENGTH` | `W_MANIFEST_UNKNOWN_FIELD` `W_NAME_LANG_MISSING` `W_LANG_CASE` `W_GAMEVERSIONS_LACKS_LOCAL` |
| Schema | `E_SCHEMA_REQUIRED` `E_SCHEMA_PATTERN` `E_SCHEMA_ENUM` `E_SCHEMA_CONST` `E_SCHEMA_TYPE` `E_SCHEMA_MINLENGTH` `E_SCHEMA_MAXLENGTH` `E_SCHEMA_MINITEMS` `E_SCHEMA_MAXITEMS` `E_SCHEMA_MINPROPERTIES` | — |
| 清单条款 | `E_TAG_PRIMARY_NOT_IN_TAGS` `E_EMPTY_NO_PLUGIN_NO_CONTENT` `E_REDLINE_EXPLICIT_MISSING` `E_REDLINE_SAVERISK_MISSING` `E_DEP_VERSION_RANGE_INVALID` `E_DEP_CYCLE` | `W_DEP_EXTERNAL` `W_DEP_CONFLICT_SELF` |
| 插件 | `E_PLUGIN_PATH_MISSING` `E_PLUGIN_PATH_NOT_DLL` `E_PLUGIN_GUID_MISMATCH` `E_PLUGIN_VERSION_MISMATCH` | `W_PLUGIN_DIR_MULTIPLE_DLL` `W_PLUGIN_UNDECLARED_DLL` |
| 内容 | `E_CONTENT_PATH_MISSING` `E_CONTENT_PATH_KIND` `E_CONTENT_FILE_MISSING` `E_CONTENT_NAME_MISMATCH` `E_CONTENT_CONFLICT_KEY` `E_CONTENT_JSON` `E_CONTENT_ENCODING` | `W_CONTENT_NAME_DIFFERS` `W_DEP_HOST_NOT_DECLARED` `W_CONTENT_HOST_GUID_UNKNOWN` `W_MISSION_V1_V2_BOTH` |
| 文件类型 / 资源 | `E_FILETYPE_NOT_ALLOWED` `E_BUNDLE_HEADER`（签名不是 UnityFS、头解析不了、size 字段 ≠ 文件大小；负责人定案 L13） `E_ICON_INVALID`（结构检查：签名 / IHDR / 逐块 CRC / IEND，不做像素级解码） | `W_BUNDLE_HEADER_MISMATCH`（格式版本 ≠ 8 或引擎修订不在已知列表；L13） `W_FILETYPE_SYSTEM_JUNK` `W_PACK_UNREFERENCED_FILE` `W_ICON_SIZE` `W_REDLINE_ASSETS_PROVENANCE` `W_REDLINE_NO_README` `W_REDLINE_SAVERISK_FALSE` |
| 任务 v1 文件层 | `E_MISSION1_ENCODING` `E_MISSION1_SIZE` `E_MISSION1_JSON` `E_MISSION1_DUP_KEY` `E_MISSION1_ROOT` `E_MISSION1_IO` | — |

**同名但判定依据不同**：

| 码 | 级别 | 参考实现（纯 Python，不读元数据） | 启动器（读 DLL 元数据） |
|---|---|---|---|
| `W_PLUGIN_DLL_DEP_UNDECLARED` | 警告 | DLL 字节里出现**别的**已知插件的 GUID（宿主插件，或本包里的另一个插件；不含它自己的 GUID）而 `depends` 没写；字节扫描分不清硬 / 软，两种都报 | 只在 DLL 元数据里是**软依赖**（`BepInDependency` 的 `SoftDependency = 2`）且 `depends` 没写时发；硬依赖没写走下面的 `E_PLUGIN_HARD_DEP_UNDECLARED`。原名 `W_PLUGIN_HARD_DEP_HEURISTIC`，skill 0.2.4 改成现名，语义不变 |

**启动器独有的码**（参考实现没有对应判定，或因为启动器能读 DLL 元数据而更严）：

| 码 | 级别 | 含义 |
|---|---|---|
| `E_PLUGIN_HARD_DEP_UNDECLARED` | 错误 | DLL 元数据里的硬依赖（`HardDependency = 1`，不写 flags 也是它）没写进 `depends`（以 DLL 为准，#6 补充决定、mod-json-v1 §6.7） |
| `E_DEP_RANGE_EXCLUDES_DLL_MIN` | 错误 | `depends` 的版本范围盖不住 DLL 里写的最低版本 |
| `E_PLUGIN_GUID_DUP` | 错误 | 同一插件 GUID 出现在多个 DLL |
| `W_PLUGIN_DLL_UNREADABLE` | 警告 | 声明过的 DLL 读不出 .NET 元数据 |
| `E_MORE_ACTIONS_INERT` | 错误 | 独立动作包（声明 `more-actions` 且 `plugins[]` 为空，L25）的 `action.json` 顶层既无有效 `bundle` 也无 `clipAsset` 键（非对象根、缺键或空值均拒导）；MoreActions 宿主会静默跳过、装了也不生效 |
| `W_CONTENT_GATE_UNVERIFIED` | 警告 | 内容格式的闸门没通过，本版只导入不部署（部署层的概念，不属于包校验规范） |
| `W_CONTENT_MANUAL_INSTALL` | 警告 | 独立动作包（声明 `more-actions` 且 `plugins[]` 为空，L26）v1 不自动部署，须手动放到 MoreActions 插件目录下的 `Actions/<name>/`（`import`、`enable` 与已启用状态下的 `list` 都会输出） |
| `E_TOOL_IO` | 工具自损（退出码 2） | 读 mod.json 时系统 I/O 失败：不是包的问题，是启动器自己没读成 |
| `E_TOOL_ARGS` | 工具自损（退出码 2） | 命令行用法错：没给命令、缺 `--home`、全局选项缺少值、命令参数不足、未知命令 |
| `E_TOOL_ENV` | 工具自损（退出码 2） | `--game` 给的游戏副本目录（或 `settings.json` 里记的那个）不存在。启动器不从环境变量读游戏目录；它读的环境变量只有 `SFM2_GAME_VERSION` 与 `SFM2_LAUNCHER_SCHEMA` |
| `E_TOOL_SCHEMA` | 工具自损（退出码 2） | mod.json 的 JSON Schema 找不到或读不出（`--schema` / 环境变量 / 程序目录三处都没有，或文件不是合法的 Schema） |
| `N_PLUGIN_NATIVE_DLL` `N_PLUGIN_DLL_UNREADABLE` | 备注 | 非 .NET 的原生 DLL / 读不出元数据的未声明 DLL：不参与插件 GUID 与依赖判断（登记表第六轮起已列） |

工具自损（`E_TOOL_*`，退出码 2，末行 `RESULT: TOOL_FAIL`）的意思是「启动器自己没做成这件事」，不是包的问题：输出行是 `[错误] TOOL <码> <说明>`。登记表里这一级的名字是「工具」，指同一件事。

与参考实现仍然不同的地方：

- 参考实现用字节搜索判 GUID / 版本 / 依赖，启动器用 DLL 元数据，所以上面「启动器独有的码」在 skill 侧没有对应；反过来 `N_PLUGIN_DEPS_UNREAD`（进游戏看 Chainloader 日志）这类备注启动器不需要发。
- 参考实现查任务 v1 的字段级规则（`E_MISSION1_FIELD` 等）、坐标占位、任务文本里的成人状态词；启动器按 M16 不查（见 §5 末尾）。

**修正记录**（原型过程中发现并修掉的问题，按时间）：

| 问题 | 现象 | 修正 |
|---|---|---|
| BepInDependency 软 / 硬依赖枚举值记反 | `SrmMetadataReader.cs` 原来按「HardDependency = 2」实现，`dllinfo` 对软依赖打印 `soft=no flags=2`；`PackageInspector.cs` 因此把软依赖当硬依赖（会强制 `depends` 声明）、把显式 flags=1 的硬依赖当软依赖（只警告不拦） | 按游戏自带的 BepInEx.Core 6.0.0.0 核对：`HardDependency = 1`、`SoftDependency = 2`。`SrmMetadataReader.cs`（默认值与 `IsSoft`）、`PackageInspector.cs`（软依赖未声明只警告）两处改掉；`DependencyChecker.cs` / `GameScanner.cs` 不使用这个字段（「无法生效」只看清单 `depends`），无需改。验收脚本加了 0c（`dllinfo` 的软硬判定）与 4a2（软依赖包导入成功 + 警告）两步 |
| 事实更正：Bicycle → MoreActions 是软依赖 | 真实的 SFM.Bicycle 1.1.0 对 `local.sfm.moreactions` 写的是 `SoftDependency`（`flags=2`、无最低版本），BepInEx 缺 MoreActions 也会加载它 | issue #10 票面与第一轮验收里「Bicycle 硬依赖 MoreActions」的说法不成立；「depends 须覆盖硬依赖」改用自制夹具 `mm-zcx.sfm2-harddep`（两条真硬依赖）验证。P4 的 Bicycle 包 mod.json 仍声明 depends，启用流程（阻断 → 一键启用依赖）不受影响 |
| 声明 GUID 不符时多发一条警告 | `plugin-guid-mismatch` 用例：报了 `E_PLUGIN_GUID_MISMATCH` 之外还对同一 DLL 发 `W_PLUGIN_UNDECLARED_DLL`（用例的 notWarnings 不许发） | 只对「已匹配的 DLL 里还藏着别的插件」才发这条警告（`PackageInspector.cs`） |
| depends 里的 `"version": null` 让工具崩溃 | 报 `TOOL mod.json 的值无法转成 JsonNode`、退出码 2 | `SchemaValidator.cs`：JSON null 直接对应 JsonNode 的 null；现在是 `E_SCHEMA_TYPE`（退出码 1） |
| 手写等价检查与 Schema 漂移 | 第三轮之前没有真正的 Schema 校验器，`content.path` 在 `plugins/` 下、`authors` 重复、目录含多个 DLL 等判定与规范不一致 | 改用 JsonSchema.Net 6.0.3 + 仓库的 `v1.schema.json`，条款层按 mod-json-v1 §6 重写（第三轮） |
| 还原清单把外来联接算成文件 | 第一轮验收里副本文件数 533 ≠ 532，多出的 1 条是降权测试留下的目录联接 | `PristineRestore.cs`：重解析点单独计数（`extraLinks`），不穿入 |
| 码改名：`W_PLUGIN_HARD_DEP_HEURISTIC` → `W_PLUGIN_DLL_DEP_UNDECLARED` | 旧名字不副实（启动器只在 DLL 元数据里是软依赖时才发，不是启发式） | skill 0.2.4 改名，启动器同步（`PackageInspector.cs` 的字面量与 README §6），语义不变 |
| `E_TOOL_IO` 的退出码 | 原来按包校验错误处理：RESULT: FAIL、退出码 1；登记表把它定为「工具」级 | 改成工具自损：RESULT: TOOL_FAIL、退出码 2（`ModManifest.cs` 抛 `LauncherException`） |
| 本机游戏版本写死 1.1.3 | 导入时固定按 1.1.3 比对 `gameVersions`、发 `W_GAMEVERSIONS_LACKS_LOCAL`，与 #3 定案 L4（版本由外部给）不符 | 改成只从 `--game-version` 或环境变量 `SFM2_GAME_VERSION` 取，默认空 = 不比对、不警告（`ValidationSupport.cs`、`ManifestRules.cs`、`LauncherService.cs`、`Program.cs`）；验收脚本第 0d 步与用例 `warn-gameversion` 覆盖 |
| 工具自损路径不带码 | 用法错、游戏目录不存在、Schema 找不到只打印 `TOOL <文字>`，登记表没法机检 | 补 `E_TOOL_ARGS` / `E_TOOL_ENV` / `E_TOOL_SCHEMA`（`LauncherException` 带上 `Code`，`Program.cs` 里直接打印的用法错也带码），都是退出码 2 |
| `more-actions` 独立动作包误部署且不拦无用 `action.json` | 以前把含 `plugins/...` 内容路径的包一律联接到 `BepInEx/plugins/<id>`，但反编译确认 MoreActions 1.7.1 只扫自身 `Actions/` 且会静默跳过缺 `bundle`/`clipAsset` 的 `action.json` | 第七轮按定案 L25/L26 修正：独立动作包（`more-actions` 且 `plugins[]` 为空）缺有效 `bundle`/`clipAsset` 报 `E_MORE_ACTIONS_INERT` 拒导；有效独立包在 `import`/`enable`/`list` 发 `W_CONTENT_MANUAL_INSTALL`，`enable` 不建 `BepInEx/plugins/<id>` 与 `more-actions` 链接（仍检查宿主硬依赖、混装其它格式仍部署）；`plugins[]` 非空的 Bicycle 型照旧联接且不发上述码 |
## 7. 启用、检查、部署、还原（照规格）

**启用与检查**（M5、#16 三档规则）
- 每次导入 / 启用 / 禁用后做全量检查；启用是「检查通过才建链接」。
- 错误（拒绝本次操作、启用集合保持操作前）：依赖成环、同落点、同插件 GUID、清单 `conflicts`、加载器互斥（SfmPoC × SFM_CustomStage、Custom Missions 1.x × v2）、跨包 stageType 重复、落点已被非台账内容占用。
- 警告（可继续）：已知冲突对、场景同名、同一侧是非受管的互斥 / 冲突、内容格式闸门未通过。
- 提示：非受管内容在场。
- 依赖缺失或版本不符 → 不部署、标「无法生效」(`blocked`，退出码 3)，列出缺的 GUID 与范围；依赖在库未启用 → 同样「无法生效」，并给出「一键启用已导入的依赖」：`sfm2-launcher enable <id> --with-deps`。没有「仍然继续」，也不自动下载。
- 非受管内容（M6）只读、只警告、绝不删，但**参与依赖满足与冲突判断**（例如任务包依赖的宿主插件 `SFM_custom_mission` 就在副本里）。

**部署**（M4）
- 只有 `plugins[]` 非空时才建 `<GAME>/BepInEx/plugins/<id>` 目录联接（`mklink /J`）指向库里的 `plugins/`；内容按对照表：目录 = 联接，单文件（如 `CustomMissions/<name>.json`）= 文件符号链接（`mklink`）。上级目录不存在时由启动器创建并登记为 `directory`。
- **独立动作包**（声明 `more-actions` 且 `plugins[]` 为空，L26）：不建 `BepInEx/plugins/<id>` 联接，也不为 `more-actions` 建任何链接（若同包混有其它已通过闸门的格式如 `custom-missions-v1`，仅部署其它格式）；仍保留对 `local.sfm.moreactions` 宿主的硬依赖检查（`enable --with-deps` 会照常启用并部署 MoreActions 宿主）。独立包启用后 `status=enabled`、台账无该包链接、`list` 显示 `deployed=no` 并输出 `W_CONTENT_MANUAL_INSTALL`。自带插件 DLL 的动作包（Bicycle 型，`plugins[]` 非空）行为不变。
- 特权检测是**实测**：部署前在 `<HOME>` 下试建一个临时文件符号链接、随即删除。不行就提示「需要管理员权限或开启 Windows 开发者模式；启动器不会改用复制。」并失败。目录联接不需要特权。
- 落点已存在且不是本 mod 的台账条目 → 拒绝并回滚本次已建链接。
- 撤下时只删链接本身（先核对目标仍在），再按深度删掉启动器自建且已空的目录。

**还原纯原版**（M7 ②）
- 对照 `<BASELINE>` 的文件清单，把副本里多出来的条目折叠成「最近的基线目录的直接子项」逐项列出、逐项确认（y / N / a）；`--yes` 跳过确认（供自动化）。删除时不穿入重解析点，不拷贝、不覆盖任何基线内文件。基线内缺的文件只报告，不补。

## 8. 规则表 `rules.json`

数据文件，改规则不用改代码；`--rules` 可换一份。内容：加载器互斥对、已知冲突对（附来源）、哪些格式参与 stageType / 场景名判重、已知宿主 GUID 的显示名。匹配键是插件 GUID 或 DLL 文件名（不区分大小写）。

## 9. 已知简化（相对规格）

- 只有命令行，没有界面；文案只有简体中文；`name` 的多语言选择没接到界面语言上。
- 清单层条款（§5 第 4 步）与文件层仍是手写实现，不是数据驱动：Schema 文件改版后，手写部分要跟着改（`schemadump` 可看 Schema 本身会不会报）。
- 按 M16 不查内容内部规则（任务 v1 字段、坐标占位、成人状态词）。
- 导入只认目录，不认 zip；没有下载、没有版本更新检查。
- 本机游戏版本不自动探测（不读游戏目录里的版本信息），要靠 `--game-version` 或环境变量 `SFM2_GAME_VERSION` 给；没给就不查 `gameVersions`。
- 内容格式闸门：只有 `custom-missions-v1/v2`、`sfmpoc-map`、`customstage` 会由启动器按落点自动部署；`more-actions` 仅在自带插件 DLL（`plugins[]` 非空，Bicycle 型）时随 `plugins/` 联接进入游戏，**独立动作包**（`plugins[]` 为空，L26）v1 只做导入校验与依赖检查、不自动部署（发 `W_CONTENT_MANUAL_INSTALL` 提示手动放到 MoreActions 的 `Actions/<name>/`）；`cosplay-*`、`texture-replacer`、`anim-replacer` 在规格里标「待实测」，原型只导入并警告「闸门未通过，不部署」。
- 规则 10（两插件补同一界面类）无法静态判断，未实现。
- 加载器互斥 / 清单冲突的一侧是非受管内容时只出警告（#16 规则 11：非受管只警告不出错误）。
- 还原纯原版不做哈希比对，除非加 `--verify-hashes`（验收脚本另外用独立脚本复核清单与哈希）。
- 没有并发保护、没有日志文件；状态文件写入是「写临时文件再替换」。
- 残留的可空引用编译警告（CS860x）没有清零，不影响运行。
- BepInEx 5 变体未测（本机副本是 BepInEx 6）。

## 10. 原型验收的工作目录（仓库外）

构建产物、游戏副本、mod 库和验收证据都不进仓库。本次验收用的位置：

| 占位符 | 实际位置 |
|---|---|
| `<BUILD>` | `D:\AppPath\sfm2-prototypes\launcher\build\` |
| `<HOME>` | `D:\AppPath\sfm2-prototypes\launcher\home\`（降权验收另用 `home-unpriv\`） |
| `<GAME>` | `D:\AppPath\sfm2-prototypes\launcher\game\SecretFlasherManaka v1.1.3\`（robocopy 自真实副本的一次性副本） |
| `<PKG>` | `D:\AppPath\sfm2-prototypes\launcher\packages\`（P1 mission-pack、P2 plugin-hello、P3 mission-pack-conflict、P4 bicycle / more-actions、反例 harddep / harddep-nodep / bicycle-nodep） |
| `<BASELINE>` | 原版基线目录（只读；实际路径见 RESULT.md） |
| `<EVIDENCE>` | `D:\AppPath\sfm2-prototypes\launcher\evidence\` |

- 验收脚本：`D:\AppPath\sfm2-prototypes\launcher\acceptance.ps1`（`-Tag <标签>`；每次重跑都会重新构建、重新 robocopy 一份干净副本），汇总在 `<EVIDENCE>\acceptance-summary-<标签>.txt`。
- 用例核对（第六轮）：`scripts/run-cases6.sh`（逐条 import，每条全新 home，带 `--game-version 1.1.3`）+ `scripts/classify6.py`（与 `cases.json` 的 expect 对比，含 notWarnings）+ `scripts/cases6-report.py` + `scripts/cases6-result.py`，结果在 `D:\AppPath\sfm2-prototypes\launcher\cases-check6\RESULT.md`、`results.json`、`table.md`（第三至五轮的 `cases-check3\`、`cases-check4\`、`cases-check5\` 保留作对照）。
- 登记表核对（只报告，不改表）：`scripts/registry-gap-data6.py`（取数）+ `scripts/gen-registry-gap6.py` + `scripts/registry-gap6.py`，结果在 `D:\AppPath\sfm2-prototypes\launcher\cases-check6\registry-gap.md`（第五轮的是 `registry-gap-data.py` + `registry-gap.py` → `cases-check5\registry-gap.md`）。
- 验收记录：`D:\AppPath\sfm2-prototypes\launcher\RESULT.md`（每步命令与输出摘要、PASS / FAIL 表、未测清单、发现的问题、对规格的疑问、进游戏验证步骤、第三轮至第七轮的改造与验收记录）。原有验收脚本共 31 步，第六轮（accept10）31/31。
- 第七轮（L25/L26）正式构建、验收与核对产物（仓库外）：构建输出 `D:\AppPath\sfm2-prototypes\launcher\r7\build-impl\`，专项验收脚本 `D:\AppPath\sfm2-prototypes\launcher\r7\acceptance-r7.ps1`（14/14 PASS，含同名占坑目录非受管插件不丢失校验），用例与登记表核对结果见 `D:\AppPath\sfm2-prototypes\launcher\cases-check7\RESULT.md` 与 `D:\AppPath\sfm2-prototypes\launcher\cases-check7\registry-gap.md`（以及总记录 `D:\AppPath\sfm2-prototypes\launcher\RESULT.md`），保持仓库内无 `bin/`、`obj/` 残留。
- 进游戏验证用的 7 个 mod：验收脚本第 E 步留下「干净副本 + P1 + P2」后，跑 `bash scripts/deploy7.sh` 再部署三个盲测任务包与 Bicycle + MoreActions；证据 `<EVIDENCE>\final-*.log`、`final-state7.txt`。
