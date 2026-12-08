# SrmMetaProbe：不加载 DLL、只用 System.Reflection.Metadata 读 BepInEx 插件元数据

> **入库说明（2026-12-08）**：原路径 `D:\AppPath\sfm2-downloads\probes\srm\RESULT.md`，探针源码（SrmMetaProbe）仍在该目录；正文原样保留。docs/research/launcher-tech-selection-brief.md 里的「srm RESULT.md」即本文。
> 【修订 2026-12-08】#12 已定目标框架 net6.0（见 docs/adr/0001-launcher-stack.md）；本文里出现的 .NET 10 字样是决策前的候选基线，正文未改。

日期：2026-12-08　环境：Win10 19045，.NET SDK 6.0.428，net6.0 控制台，**零第三方依赖**（未加任何 PackageReference，restore/build 离线成功）。全程未调用 Assembly.Load / ReflectionOnlyLoad；仅用 PEReader + MetadataReader 按字节解析 PE 元数据表。源码：D:\AppPath\sfm2-downloads\probes\srm\SrmMetaProbe\Program.cs（完整运行输出 probe_out.txt 同目录）。

## 结果表

| 文件 | 程序集@版本 | 特性全名(Scope) | GUID | 名称 | 版本 | 依赖 |
|---|---|---|---|---|---|---|
| CollectiblesMenu.dll | CollectiblesMenu v0.0.0.0 | BepInEx.BepInPlugin@BepInEx.Core | local.gpt.collectibles | Collectibles Menu | 2.6.5 | – |
| SFMCosplayLoaderMod.dll | SFMCosplayLoaderMod v0.0.0.0 | BepInEx.BepInPlugin@BepInEx.Core | com.TetoraFetora.SFMCosplayLoaderMod | Secret Flasher Manaka Cosplay Loader Mod | 2.2.1 | – |
| HubnyiUkrainian.dll | HubnyiUkrainian v1.0.0.0 | BepInEx.BepInPlugin@BepInEx.Core | com.secretflashermanaka.uilocalization | UI Localization | 1.0.0 | – |
| Texture_Replacer_BE_il2cpp.dll | Texture_Replacer_BE_il2cpp v1.0.8.2 | BepInEx.BepInPlugin@BepInEx.Core | com.kumarin.Texture_Replacer | Texture_Replacer | 1.0.8.2 | – |
| SFM.Bicycle.dll | SFM.Bicycle v1.1.0.0 | BepInEx.BepInPlugin@BepInEx.Core | local.sfm.bicycle | SFM Bicycle | 1.1.0 | local.sfm.moreactions, MinVer=null(空), Flags=0(Hard) |
| SFM.MoreActions.dll | SFM.MoreActions v1.0.0.0 | BepInEx.BepInPlugin@BepInEx.Core | local.sfm.moreactions | SFM More Actions | 1.7.1 | – |
| SfmPoC.dll | SfmPoC v0.0.0.0 | BepInEx.BepInPlugin@BepInEx.Core | com.sfm.poc | SFM Stage PoC | 1.0.0 | – |
| SFM_CustomStage.dll | SFM_CustomStage v1.0.1.0 | BepInEx.BepInPlugin@BepInEx.Core | local.sfm.customstage | SFM Custom Stage | 1.0.1 | – |
| ManakaThaiLocalization.dll（泰文目录，已复制到探针目录） | ManakaThaiLocalization v0.0.0.0 | BepInEx.BepInPlugin@BepInEx.Core | com.secretflashermanaka.thailocalization | Secret Flasher Manaka Thai Localization | 1.0.0 | – |

> 【修订 2026-12-08】上表 SFM.Bicycle.dll 一行与下文「证据」里的 `Flags=0` / `SoftDependency=False` 是解码错误：该 BepInDependency 特性的 blob = `01 00 | 15 "local.sfm.moreactions" | 02 00 00 00`，依赖 flags = 2 = SoftDependency（BepInEx.Core 6.0.0.0 反射核对：HardDependency = 1、SoftDependency = 2），即 Bicycle → MoreActions 是**软依赖**；原文保留不动，以本行为准（#3 负责人核实）。

9/9 全部成功解码；本批样本均为 BepInEx 6 插件（特性走 BepInEx.Core 的 TypeRef，全名 BepInEx.BepInPlugin / BepInEx.BepInDependency）；BepInEx 5 的 BIPInPlugin 变体未测（但代码按「先列出全部特性全名、再按 simple name 匹配」处理，不依赖固定名）。

## 证据（命令 + 实际输出节选）

- 构建：`dotnet build --nologo` → `已成功生成。 0 个警告 0 个错误`（csproj 无任何 PackageReference，离线 restore）。
- 运行：`dotnet bin/Debug/net6.0/SrmMetaProbe.dll <dll 路径>`（逐个 DLL），输出节选：

  ```
  === SFM.Bicycle.dll ===
    Assembly: SFM.Bicycle v1.1.0.0
  [PLUGIN] BepInEx.BepInPlugin@BepInEx.Core (scope: BepInEx.Core)
    GUID=local.sfm.bicycle  Name=SFM Bicycle  Version=1.1.0
  [DEPEND] BepInEx.BepInDependency@BepInEx.Core (scope: BepInEx.Core)
    DependsOn GUID=local.sfm.moreactions  MinimumVersion=  Flags=0  SoftDependency=False
  ```

- 交叉验证（grep -a 字节扫描，UTF-8 字符串确实以明文存在特性 blob 中）：
  - `grep -ac 'local.sfm.moreactions' ...SFM.Bicycle.dll` → 2（与解码的依赖 GUID 一致）
  - `grep -ac 'com.sfm.poc' ...SfmPoC.dll` → 1（与解码一致）
  - `grep -ac 'com.TetoraFetora.SFMCosplayLoaderMod' ...SFMCosplayLoaderMod.dll` → 1（一致）

## 结论

✅ **可行**。纯 System.Reflection.Metadata（net6.0 自带）即可在不加载、不执行任何 mod DLL 的情况下读出 BepInPlugin/BepInDependency 的全部构造参数；零第三方依赖。

## 踩到的坑 / 代码量

- 特性构造器可能是 MemberReference（跨程序集，经其 Parent TypeRef 取类型全名与 ResolutionScope 的 AssemblyReference Name，即 ScopeName），也可能是 MethodDefinition（本程序集 TypeDef）。解析出来要带 @Scope 后缀再按 simple name 匹配，否则 `BepInPlugin@BepInEx.Core` 会被当成完整 simple name 而匹配失败（本探针实测踩中）。
- 【订正·已编译验证】`ICustomAttributeTypeProvider<object>` 在 net6.0 自带（netstandard2.1/.NET Core 3.0 起即有）：实现其 8 个接口成员 + DecodeViaProvider 共约 20 行，`ca.DecodeValue(provider)` 对全部 9 个 DLL 输出与手工 blob 解码一致——**两条路都可行**；手工 blob 解码仍是更省代码的路（首个实现尝试踩坑：接口需 GetSystemType()/GetPrimitiveType(PrimitiveTypeCode)/GetUnderlyingEnumType 返回 PrimitiveTypeCode 等精确签名）；
- SerString 长度用 ReadCompressedInteger；写文件时 C# 插值字符串里的 \" 转义经工具链转写会出错，改用字符串拼接。
- MSYS bash 里 `read` 默认吞掉无换行符的最后一行（泰文路径 DLL），用 `|| [ -n \"$d\"]` 兜底；泰文目录路径直接在 bash 里处理易乱码，用 find+cp 先复制成 ASCII 名最稳。
- 解码器核心约 120 行（读全名+匹配+blob 解码，共 Program.cs ~210 行）。**不需要换 Mono.Cecil**；本批样本未遇到需要符号解析的场景（如泛型特性、AttributeUsage 继承链判断），若未来要解析 named arguments 的复杂类型（数组/嵌套类）再考虑。

## 对启动器设计的含义

1. 扫描器可以是纯库（探针用 net6.0 验证；同一 System.Reflection.Metadata API 在新目标框架如 .NET 10 上沿用，届时重新编译确认），进程内零加载、零执行，天然免疫恶意 mod 代码；也可并入主程序省一个进程。
2. GUID/名称/版本/依赖图（含软依赖 Flags）足以在启动前做依赖校验、加载排序与冲突检测，不需要真加载程序集。
3. BepInEx 5 特性类型全名固定走 BepInEx.Core 的 TypeRef，匹配时按「列出→simple name 模糊匹配」而非硬编码，兼容 BIPIn* 等变体。
4. 字符串在 blob 中是明文 UTF-8，实现一个极简「应急」版本甚至可以只做字节扫描（grep 级别），但拿不到版本/Flags 等结构化字段。
5. IL2CPP mods 与普通 mods 在元数据层面无差别（Texture_Replacer_BE_il2cpp 同样解码成功）。

## 未测清单

- BepInEx 5（BIPInPlugin 变体命名）的 DLL：未测（本批样本全为 BepInEx 6；代码按「列出后匹配」处理，理论兼容，未经实证）。
- named arguments（如 BepInDependency 的 Flags 作为命名参数）解码路径：本批样本 Flags 走构造位置参数，named-arg 分支未实触发。
- net6.0 以下目标框架、单文件发布、AOT（NativeAOT 下 MetadataReader 可用性）：未测。
- 非托管 PE / 损坏 DLL 的容错路径：仅代码兜底（打印 ERROR），未构造样本实测。
- 在 .NET 10（启动器目标框架）上重新编译验证同一 API：未测（本机仅有 SDK 6.0.428）。
