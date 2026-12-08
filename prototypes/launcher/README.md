# 启动器原型（issue #10）：部署 + 依赖冲突检测 + 还原纯原版

> 这是一次性原型（HITL），用来回答：**用已选定的技术栈，能不能做出「部署（链接）+ 依赖冲突检测 + 从原版基线还原」的最小可用闭环。**
> 技术栈按 #12 决策：C# 10 / net6.0 / 三层结构里的前两层（核心类库 + 命令行），只读 DLL 元数据，目录联接 + 文件符号链接部署，状态是 JSON 文件，构建只用 dotnet CLI，**零 NuGet 依赖**。
> 规格出处：`docs/specs/launcher-requirements-v1.md`（M1、M4、M5、M6、M7、M12、M13、M16）、`docs/specs/mod-json-v1.md`、issue #16 的规则表决策。
> 验收记录见仓库外的 `RESULT.md`（路径见文末）。

## 1. 结构

```
prototypes/launcher/
├─ Sfm2.Launcher.Core/            核心类库（纯逻辑，不依赖控制台）
│  ├─ ModManifest.cs              mod.json 解析 + 校验（§6 与 Schema 里能机检的条款）
│  ├─ SemVer.cs                   SemVer 2.0 解析 / 比较 / 版本范围（^ ~ >= > <= < = 精确 通配）
│  ├─ SrmMetadataReader.cs        只读 DLL 元数据：BepInPlugin(GUID/名称/版本)、BepInDependency(GUID/最低版本/硬软)
│  ├─ PackageInspector.cs         导入时的包检查：声明与 DLL 是否一致、depends 是否覆盖硬依赖、内容路径是否存在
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
   ├─ Program.cs                  命令行入口（薄）：参数解析、调用核心类库、打印
└─ README.md
```

没有第三层界面：本原型不做 WPF，命令行就是界面。

## 2. 构建

需要 .NET SDK 6（本机 6.0.428）。没有 NuGet 依赖，所以不需要网络。

```bash
dotnet build prototypes/launcher/Sfm2.Launcher.Cli/Sfm2.Launcher.Cli.csproj -c Release -o <BUILD>
# 产物：<BUILD>/sfm2-launcher.exe、Sfm2.Launcher.Core.dll、rules.json
```

不要在仓库里留 `bin/`、`obj/`（已加进 .gitignore）。原型验收时把产物放到仓库外。

## 3. 目录约定

| 占位符 | 含义 | 原型验收时的实际位置 |
|---|---|---|
| `<HOME>` | 启动器安装位置：mod 库 + 状态 | `<工作目录>/home` |
| `<GAME>` | 一次性游戏副本（已改装） | `<工作目录>/game/SecretFlasherManaka v1.1.3` |
| `<BASELINE>` | 原版基线目录（只读，永不写） | 原版安装目录 |
| `<PKG>` | 标准包（目录，含 mod.json） | `<工作目录>/packages/<包名>` |
| `<BUILD>` | 构建输出目录 | `<工作目录>/build` |

`<HOME>` 里的内容（M13：每个 mod 一个状态文件 + 一份台账，不设数据库）：

```
<HOME>/
├─ settings.json          记住 <GAME>、界面语言（原型只有 zh-CN 文案）
├─ mods/<id>/<version>/   导入时整包拷贝入库（包原目录之后可以删）
└─ state/
   ├─ <id>.json           该 mod 的状态：disabled / enabled / blocked、被阻断原因、一键启用提示、声明摘要、内容事实
   └─ ledger.json         部署台账：每条 = 类型(junction|symlink|directory) + 路径 + 目标 + 所属 mod + 创建时间
```

启动器只会往 `<GAME>` 的三个根写入：`BepInEx/plugins/`、`CustomMissions/`、`CustomMissions2/`。

## 4. 命令

```
sfm2-launcher --home <HOME> [--game <GAME>] [--rules <rules.json>] <命令> [参数]
```

`--game` 给一次后会记在 `settings.json`。所有命令：简体中文输出 + 证据友好的稳定关键字（如 `LINK_CREATED`、`LANDING_DUP`、`REJECTED`），末行 `RESULT: OK | BLOCKED | FAIL`，退出码 0（OK、BLOCKED）或 1（FAIL）。

| 命令 | 做什么 | 关键输出 |
|---|---|---|
| `doctor` | 体检（只读）：运行时、是否提权、能否建文件符号链接、三个根、BepInEx 6/5、库里与非受管数量 | `PRIVILEGE file-symlink=yes/no` |
| `import <PKG> [--yes]` | 校验 mod.json 与 DLL 元数据 → 拷贝入库 → 写状态文件（`disabled`）→ 全量检查（只报告） | `IMPORTED` / `IMPORT_SKIPPED` / `REPLACE` / `STATE_WRITTEN` |
| `enable <id> [--with-deps]` | 全量检查；有「错误」→ 拒绝本次操作、启用集合不变；通过 → 建链接、写台账。被依赖阻断 → 不部署、标 `blocked`（无法生效）。`--with-deps` = 一键启用库里已导入但未启用的依赖 | `REJECTED` / `ENABLED` / `LINK_CREATED` / `DEPS_ENABLED` |
| `disable <id>` | 撤下该 mod 的链接并从启用集合移除（检查有错只报告，不拒绝） | `DISABLED` / `LINK_REMOVED` |
| `uninstall <id> [--yes]` | 撤下 + 删库里的目录 + 删状态文件 | `UNINSTALLED` |
| `list` | 受管 mod：版本、状态、部署时间、被阻断原因与提示、链接 | `MOD id= … status=` |
| `unmanaged` | 未接管清单：GUID / DLL 文件名 / 版本 / 路径（副本里原本就有的） | `UNMANAGED kind= guid= dll= version= path=` |
| `check` | 全量依赖与冲突检查（只报告，并刷新状态文件里的被阻断原因） | `[错误]/[警告]/[提示] <代码> mods=…` |
| `dllinfo <dll>...` | 诊断：只读打印 DLL 里的 BepInPlugin / BepInDependency（不需要 --home） | `PLUGIN guid= version=` / `DEPENDS_ON` |
| `remove-all [--yes]` | 撤下全部 mod：只删台账里的自建链接与自建目录；所有状态置 `disabled` | `REMOVE_ALL removed= ledgerEntries=` |
| `restore-pristine --baseline <BASELINE> [--yes] [--verify-hashes]` | 还原纯原版：先撤下全部 mod → 对照基线清单列出多出来的条目 → 逐项确认后删除（不拷贝、不覆盖）→ 复核；`--verify-hashes` 再对基线内每个文件算 SHA-256 比对 | `MANIFEST` / `[待确认] EXTRA` / `REMOVED` / `VERIFY` / `RESTORED` |

## 5. 行为要点（照规格）

**导入**（M1、M16、mod-json-v1 §6）
- 校验在 C# 里实现了一份与 Schema 等价的机检：UTF-8 无 BOM、≤64 KB、字段必填与取值、正则（id、semver、语言码、路径不能 `..` / 反斜杠 / 盘符 / 控制字符等）、枚举、数组不重复、`primaryTag ∈ tags`、`plugins` 与 `content` 至少一个非空、包内落点不重复、依赖不成环；警告：未知字段、name 缺英文、gameVersions 不含 1.1.x。
- **生产版应改用真正的 JSON Schema 校验器**（本原型为零 NuGet 依赖手写了等价检查，和 Schema 文件可能随修订漂移）。
- 以 DLL 为准（#6 补充决定）：`plugins[].path` 必须指到 DLL；声明的 GUID 必须能在 DLL 里读到且版本一致；`plugins/` 下未声明的插件 → 错误；DLL 的每个硬依赖（非包内提供）必须出现在 `depends` 且版本范围含最低版本，否则**拒绝导入**。
- 只支持目录形式的包，不支持 zip。同 id 更低版本直接拒绝；同版本已在库 → 跳过；更高版本 → 需确认后替换。

**启用与检查**（M5、#16 三档规则）
- 每次导入 / 启用 / 禁用后做全量检查；启用是「检查通过才建链接」。
- 错误（拒绝本次操作、启用集合保持操作前）：依赖成环、同落点、同插件 GUID、清单 `conflicts`、加载器互斥（SfmPoC × SFM_CustomStage、Custom Missions 1.x × v2）、跨包 stageType 重复、落点已被非台账内容占用。
- 警告（可继续）：已知冲突对、场景同名、同一侧是非受管的互斥 / 冲突、内容格式闸门未通过。
- 提示：非受管内容在场。
- 依赖缺失或版本不符 → 不部署、标「无法生效」(`blocked`)，列出缺的 GUID 与范围；依赖在库未启用 → 同样「无法生效」，并给出「一键启用已导入的依赖」：`sfm2-launcher enable <id> --with-deps`。没有「仍然继续」，也不自动下载。
- 非受管内容（M6）只读、只警告、绝不删，但**参与依赖满足与冲突判断**（例如任务包依赖的宿主插件 `SFM_custom_mission` 就在副本里）。

**部署**（M4）
- `plugins/` → `<GAME>/BepInEx/plugins/<id>` 一条目录联接（`mklink /J`）指向库里的 `plugins/`；内容按对照表：目录 = 联接，单文件（如 `CustomMissions/<name>.json`）= 文件符号链接（`mklink`）。上级目录不存在时由启动器创建并登记为 `directory`。
- 特权检测是**实测**：部署前在 `<HOME>` 下试建一个临时文件符号链接、随即删除。不行就提示「需要管理员权限或开启 Windows 开发者模式；启动器不会改用复制。」并失败。目录联接不需要特权。
- 落点已存在且不是本 mod 的台账条目 → 拒绝并回滚本次已建链接。
- 撤下时只删链接本身（先核对目标仍在），再按深度删掉启动器自建且已空的目录。

**还原纯原版**（M7 ②）
- 对照 `<BASELINE>` 的文件清单，把副本里多出来的条目折叠成「最近的基线目录的直接子项」逐项列出、逐项确认（y / N / a）；`--yes` 跳过确认（供自动化）。删除时不穿入重解析点，不拷贝、不覆盖任何基线内文件。基线内缺的文件只报告，不补。

## 6. 规则表 `rules.json`

数据文件，改规则不用改代码；`--rules` 可换一份。内容：加载器互斥对、已知冲突对（附来源）、哪些格式参与 stageType / 场景名判重、已知宿主 GUID 的显示名。匹配键是插件 GUID 或 DLL 文件名（不区分大小写）。

## 7. 已知简化（相对规格）

- 只有命令行，没有界面；文案只有简体中文；`name` 的多语言选择没接到界面语言上。
- mod.json 校验是手写的等价检查，不是 JSON Schema 校验器（见上）。
- 导入只认目录，不认 zip；没有下载、没有版本更新检查。
- 内容格式闸门：只有 `custom-missions-v1/v2`、`sfmpoc-map`、`customstage`、`more-actions` 会部署；`cosplay-*`、`texture-replacer`、`anim-replacer` 在规格里标「待实测」，原型只导入并警告「闸门未通过，不部署」。
- 规则 10（两插件补同一界面类）无法静态判断，未实现。
- 加载器互斥 / 清单冲突的一侧是非受管内容时只出警告（#16 规则 11：非受管只警告不出错误）。
- 还原纯原版不做哈希比对，除非加 `--verify-hashes`（验收脚本另外用独立脚本复核清单与哈希）。
- 没有并发保护、没有日志文件；状态文件写入是「写临时文件再替换」。
- 残留的可空引用编译警告（CS860x）没有清零，不影响运行。
- BepInEx 5 变体未测（本机副本是 BepInEx 6）。

## 8. 原型验收的工作目录（仓库外）

构建产物、游戏副本、mod 库和验收证据都不进仓库。本次验收用的位置：

| 占位符 | 实际位置 |
|---|---|
| `<BUILD>` | `D:\AppPath\sfm2-prototypes\launcher\build\` |
| `<HOME>` | `D:\AppPath\sfm2-prototypes\launcher\home\`（降权验收另用 `home-unpriv\`） |
| `<GAME>` | `D:\AppPath\sfm2-prototypes\launcher\game\SecretFlasherManaka v1.1.3\`（robocopy 自真实副本的一次性副本） |
| `<PKG>` | `D:\AppPath\sfm2-prototypes\launcher\packages\`（P1 mission-pack、P2 plugin-hello、P3 mission-pack-conflict、P4 bicycle / more-actions、反例 bicycle-nodep） |
| `<BASELINE>` | 原版基线目录（只读；实际路径见 RESULT.md） |
| `<EVIDENCE>` | `D:\AppPath\sfm2-prototypes\launcher\evidence\` |

- 验收脚本：`D:\AppPath\sfm2-prototypes\launcher\acceptance.ps1`（`-Tag <标签>`；每次重跑都会重新构建、重新 robocopy 一份干净副本），汇总在 `<EVIDENCE>\acceptance-summary-<标签>.txt`。
- 验收记录：`D:\AppPath\sfm2-prototypes\launcher\RESULT.md`（每步命令与输出摘要、PASS / FAIL 表、未测清单、发现的问题、对规格的疑问、进游戏验证步骤）。
