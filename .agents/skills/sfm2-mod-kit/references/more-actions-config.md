# 事实卡（已订正 / 第三档不做）：more-actions（动作包）

| 项 | 值 |
|---|---|
| 内容类型 type | `animation` |
| 格式代码 format | `more-actions` |
| 宿主插件 | MoreActions —— `local.sfm.moreactions`（1.7.1 已反编译确认） |
| 扫描根（L23） | `<MoreActions 插件目录>/Actions/`（cfg `[Actions] Directory`，默认 `Actions`） |
| 包内路径形态 | `plugins/<任意目录>/Actions/<动作名>/action.json`（独立动作包须带 UnityFS `.bundle` 与 `clipAsset`；Bicycle 型由自带插件自读） |
| 部署（L26） | **分两种**：1) 独立动作包（`plugins[]` 为空）：v1 不自动建链接，需用户手动放到 `MoreActions` 插件目录下的 `Actions/<动作名>/`；2) Bicycle 型（`plugins[]` 非空）：随 `plugins/` 的 junction 一起部署，由自带插件自行读取 |
| 冲突键 | 动作目录名 |
| 校验器（L25） | 路径形态、`action.json` 存在且 JSON 可解析、bundle 头；独立动作包（`plugins[]` 为空）还要求 `action.json` 顶层存在 `bundle` 或 `clipAsset`（大小写不敏感、非空非纯空白字符串），否则报 `E_MORE_ACTIONS_INERT`；带 `plugins[]` 的 Bicycle 型跳过 `action.json` 内部检查 |

- 订正日期：2026-12-10（依据 `SFM.MoreActions.dll` 1.7.1 与 `SFM.Bicycle.dll` 1.1.0 反编译事实，推翻旧「扫描自身父级」与「纯配置动作包」假设）。
- 本卡自足：出处见卡末"维护者出处（生成时不读）"。

## 已知事实（反编译确认）

- **扫描根**：MoreActions 1.7.1 只扫描自身插件目录下的 `Actions/` 子目录（配置键 `[Actions] Directory`，默认 `"Actions"`），**不是** `BepInEx/plugins/` 根，也**不是**父级目录。
- **发现规则**：递归查找 `*.action.json`，但只有顶层含 `bundle` 或 `clipAsset` 键（大小写不敏感、非空字符串）的才会注册进动作环；**既无 `bundle` 也无 `clipAsset` 的 `action.json`（如只写 `stats` 或 `nativeKind`）会在 `ValidateJson` 后被静默跳过，无任何日志、不进动作环**。
- **「纯配置型动作包」不成立**：要让 MoreActions 1.7.1 发现并注册动作，必须带 UnityFS `.bundle`（含 `UnityFS` 魔数）+ `clipAsset`，属于需要 Unity AssetBundle 打包能力的**第三档**。
- **独立动作包部署（v1）**：`plugins[]` 为空的独立动作包即使包内路径写成 `plugins/<x>/Actions/<名>`，把它联接到 `BepInEx/plugins/<包 id>` 也进不去 MoreActions 的 `Actions/` 目录；因此 v1 不自动部署，需用户手动放进 `MoreActions` 插件目录下的 `Actions/<动作名>/`（启动器发 `W_CONTENT_MANUAL_INSTALL` 提示）。
- **Bicycle 型动作包（自带插件 DLL）**：`plugins[]` 非空的包（如 `SFM.Bicycle.dll`）由自带插件自己按相对自身程序集的路径读取 `Actions/<名>/action.json`（例如只读 `staminaPerSecond`），并通过 `ExternalActionApi` 注册会话，**不属于 MoreActions 的文件扫描范围**。MoreActions 日志打出 `packs=0`、`bundles=0` 对这类包属正常现象，判读时看包自身插件的就绪行（如 `BICYCLE_READY`）。

## 本原型期能做到 / 做不到

- **能做到**：对**已有的** `more-actions` 包做离线校验（`validate_mod.py`，含 L25 `E_MORE_ACTIONS_INERT` 与 `.bundle` 头检查）、打印部署提示（`deploy_commands.py`）、判读 `LogOutput.log` 中的 MoreActions / Bicycle 日志行（`judge_log.py`）。
- **做不到（不做）**：从零生成可生效的 `more-actions` 动作包（纯配置动作包不成立；带 Unity bundle + clipAsset 属第三档能力）。用户要求「做纯配置动作包 / 只改 action.json 调体力消耗」时，直接告知该路线在 MoreActions 1.7.1 中不成立，不生成会被静默跳过的空壳包。

## 日志关键行

见 `references/log-lines.json` 的 `more-actions` 段（覆盖 `MORE_ACTIONS_READY`、`ACTION_BUNDLES_DISCOVERED`、`ACTION_BUNDLES_READY`、`ACTION_BUNDLE_CLIP_READY`、`ACTION_PACK_REJECTED`、`ACTION_BUNDLE_IMPORT_FAILED`、`BICYCLE_READY`）。

## 维护者出处（生成时不读）

`docs/research/moreactions-discovery-logic.md`（反编译 `SFM.MoreActions.dll` 1.7.1 与 `SFM.Bicycle.dll` 1.1.0）；`#3` 负责人定案 L23 / L24 / L25 / L26；`prototypes/launcher/Sfm2.Launcher.Core/PackageInspector.cs` & `Deployer.cs`。
