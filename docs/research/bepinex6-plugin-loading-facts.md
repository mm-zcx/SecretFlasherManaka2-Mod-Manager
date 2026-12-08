# 调研笔记：BepInEx 6 插件发现、依赖解析与加载顺序（一手来源核对）

- **日期**：2026-12-08
- **一句话结论**：BepInEx 6 对 `BepInEx/plugins`（含任意子目录）递归扫描 DLL，按 GUID 分组取最高版本，用拓扑排序排出加载序；加载期再逐个校验依赖——硬依赖缺失或版本不满足则报 Error 并跳过（其依赖者连锁跳过），软依赖缺失或版本不符静默放行；依赖成环则在拓扑排序处抛异常、本轮**所有插件都不加载**，但游戏仍能启动。启动器可据此实现一致的依赖/冲突预检。（源码：BepInEx/BepInEx master 分支，2026-12-08 抓取）

## 0 检索边界

- **已查一手来源**：
  - GitHub BepInEx/BepInEx 仓库 **master 分支**（v6 开发线）源码：`BepInEx.Core/Bootstrap/BaseChainloader.cs`、`BepInEx.Core/Bootstrap/TypeLoader.cs`、`BepInEx.Core/Contract/Attributes.cs`、`BepInEx.Core/Contract/PluginInfo.cs`、`BepInEx.Core/Utility.cs`、`BepInEx.Core/Paths.cs`、`Runtimes/Unity/BepInEx.Unity.IL2CPP/IL2CPPChainloader.cs`（raw.githubusercontent.com 抓取全文，本地留档 `.scratch/bepinex-src/`）。
  - GitHub BepInEx/BepInEx.Templates 仓库 master：README.md 与 `BepInEx6.PluginTemplate.Unity.Il2Cpp` 模板（csproj / Plugin.cs / template.json）。
  - Unity 官方文档（docs.unity.com / docs.unity3d.com 镜像）：SceneManager.LoadScene / LoadSceneAsync 脚本参考。
- **未查/未查到**：docs.bepinex.dev 的 v6 chainloader 散文说明（以源码为准）；BepInEx 5 行为对照仅取 Attributes.cs 中官方注释自述；IL2CPP Preloader 对 patchers 的扫描代码未逐行核对。
- **局限**：源码为抓取日 master 快照，行号可能随后续提交漂移；未实际运行验证。

## 1 插件发现

- **扫描目录**：chainloader 的 `DiscoverPlugins()` 只扫一个路径：`Paths.PluginPath` = `BepInExRootPath/plugins`（Paths.cs：`PluginPath = Path.Combine(BepInExRootPath, "plugins")`）。patchers 目录 `BepInEx/patchers` 由 Preloader 处理，不经 chainloader 插件发现。config（BepInEx.cfg）不影响「发现哪些 DLL」；唯一相关配置 `Caching.EnableAssemblyCache`（默认 true）只加速元数据缓存、不改变结果（TypeLoader.cs:68-71）。
- **递归**：是。`TypeLoader.FindPluginTypes` 用 `Directory.GetFiles(path, "*.dll", SearchOption.AllDirectories)` 递归取全部 DLL（TypeLoader.cs:142），逐个读 Cecil 元数据；非 .NET 程序集以 `BadImageFormatException` 静默跳过（Debug 级日志，TypeLoader.cs:170-174）。
- **类型筛选**：程序集须引用 `BepInEx.Core` 且引用 `BepInPlugin` 类型（`HasBepinPlugins`，BaseChainloader.cs:92-100）；类型须继承 `BasePlugin`（`ToPluginInfo`，BaseChainloader.cs:28-90），interface/abstract 排除。
- **同名/同路径程序集**：发现阶段按文件逐个处理、无文件名去重；去重发生在加载序构建阶段、按 **GUID** 而非文件名（见 §2）。加载阶段按 `plugin.Location` 缓存 `Assembly.LoadFrom`：同一 DLL 里的多个插件类共享一次程序集加载（BaseChainloader.cs:434-435）。

## 2 依赖解析与加载顺序

流程（`ModifyLoadOrder` + `LoadPlugins`，BaseChainloader.cs:219-455）：

1. **同 GUID 分组取最高版本**：`plugins.GroupBy(Metadata.GUID)`，组内按 `Metadata.Version`（SemanticVersioning.Version）降序取第一个为胜者，其余记警告。若该 GUID 已有已加载插件，整组跳过（BaseChainloader.cs:226-243）。
2. **排序**：GUID→依赖列表 放入 `SortedDictionary<string, IEnumerable<string>>(StringComparer.InvariantCultureIgnoreCase)`（BaseChainloader.cs:222-223）后做 `Utility.TopologicalSort`（Utility.cs:130-171，深度优先）。顺序确定性由 SortedDictionary 保证；缺失的依赖名不在字典里，被当作「无依赖」节点排最前，随后 `sortedPlugins.Where(pluginsByGuid.ContainsKey)` 滤掉。**BepInEx 6 源码中没有 Priority 属性/字段**（仓库树搜索无命中；排序完全由依赖拓扑 + GUID 字典序决定）。
3. **加载期逐插件校验依赖**（LoadPlugins，BaseChainloader.cs:351-452）：
   - 依赖未安装：硬依赖记入 `missingDependencies`；软依赖直接 `continue`（无日志）（:372-377）。
   - 依赖已装但版本不满足 `VersionRange`：算「版本不兼容」而非缺失——硬依赖记入 `incompatibleDependencies`；软依赖静默跳过（:379-385）。
   - 硬依赖本身未加载成功（在 `invalidPlugins` 中）：本插件也跳过（连锁失效，:388-403）。
   - 加载异常：记 invalid，Error 日志，游戏继续（:444-451）。

### 情形 → BepInEx 行为 → 日志原文 → 来源

| 情形 | BepInEx 行为 | 日志原文（格式串） | 来源 |
|---|---|---|---|
| 同 GUID 多个 DLL | 取版本最高者加载，其余跳过 | `Skipping [{pluginInfo}] because a newer version exists ({loadedVersion})`（Warning） | BaseChainloader.cs:240-241 |
| GUID 已加载后再次出现 | 整组跳过 | `Skipping [{key}] because a plugin with a similar GUID ([{loadedPlugin}]) has been already loaded.`（Warning） | BaseChainloader.cs:230-231 |
| 硬依赖完全缺失 | 本插件不加载，标 invalid | `Could not load [{plugin}] because it has missing dependencies: {list}. Install the listed plugin(s) and restart the game.`（Error） | BaseChainloader.cs:410-414 |
| 软依赖完全缺失 | 照常加载，无任何日志 | ——（源码直接 `continue`） | BaseChainloader.cs:372-377 |
| 硬依赖版本不满足 VersionRange | 本插件不加载，标 invalid | `Could not load [{plugin}] because the following dependencies are installed with an incompatible version: {guid} (found {v}, requires {range}). Update the listed plugin(s) to a version that satisfies the requirement.`（Error） | BaseChainloader.cs:417-424 |
| 软依赖版本不满足 | 照常加载，无日志 | —— | BaseChainloader.cs:380-385 |
| 依赖成环 | TopologicalSort 抛 Exception → 被 Execute 捕获 → 本轮一个插件都不加载；游戏本身仍启动（异常不逃逸宿主，随后仍输出 `Chainloader startup complete`） | 异常文本 `"Cyclic Dependency:\r\n - {node}…"`；外层 `Error occurred loading plugins: {ex}`（Error） | Utility.cs:142-144；BaseChainloader.cs:328-339 |
| 硬依赖的上游加载失败 | 连锁跳过本插件 | `Skipping [{plugin}] because it has a dependency that was not loaded. See previous errors for details.`（Warning） | BaseChainloader.cs:399-402 |
| [BepInProcess] 不匹配当前进程 | 跳过 | `Skipping [{pluginInfo}] because of process filters ({names})`（Warning） | BaseChainloader.cs:255-256 |
| 声明不兼容插件且对方在列 | 本插件不加载 | `Could not load [{pluginInfo}] because it is incompatible with: {list}`（Error） | BaseChainloader.cs:280-283 |
| 针对错误 BepInEx 大版本编译 | 仍尝试加载，仅警告 | `Plugin [{pluginInfo}] targets a wrong version of BepInEx ({ver}) and might not work until you update`（Warning） | BaseChainloader.cs:285-291 |

## 3 特性取值规则（Attributes.cs）

- **[BepInPlugin(string GUID, string Name, string Version)]**：
  - GUID 校验：正则 `^[a-zA-Z0-9\._\-]+$`（BaseChainloader.cs:20）；空或非法 → `"Skipping type [{type}] because its GUID [{guid}] is of an illegal format."`（Warning）。
  - Version 是 `SemanticVersioning.Version`（SemVer，含 prerelease/build，按 SemVer 优先级比较，非 System.Version）。构造时 `Version.TryParse`，失败再以 System.Version 兜底（无补丁号补 0），仍失败为 null → `"Skipping type [{type}] because its version is invalid."`（Attributes.cs:48-64；BaseChainloader.cs:60-64）。
- **[BepInDependency]**：
  - 两参形式 `(guid, DependencyFlags)`：默认 `HardDependency`（=1），`SoftDependency`（=2）（Attributes.cs:88-100）。
  - 带版本形式 `(guid, string version)`：解析为 `SemanticVersioning.Range`（支持 `>=1.2.0`、`1.2.*`、`~1.2.0`、`^1.2.0`）。**官方注释明确：给版本后一律按硬依赖处理；v6 中裸版本是精确匹配（v5 曾是 `>=` 语义，官方标注为行为变更）**（Attributes.cs:129-138）。
  - Cecil 读取按第二个构造参数类型区分：string→版本范围，否则→Flags（Attributes.cs:171-181）。
- **[BepInProcess(string ProcessName)]**：进程过滤；比较忽略大小写并剥掉 `.exe`（BaseChainloader.cs:246-252）。未声明则所有进程都加载。

## 4 官方插件模板（BepInEx/BepInEx.Templates）

- **安装**（README）：需 **.NET 6 或更新** SDK；`dotnet new install BepInEx.Templates --nuget-source https://nuget.bepinex.dev/v3/index.json`（6.0.0-pre 线）；BE 线 `dotnet new install BepInEx.Templates::2.0.0-be.4 --nuget-source …`。
- **模板清单**（stable/6.0.0-pre 线，README 表格原文）：`bepinex5plugin`、`bep6plugin_netfx`（.NET Launcher）、`bep6plugin_il2cpp`（Unity Il2Cpp）、`bep6plugin_unitymono`（Unity Mono）。BE（6.0.0-be）线另含 `bep6plugin_coreclr`，Unity 模板短名改为 `bep6plugin_unity_il2cpp` / `bep6plugin_unity_mono`（master 的 template.json 确认现行短名为 `bep6plugin_unity_il2cpp`，identity `BepInEx6.Plugin.Unity.Il2Cpp`）。
- **生成物**：一个 csproj + `Plugin.cs`（`[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]` 的 `BasePlugin` 子类，`override void Load()` 启动逻辑骨架）。
- **csproj**：`TargetFramework` 模板参数默认 `netstandard2.1`（仓库示例 csproj 写 `net6.0`）；`AllowUnsafeBlocks`；PackageReference `BepInEx.Unity.IL2CPP 6.0.0-be.*`（`IncludeAssets="compile"`，仅编译期引用）与 `BepInEx.PluginInfoProps 2.*`（source generator 自动生成 MyPluginInfo 常量）；`RestoreAdditionalProjectSources` 预置 nuget.bepinex.dev 与 nuget.samboy.dev。**模板不自动引用游戏 interop 程序集**——要访问游戏代码须自行加 Interop 引用。

## 5 AssetBundle 同名场景

- **已找到的一手来源（有限）**：Unity 官方 LoadScene 文档（6000.0 脚本参考，docs.unity3d.com / docs.unity.com）：原文 `"If only the Scene name is given this will load the first Scene in the list that matches. If you have multiple Scenes with the same name but different paths, you should use the full path."`——这是针对 BuildSettings 场景列表的描述；同页另载 `"Note that sceneName is case insensitive, except when you load the Scene from an AssetBundle."`（**从 AssetBundle 加载时场景名区分大小写**，官方对 bundle 场景名唯一的一条显式差异说明）。
- **未找到一手来源**：「两个已加载的 AssetBundle 各含同名场景时 LoadSceneAsync 选中哪一个/是否报错」——手册、脚本参考、官方论坛均未检索到明确陈述，**不下结论**。稳妥做法：启动器检查各 mod bundle 场景名是否全局唯一。
- 官方确认的 Additive 语义：同一场景可 Additive 加载多次、名字相同、无法按名区分具体实例（LoadScene 文档remarks）。

## 6 对本项目的启示

1. 启动器可复刻 BepInEx 判定链：GUID 格式（`^[a-zA-Z0-9._-]+$`）→ 版本可解析（SemVer）→ 进程过滤 → 同 GUID 取最高版本 → 不兼容检查 → 依赖存在性/版本范围（SemVer Range）。与 chainloader 一致即可保证「启动器认为能装 = 游戏里能加载」。
2. **软依赖是静默的**：BepInEx 对软依赖缺失/版本不符零日志；「可选依赖提示」须启动器自己实现。
3. **注意 v6 裸版本 = 精确匹配**：`[BepInDependency("guid", "1.2.0")]` 在 v6 要求恰好 1.2.0（v5 是 `>=`）；启动器版本兼容检查要按 SemVer Range 语义解释，不能简单按 ≥。
4. **成环 = 全灭**：有环集合一个插件都不会加载。启动器预检应先做拓扑排序检测环，在安装前拒绝。
5. plugins 子目录递归扫描：mod 文件夹内嵌套 DLL 也会被检查——无 [BepInPlugin] 的依赖 DLL 会被 `HasBepinPlugins`/`ToPluginInfo` 静默过滤；启动器应把「DLL 存在但无插件特性」与「插件」区分统计。
6. 同名场景冲突无官方保障行为，应作为启动器可检出的冲突项。

## 7 仍未回答

1. 两个已加载 AssetBundle 含同名场景时 LoadSceneAsync 的确切行为（未找到 Unity 一手来源）。
2. IL2CPP Preloader 对 `BepInEx/patchers` 的扫描细节（是否同样递归、失败处理）未逐行核对。
3. BepInEx 6 稳定版发布后上述 master 行为有无变化——仅核对 2026-12-08 的 master 快照。
4. 同 GUID 组「最高版本」按 SemVer 比较时 prerelease（如 `1.0.0-be.5` vs `1.0.0`）的胜负顺序未实测（SemVer 规范 prerelease < 正式版，源码未显式处理该边界）。

## 参考来源

- BepInEx/BepInEx master（raw.githubusercontent.com/BepInEx/BepInEx/master/ 下同路径，行号为抓取快照）：
  - <https://github.com/BepInEx/BepInEx/blob/master/BepInEx.Core/Bootstrap/BaseChainloader.cs>（allowedGuidRegex :20；ToPluginInfo :28-90；ModifyLoadOrder :219-306；LoadPlugins :342-455）
  - <https://github.com/BepInEx/BepInEx/blob/master/BepInEx.Core/Bootstrap/TypeLoader.cs>（FindPluginTypes :128-184，递归扫描 :142）
  - <https://github.com/BepInEx/BepInEx/blob/master/BepInEx.Core/Contract/Attributes.cs>（BepInPlugin :19-77；BepInDependency :82-182；BepInProcess :224-244）
  - <https://github.com/BepInEx/BepInEx/blob/master/BepInEx.Core/Utility.cs>（TopologicalSort :130-171，成环异常 :142）
  - <https://github.com/BepInEx/BepInEx/blob/master/BepInEx.Core/Paths.cs>
  - <https://github.com/BepInEx/BepInEx/blob/master/Runtimes/Unity/BepInEx.Unity.IL2CPP/IL2CPPChainloader.cs>
- BepInEx.Templates：<https://github.com/BepInEx/BepInEx.Templates>（README.md；templates/BepInEx6.PluginTemplate.Unity.Il2Cpp/ 下 csproj、Plugin.cs、template.json）
- Unity 官方文档：<https://docs.unity3d.com/6000.0/Documentation/ScriptReference/SceneManagement.SceneManager.LoadScene.html>（docs.unity.com 同内容镜像）