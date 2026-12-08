# 研究：翻译、动作、贴图内容包的格式与加载方式

**问题**：翻译/语言包、动作替换（Anim Replacer）、贴图替换三类内容包各自的格式、放置路径与加载方式？哪些可做成"纯数据包"，哪些必须配插件？

**日期**：2026-12-08
**状态**：回答（三类均有一手来源支撑；个别细节见文末「仍未回答的问题」）

---

## 结论速览

| 类别 | 内容格式 | 放置路径 | 加载方式 | 纯数据包可行性 |
|------|---------|---------|---------|--------------|
| 翻译/语言包 | 纯 JSON `{key: string}`（{0} 占位符） | `BepInEx/plugins/<插件名>/xx.json`（与插件 dll 同目录） | BepInEx 插件 Harmony 挂游戏 `Localizer`，写入 5 个语言槽 | **不行**——必须配一个"翻译加载插件"，但一个通用插件可服务任意多个 JSON |
| 动作替换 | Unity AssetBundle（无后缀 `animbundle` 文件，含命名以 `_new` 结尾的 AnimationClip） | `BepInEx/plugins/AnimReplacer/` 或 `BepInEx/plugins/SFMMoreActions/Actions/<包名>/` | AnimReplacer 插件（或 MoreActions 插件）运行时把原动画换为 bundle 内 clip | **不行**——bundle 是数据，但必须配宿主插件来加载替换 |
| 贴图替换 | 普通 PNG，文件名编码绑定规则 | `BepInEx/plugins/ModImages/`（套装子目录 `ModImages/Select/<套装名>/`） | Texture Replacer（kumarin，通用插件，IL2CPP 版）扫描目录、运行时替换 | **接近纯数据**——PNG 本身是纯数据，但依赖通用 Texture Replacer 插件在场 |

共性结论：三类都"数据 + 插件"分离，但**没有任何一类是零插件的纯数据包**；所有加载路径都经过 BepInEx/plugins。对 mod 管理器而言，三类都可以建模为「插件包（含 dll）+ 数据附件（json / animbundle / png）」的同一包装形态。

---

## 1. 翻译 / 语言包

### 一手证据：skilldiez/Secret-Flasher-Manaka-Rus（俄语包，MIT，源码可审）

- 格式：纯 JSON 映射，键为游戏文本键（如 `item_peeing_not_water`、`difficulty_casual`、`rp_buff_expose`），值为字符串，支持 `{0}` 占位符。文件 `res/ru.json`，1183 条译文。
  https://github.com/skilldiez/Secret-Flasher-Manaka-Rus
- 放置：`BepInEx/plugins/SkilldiezRus/{SkilldiezRus.dll, ru.json}`——README 明确要求 JSON 必须与 dll 同目录，否则插件找不到。
- 加载机制（src/Plugin.cs 已核实）：Harmony **postfix** 挂游戏类 `Localizer.LoadLocalizeDataIfNot`，在游戏装载完语言数据后运行 `Process()`，用 `IL2CPP.il2cpp_gc_wbarrier_set_field(arrPtr, slot, strPtr)`（带 write barrier 的 IL2CPP 字段写入）把译文写进全部 **5 个语言槽** 数组。日志特征：`applied 1183 translations (5915 language slots)`。
- 效果：因为写满 5 个槽，游戏内语言设置选什么都不影响——译文在任何语言下生效。这也与既有笔记「语言包=插件替换 5 个语言槽」（docs/research/manaka2-game-and-mod-scene.md）互相印证。
- 附带工具价值：该插件能把全部文本键 dump 到 `dump_latest.json`——即"提取待翻译键"已有一个可复用的现成实现。
- 字体：俄语（西里尔）无需替换字体，README 未提及任何字体步骤；推测游戏自带 LiberationSans 已覆盖西里尔（**未核实**，未读字体资源清单）。CJK 翻译则必须配字体（见下）。

### 字体（中文/韩文包的必要附件）

- 本机已改装副本（只读盘点，**已证实**）：游戏根目录存在 `NotoSerifSC-Regular.otf`（24.5MB），文件名必须精确；`BepInEx/plugins/` 下有 junction 形式的字体包 `manaka.font-noto-serif-sc`，其 `mod.json` 为 `type=asset, entry=fonts, id=manaka.font-noto-serif-sc`，字体本体放 `fonts/` 子目录。
- 含义：语言槽文本是"纯数据"，但 CJK 译文的**显示**依赖根目录精确文件名的字体文件（或字体 asset 包）。做中文/韩文语言包时字体是必须的附加数据文件。

### F95 上的其他语言包（二手定位，正文细节未核实）

主帖 Extras 区列有：Spanish TL（post-17667875）、Ukrainian TL（post-18699499）、Thai TL（post-21564317）、Russian TL（page-278#post-22129126），均见
https://f95zone.to/threads/secret-flasher-manaka-v1-1-3-sheablesoft.256682/
（实测打开 Ukrainian TL 定位偏移未读到正文；推测同为"插件+JSON"形态，**未核实**。）

### AI 可生成的最小翻译包草图

```
my-translation-pack/
├─ SkilldiezRus.dll            # 可直接复用 skilldiez 的 MIT 插件（或自编译通用加载器）
└─ zh-Hans.json                # {"item_peeing_not_water": "没水也嘘嘘（{0}）", ...}
# 放置：BepInEx/plugins/MyTranslationPack/ （dll 与 json 同目录）
# 可选：../NotoSerifSC-Regular.otf 放游戏根目录（CJK 必需，文件名精确）
```

**校验点**
1. 启动后 `BepInEx/LogOutput.log` 出现 `applied N translations`；N 应等于 JSON 键数。
2. 游戏语言无论选哪种，目标文本均显示译文（5 槽生效）。
3. JSON 内出现游戏没有的键 → 被静默忽略（dump_latest.json 可对照全集）。
4. CJK：乱码/方框 = 字体缺失或文件名不精确。

---

## 2. 动作替换（Anim Replacer）

### 一手证据 A：F95 AnimReplacer 帖（作者 eifthbazvfn，v1.0.0，MIT，源码公开）

https://f95zone.to/threads/secret-flasher-manaka-anim-replacer.299100/

- 安装：`(游戏路径)\BepInEx\plugins\AnimReplacer\anim.dll`；F1 开 UI。**动画数据放同一目录**。
- 数据制作流程（作者原帖"Create Your Own Animations"）：
  1. Unity Hub + **Unity Editor 2022.3.62f2**（与游戏版本一致）。
  2. **AssetRipper.GUI.Web 1.3.14** 把游戏文件导出为 Unity 工程（作者注明仅限非营利/教育用途）。
  3. 在导出工程的 `AnimationClip` 文件夹内做动画：**替换类**命名 = 原名 + `_new`（如 `Female_Idle_Base_new`）；**新增类**任意名 + `_new`（如 `V-sign_new`）。Clip 必须放 `AnimationClip` 文件夹。
  4. Unity 菜单 Tools → **Build and Verify PURE Bundle**。
  5. 取 `AnimBundles/<名字>/` 下**无后缀**的 `animbundle` 文件（作者称只需这一个，其余产物忽略），复制到 `BepInEx\plugins\AnimReplacer\`。
- 机制：替换"基础站姿动画"实现，触发后必须按对应热键取消，否则角色停留在触发的动作上。

### 一手证据 B：LuMianJun/SecretFlasherManaka-MoreActions（中文社区，规约更完整）

https://github.com/LuMianJun/SecretFlasherManaka-MoreActions

- 动作包路径：`BepInEx/plugins/SFMMoreActions/Actions/<包名>/`，每包一个子文件夹，内容 = Unity AssetBundle（`.bundle`，含 AnimationClip）+ 可选 `action.json` + 可选 `expression.json` + 可选外部音频（WAV PCM16/float32、MP3）。
- 绑定规则：bundle 内 clip 名与原版片段**同名（区分大小写）** → 进"管理动作替换"页作为替换资源；不同名 → 作为新增动作进原版转盘（数字键 1-8 开轮盘，Z/X 翻页）。
- `action.json` 元数据字段（README 原文样例）：`id, displayName, description, bundle, clipAsset, variants{ikuClipAsset, alternateClips, breastSize{smallClip,bigClip,thresholds[-100,0,700]}}, audioAsset/audioFile/audioDelaySeconds/volume, stateSpeed, useMotionSpeedScale, loop, requirements{posture: Standing|Any|NativeChair, requiresHands, frontExposure}, bodyMask: FullBody|UpperBody|LowerBody, bonePaths[], writeHipTranslation, writeFaceMorphs, keepGameExpressions, expressionFile, followFaceCamera, showInRing, nativeKind, stats{ecstasyPerSecond, dokidokiAdd, moisturePerSecond, staminaPerSecond, strange, strangenessScale, discomfort, canStartPee}, poseMission, useClipEvents, events[], onStart/onFinish/onCancel`。
- 容错：未知顶层字段记 `ACTION_PACK_UNKNOWN_FIELD` 后继续；带音乐的动作不可 `loop=true`。
- 兼容性：README 称兼容 AnimReplacer 的动画资源包（其 dll 可省略）——即两个宿主插件消费同一种 bundle 数据。
- 共享文件 `body-bones.json`（49 条骨骼路径）为插件级共享数据，勿删。

### AI 可生成的最小动作包草图

```
Actions/MyPose/                    # MoreActions 规约
├─ MyPose.bundle                   # Unity 2022.3.62f2 打的 AssetBundle，含 AnimationClip
├─ action.json                     # {"id":"MyPose/Pose","displayName":"姿势","bundle":"MyPose.bundle","clipAsset":"Pose", ...}
└─ (可选) expression.json / bgm.wav
# AnimReplacer 规约的等价物：无后缀 animbundle 文件放 BepInEx/plugins/AnimReplacer/
```

**校验点**
1. `BepInEx/LogOutput.log` 无 bundle 加载错误 / `ACTION_PACK_UNKNOWN_FIELD`（若有，核对字段名）。
2. 替换类：同名 clip 生效后原动作位置变为新动画；新增类：转盘中出现新动作图标。
3. 动画版本必须 Unity **2022.3.62f2** 打包，版本不符会加载失败或骨骼错位。
4. 带音频的包确认 `loop` 与音频设置不冲突。

---

## 3. 贴图替换

### 一手证据 A：kumarin Texture Replacer（通用 Unity BepInEx 插件，v1.4.0.2）

https://f95zone.to/threads/bepinex-plugin-texture-replacer-v1-4-0-2.118422/

- 放置：`BepInEx/plugins/ModImages/`；插件运行时扫描并替换，**不修改任何游戏资产文件**。
- **文件名即配置**（去扩展名后解析）：
  - `texture_00` → 按 Unity 贴图名精确匹配；
  - `texture_00_<8位hex>` → strict hash 模式（hash 不匹配则静默跳过）；
  - `texture_00_<8hex>_`（尾随下划线）→ dump 式：hash 优先 + 128x128 视觉签名兜底（**推荐**，跨 GPU 可移植）；
  - 名字尾部 `_` → 字面匹配；>8 位 hex 视为防重复后缀；同名唯一文件可省略 hash。
- dump 工作流：游戏内 Alt+F11 / Alt+Shift+F11 把场景贴图导出到 `BepInEx/plugins/ModImagesDump/<Scene>/texture_00_<crc32>_.png`；生成 `Texture_Replacer.hashmap.txt` 报告。
- 套装：`ModImages/Select/<套装名>/` 子目录，游戏内 F12 轮换。
- 兼容 Mono 与 IL2CPP（本作用 IL2CPP 版），支持 UI sprite 与 Live2D 图集；游戏运行中热生效。

### 一手证据 B：F95 Texture Edits 帖（CinaBunZee 社区贴图合集）

https://f95zone.to/threads/secret-flasher-manaka-texture-edits.288994/

- 安装指引原文要点：先装 BepInEx，再装 **Texture Replacer 的 IL2CPP 版**，跑一次游戏生成 cfg 与目录；"自定义贴图放 ModImages 文件夹即可加载"；v1.4 起文件名可省略 hash 与尾随 `_`。另有 Youyang_ 的 Performance Fix（把周期性扫描改为仅首次大加载时执行）。

### 交叉证据：Ascension 整合包

https://f95zone.to/threads/secret-flasher-manaka-sfm-ascension-mod.312261/

- copy-and-merge 安装、捆绑 Texture Replacer / AnimReplacer / MPAsset；贴图操作示例「delete BepInEx/plugins/ModImages/ForFaceTexture.png」「Tex_Body.png = 身体贴图」——证实本作社区贴图包的事实标准就是 ModImages 目录 + PNG。

### AI 可生成的最小贴图包草图

```
ModImages/
├─ texture_00_<crc32hex>_.png      # dump 式命名（推荐）：Alt+F11 从 ModImagesDump 取名后改图
└─ Select/MyCostume/               # 可选套装
   └─ Tex_Body.png                 # 同名唯一文件可省略 hash
```

**校验点**
1. 游戏内 F12 能看到套装 / 热生效换图。
2. strict hash 命名若拼错 hash → 静默不替换（无报错），务必用 dump 文件名原样改名。
3. 读 `Texture_Replacer.hashmap.txt` 核对每张图的绑定命中情况。
4. `BepInEx/LogOutput.log` 中 Texture Replacer 的加载行数 = 命中贴图数。

---

## 与 mod.json（mod-station schema v1）的映射建议

按 docs/research/manaka-mod-station-inventory.md 的 schema v1（type: plugin/missions/map/asset）：
- 翻译包 → `type=plugin`（entry=dll）+ 附件 json（和字体 asset 依赖，可写 dependsOn 指向字体包如 `manaka.font-noto-serif-sc`）；
- 动作包 → `type=plugin`（宿主插件 AnimReplacer/MoreActions 已装时可降级为数据包形态，但 schema 没有独立 "anim" 类型——这是 schema 的一个潜在缺口）；
- 贴图包 → `type=asset` 最贴近（纯 PNG 数据），但依赖 Texture Replacer 插件在场，应表达为 dependsOn。

## 证据边界声明

- 检索范围：F95 主帖 Extras 与 4 个 mod 专帖（Anim Replacer / Texture Replacer / Texture Edits / Ascension）、GitHub 上 skilldiez 与 LuMianJun 两个开源仓库、本机已改装副本只读盘点。语言：中文/英文/俄文资料。
- 西/乌/泰三个语言包帖子只拿到链接，未读正文（见下节）；西班牙语包是否同为"插件+JSON"形态**未核实**。
- AnimReplacer 与 MoreActions 对 bundle 打包设置（压缩、平台目标）的细节要求未逐字核实（两者 README/帖都只说 Unity 2022.3.62f2 + 原工程导出流程）。

## 补充（2026-12-08 登录态实读）

来源：登录态实读 F95 主帖西/乌/泰三个 TL 楼层、Anim Replacer 帖第 1/8 页、Custom Missions 帖第 1 页（后者为笔记 §1 字体结论提供一手旁证）。

1. **乌克兰语包格式（部分回答原缺口 1）**【post-18699499，作者 Hubnyi】：是 BepInEx 插件包，但**不是**"通用翻译插件+JSON"的等价描述——原文：\"It comes with Texture_Replacer_BE_il2cpp.dll with 2 textures... to enable the localized graffiti texture and menu title.\" 即它自带 Texture Replacer（IL2CPP 版）+ 2 张 PNG 来替换涂鸦贴图与主菜单标题图；纯文本部分的加载机制帖内未说明（README_UA.txt 未抓取）。可确认：**主菜单标题这类图片 UI 没有文本翻译入口，社区用 Texture Replacer 换图解决**（原缺口 4 部分回答：存在独立入口，但是贴图替换而非 JSON）。
2. **西班牙语包（仍不能定格式）**【post-17667875，作者 SkullCat667，2025-07-29】：正文只说 \"I made a spanish translation... Please read the README.txt (or \"LÉEME.txt\") file contained inside for installation instructions.\" 未提插件与 JSON；帖内可见附件未抓取，格式仍未核实。
3. **泰语包（正文被截断，仍未核实）**【post-21564317，作者 doffin，2026-09-08】：正文截断（总 2196 字符未抓全），附件 SecretFlasherManaka_ThaiMod_v1.1.3.zip（https://attachments.f95zone.to/2026/09/6472960_SecretFlasherManaka_ThaiMod_v1.1.3.zip）未下载，命名暗示按游戏版本 v1.1.3 打包。
4. **AnimBundle 打包设置（缺口 2 仍无压缩/平台细节）**：Anim Replacer OP（post-20412694，eifthbazvfn，2026-05-18）确认流程为 Unity 2022.3.62f2 + AssetRipper.GUI.Web 1.3.14 + 菜单 **Tools → \"Build and Verify PURE Bundle\"**，取 `(Unity project path)/AnimBundles/(名字)` 下**无后缀** animbundle 文件，\"You only need to copy the suffix-less \"animbundle\" file\"。压缩格式（LZ4/LZMA）与目标平台两处来源均未明说，缺口保留。新增两条使用侧事实：插件需先带 dll 跑一次游戏生成 AnimReplacer 目录（post-20584893，ttsleep）；穿大衣时外套手臂动画会覆盖替换动画，需脱外套（post-20537566，ruufah）。
5. **字体补充（缺口 5 相关旁证）**：俄语免字体仍未验证；但 Custom Missions OP（post-17601844，Crisp2002）一手确认：\"The game uses the 'Noto Serif' fonts\"，缺亚洲字符时把如 NotoSerifSC-Regular.otf 放游戏根目录；v2 段给出**精确文件名白名单**（NotoSans/Serif × Regular/JP/SC/TC/KR，ttf/otf 皆可），\"Sans fonts are used for the smartphone, Serif for the subtitles and the rest of the game\"——证实笔记 §1 字体结论，并补充 Sans/Serif 用途分工。
6. **Texture Replacer 多切片 PNG 命名（缺口 3）**：抓取页未涉及，仍无答案。

## 补充（2026-12-08 登录态实读：Texture Edits 帖第 1–2 页全文）

来源：https://f95zone.to/threads/secret-flasher-manaka-texture-edits.288994/ （CinaBunZee 首帖 post-19607443，2026-02-26，后续更新至 2026-11-03）

1. **分发格式**：普通 PNG；**带透明通道的图必须打包成 zip 上传**（论坛直传会转格式丢透明），作者建议除预览图外一律 zip。由于站内上传限制，全部贴图包集中在 PIXEL 网盘：https://pixeldrain.com/l/Eso4wqid ；站内附件只是单张示例/参考图（首帖引用块列了 25 个 attachments 链接，如 https://f95zone.to/attachments/5759343/ 、5759352、5759353…5774137）。
2. **安装**：装 BepInEx（或直接下预装版游戏）→ 装 **Texture Replacer 插件的 IL2CPP 版** → 跑一次游戏生成 cfg 与目录 → 得 `BepInEx/plugins/ModImages/`（放自定义图）与 `ModImagesDump/`（dump 输出）两个目录。与笔记既有结论一致。
3. **命名规则细化（对既有“文件名即配置”结论的修正/补充）**：新版插件可省略文件名尾部 `_hash`（“Only delete the hash number and the '_' that proceeds it”）；**例外**：`texture_3` 开头的 NPC 贴图因同名只靠 hash 区分，“看起来可能仍需 hash”（作者自述 “I could be wrong”，post-19607443）。即 hash 可省略不是无条件的。
4. **社区实际工作流**（CinaBunZee post-19662770，回 Multa post-19662715 求助“贴图不生效”）：Alt+F11 dump 当前场景贴图到 ModImagesDump/ 下**按场景分目录**（kobini、apartment 等），找到目标贴图（如 painting01/pcscreen/casual4）**原样复制其含 hash 的文件名**给新图，放 ModImages。根因：文件名 hash 需与运行时匹配，别处下载的 PNG 直接放进去不生效。另有 Youyang_ 的 Performance Fix（把周期性扫描改为仅首次大加载）。
5. **替代路线与坑**（AkaiKo post-19640403/19643450；kumarin post-19644270）：Texture Replacer 被 ILSpy 反编译发现**每 ~2s 轮询重载文件**、帧尖峰 ~50ms、闭源不可改，AkaiKo 改用 3DMigoto 性能优化 fork（XXMI，github.com/SpectrumQT/XXMI-Libs-Package）hook DX11 pixel shader 换纹理，还支持按单体 dump 与改 draw call 加透明效果；**坑：crc32 hash 随 GPU 不同**，dump 出的 PNG 在别的机器上 hash 不匹配不生效。首帖顶楼也将此列为 “Alternate Methods (Loading Textures)”。
6. **编辑侧观察**：作者用网页版 Photopea 改图（post-19670075）；身体 UV 中乳头区与胸部区分离，跨区连续图案需手动对齐（post-19678311）；社区例图命名如 `Selestia_body22_08ec2805.png`、`door03_1_f3c28a86.png`（原版名+8 位 hash）。

## 补充（2026-12-08 翻译包实读：泰语包 + 乌克兰语包）

> 证据等级：【直接】= 文件/文档实读；【间接】= DLL 字节扫描字符串（类/方法名、日志串），逻辑未核实。

### 泰语包（SecretFlasherManaka_ThaiMod_v1.1.3，作者 Doffin/DolphinKawaii）【直接+间接】

1. **ThaiTranslation.txt 格式已答**：`key=value` 逐行文本（非 JSON、非行号索引）。全文 3666 行 = **1220 条 键=泰译** + 1220 条注释 + 1222 空行。每条译文上一行带 `# [UA: <乌克兰语原文>]` 注释——**泰语包直接从乌克兰语包派生**。键与俄语包同一键空间（`item_peeing_not_water` 等）。插件读法（间接）：`ReadAllLines` 逐行 split（`LoadTranslations`）；找不到外部文件时回退**内嵌资源** `SecretFlasherManaka.ThaiLocalization.ThaiTranslation.txt`（`GetManifestResourceStream`）。日志串还出现 `HubnyiUkrainian.txt`/`translation_th.txt` 兼容文件名。
2. **字体加载已答**（间接）：三路 fallback——①插件目录 `ThaiFont.ttf` 经 `TMP_FontAsset.CreateFontAsset` 生成动态字体并 `LoadAndInjectFontGlyphs` 预烘焙泰文字形进图集；②失败则 `CreateDynamicFontFromOSFont` 加载 Windows 字体（硬编码 `C:\Windows\Fonts\LeelawUI.ttf`、`leelawad.ttf`、`tahoma.ttf`）；③注入 `TMP_Settings.fallbackFontAssets` 与游戏主字体 `fallbackFontAssetTable`（`SwapFontIfNeeded`/`FindMainGameFont`）。即泰语包=翻译 txt + ttf 双附件，与 §1「CJK 必须配字体」同构。
3. **文本替换机制已答**（间接）：Harmony postfix 挂 `ExposureUnnoticed2.Scripts.Base.Localizer.Trans(String)`（`Localizer_Trans_Postfix`），另挂 TMP 渲染层：`TMP_Text.set_text` prefix、`TextMeshProUGUI/TextMeshPro OnEnable` postfix、UI 专用补丁（Handcuffs/BlackCensor/MessagePanel）。与俄语包同路数 + TMP 层兜底。
4. **插件身份**（间接）：GUID `com.secretflashermanaka.thailocalization`，版本 **1.0.0**，BepInEx 6 IL2CPP BasePlugin，.NET 6。会 dump 全部文本键到 `ThaiLocalization-labels-dump.txt`（同俄语包 dump 功能）。无仓库/license 字符串。

### 乌克兰语包（ManakaHubnyiUkrainian）【直接+间接】

1. **文本替换机制**（间接）：与泰语包同一代码家族——postfix `Localizer.Trans(String)` + TMP 层补丁。GUID **`com.secretflashermanaka.uilocalization`**，版本 **1.0.0**，.NET Framework 4.6.2 目标（BepInEx IL2CPP）。
2. **翻译数据存放已答**：**内嵌资源为主**（`HubnyiUkrainian.HubnyiUkrainian.txt` 经 `GetManifestResourceStream`），找不到时回退插件目录外部 txt。同为 `key=value` 逐行格式。
3. **字体已答**：内嵌 `Ukrainian.notoserifjp-ukr.asset`——**现成 TMP_FontAsset**（资产文件，非 ttf 运行时转换）。两包两种方案：ttf 转换（泰）vs 预制 .asset（乌）。
4. **ModImages 命名规则已答**【直接】：`<原贴图名>_<32位hex>.png`。包内两个文件名在磁盘上是**双重乱码**（日文 UTF-8 被 CP932 误读再编码；`らくがきselestia2_8371...png` 可逆向恢复，另一个含不间断空格恢复失败）——说明贴图替换按"文件名文本匹配原贴图名"，对文件名编码敏感；管理器应容忍此类损坏包。
5. **Texture_Replacer_BE_il2cpp 版本已答**（间接）：GUID `com.kumarin.Texture_Replacer`（patch ID `com.kumarin.Texture_Replacer.patch`，属性 GUID `758807bf-eee2-4dda-9fcb-14770338f3c6`），版本 **1.0.8.2**，.NET 6 IL2CPP。机制：patch `Anima2D.SpriteMeshInstance.get_spriteTexture` + 场景加载钩子，扫描 `ModImages\*.png` 运行时替换，含 `ModImagesDump` 导出（命名规则由 dump 生成）。
6. **README 要点**【直接】：需 BepInEx 6 be.752 IL2CPP；dll 放 `BepInEx/plugins/`；**游戏内语言必须选英语**（英文槽作基准，与"写满 5 槽"的俄语包策略不同）。

### 对翻译包通用结论的修正

- §1 草图"一个通用插件可服务任意多个 JSON"仍成立，但生态里实际流通的是 **`key=value` 逐行 txt**（泰/乌）而非 JSON（仅 skilldiez 俄语包用 JSON）。管理器解析器应同时支持两种格式，并识别"派生包"（泰语包内嵌乌克兰原文注释）。
- 泰、乌两包复用同一 `com.secretflashermanaka.*` GUID 前缀与同一代码骨架——同作者/模板家族而非独立实现，评估兼容性时视为一个实现。

## 仍未回答的问题


1. 已部分回答：见补充 §1–§3（乌克兰语=BepInEx 插件包+Texture Replacer 换图；西/泰仍未核实）。
2. 仍未回答：见补充 §4（仅确认菜单项名与产物形态，压缩/平台未明说）。
3. Texture Replacer 对 Live2D 图集替换时多切片 PNG 的命名细则（帖中提及支持，细节未展开）。
4. 已部分回答：见补充 §1（主菜单标题图社区用 Texture Replacer 换图，无 JSON 入口）。
5. 仍未回答：见补充 §5（仅获得官方字体白名单与 Sans/Serif 分工，西里尔覆盖未验证）。

## 需要登录或人工处理的链接

- https://f95zone.to/threads/secret-flasher-manaka-v1-1-3-sheablesoft.256682/post-18699499 （Ukrainian TL 帖，锚点定位偏移，需人工翻页找到正文）
- （其余 F95 帖本次均以登录态只读打开成功，无验证码拦截）

## 补充（2026-12-08 AnimReplacer 落点核实）

- **落点**：本节 §2 一手证据 A（F95 AnimReplacer 帖，作者 eifthbazvfn）已明示：插件与动画数据同目录，即 `(游戏路径)\\BepInEx\\plugins\\AnimReplacer\\`（anim.dll 与无后缀 animbundle 文件并列）——落点**有一手来源**，规格表 §4 的"（待实测）"可改为该结论，无需再实测。
- **GUID**：仍未找到一手来源。F95 帖需登录，作者称源码公开（MIT）但帖子内/公开搜索均未检索到 GitHub 仓库链接（2026-12-08 用 "SecretFlasherManaka AnimReplacer eifthbazvfn github" 等词组 web 搜索，命中的均为无关项目）。本机已改装游戏副本 plugins 目录无 AnimReplacer，无 DLL 可扫。**不猜 GUID；需登录 F95 或取得 DLL 后再补。**
- 旁证（宿主等价性）：MoreActions 1.7.1 README 称兼容 AnimReplacer 的动画资源包（其 dll 可省略）——两个宿主消费同一种 bundle 数据，落点差异只在目录名（AnimReplacer/ 平铺 vs */Actions/ 子目录）。见 map-loader-packages.md §补充 B。
