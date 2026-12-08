# 研究：Windows 桌面启动器技术选型的事实基础

问题：对一个 Windows-only、只做「包管理 + junction/复制部署 + 启停/排序 + 依赖冲突检测 + 原版备份还原 + NSFW 开关 + 启动游戏」的桌面启动器，候选技术栈在各维度的事实对比是什么？

候选：.NET 8 WPF、WinUI 3、Avalonia、Tauri 2、Qt 6、Python+PySide6、Electron。

日期：2026-12-08
状态：部分回答

检索边界：仅用 web_search/web_fetch（公开网页），未实测任何框架；junction 权限结论来自 Microsoft/nvm-windows 等文档与多个独立项目的 bug 报告交叉印证；「AI 编码代理友好度」仅有间接证据（官方博客、第三方评分站），按低置信度处理。未做本地原型验证。

## 0. 跨技术栈的公共事实（与框架无关，先定基调）

- **NTFS junction 不需要任何特权**；创建符号链接（symlink）才需要 `SeCreateSymbolicLinkPrivilege`（管理员或 Windows 10 1703+ 的开发者模式）。来源：nvm-windows 文档 https://github.com/nvm-windows/docs/blob/main/docs/_components/SymlinkPermissionExplainer.mdx ；dotnet/runtime#69030 讨论同结论 https://github.com/dotnet/runtime/issues/69030 ；两个独立项目的 bug 报告佐证 https://github.com/nexu-io/open-design/commit/a4fd4f949ff5e7c608158f2ecfd1e4e52ce4df8c 、https://github.com/RapierCraftStudios/ForgeDock/issues/1880 。
  → 结论：本启动器用 **junction 部署时，任何技术栈都不需要管理员/开发者模式**；用真 symlink 才需要。这是选型的硬约束项，且不偏向任何框架。
- BepInEx 插件的目标框架是 netstandard2.0/2.1（Mono 游戏）或 net6（IL2CPP 游戏）（[BepInEx 官方文档](https://docs.bepinex.dev/master/articles/dev_guide/plugin_tutorial/2_plugin_start.html)，[DeepWiki 目标框架矩阵](https://deepwiki.com/BepInEx/BepInEx/1.3-project-structure)）。对启动器的影响仅在「依赖冲突检测时需要解析 .NET 程序集元数据/引用」——C# 栈可用 System.Reflection.Metadata 一等公民支持；其他栈需第三方解析器。这是 C# 系栈唯一的结构性优势。

## 1. 对比表

| 维度 | .NET 8 WPF | WinUI 3 (WASDK) | Avalonia 11 | Tauri 2 | Qt 6 (C++) | Python+PySide6 | Electron |
|---|---|---|---|---|---|---|---|
| junction/symlink/文件系统 | 有 File/Directory.CreateSymbolicLink（.NET 6+，symlink 需特权）；junction 需 P/Invoke 或第三方库（[dotnet/runtime#69030](https://github.com/dotnet/runtime/issues/69030)） | 同左（同为 .NET） | 同左 | Rust：`std::os::windows::fs::symlink_dir` + junction crate，原生能力最完整 | C++：Win32 API 直调，能力完整 | Python：`os.symlink`/`_winapi.CreateJunction`，可行 | Node：`fs.symlink`；junction 需 `junction` npm 包或调用 cmd mklink /J |
| 是否需管理员/开发者模式 | junction：否；symlink：是 | 同左 | 同左 | 同左 | 同左 | 同左 | 同左 |
| 单文件发布 | 支持 PublishSingleFile+self-contained；体积量级 60–150 MB（[微软称需按 app 实测](https://github.com/bhemsen/podbridge/blob/ae1efd46f0cbbb9da38aaa4815feb543a63778c0/docs/research/release-1.0.md)，**待实测**） | 支持，但 self-contained「显著增大输出体积」（[微软官方](https://learn.microsoft.com/windows/apps/package-and-deploy/unpackage-winui-app)）；Hello World 安装包量级数十 MB（[社区讨论 #7683](https://github.com/microsoft/microsoft-ui-xaml/discussions/7683)） | PublishSingleFile 可用，但 Avalonia 程序集不能做 assembly merging（[Babel 文档](https://docs.babelfor.net/obfuscator/merge-and-embed/assembly-merging)）；体积 ≈ WPF（待实测） | 最小：Hello World Windows x64 约 2.5–10 MB（依赖系统 WebView2）（[第三方对比](https://github.com/jwynia/agent-skills/blob/main/skills/tech/development/tooling/electron-best-practices/references/tooling/tauri-comparison.md)） | 需 windeployqt 打包运行时 DLL，几十 MB 量级；无官方单文件方案（待实测） | PyInstaller 可单文件但体积大（数十至 100+ MB）、启动慢（[CSDN 对比](https://blog.csdn.net/interview_tc/article/details/146533385)） | 最大：生产包约 80–150 MB（自带 Chromium+Node）（[同上第三方对比](https://github.com/jwynia/agent-skills/blob/main/skills/tech/development/tooling/electron-best-practices/references/tooling/tauri-comparison.md)） |
| 自动更新 | 无内置；社区方案 Velopack/Squirrel.Windows（**待实测项**） | 无内置一等方案；MSIX 可走 Store 或自管 | 无内置；同 WPF 走 Velopack 等 | 官方 updater 插件，稳定版内置支持（[Tauri 2.0 发布公告](https://tauri.app/blog/tauri-20/)） | Qt Installer Framework 维护模式，自动更新弱（未核实细节） | 无官方方案；生态工具多已停滞（未核实） | 官方 autoUpdater，macOS/Windows 支持（[Electron 文档](https://www.electronjs.org/docs/latest/api/auto-updater)）+ electron-updater |
| 测试工具 | 无官方 UI 测试框架； FlaUI/WinAppDriver 走 UIA（WinAppDriver 维护状态存疑，未核实） | 同左（UIA） | **官方 Avalonia Headless 测试**（随框架分发，细节待核实链接） | WebDriver（msedgedriver 桥 WebView2）+ 前端任意测试栈（[WebDriverIO 文档](https://webdriver.io/docs/desktop-testing/tauri/platform-support.md)） | 官方 QtTest/Qt Quick Test 一等支持 | pytest-qt，生态成熟 | 官方 Playwright Electron 支持（[Playwright](https://playwright.dev)） |
| AI 编码代理友好度（公开经验） | 训练语料最多但质量参差；无官方代理工具 | 语料少、API 变动快，公认较弱（间接证据） | 官方推出 AI/MCP 工具并公开博客背书（[Avalonia 博客](https://avaloniaui.net/blog/your-ai-assistant-just-got-fluent-in-avalonia)、https://avaloniaui.net/ai）——注意是利益相关方 | Web 栈代理经验最丰富（通用前端语料）；Rust 侧中等 | 中等；QML 语料尚可 | 高（Python 语料最多），但 PySide 特有坑 | 高（JS/TS 语料最多） |
| 与 C# 插件（BepInEx）生态协同 | **最好**：可直接引用 netstandard/net6 元数据做依赖冲突检测；与 mod.json schema 校验共享代码 | 同 WPF | 同 WPF | 需 Rust 侧重写解析或 sidecar 调 dotnet 工具 | 同左 | 需 pythonnet 或独立工具，复杂 | 同左（Node 侧无好的 .NET 元数据解析器） |
| 社区接受度（Windows 桌面工具类） | 最大存量；WPF 是 Windows 工具长期主流（间接证据） | 新但推广慢，负面反馈较多（间接） | 快速增长，跨平台社区活跃 | 增长快、对新项目吸引力强 | 稳定但偏工业/嵌入式 | Python 桌面工具式微 | 桌面应用主流（VS Code、Discord 等） |
| 许可证 | MIT（.NET 一部分） | MIT（Windows App SDK / microsoft-ui-xaml 仓库，未逐条核实仓库 LICENSE） | MIT（核心）；XPF 商业另售（[Avalonia XPF 文档](https://docs.avaloniaui.net/xpf)） | MIT / Apache-2.0 双许可（[发布博客](https://tauri.app/blog/tauri-20/)） | LGPLv3/GPLv3/商业三选一；LGPL 动态链接义务需履行（[Qt 论坛讨论](https://forum.qt.io/topic/146583/)） | PySide6 LGPLv3（闭源可行但需允许用户替换库，PyInstaller 单文件与 LGPL 兼容性需注意，[StackExchange 讨论](https://opensource.stackexchange.com/questions/15533/)） | MIT |

## 2. 分项要点（溯源）

1. **部署（junction）**：所有栈都能做，因为没有栈的 SDK 提供「特权 junction」——junction 本身就是无特权操作。差异只在 API 顺手程度：Rust/Python/Node 一行调用；.NET 需 P/Invoke reparse point（无官方 junction API）。旧项目 Rust 部署逻辑可参考 [manaka-mod-station-inventory.md](manaka-mod-station-inventory.md)。
2. **体积**：Tauri ≪（WPF≈Avalonia≈Qt）< Electron。唯一的第三方对照：[Tauri 2–5 MB vs Electron 85–120 MB ADR](https://raw.githubusercontent.com/HodeTech/Relavium/refs/heads/main/docs/decisions/0001-tauri-v2-over-electron.md)（二手来源，方向可信、数值待实测）。
3. **自动更新**：只有 Tauri 与 Electron 有一等官方方案；.NET 系靠社区 Velopack（前 Squirrel.Windows 维护者的后续项目）。
4. **测试**：Avalonia（Headless）与 Qt（QtTest）、Electron（Playwright）、Tauri（WebDriver）有官方/一等路径；WPF 与 WinUI 3 依赖第三方 UIA 工具（FlaUI），WinAppDriver 已边缘化。
5. **C# 协同**：BepInEx 生态是 netstandard/net6（见上），C# 系栈在「解析插件 DLL 依赖做冲突检测」上独占优势。若冲突检测只读 mod.json（纯 JSON），则此优势消失——**取决于 mod 规范最终是否要求读 DLL 元数据，待定**。
6. **许可证**：全部候选均有可闭源发布的路径（Qt 走 LGPL 动态链接、PySide6 同理；其余 MIT）。Qt 的 LGPL 义务（保留替换能力、声明）是合规成本而非障碍。

## 3. 待实测项

- [ ] WPF/Avalonia self-contained 单文件实际体积与本启动器场景（各装一份 zip）下的启动耗时。
- [ ] .NET 侧 junction 的 P/Invoke（或选库）在无开发者模式普通账号下的实测行为。
- [ ] Velopack 对自托管更新源的适配与签名流程。
- [ ] Tauri sidecar 调用外部 exe（若做 C# 依赖解析工具）的打包体验。
- [ ] Avalonia Headless 测试在本机 CI 的可用性（拿官方模板跑通一次）。
- [ ] WinUI 3 unpackaged 分发在无 Windows App SDK 运行时的目标机器上的真实安装体积。
- [ ] PyInstaller 单文件 + LGPLv3（PySide6）的合规实现（是否满足「用户可替换库」义务）。
- [ ] WinAppDriver 当前维护状态（是否已归档）。

## 4. 仍未回答的问题

- mod 依赖冲突检测是否需要解析 BepInEx 插件 DLL 的程序集引用（决定 C# 栈优势是否成立）——属 mod 规范票范围。
- 各框架「AI 编码代理友好度」缺乏独立第三方量化证据；现有评分站（agentfriendlycode.com）方法学未核实，未纳入结论。
- Tauri 2 在 NSFW 场景常见的分发渠道（网盘直发 exe）下，WebView2 运行时缺失机器的兜底安装体验。
- Qt 6 LGPL 动态链接在本项目「绿色单文件」分发偏好下的可行性（windeployqt 目录 vs 单文件诉求冲突）。

## 5. 需要登录或人工处理的链接

- 无需登录的链接均已列出。Qt 官方授权页面（qt.io/licensing）本次未直接抓取成功，LGPL 条款细节建议人工复核：https://www.qt.io/licensing/
