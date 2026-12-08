# data.unity3d 只读探测补遗 与「覆盖」类需求的运行时替换机制

- **问题**：在 Unity 2022.3 IL2CPP + BepInEx 6 上，不修改原版文件的前提下，贴图 / 动作 / UI 预设等「覆盖/替换」类需求的运行时替换机制有哪些，各自证据与限制？
- **日期**：2026-12-08
- **状态**：部分回答（机制清单与证据已回答；Cosplay Loader 内部实现与 F95 帖细节因 Cloudflare 拦截未核实，见文末）

## 0. 与前作的衔接（不重复）

前作笔记 `docs/research/manaka2-game-and-mod-scene.md` §6 已确认：`data.unity3d` 是 **UnityFS v8、未加密、276,761 个对象**的单一归档（24 个序列化文件 + 45 个 .resS，`enable_type_tree = false`）；`StreamingAssets/StandaloneWindows64/-265379604`（223MB）整体为加密 AssetBundle。本篇只补「不改原版文件、运行时替换」这条线。

关键衔接事实：**引擎侧资源入口是双轨的**——
1. `data.unity3d` 内的序列化资源（场景对象、resources.assets 里的 88,285 个对象）大多通过**序列化引用**（场景里预建的 GameObject/AnimationClip/Material 引用）进入游戏，**不经过任何可拦截的加载函数**——这些只能在加载后改实例属性（见 §2 机制 C/E）。
2. `Resources.Load`（Resources API）与 `AssetBundle.LoadFromFile`（含那个 StreamingAssets 包，按命名习惯是 Addressables/Bundle 加载）是运行时调用，**可被 Harmony/MonoMod 钩子拦截替换**（见 §2 机制 A/B）。Unity 官方对 Resources API 的定义见 [Unity 文档](https://docs.unity3d.com/ScriptReference/Resources.html)。

## 1. 机制清单

不改原版文件时的 5 条运行时替换路径：

| # | 机制 | 拦截点 | 典型用途 | 在本作的证据 |
|---|------|--------|---------|-------------|
| A | XUnity.ResourceRedirector 钩子 | `Resources.Load*` / `AssetBundle.LoadFromFile/LoadFromMemory/LoadFromStream` / `AssetBundle.LoadAsset*` / AssetBundleRequest 属性 | 贴图翻译、bundle 仿真/重定向 | XAT 官方插件，IL2CPP 包存在（见 §2A） |
| B | 自己写 Harmony/HarmonyX 补丁 | 同上的 Unity 引擎方法，或游戏自己的加载类 | 任意加载点替换 | Il2CppInterop.HarmonySupport（BepInEx 6 自带，本机已装）；slider-plugin 等已在本作实践（见 §2B） |
| C | 加载后改实例（不走拦截） | `Renderer.material` / `sprite` / `Animator` / TMP 字体等实例属性 | 去码（shader/material 换）、字体、运行时拼装 | Demosaic 插件、MoreActions 动画包（见 §2C） |
| D | 自有 AssetBundle + 游戏逻辑挂接 | 不拦原版加载，另起 `AssetBundle.LoadFromFile` 加自己的 .bundle，再接入游戏 | 动作包、服装部件、任务包 | MoreActions / AnimReplacer（见 §2D） |
| E | 直接改存档/数据文件内容（非原版文件） | 任务 .code/JSON、存档 | UI 预设、外观预设、关卡 | Custom Missions、SaveEditor（前作笔记 §4f，不展开） |

## 2. 证据与限制（逐机制）

### 2A. XUnity.ResourceRedirector（一手：源码）

- 钩子注册面（源码 [`ResourceRedirection.cs`](https://github.com/bbepis/XUnity.AutoTranslator/blob/master/src/XUnity.ResourceRedirector/ResourceRedirection.cs)，master）：
  - `RegisterResourceLoadedHook`（Resources API，**只有 postfix 回调**——资源已经加载完才给你替换结果的机会；README 原话 "The resource redirector comes only with postfix callbacks when loading an asset from the Resources API"，[README](https://github.com/bbepis/XUnity.AutoTranslator/blob/master/README.md) §Implementing a Resource Redirector）
  - `RegisterAssetBundleLoadingHook` / `RegisterAssetBundleLoadedHook`（**prefix 可整个短路**：换路径、换 bundle，甚至 `return false` 跳过原调用，源码 `Hook_AssetBundleLoading_Prefix`）
  - `RegisterAssetLoadingHook` / `RegisterAssetLoadedHook`（bundle 内 `LoadAsset` 层，prefix/postfix）
  - 异步版全套（`RegisterAsyncAssetBundleLoadingHook` 等），以及同步/异步统一入口 `RegisterAsyncAndSync*Hook`
- 实际被挂钩的引擎方法清单（一手：[`ResourceAndAssetHooks.cs`](https://github.com/bbepis/XUnity.AutoTranslator/blob/master/src/XUnity.ResourceRedirector/Hooks/ResourceAndAssetHooks.cs) 的 `GeneralHooks`）：`AssetBundle.LoadFromFile/LoadFromMemory/LoadFromStream(Async)`、`AssetBundle.Load/LoadAsync/LoadAll`、`AssetBundle.LoadAsset*Internal` 系列、`AssetBundleRequest.asset/allAssets`、`Resources.Load/LoadAll`、`Resources.GetBuiltinResource`。
- **限制 1（bundle 仿真只覆盖 LoadFromFile）**：源码中 bundle 重定向/仿真分支都写死 `if (context.Parameters.LoadType == AssetBundleLoadType.LoadFromFile)`（ResourceRedirection.cs:282/347）；MoyouDE fork 的 README 也明说 "the current implementation only hooks the LoadFromFile/LoadFromFileAsync ways of loading AssetBundles"（[MoyouDE/XUnity.AutoTranslator README](https://github.com/MoyouDE/XUnity.AutoTranslator)）。LoadFromMemory/Stream 只给 loaded 钩子，不给"换成另一个文件"的完整仿真。
- **限制 2（IL2CPP 支持是"有限支持"）**：README 有专节 "## IL2CPP Support"，v5.0.0 原文（[tag v5.0.0 README](https://cdn.jsdelivr.net/gh/bbepis/XUnity.AutoTranslator@v5.0.0/README.md)）："While this plugin offers some level of IL2CPP support, it is by no means complete"，列缺陷：文本钩子能力较差、TextGetterCompatibilityMode 不支持、插件级翻译不支持、IMGUI 翻译不支持。**资源重定向本身 IL2CPP 可用**——源码里有 IL2CPP 专用分支 `Hook_ResourceLoaded_Postfix(... Il2CppReferenceArray<UnityEngine.Object> ...)`（ResourceRedirection.cs:1042），且有 `BepInEx-IL2CPP` 发行包，要求 BepInEx 6 bleeding-edge，README 声明其版本"built against bleeding edge build 704"（master README，BepInEx IL2CPP Plugin 一节）；CHANGELOG 5.3.0 起跟进新版 BepInEx BE（[CHANGELOG](https://github.com/bbepis/XUnity.AutoTranslator/blob/master/CHANGELOG.md)）。
- **限制 3（贴图翻译定位）**：贴图替换是 XAT 的内置用法（`[Texture]` 配置节，dump→按资源名+哈希替换 PNG，README §Texture Translation），但 README 自述 "primarily intended for replacing UI textures, not textures for 3D meshes"，且 SpriteRenderer 钩子是 workaround（"can't actually be hooked properly"）。
- 权重：一手源码 + 官方 README，高。未在本作实测（未核实项：XAT 是否有人在本作发布过中文翻译包）。

### 2B. 自己写 HarmonyX 补丁（一手：BepInEx 文档 + 源码级机制）

- BepInEx 6 官方文档：运行时补丁用 HarmonyX / MonoMod.RuntimeDetour，二选一均可；HarmonyX 用法沿用原版 Harmony 文档（[Patching methods during runtime](https://docs.bepinex.dev/articles/dev_guide/runtime_patching.html)，v6.0.0-pre.1）。Harmony 补丁 target 由 [`HarmonyX wiki`](https://github.com/BepInEx/HarmonyX/wiki/Patching-with-Harmony) 定义（attribute 或手动 Patch）。
- IL2CPP 下可行因为 BepInEx 6 用 Il2CppInterop 生成 interop 程序集，HarmonySupport 把 Harmony 补丁落到原生方法指针上（前作笔记 §4e 本机证据：`Il2CppInterop.HarmonySupport` 在 BepInEx/core，本机 108 个 interop dll）。补丁 `Resources.Load` / `AssetBundle.LoadAsset` 属于"补 UnityEngine 引擎类"，与补游戏类同机制；社区成熟范例是给 IL2CPP 游戏补引擎/游戏方法的现成写法（[Mjolnir 文档 Harmony patches](https://aska-modding-community.github.io/mjolnir-docs/docs/concepts/harmony)，二手但与 Il2CppInterop 机制一致）。
- **坑（IL2CPP 特有，Mjolnir 文档汇总 + 通用 interop 事实）**：
  1. `is/as` 失效：interop 包装按**声明类型**返回，`transform.Find` 拿到的永远测不出 `RectTransform`——必须 `TryCast<T>()`。
  2. **小方法可能被 IL2CPP 编译器内联**：补丁打了也不触发，且无任何报错——要补"调用方"。
  3. 游戏从未调用的 Unity 方法经 interop 可能抛 `MissingMethodException`——优先补游戏自己用的入口。
  4. 已打的补丁**不可靠卸载**（原文 "A disabled mod's patches stay applied, since on IL2CPP they cannot be reliably undone"）。
  5. 泛型方法无法暴露给 IL2CPP（[lustralmodding LUS0303 分析器规则](https://lustralmodding.com/reference/analyzers#lus0103)）。
- 本作实证：`LanluZ/manaka-slider-plugin`（[GitHub](https://github.com/LanluZ/manaka-slider-plugin)，★27）即 BepInEx+Harmony 补丁改游戏行为；前作笔记 §4d 的 Bilibili 实测结论（不要按 GetType 清理克隆组件）同样适用于替换后挂接。
- 权重：文档一手 + 社区交叉印证，高。

### 2C. 加载后改实例（绕开拦截面）

- 原理：等对象已在内存（`FindObjectOfType` / 场景扫描 / 补丁 postfix 拿 `__result`），然后改实例属性：`Renderer.material/mainTexture`、`Image.sprite`、`TMP_Text.font`、`Animator.runtimeAnimatorController`（换 `AnimatorOverrideController`）等。**不依赖资源经过哪个加载函数，因此对"序列化引用"资源也有效**——这是本作主资源（data.unity3d 场景对象）唯一可行的贴图/材质替换面。
- 证据（本作）：
  - 通用去码插件 `DumbRendererDemosaicIl2Cpp_v1.4.6.0`：运行时换/加材质实现去码，不改原版文件（[Bilibili 教程帖 opus 1102892643270000644](https://www.bilibili.com/opus/1102892643270000644)，"使用BepInEx+通用去码插件"，正式版仍可用）。机制细节（是否 shader replace）未核实——插件本身闭源分发。
  - MoreActions 的动作替换/播放即实例层操作（对角色 Animator 播放导入 clip、保留游戏物理与状态），见 2D。
  - 字体替换：根目录放 `NotoSerifSC-Regular.otf`（文件名必须精确）——游戏侧按名字加载字体（前作笔记 §0/§4b 实测）。
- 限制：每帧/每次实例重建（换装、换场景）都要重挂；不是"资源级"替换，mod 间容易争同一实例（前作笔记 Ascension WIRING.md 提到多 mod 争用同一游戏状态）。

### 2D. 自有 AssetBundle + 游戏逻辑挂接（本作已验证的「动作替换」全链路）

- **AnimReplacer → MoreActions 谱系**（一手 README）：
  - AnimReplacer（F95 发布，MIT，作者向 MoreActions 提供了源码）建立"Unity 动画包（AssetBundle，内含 .anim AnimationClip）+ 按原版 clip 同名匹配替换"的模式。
  - [LuMianJun/SecretFlasherManaka-MoreActions](https://github.com/LuMianJun/SecretFlasherManaka-MoreActions)（v1.8.0，BepInEx 6 IL2CPP）沿用并扩展：`BepInEx/plugins/SFMMoreActions/Actions/<包>/*.bundle` 后台 `AssetBundle.LoadFromFile` 加载；"clip 名与原版片段同名时，作为替换资源"；批量或逐个选择替换来源；兼容 AnimReplacer 的动画资源包（"包内控制器或 OverrideController 模板不参与导入，只需复制动画资源包"）。替换选择存插件 cfg（`[Replacements] Enabled/Selections`），不碰存档。
  - Humanoid 动画经游戏角色 Avatar 播放、Generic 按骨骼路径匹配；骨骼清单在 `body-bones.json`（同 README）。
- **服装（Cosplay Loader）**：前作笔记 §4b 已记录其数据目录 `ModCosplays`/`ModMaterials`；内部格式（是否 Unity AssetBundle + 清单）为**推测，未核实**——F95 帖被 Cloudflare 拦截（见文末），GitHub 无公开源码仓库（检索未找到，2026-12-08）。
- 限制：需要懂游戏骨架/资源名；bundle 必须按 Unity 2022.3 打包（版本不匹配会加载失败或行为异常——通用 Unity 事实，本作未实测版本容差）；皮肤网格类 mod 卸载后存档引用残留（Cosplay Loader 已知问题，前作笔记 §4b）。

### 2E. StreamingAssets 那个加密 bundle 的可拦截性

- 前作笔记 §6：`StreamingAssets/StandaloneWindows64/-265379604`（223MB）"整体加密"。`IKA9nt.Encrypter` 程序集在 ScriptingAssemblies 里（推测用于解密）。
- 含义：若游戏经 `AssetBundle.LoadFromFile` 从解密后内存/临时文件加载，ResourceRedirector 的 loaded 钩子仍能拿到结果（postfix 换内容），但 **LoadFromFile 路径仿真（§2A 限制 1）对它多半不适用**；若解密走 `LoadFromMemory/Stream`，prefix 路径替换不可用、只有结果级替换。**本作实际调用路径未核实**（不运行游戏的前提下无法确认），标【未核实】。

## 3. 推荐

1. **贴图（尤其 UI/界面）**：优先 XUnity.ResourceRedirector（ResourceLoaded postfix）或 XAT 的贴图翻译管线；3D 模型贴图用 §2C 实例替换。
2. **动作**：照 MoreActions/AnimReplacer 模式——自有 .bundle + 同名 clip 匹配 + Animator 层播放，替换选择写插件 cfg。这是本作唯一有开源全链路验证的路线。
3. **UI 预设**：不改原版 prefab（在 data.unity3d 里、走序列化引用），用"克隆原生控件实例 + 挂自己数据"（前作笔记 §4d 的 Bilibili 实测方案）。
4. **通用兜底**：HarmonyX 补丁游戏自己的加载/装配函数（而非引擎通用函数），避开内联与 MissingMethodException 两个坑；补丁视为不可卸载，设计上让"禁用 = 不加载插件"。
5. 管理器侧动作：部署 .bundle/.json/字体文件到约定目录 + 管理 cfg；不做内存补丁（那是插件的事）。

## 4. 边界清单：知识可提取、资产不可分发

前作笔记已确认游戏 readme 原话：**禁止游戏数据的二次利用、再配布、无断转载、抽出**。落到工程红线：

**可提取（知识/结构，低风险面）**：
- 资源清单：名字、类型、数量、PathID、容器结构（前作笔记 §6 的 276,761 对象统计即属此类）。
- 类名/方法名/字段名（来自 global-metadata.dat，本就是 interop 生成的必需品；BepInEx 社区常规）。
- 骨骼路径、动画 clip 名、UI 层级结构（如 `GameSystemMenu(Clone)/...`）、动画事件名、任务 .code 表达式语法（felixchaos 编辑器文档化 177+ 条件）。
- 为兼容目的记录的"替换目标名清单"（如"原版坐姿 clip 叫 X"）。

**不可分发（资产本体，明确禁止）**：
- 从 data.unity3d 导出的贴图、网格、动画 clip、音频、shader、字体文件本体；resources.assets/.resS 内容；StreamingAssets bundle 解密内容。
- 游戏文本/翻译基准（XAT 的 dump 功能 README 连写三遍 "Never redistribute the mod with this enabled"——dump 出的贴图同理）。
- 存档解密后的内容再分发。
- 操作约定：管理器只做"通道"（把用户合法持有的 mod 包放到约定目录、写 cfg），自身仓库不带任何游戏资产与解密产物；兼容用资源名写死在代码/文档中属于知识，导出的资产文件一律不进仓库。

## 仍未回答的问题

1. 游戏是否真的用 `Resources.Load` 加载过可替换资源（还是几乎全走序列化引用）——不运行游戏/不挂钩无法确认；决定 ResourceRedirector 对本作的覆盖率。【未核实】
2. StreamingAssets 加密 bundle 的运行时加载路径（FromFile 还是解密后 Memory）与内容。【未核实】
3. Cosplay Loader 的 ModCosplays 内部格式与加载方式（GitHub 无源码，F95 拦截）。【未核实】
4. XAT 当前 master 的 IL2CPP Support 一节相对 v5.0.0 是否扩充（master README >100KB 截断，未能全文读取；v5.0.0 文本已核）。【部分核实】

## 需要登录或人工处理的链接

- F95 Cosplay Loader 帖 <https://f95zone.to/threads/secret-flasher-manaka-cosplay-loader-mod-2-2-1.273479/> —— Cloudflare "Enable JavaScript and cookies" 拦截，未登录未读（web_fetch 403）。
- F95 Anim Replacer 帖 <https://f95zone.to/threads/secret-flasher-manaka-anim-replacer.299100/> —— 未直接读取；其机制经 MoreActions README（引用该项目及作者提供的源码、MIT）二手转述。
- F95 主帖与 Ascension 帖同域，预计同样拦截。
