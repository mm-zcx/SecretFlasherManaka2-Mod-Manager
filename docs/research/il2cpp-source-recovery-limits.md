# IL2CPP 游戏能否把源码整个逆向出来——决策笔记

> 面向非程序员决策者。回答一个问题：像「雷赛卡2」这样的 Unity IL2CPP 商业游戏，能不能被人把源码（游戏代码和资源）整个还原出来？

## 结论速览

1. **源码文件本身不在游戏包里**【直接证据，Unity 官方文档】。IL2CPP 构建把 C# 先编成 IL 再转成 C++，最后编成机器码（GameAssembly.dll），发布包里没有 .cs 源码、也没有可直接反编译的 IL（对比 Mono 构建有 Managed 目录下的 DLL，ILSpy/dnSpy 能近乎完整还原成可读 C#）。但 Il2CppDumper 这类工具能从 GameAssembly.dll + global-metadata.dat 恢复出**全部类型名、方法签名**，所以"类长什么样"基本是公开可读的，"方法干了什么"不是。
2. **能还原的：类/方法签名（接近 100%）**；**很难还原的：方法体**——只剩原生机器码，要用 Ghidra/IDA 逐个函数人工反编译，得到的是没有局部变量名、没有注释的近似 C 伪代码；想拼回"可编译的 C# 工程"至今没有成熟工具（Cpp2IL 自述 WIP、"不生成 IL"）【直接证据，各工具 README】。
3. **资源（图片/模型/音频/场景）用 AssetRipper/AssetStudio 可以批量导出**，但 Shader 无法还原成源码（标准版无反编译，付费版才是实验性功能），MonoBehaviour 上的自定义逻辑只剩"桩"——字段数据在、代码在 GameAssembly 里【直接证据 + 工具文档】。本游戏 StreamingAssets 223MB 整体加密，导出前要先解决解密【背景已核实】。
4. **整游戏反编译是周级到月级的多人工程，不是"一键完成"**：2.4GB 单一归档 + 45 个 .resS；社区有大型项目导出超过 30 小时、损坏率/缺引用常见的记录【推断 + 间接证据，见 §3】。
5. **法律与规约都不给"整包提取再分发"留空间**：游戏 readme 明文禁止一切提取/再利用/再配布【背景已核实】；DLsite 用户规约禁止对平台软件做逆向工程与解析【直接证据】；日本著作权法第 30 条的私用复制例外对明知规避技术保护手段的情形不适用、第 113 条把相关规避行为列为视为侵害【直接证据，e-Gov 条文】；中国《计算机软件保护条例》第 17 条的"学习研究"例外范围很窄，第 24 条明确禁止故意避开/破坏技术措施【直接证据，条文】。
6. **对本项目（启动器 + mod 管理器），不需要逆向源码，也从未打算碰 data.unity3d**。够用且便宜的路径：本地个人参考 Il2CppInterop 生成的 interop 程序集（BepInEx 已自动生成）+ Il2CppDumper 的 dump.cs 按需查阅 + 需要时只反编译单个函数。IG5（Ghidra 工作台）对 IL2CPP/Unity 没有专门支持，不能替代 Il2CppDumper，且许可证为 CC BY-NC-SA（非商业）【直接证据，README/LICENSE】。

## 0. 检索边界与既有笔记

- **检索来源**：Unity 官方文档（docs.unity.cn / docs.unity.com）、Il2CppDumper / Cpp2IL / Il2CppInterop / AssetRipper 官方 README、GitHub API（IG5 仓库）、e-Gov 日本法令 API（著作权法原文）、中国政府网/法院系统转载的《计算机软件保护条例》全文、DLsite 用户规约、ci-en 创作者公告、搜索引擎（日/英/中）。时间范围截至 2026-12-08；语言日/英/中。**未做**：不分析任何本地二进制、不安装工具、不下载游戏文件（按任务约束）。
- **既有笔记（不重复）**：docs/research/il2cpp-plugin-workflow.md（BepInEx 插件开发工作流，含 interop 生成流程与 Harmony 限制）；docs/research/manaka2-game-and-mod-scene.md（游戏目录结构、data.unity3d/StreamingAssets、readme 禁止条款、本机 BepInEx 状况）。
- **证据标记**：【直接证据】= 一手来源原文或本机已核实事实；【推断】= 由证据推出、未逐项验证。

## 1. IL2CPP 编译管线：IL 在发布包里还在吗

**管线**（Unity 官方手册，2022.3 版）：① Roslyn 把 C# 编译成 .NET DLL（托管程序集，内含 IL）；② Unity 做 managed bytecode stripping（按引用裁剪，把没被用到的代码剪掉）；③ IL2CPP 后端把**所有**托管程序集的 IL 转成标准 C++ 代码；④ C++ 编译器把生成的 C++ 和 IL2CPP 运行时一起编成原生二进制（Windows 上即 GameAssembly.dll）——AOT（提前编译），对照 Mono 后端是运行时 JIT【直接证据，IL2CPP Overview 页】。官方 Windows 播放器文档列出发布产物：GameAssembly.dll（含 IL2CPP 运行时+全部脚本代码）、global-metadata.dat 等，**没有托管 DLL 也没有 IL**；唯一含生成 C++ 源码与 PDB 的目录（BackUpThisFolder…）按官方说明"不要随游戏分发"【直接证据，Windows Player: IL2CPP 页】。本机已核实：游戏目录无 Managed 目录（非 Mono）【背景已核实】。

**与 Mono 构建对比**：Mono 构建发布 Data/Managed/Assembly-CSharp.dll 等，dnSpy/ILSpy 可把 IL 反编译回接近原貌的 C#（保留方法体逻辑结构，丢失注释/部分局部变量名；若经混淆则名称不可读，但逻辑仍在）。IL2CPP 下这些工具没有输入可吃——IL 已不存在，只剩机器码 + 元数据。

**元数据保住了"骨架"**：global-metadata.dat 里存着全部类型/方法/字段/字符串字面量的名字。所以 Il2CppDumper 宣称 "Complete DLL restore **(except code)**"，并能生成 Ghidra/IDA/BinaryNinja 脚本给机器码标注符号【直接证据，Il2CppDumper README】；Cpp2IL 自述 "WIP Tool to reverse Unity's IL2CPP build process back to the original managed DLLs"，但明确 "**Does not currently generate IL code, only generates pseudocode**"【直接证据，Cpp2IL README】。Il2CppInterop 再从 Cpp2IL 输出生成可被 .NET 引用的互操作程序集【直接证据，Il2CppInterop README】。

## 2. 三类可还原性对照表

| 类别 | 能还原到什么程度 | 工具与证据 | 成熟度 |
|---|---|---|---|
| ① 类型/方法签名 | ≈100%：dump.cs 列出全部类、字段、属性、方法签名及 RVA 偏移；DummyDll / interop 程序集可用 dnSpy/ILSpy 浏览、可被 C# 插件直接引用 | Il2CppDumper（"Complete DLL restore (except code)"）、Cpp2IL → Il2CppInterop（BepInEx 首跑已在 BepInEx 的 interop 目录生成 108 个程序集，本机已核实）【直接证据】 | 成熟，mod 社区日常依赖 |
| ① 缺口 | 方法体、局部变量名、注释不存在于元数据；泛型实例化点、async/迭代器状态机已被 IL2CPP 转换/编译展开，签名可见但语义边界要人工推断；被 stripping 裁掉的方法根本不在包里【推断，由管线与工具文档推出】 | Unity 手册（stripping 步骤）；interop 生成器文档 | — |
| ② 方法体 | 不存在自动"转回 C#"。可行做法：Ghidra/IDA + Il2CppDumper 的 ghidra.py / ida.py 脚本给函数标注名称与结构（il2cpp.h），人工逐函数读反编译伪代码；Cpp2IL 提供 ISIL/伪代码分析但自述不生成 IL、其分析引擎对 Unity 2020.2+ 长期标 WIP【直接证据，两 README】；社区相关项目（如 Il2CppAssemblyUnhopper 类思路）只做程序集层面搬运，不做方法体反编译【推断】 | Il2CppDumper 输出 ida.py / ghidra.py / il2cpp.h；Ghidra 开源、IDA 商业 | 单函数可行（小时级/函数）；整工程方法体还原**无成熟方案** |
| ③ 资源 | 贴图/网格/音频/动画/场景/预制体可批量导出回 Unity 工程格式（Unity 3.5–6000.x 均支持）【直接证据，AssetRipper README】。缺口：**Shader 不可还原源码**——包里只有编译后的着色器变体（标准版无反编译，Premium 的 Shader Decompilation 自述 "experimental"）；**MonoBehaviour 脚本只剩桩**：序列化字段值在资产里，代码逻辑在 GameAssembly.dll【直接证据，Premium 文档 + ①】。加密 AssetBundle（本游戏 StreamingAssets 223MB 整体加密）：需先逆出密钥/算法，AssetRipper 不代解【背景已核实 + 工具文档，推断】 | AssetRipper、AssetStudio | 中高：常见格式成熟；自定义类型/加密/新 Unity 版本经常失败（社区 issue 常态） |

**一句话**：①"游戏的类目和 API 长什么样"可完整还原；②"每个函数写了什么"只能逐个函数人工啃机器码；③"美术/音频资产"可以整体搬走，但"游戏逻辑源码 + Shader 源码"还原不回来。

## 3. 「整游戏反编译」的工作量级

- **资源导出耗时**：有公开的性能分析记录大型 Unity 游戏用 AssetRipper 全量导出时，单个动画资源耗时数秒、**整体导出超过 30 小时**，不同导出模式耗时差异大（Unity 工程模式约 3 小时 vs 主资源提取模式显著更久）【间接证据（第三方性能剖析文章）】。
- **导出质量问题**：AssetRipper issue tracker 充满"整游戏导出失败/损坏/缺引用"报告（例：Unity 2022.3 无法反编译的 issue #1507）；README 自认"不同 Unity 版本支持质量有差异"【直接证据】。社区 ripper 教程（FACS Utilities wiki 等）一致把"导出后修复引用、重建工程"列为独立人工步骤【间接证据】。
- **方法体还原**：没有任何公开案例是把一个 IL2CPP 商业游戏"整个还原成可编译 C# 工程"——存在的是逐函数逆向（外挂/私服/学术分析）的零散实践【推断；标注为"检索未找到反例"，非"不存在"】。
- **本游戏的放大因素**：全部 24 个序列化文件 + 45 个 .resS 打进 2.44GB 单一 data.unity3d（UnityFS v8 未加密，可解析【背景已核实】）+ 223MB 加密 StreamingAssets + GameAssembly.dll 51MB（本机已核实）——资产体量到"小时到天级导出"，代码体量到"万级函数"，整包还原量级为**人月级**【推断】。

## 4. 法律与平台规则（个人自用 vs 分发）

> 本节仅整理条文与规约原文，非法律意见。

- **游戏 readme（一手，最直接）**：明文禁止本作品全部数据的二次利用、再配布、无断转载、无断利用、**抽出**——条款层面"提取"本身已被禁止（自用与分发都不例外）【背景已核实】。
- **DLsite 用户规约**：第 17 条禁止事项包含对「当社が提供するソフトウェアその他のシステム」的「**リバースエンジニアリングその他の解析行為**」【直接证据，DLsite 利用規約页】。DLsite 创作者已公开公告禁止任何"不正な方法での抽出"（连"个人欣赏"理由也不接受），并威胁平台投诉/删 content（不同创作者「びぶ」的公告，作为平台实践风向例证，**非本作作者**）【直接证据，ci-en 公告】。
- **日本著作权法**（e-Gov 原文）：
  - 第 30 条（私的使用复制）：个人/家庭内使用目的可复制，**但例外**包括明知规避技术保护手段/技术利用限制手段的情形【直接证据，第 30 条】——若内容有技术保护手段（本作 StreamingAssets 加密可归入讨论范围），"规避后自用"难以落入私用例外【推断】。
  - 第 113 条（视为侵害的行为）：以国内颁布为目的进口侵权物等视为侵害；提供规避技术保护手段/技术利用限制手段的设备、程序之公开提供等行为亦被列为视为侵害【直接证据，第 113 条】。
  - 未见条文明文把"仅为互操作的个人逆向分析"设为一般例外（与欧盟软件指令不同）——**日本对纯自用逆向的合法性主要落在契约（规约）与规避条款的缝隙里，无明确豁免**【推断】。
- **中国《计算机软件保护条例》（2013 修订）**：
  - 第 17 条：「为了学习和研究软件内含的设计思想和原理，通过安装、显示、传输或者存储软件等方式使用软件的，可以不经软件著作权人许可，不向其支付报酬」【直接证据，最高法知产法庭转载全文】。注意：例外覆盖的是"使用软件"的学习研究，**没有明文授权反编译或提取资产**【推断】。
  - 第 24 条：未经许可复制/部分复制、向公众发行/信息网络传播、**故意避开或者破坏著作权人为保护其软件著作权而采取的技术措施**、故意删除权利管理电子信息等属侵权，可承担民事责任乃至行政/刑事责任【直接证据，同上】。
- **mod（外挂式 BepInEx 插件） vs 提取资产再分发的实践风险差**：外挂式插件运行时挂钩、不携带游戏代码/资源，分发的是自己的代码，风险显著更低；但 interop 程序集派生自游戏元数据，公开分发仍处灰色。"提取贴图/模型/音频再打包分发"则是复制品本身，几乎必然构成侵权+违约，也是权利人投诉处置的典型对象（见上文 ci-en 实践）【推断】。

## 5. 工具评估：IG5（dsh-infinite-gen-5）

- **是什么**：面向 DeepSeek Harness / Claude Code / Antigravity / Codex 的全自动逆向工作台与 MCP 服务端：Ghidra（静态）+ 内置 xdec（AArch64/Mach-O）+ 无头 x64dbg（动态）+ Unicorn（仿真脱壳）+ PyInstaller/ASAR/BSJB(.NET CIL) 容器解包 + HTTPS 采集；Windows x64，约 413MB 自包含运行时；4,800+ stars【直接证据，README、llms.txt】。
- **IL2CPP/Unity 专门支持：没有**。README 与 llms.txt 全文 **0 处**提及 IL2CPP、Unity、global-metadata、GameAssembly（仅笼统提 ".NET BSJB/CIL 解码"，针对普通 .NET 程序集，不解析 Il2Cpp 元数据格式）【直接证据，全文检索】。其 Ghidra 集成对 GameAssembly.dll 只能给出**无符号**的反编译——符号恢复恰恰是 Il2CppDumper 的核心价值，IG5 不能替代它【推断，由功能面推出】。能配合的形态是：先用 Il2CppDumper 生成 script.json/ghidra.py 打符号，再用 IG5 的 Ghidra 工具做单函数分析——组合使用，非内置能力【推断】。
- **使用限制（其自身声明）**：README 明示「仅限自有或合法授权目标的逆向工程、安全审计与教学研究」；许可证 **CC BY-NC-SA 4.0**（非商业；GitHub API 亦标 license: Other/NOASSERTION，LICENSE 文件为 CC BY-NC-SA 全文）【直接证据】。→ 商业用途受限，对无授权的第三方游戏二进制使用也与其自身声明相悖。
- **结论**：对本项目无增量价值；本机 BepInEx 生态（interop + Cpp2IL）已覆盖需求【推断】。

## 6. 给本项目的建议

启动器 / AI skill 的需求是"知道游戏有哪些类和方法、必要时看某个逻辑"，不需要"还原源码"。够用且便宜的路径（按优先级）：

1. **interop 程序集**：BepInEx 首跑已生成（BepInEx/interop/，108 个 DLL，含 Assembly-CSharp）【背景已核实】——AI skill 直接用 ILSpy/ilspycmd 读签名即可，零额外成本。
2. **dump.cs / stringliteral.json 作本地个人参考**：需要字符串表/调用偏移时用 Il2CppDumper 跑一次（分钟级），输出只留本机、不进仓库不分发（遵守 readme 条款，也避免仓库携带派生物）【推断】。
3. **按需反编译单个函数**：只在排查 mod 冲突等必要时，对具体一个方法用 Ghidra + Il2CppDumper 脚本人工看；不做整游戏方法体还原（人月级、无收益）。
4. **不碰 data.unity3d / StreamingAssets**：维持启动器既定决策；若未来需要读任务 JSON 等自定义格式，走 mod 社区已公开的格式文档（Custom Missions readme 已记录顶层 7 键结构【背景已核实】），而不是资产提取。
5. **分发纪律**：仓库与发行物中不包含任何提取自游戏的数据/元数据派生物；插件引用的资产由用户本机的游戏副本提供（BepInEx 标准做法）。

## 7. 仍未回答

- Il2CppDumper 对 **Unity 2022.3.62f2（新 metadata 版本）** 的兼容性未逐版核实（README 写 "Supports Unity 5.3 - 2022.2"，更新版本靠社区分支/Cpp2IL 兜底——哪个工具对本作版本开箱即用需实测，本次未做本地分析）。
- 整游戏反编译耗时/损坏率**没有系统性量化统计**（只有个案：30 小时级导出、零散 issue）；"人月级"是从个案放大的推断。
- DLsite 针对游戏本体的**作品级**利用规约（区别于平台用户规约）是否有更具体的逆向条款，未逐条核对（平台规约禁止的是对"当社提供之软件/系统"的逆向与解析）。
- 日本法下"规避加密自用"的司法判例未检索（只核对了条文）。
- IG5 文档面极广（85+ 篇），未逐篇排查是否存在未写入 README/llms.txt 的 Unity 模块（基于其公开能力矩阵判定为无，置信中等）。

## 8. 参考来源

1. Unity 手册（2022.3）：IL2CPP Overview — https://docs.unity.cn/cn/tuanjiemanual/Manual/IL2CPP.html ；Windows Player: IL2CPP Scripting Backend — https://docs.unity.cn/cn/tuanjiemanual/Manual/WindowsPlayerIL2CPPScriptingBackend.html ；Managed code stripping — https://docs.unity.com/en-us/manual/ManagedCodeStripping.html
2. Il2CppDumper README — https://github.com/Perfare/Il2CppDumper （"Complete DLL restore (except code)"、ida.py/ghidra.py 输出）
3. Cpp2IL README — https://github.com/SamboyCoding/Cpp2IL （WIP、"does not currently generate IL"）
4. Il2CppInterop README — https://github.com/bepinex/il2cppinterop （由 Cpp2IL 输出生成 .NET 程序集）
5. AssetRipper README — https://github.com/AssetRipper/AssetRipper ；Premium Features（Shader Decompilation experimental）— https://github.com/assetripper/assetripper/blob/main/docs/articles/PremiumFeatures.md ；issue #1507 — https://github.com/AssetRipper/AssetRipper/issues/1507
6. 大型项目导出耗时案例（30 小时级）：https://blog.gitcode.com/8e6ff4e17f9ed2ed42f903d8c3cdc3ef.html ；FACS Utilities rip 教程 wiki：https://github-wiki-see.page/m/FACS01-01/FACS_Utilities/wiki/How-to-rip-%7C-Recovering-a-Project
7. 日本著作权法（e-Gov 原文，第 30/113 条）：https://laws.e-gov.go.jp/law/345AC0000000048
8. 《计算机软件保护条例》全文（第 17/24 条，最高法知产法庭转载）：https://ipc.court.gov.cn/zh-cn/news/view-407.html
9. DLsite 用户利用规约（第 17 条禁止逆向/解析）：https://api.dlsite-library.app/static/regulations ；DLsite 创作者禁止提取公告实例（びぶ，非本作作者）：https://ci-en.dlsite.com/creator/24288/article/1685561
10. IG5：README — https://github.com/Minglink/dsh-infinite-gen-5 ；llms.txt — https://github.com/Minglink/dsh-infinite-gen-5/blob/master/llms.txt ；LICENSE（CC BY-NC-SA 4.0）— https://github.com/Minglink/dsh-infinite-gen-5/blob/master/LICENSE ；GitHub API 元数据（license: Other/NOASSERTION）
11. 背景已核实项（本机只读检查 + 既有笔记）：docs/research/manaka2-game-and-mod-scene.md、docs/research/il2cpp-plugin-workflow.md
