# BepInEx 6 IL2CPP C# 插件（含 uGUI）最小工作流研究

## 问题
在 BepInEx 6 IL2CPP（游戏 Unity 2022.3.62f2）上开发一个 C# 插件（含 uGUI 界面挂载）的最小工作流是什么？AI 编码代理需要哪些材料（模板工程、interop 引用、类型/API 说明、构建与部署脚本、测试回路）才能稳定产出可加载的插件？

## 日期
2026-12-08

## 状态
部分回答（主要结论已回到一手来源；6 个遗留问题见文末）

## 仓内既有笔记
- docs/research/mod-manager-prior-art.md —（BepInEx 节：先前同类工具综述）
- docs/research/agent-skill-format-and-hosts.md —（AI 技能格式与宿主综述）
- docs/research/manaka2-game-and-mod-scene.md —（游戏与 Mod 生态；§4d 记录本机 LogOutput.log 中的游戏类名；Bilibili UI 兼容记录 bilibili.com/opus/1235309856527745029）

## 1. BepInEx 6 IL2CPP 插件开发基础（docs.bepinex.dev 等）

- **模板**：BepInEx.Templates 是官方 dotnet new 模板集，**适用于 BepInEx 6**。安装：`dotnet new install BepInEx.Templates --nuget-source https://nuget.bepinex.dev/v3/index.json`（需 .NET 6+ SDK）。模板名分两套：稳定版（对应 6.0.0-pre）为 `bep6plugin_il2cpp`；Bleeding Edge（6.0.0-be）为 `bep6plugin_unity_il2cpp`（另有 `bep6plugin_unity_mono`、`bep6plugin_netfx`、`bep6plugin_coreclr`）。[README: https://github.com/BepInEx/BepInEx.Templates]
- **官方教程流程**（docs.bepinex.dev，Unity Il2Cpp 页签）：`dotnet new bep6plugin_unity_il2cpp -n MyFirstPlugin` + `dotnet restore`（master 文档示例命令；用稳定版模板时名为 `bep6plugin_il2cpp`）。插件至少一个类标注 `[BepInPlugin]`，并需引用 BepInEx 库与游戏 interop 库。[https://docs.bepinex.dev/master/articles/dev_guide/plugin_tutorial/2_plugin_start.html]
- **环境要求**：.NET SDK 6 或更新；游戏内装好 BepInEx 并至少跑一次以生成配置与 interop 库；建议在 BepInEx.cfg 开启 `[Logging.Console] Enabled=true` 便于调试。[https://docs.bepinex.dev/v6.0.0-pre.1/articles/dev_guide/plugin_tutorial/1_setup.html]
- **interop 程序集**：Il2CppInterop（BepInEx 的 Il2CppAssemblyUnhollower 分叉）由三层组成：Runtime / Generator / CLI（NuGet 包 Il2CppInterop.CLI 等，CI 源 nuget.bepinex.dev）。生成代理程序集的标准 CLI 流程：先用 Cpp2IL 从 GameAssembly.dll 生成 dummy 程序集（`Cpp2IL --game-path <...> --exe-name <...> --skip-analysis --skip-metadata-txts` → cpp2il_out），再 `il2cppinterop generate --input cpp2il_out --output <dir> --unity <原始Unity程序集> --game-assembly GameAssembly.dll`。注意 CLI 主要给 CI/工具用，BepInEx 6 在游戏首次运行时会自动在 BepInEx/interop 下生成这套代理程序集，插件直接引用即可。[https://github.com/bepinex/il2cppinterop Documentation/Command-Line-Usage.md, README]
- **目标框架**：Mono Unity 教程按游戏 Managed 目录判断 TFM（Unity 2021.2+ → netstandard2.1）。IL2CPP 模板自身默认 TFM 以模板为准（`dotnet new bep6plugin_unity_il2cpp --help` 查看）；待进一步核实其默认值（未核实，可能为 net6）。
- **加载日志**：插件加载结果记录在 BepInEx/LogOutput.log（配合上条 console 开关可见）。（LogOutput.log 本机已有 §4d 记录见 docs/research/manaka2-game-and-mod-scene.md）

## 2. Harmony 在 IL2CPP 下的补丁与限制

- **BepInEx 6（含 IL2CPP 版）用 HarmonyX + MonoMod.RuntimeDetour 做运行时补丁**；HarmonyX 是 Harmony 的分叉，attribute 式 API 与原 Harmony 基本一致，可直接参考官方 Harmony wiki。[https://docs.bepinex.dev/articles/dev_guide/runtime_patching.html]
- HarmonyX 明确列出「可扩展到 IL2CPP 方法」是它的设计目标之一（"Easy extendibility to support patching special methods (like IL2CPP methods)"）；它能在不支持动态代码生成的环境（如 Unity .NET Standard 2.0 profile）下工作。HarmonyX 本体构建目标是 net35/net40/netstandard2.0。[HarmonyX wiki Home: https://github.com/BepInEx/HarmonyX/wiki]
- **IL2CPP 下的关键机制**：HarmonyX 通过 MonoMod/自定义补丁后端支持 IL2CPP 方法；BepInEx 6 的 IL2CPP 版以 `Il2CppInterop.HarmonySupport`（NuGet 包）桥接 Harmony 与 interop 方法。[HarmonyX README: https://github.com/BepInEx/HarmonyX；https://github.com/bepinex/il2cppinterop README 包表]
- **限制/坑**（来自 HarmonyX wiki Valid-patch-targets）：方法内联——Mono 下 Harmony 能自动禁用小方法内联，IL2CPP（AOT，方法已原生编译）场景下 transpiler 不可用，只能 Prefix/Postfix（对已 native 化的方法没有 IL 可改）；对 `extern`/native 方法 Harmony 2 只能 transpile 不能回调原方法（HarmonyX 扩展支持）。[https://github.com/BepInEx/HarmonyX/wiki/Valid-patch-targets]
- 具体「IL2CPP 下 Transpiler 不可用、需用 NativeDetour/Il2CppInterop detour」的逐条清单：本次未在官方文档找到集中页，主要散在社区帖——细节标**未核实**，实践时以 Il2CppInterop.HarmonySupport 源码为准。

## 3. uGUI 挂载做法与社区示例

- **推荐做法（社区已验证）：克隆游戏原生 UI 组件，而不是从零搭 canvas**。一手来源：rehan-remade/universal-modder 的 technique 文档《An in-game settings menu in an IL2CPP Unity game: clone the game's own tab and drive it from Harmony》（2026-11-05，标注 status: working，由 OpenCode+DeepSeek 生成的 mod 验证于 Unity 6000.0.59f2 IL2CPP + MelonLoader 0.7.3）。[https://github.com/rehan-remade/universal-modder/blob/main/knowledge/techniques/an-in-game-settings-menu-in-an-il2cpp-unity-game-clone-the-g.md] 要点：
  - 运行时 `Object.Instantiate` 游戏自己的设置面板/页签按钮 prefab，清空子物体后填自己的内容——免费继承 canvas、排序、GraphicRaycaster、TMPro 字体与主题；
  - **不要** `Shader.Find` / `Resources.Load` 找 UI 素材——IL2CPP 构建可能被 strip 返回 null；从零手搭 uGUI 也有同样的 shader/字体被 strip 风险；
  - 点击分发用 Harmony postfix 挂在游戏按钮回调（如 `Button.OnPointerClick` 或菜单管理器的 `ChangeActiveTab(int)`）上，不改游戏数组 `settingsTabs`（没有已发布 mod 这么做，未验证）；
  - 菜单管理器在首场景后才出现且会随场景重建——每秒探测 + 缓存引用复检；
  - 具体工作示例源码：Skibidi41Rizz/CustomMusic 的 MusicPanel.cs [https://github.com/Skibidi41Rizz/CustomMusic/blob/main/MusicPanel.cs]。
- **同类 IL2CPP 游戏 UI 插件示例**：ManlyMarco/RuntimeUnityEditor（可在 IL2CPP 游戏内运行的开发者工具/对象浏览器，BepInEx 生态）[https://github.com/manlymarco/RuntimeUnityEditor]；ManlyMarco/ConfigurationManager 提供 BepInEx 插件内嵌设置 UI（支持 IL2CPP 版本）（存在性由 awesome-ecosyste.ms 索引页提及，未逐条回到仓库主页——标未核实）。
- 游戏原生 UI 类名已在本机 LogOutput.log 落盘：见 docs/research/manaka2-game-and-mod-scene.md §4d；Bilibili UI 兼容记录：bilibili.com/opus/1235309856527745029（见文末「需要登录或人工处理的链接」）。

## 4. AI 生成先例与失败模式

- **minecraft-agent-skills**（Jahrome907，13 个 Minecraft 技能：mod/plugin/datapack/测试/CI 等）：结构上按「一个任务一个技能文件夹」，配套 `minecraft-testing`（JUnit、MockBukkit、GameTests 测试回路）与 `minecraft-ci-release`（GitHub Actions 发布）。设计要点：技能内含版本锁定（如 Forge 1.20.1）与安装/路由文档。[https://github.com/Jahrome907/minecraft-agent-skills] —— 结构校验器细节本次未读到（README 未含校验器说明），标**未核实**。
- **社区 BepInEx skill 已存在**：skillsmp.com 索引到 `bepinex-il2cpp-mod-skill`（Meta…kuAI）与 `bepinex-mono-mod-quality-check`（aoirint/skills）两个面向代理的 BepInEx 插件开发技能。[https://skillsmp.com/creators/metamikuai/bepinex-il2cpp-mod-skill/skill；https://skillsmp.com/creators/aoirint/skills/agents-skills-bepinex-mono-mod-quality-check]（页面为 JS 渲染，正文内容本次抓不到，具体章节**未核实**；可后续人工或 GitHub 原仓库核查。）
- **AI 生成 C#/游戏插件失败模式**（omer-metin/skills-for-antigravity 的 sharp_edges 参考，一手清单）：(1) **幻觉 API**（critical）：LLM 混用引擎版本、编造不存在的方法，症状是 Method/Namespace not found——对策：提示词锁定版本（Unity 2022.3.62f2）、列出已知存在的 API、要求逐方法确认归属，甚至显式禁用已知幻觉名；(2) **静默逻辑 bug**（critical）：编译通过但条件反转/差一/漏 null 检查——对策：边界值断言 + 代码审查清单。[https://github.com/omer-metin/skills-for-antigravity/blob/main/skills/llm-game-development/references/sharp_edges.md]
- 另一个 IL2CPP UI 先例（AI 代理产出的 mod，已在第 3 节）：universal-modder technique 文档本身就是「OpenCode (DeepSeek V4.1 Flash) agents」产出并验证过的 mod 经验——说明「克隆原生 UI + Harmony postfix」路线对 AI 代理是可行且被验证过的。

## 5. 推荐模板工程清单

1. **BepInEx.Templates 官方模板**（首选）：`dotnet new install BepInEx.Templates --nuget-source https://nuget.bepinex.dev/v3/index.json`；6 IL2CPP 用稳定版 `bep6plugin_il2cpp`（若用 6.0.0-be 构建则 `bep6plugin_unity_il2cpp`），`--help` 可查 TFM/Unity 版本等选项。[https://github.com/BepInEx/BepInEx.Templates]
2. **参考示例工程**：Skibidi41Rizz/CustomMusic（IL2CPP 游戏内克隆 UI 面板的完整插件源码，MelonLoader 路线但 UI 手法同 BepInEx）[https://github.com/Skibidi41Rizz/CustomMusic/blob/main/MusicPanel.cs]。
3. **interop 生成工具链**：Cpp2IL [https://github.com/SamboyCoding/Cpp2IL] + Il2CppInterop.CLI [https://github.com/bepinex/il2cppinterop]；注意 BepInEx 6 首跑已自动生成 interop 程序集，本地开发优先直接引用游戏目录 BepInEx/interop 下的产物。
4. **游戏内调试工具**：RuntimeUnityEditor（可在 IL2CPP 游戏内运行的对象浏览器）[https://github.com/manlymarco/RuntimeUnityEditor]。

## 6. 本机工具清单（.NET SDK / 构建 / 部署）

- **.NET SDK 6 或更新**（官方模板与教程的硬性要求；验证命令 `dotnet --list-sdks`——**待本机验证**，本次按规则未运行本机命令）。[https://docs.bepinex.dev/v6.0.0-pre.1/articles/dev_guide/plugin_tutorial/1_setup.html]
- **构建命令**：`dotnet new bep6plugin_il2cpp -n <名>`（BE 构建用 `bep6plugin_unity_il2cpp`）→ `dotnet restore` → `dotnet build -c Release`；模板自带 BepInEx 库引用，游戏 interop 引用路径由模板选项指定。[docs.bepinex.dev 教程第 2 节：https://docs.bepinex.dev/master/articles/dev_guide/plugin_tutorial/2_plugin_start.html]
- **部署**：把编译出的插件 DLL 复制到 `<游戏>/BepInEx/plugins/`；启动游戏，先在 BepInEx.cfg 开 `[Logging.Console] Enabled=true`，查 `BepInEx/LogOutput.log` 确认插件加载、无 MissingMethod/类型加载错误。[docs.bepinex.dev 教程第 1 节]
- 模板安装/游戏首跑是否成功生成本机 interop：**待本机验证**（超出本次只读网页的范围）。

## 7. AI 生成的最小材料集

要 AI 编码代理稳定产出可加载的 BepInEx 6 IL2CPP 插件（含 uGUI），需准备：

1. **模板工程**：预生成好的 `bep6plugin_il2cpp` 项目，csproj 已含 BepInEx 引用与游戏 interop 引用路径（AI 不必自己配 csproj）。[https://github.com/BepInEx/BepInEx.Templates]
2. **interop 引用约定**：只允许引用 BepInEx/interop 与 interop 程序集中存在的类型；显式禁用 `Shader.Find` / `Resources.Load` 找 UI 素材（IL2CPP strip 风险）[universal-modder technique：https://github.com/rehan-remade/universal-modder/blob/main/knowledge/techniques/an-in-game-settings-menu-in-an-il2cpp-unity-game-clone-the-g.md]。
3. **类型/API 说明**：锁定 Unity 2022.3.62f2 与 BepInEx 6 版本；以游戏实际类名为准（来源：docs/research/manaka2-game-and-mod-scene.md §4d 的 LogOutput.log 类名记录 + 建议运行时反射转储），防止版本混用幻觉 [sharp_edges：https://github.com/omer-metin/skills-for-antigravity/blob/main/skills/llm-game-development/references/sharp_edges.md]。
4. **构建与部署脚本**：`dotnet build -c Release` + 复制 DLL 到 plugins 的脚本（见第 6 节）。
5. **测试回路**：启动游戏 → 脚本 grep `BepInEx/LogOutput.log`（插件 GUID、加载完成行、异常行）→ 失败回喂代理；范式同 minecraft-agent-skills 的 `minecraft-testing` 测试技能 [https://github.com/Jahrome907/minecraft-agent-skills]。
6. **失败模式护栏**：把 sharp_edges 清单（幻觉 API 对策、边界断言、显式禁用已知幻觉 API）与 UI 路线指引（克隆原生 UI、postfix 按钮回调、每秒探测场景管理器）写进 SKILL.md [两处来源同上]。

## 补充（2026-12-08 登录态实读）

来源：《一次 Unity IL2CPP 服装显示 Mod 的完整开发记录》，B站专栏全文（约 8k 字）已实读，作者为 unity 新人自述。【实测记录】 https://www.bilibili.com/opus/1235309856527745029

1. **作者完整工作流（实测）**：
   - 工具：AssetRipper（静态资源分析：Mesh/AnimationClip/AnimatorController/Material）+ **BepInEx 6 IL2CPP 运行时探针**。全文**未用 dnSpy/ILSpy 反编译，也未写 Harmony 补丁**——核心修改只有一行 `coatRenderer.enabled = false`（目标是大衣的 SkinnedMeshRenderer）。
   - 探针方法：BasePlugin.Load() + AddComponent<T>() 把自写 Inspector（ManakaAnimationInspector / ManakaSettingsInspector）挂进场景，只枚举运行时对象不改游戏；先确认真实玩家实例路径 InGameManager/Player(Clone)/Manustia/ClothesParent/トレンチコート01，再动手。作者明言“静态资源名称与层级 ≠ 运行时实例”。
   - 正式 mod（ManakaPersonalMod）与诊断工具**完全分离**（两个独立项目）；部署后用 BepInEx\LogOutput.log 验证（文中引用 log 行号）。
   - 配置：ConfigEntry<bool>（[Visual] HideOuterCoat=true）存 BepInEx\config\<GUID>.cfg；加 File.GetLastWriteTimeUtc 检测 cfg 修改 + Config.Reload() 实现改文件即生效、无需读档。
   - UI 集成：不手搭 UI，Object.Instantiate 克隆游戏设置菜单的 MenuItemCheck(6) 行，替换 toggle.onValueChanged 事件并绑定 HideOuterCoat.Value = !toggle.isOn + Config.Save()；Content 有 VerticalLayoutGroup+ContentSizeFitter，克隆行自动入滚动列表。多语言不用语言索引，读游戏已本地化的行文本作“语言探针”（5 语对照）。
2. **踩坑与解法（实测）**：
   - GameObject.Find 绝对路径对运行时 Clone 层级不可靠 → 改 Object.FindObjectsOfType<Toggle>(true) 找已知局部特征节点（MenuItemCheck(6)）再反向爬父子。
   - 最大坑：克隆行后写“自动清理非 UI 组件”逻辑，用 component.GetType() 判断——IL2CPP interop 下一批真实组件被表现成泛化的 UnityEngine.Component，导致 Text/Toggle/Image 全被 Destroy，出现“大小正常但全空的空气设置行”。解法：不做清理，保留全部组件，只替换 onValueChanged。原文教训：“不要过度相信 IL2CPP 环境下‘看起来和普通 C# 一样’的运行时类型信息”。
   - 第一次失败（UI 没出现）即上面的绝对路径问题；日志显示 coat 功能正常而 [UI] 日志缺失，靠运行时 Inspector 才定位。
3. **对 AI 生成的启示（应进 SKILL.md 的知识）**：① 静态分析（AssetRipper）与运行时探针（BepInEx Inspector）互补，缺一不可，代理必须先“探后改”；② 最小侵入原则：改渲染状态（Renderer.enabled）而不是游戏业务状态（CoatState/ClothesId/Animator）；③ IL2CPP interop 的 GetType() 不可信，禁止“自动智能清理”组件；④ 克隆原生 UI 优于手搭（免费继承字体/布局/风格）；⑤ 诊断工具与正式 mod 分离；⑥ Config 热重载模式可直接复用。

（本节不回答原「仍未回答」中关于模板 TFM、Harmony transpiler 清单等文档性问题——文章作者未涉及这些。）

## 仍未回答的问题

1. `bep6plugin_il2cpp`（稳定版）模板的默认 TFM 与完整选项——**待本机验证**：安装模板后跑 `dotnet new bep6plugin_il2cpp --help`；本笔记只核实到 master 教程的 `bep6plugin_unity_il2cpp` 命令形态 [https://docs.bepinex.dev/master/articles/dev_guide/plugin_tutorial/2_plugin_start.html]。
2. IL2CPP 下 Harmony Transpiler 不可用/替代 detour 的权威逐条清单——官方文档无集中页，需查 Il2CppInterop.HarmonySupport 源码或实测 [https://github.com/bepinex/il2cppinterop]。
3. minecraft-agent-skills 的「结构校验器」具体实现（README 未提及）——未核实。
4. 两个社区 BepInEx skill（metamikuai、aoirint）的正文内容——skillsmp 页面 JS 渲染抓不到，需找 GitHub 原仓库。
5. 本机是否已装 .NET SDK 6+、游戏首跑 interop 是否生成——**待本机验证**（按规则未运行本机命令）。

## 需要登录或人工处理的链接

- ~~https://www.bilibili.com/opus/1235309856527745029~~ —— 已于 2026-12-08 用登录态浏览器实读全文，见「补充」节。
- https://skillsmp.com/creators/metamikuai/bepinex-il2cpp-mod-skill/skill 、 https://skillsmp.com/creators/aoirint/skills/agents-skills-bepinex-mono-mod-quality-check —— JS 渲染页，只有标题可见，正文需人工或原仓库核查。