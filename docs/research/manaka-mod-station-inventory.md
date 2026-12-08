# Manaka-MOD-Station 盘点（查事实）

- 问题：盘点 D:/Code/DSH/Manaka-MOD-Station 的功能、包格式、ManakaFramework、技术栈与成熟度；查明 D:/AppPath/SecretFlasherManaka v1.1.3 下来历不明的 SecretMOD-Client-2.2.1.exe；追加核对 D:/AppPath/SecretFlasherManaka2/SecretFlasherManaka v1.1.3 是否为原版。
- 日期：2026-12-08
- 状态：已完成（只读盘点；未运行任何第三方 exe，未修改/删除目标仓库与游戏目录文件）
- 方法：读 README / docs / Cargo.toml / package.json / 源码目录、MSYS Bash + PowerShell 只读命令、对 exe 做字节级字符串探测。

## 1. 功能清单（证据路径）

| 功能 | 有/无/部分 | 证据 |
|---|---|---|
| 安装（zip 导入解压入库） | 有 | src-tauri/src/deploy/zip_import.rs（zip-slip/大小/条目数/压缩比防护；包根两种布局）；README「Mod 管理」 |
| 卸载 | 有 | README「浏览本地 Mod 列表…删除」；src/pages/ModManagerPage.tsx；deploy/state.rs |
| 部署方式 | 有（junction） | src-tauri/src/deploy/junction.rs（NTFS junction，非提升可建；注释引 docs/research/link-deployment-boundaries.md） |
| 启用/禁用 | 有 | junction 链接在=启用（docs/specs/station-deploy-mvp.md §1、§3 deployments.json）；库页启用/禁用（README） |
| 加载顺序 | 有（框架侧） | framework/ManakaFramework.Core 依赖图 Tarjan/Kahn（framework/README.md）；mod.json 无 loadOrder/priority（属禁止键） |
| 依赖检测 | 有 | deploy/manifest.rs 必填 dependsOn；框架环检测整组拒绝（mod-manifest-v1.md §7） |
| 冲突检测 | 有 | deploy/conflict.rs（加载器冲突）；git log「并存插件检测行」 |
| 原版备份/还原 | 无（站点内） | 全仓库无备份/还原命令；SaveBackups 目录属第三方 exe（见 B 节） |
| 任务编辑器 | 有 | src/pages/JsonEditorPage.tsx、Monaco（package.json）、src/editor/missionVocabulary.ts（任务词汇表/校验） |
| 分类/标签 | 有 | mod.json type（4 类）+ tags（0–10） |
| NSFW 开关 | 无 | 全 src 与 src-tauri 无 NSFW/成人过滤开关（仅任务词汇表含 AdultToy 枚举名，是游戏数据词汇，非开关） |
| 启动游戏 | 无 | commands/ 无 launch game 命令；grep 无命中 |
| 更新检查 | 有（自更新） | tauri-plugin-updater、src-tauri/src/commands/updater.rs、tauri.conf.json updater endpoint（github felixchaos releases） |
| 导入社区 mod 包 | 有 | zip_import.rs + git log #59「导入 missions 包时预检任务文件」；deploy/mission_precheck/ |
| 任务目录同步 | 有 | README「CustomMissions 同步回本地任务库…冲突重命名」；commands/game_sync.rs |

## 2. mod 包格式与清单（mod.json schema v1）

摘自 docs/specs/mod-manifest-v1.md §3 与 src-tauri/src/deploy/manifest.rs：

- 必填 8 键：schemaVersion(=1)、id（作者.名字 小写，正则 ^[a-z0-9][a-z0-9_-]{0,31}\.[a-z0-9][a-z0-9_-]{0,31}$）、name(1–64字)、version(semver)、type(plugin/missions/map/asset)、entry(包内相对路径)、dependsOn(id 数组，可空)、description(1–500字)。
- 选填：apiVersion(plugin 必填，v1=1)、tags(0–10)、authors(1–16)、license、homepage/sourceUrl、cover、settings[](≤50；每项 section/key/type/default/label[/description/min/max/options])、i18n。
- 禁止顶层未知键：gameVersion, install, scripts, files, loadOrder, priority, copyTo。
- 约定文件：icon.png(256×256, ≤512KB)、README.md；mod.json UTF-8 无 BOM ≤64KB。
- 示例：framework/samples/HelloMod/（HelloMod.dll + mod.json）、docs/specs/examples/ 四类示例；本机库实际样本 %APPDATA%\ManakaModStation\database\Mods\manaka.hellomod。

## 3. ManakaFramework 是什么

- 是本项目自己产出的游戏内 Mod 加载框架：一个 BepInEx 6 插件（IL2CPP，BepInEx.Unity.IL2CPP.BasePlugin，framework/ManakaFramework/ManakaFrameworkPlugin.cs）+ 纯逻辑 Core + Api。实现 docs/specs/framework-api-v1.md。
- ManakaFramework.Api 公开类型：ApiVersion, DayNight, ErrorSeverity, GameEvents, IMod, IModContext, IModLog, IModSettings, ISetting, ManakaModAttribute, ModApiException, Overlay, Providers, Stage。
- ManakaFramework.Core：Errors/Events/Hosting/Logging/Manifest/Overlay/Providers/Settings —— manifest 校验、Tarjan/Kahn 依赖图、错误中心 jsonl、事件总线、程序集加载守卫、加载管线。
- ManakaFramework：宿主接线（Harmony 钩子、ConfigFile、面板、UnityLogHarvester、GameStateTracker）。
- 内建 provider：Missions（任务包解析/校验 + Harmony 5 钩点，93 测试）、Maps（map.json 解析/合并，含小地图/快旅大图写入，83 测试）。
- 部署到游戏的是 7 个 dll（framework/README.md）：ManakaFramework.dll、Core、Api、Manaka.Missions(.Core)、Manaka.Maps(.Core)——全部本仓库产出，见 framework/dist/framework.json（frameworkVersion 0.1.0，gameVersion 1.1.3，逐文件 sha256）。游戏 BepInEx/plugins/ManakaFramework 已装这套 dll。

## 4. 技术栈与构建

- 前端：React 19 + TypeScript + Vite 7 + Fluent UI v9 + Monaco + i18next（package.json）。
- Rust 后端：Tauri 2 + 插件（dialog/fs/shell/http/process/updater/opener）、serde、junction、axum+tokio（station-web 浏览器模式，第二 bin station_web.rs）、sha2/walkdir/zip/ureq（src-tauri/Cargo.toml）。
- 构建：npm install && npm run build && npm run tauri dev；便携包 npm run portable；后端 cargo check / cargo test（tests/: deploy_mvp.rs, deploy_framework.rs, mission_precheck.rs, station_web.rs）；框架 dotnet build framework/ManakaFramework.sln + dotnet run --project framework/tests（66 + 93 + 83 用例）。
- 代码规模（wc -l）：前端 TS/TSX ≈6,967；Rust ≈11,665；框架 C# ≈23,564。
- git log 最近 20 条主题（2026-12-07~08）：framework 叠加层/雷达路线、missions 包导入预检坏文件、sfmmm 源码调研、maps 快旅大图/小地图 Sprite 缓存修复、样例包重建、验证报告多轮。
- 成熟度：版本 1.1.0 已安装；多轮实机验证记录（docs/verification-checklist.md 等）；测试合计 240+ 用例。

## 5. 明显未完成项

- grep "TODO|FIXME|todo!" 在 src 与 src-tauri/src：0 命中。
- 功能缺口：原版备份/还原、NSFW 开关、启动游戏——代码里没有。
- framework/README.md 自称「原型 MVP」，列出「维护者待验证清单」与 U2–U6 待游戏内验证条目。
- samples/variants/Overlay/ 标注「待实施票 #61 交付」。

## 6. 部署关系（本机实际状态）

- 游戏 D:/AppPath/SecretFlasherManaka v1.1.3/BepInEx/plugins/ 现有：ManakaFramework（7 dll + pdb）、SFM_custom_mission.dll、SFM_custom_mission_v2(.dll)（无 mod.json 的老插件，框架只记日志忽略）、manaka.font-noto-serif-sc、manaka.hellomod、manaka.park-night-run、manaka.rooftop-run。
- 机制：启用 = 在 plugins/<id> 建 junction → 库 %APPDATA%\ManakaModStation\database\Mods\<id>\<version>；禁用 = 删链接（fs::remove_dir 只删链接本身）；记录在 database/deployments.json。
- 老任务目录：游戏根 CustomMissions/（4 个 testmission*.json）+ CustomMissions2/，属 SFM_custom_mission 插件路线，与框架路线并存。
- 库结构：%APPDATA%\ManakaModStation\database\ 下有 CustomMissions（4 个 testmission json）、Mods\manaka.*（15 个包目录）、Settings\settings.json、deployments.json。注意：本机 Settings 下未见 README 提到的 mods_state.json。

## B. SecretMOD-Client-2.2.1.exe 判断

位置：D:/AppPath/SecretFlasherManaka v1.1.3/SecretMOD-Client-2.2.1.exe，103.8MB，2026-12-08 09:33。未运行。

- VersionInfo 全空（CompanyName/ProductName/FileDescription/ProductVersion/OriginalFilename 均空）。
- SHA256：CFE76BEC16D2E5C734B95B7BD8E44F21941832D5D99F04AF838FB19093195E29。
- 字符串探测：含 MEIPASS、pyi-、python311.dll、_internal、PYZ.pyz、「Failed to get _MEIPASS as PyObject」、内嵌资源 resources\avatars\a01.jpg —— 是 PyInstaller 打包的 Python 3.11 程序。
- 不含：tauri、ManakaModStation、Manaka MOD Station、ManakaFramework、Electron、WebView2、rustc、gitea、192.168.2.31（ASCII 与 UTF-16LE 均无）。
- 运行痕迹：ManagerData/logs/manager.log 首行「aowu.core.i18n: i18n 初始化: setting=auto -> lang=zh」——内部命名空间 aowu.*。
- 结论：证据支持它是另一个第三方程序（PyInstaller/Python 的 aowu 系 Mod 管理器），不是 Manaka-MOD-Station 的产物或改名版；与本项目无字符串级关联。其 ManagerData/{DisabledMissionsStorage（BE_Json/V2_Folders）, SaveBackups, avatar_cache, cache, config, logs} 中 config 目录为空。

## C. 本机两份游戏：原版与已改装

- 原版：D:/AppPath/SecretFlasherManaka2/SecretFlasherManaka v1.1.3/，顶层仅：GameAssembly.dll、LICENSES.txt、SecretFlasherManaka.exe、SecretFlasherManaka_Data/、UnityCrashHandler64.exe、UnityPlayer.dll、baselib.dll、readme.txt。无 BepInEx/、CustomMissions*/、ManagerData/、winhttp.dll、doorstop_config.ini、dotnet/、*.otf、SecretMOD-Client。
- 改装版：D:/AppPath/SecretFlasherManaka v1.1.3/ = 原版 + 10 个新增顶层条目（BepInEx, CustomMissions, CustomMissions2, ManagerData, NotoSerifSC-Regular.otf, SecretMOD-Client-2.2.1.exe, changelog.txt, doorstop_config.ini, dotnet, winhttp.dll）（comm -3 差集）。
- 哈希对比（一致）：UnityPlayer.dll 两边同为 43fb0aea1b80c749…（31,006,120 字节）；GameAssembly.dll 同 6003033049ac32e8…（51,356,160）；global-metadata.dat（il2cpp_data/Metadata/）同为 457203754abe77b346fd…。
- 结论：证据支持 D:/AppPath/SecretFlasherManaka2/… 为未改装原版（三个关键二进制与改装版完全一致，改装仅是叠加注入层，未改动游戏本体文件）。
- 含义（事实层面）：备份/还原可在改装版上做「摘除叠加层」——移除 winhttp.dll + doorstop_config.ini + BepInEx/ + dotnet/ 即回到与原版哈希一致的运行集；原版目录可作干净测试基线与对照。第三方 exe 与 ManagerData 只存在于改装版。

## 仍未回答的问题

1. SecretMOD-Client-2.2.1 的具体作者/发布渠道（exe 无版本信息、字符串无 URL；未解包 PyInstaller 归档——那需要提取操作，超出本次只读范围）。
2. README 提到的 mods_state.json 在本机未出现——启用状态是否已迁移到 deployments.json，未在代码里逐行确认。
3. aowu 程序的 DisabledMissionsStorage（BE_Json/V2_Folders）具体语义未读取内容（含个人任务数据，按约定未打开）。
4. _legacy/ 旧版 PyQt 实现的完整功能对照未逐文件核对。
