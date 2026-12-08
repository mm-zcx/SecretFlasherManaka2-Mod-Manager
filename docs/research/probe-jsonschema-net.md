# 探针：C# JSON Schema 库（JsonSchema.Net）与 Python jsonschema 在 mod.json v1 上的判定一致性

> **入库说明（2026-12-08）**：由 #10 的遗留项「C# 侧 JSON Schema 校验库」（docs/adr/0001-launcher-stack.md §8 第 1 条）发起，供 #3 汇编 ADR-0001 §8 第 1 条使用。探针产物（工程、结果、明细）原样保留在 `D:\AppPath\sfm2-prototypes\probes\jsonschema\`。

日期：2026-12-08　状态：已完成（探针，非产品代码）　环境：Win10，.NET SDK 6.0.428 / net6.0 控制台 + Python 侧现成 venv（jsonschema 4.26.0，D:\AppPath\sfm2-prototypes\skill\.venv）。用例集：仓库 `schemas/mod-json/cases/`（cases.json 清单，101 条，kind=valid/invalid）；Schema：`schemas/mod-json/v1.schema.json`（draft 2020-12）。

## 结论（先行）

✅ **能用**。选 **JsonSchema.Net 6.0.3**（json-everything，MIT，draft 2020-12 全支持）。对 101 个用例的 mod.json 做纯 Schema 校验（只跑 Schema，不加手写规则），与 Python jsonschema 的 Draft202012Validator **逐条一致 98/101（97.0%）**。3 条不一致全部出在 **JSON 编码/解析层**（BOM、非 UTF-8 编码、重复键），**零 Schema 能力差异**（pattern、正则方言、const、enum、\$ref、uniqueItems、minProperties、propertyNames、anyOf 均无分歧）。⚠️ 最新版 9.7.1 的传递依赖面向 net10，net6.0 构建出官方不兼容警告 → net6.0 场景钉 6.0.3。

## 候选库对比

| 库 | 版本 | 许可证 | draft 支持 | net6.0 可用性 |
|---|---|---|---|---|
| JsonSchema.Net（json-everything） | **6.0.3（本次采用）** / 最新 9.7.1 | MIT | 2020-12、2019-09、6、7 | ✅ 6.0.3 多目标含 net6.0；9.x 传递依赖（System.Collections.Immutable 11 等）针对 net10，net6.0 上有 "doesn't support net6.0" 官方警告 |
| NJsonSchema | 11.x | MIT | 以 draft4 为主，2020-12 特性不全 | ✅ 但不满足本 Schema 需求 |
| Newtonsoft.Json.Schema | 3.x | **AGPL-3.0 / 商业双许可** | 2020-12、2019-09、6、7、4、3 | ✅ 许可证与仓库不兼容，**只记录不采用** |

出处：
- JsonSchema.Net NuGet（各版本 TFM）：https://www.nuget.org/packages/JsonSchema.Net
- json-everything 仓库（MIT）：https://github.com/gregsdennis/json-everything
- 官方 JSON Schema 工具表（json-schema-org/website validator-libraries-modern.yml）：JsonSchema.Net date-draft [2020-12, 2019-09]、MIT；Json.NET Schema AGPL-3.0-only、date-draft [2020-12, 2019-09]
- NJsonSchema：https://github.com/RicoSuter/NJsonSchema（MIT，draft v4+）
- Newtonsoft.Json.Schema LICENSE.md（3.0.5，AGPLv3 + Commercial）：https://github.com/JamesNK/Newtonsoft.Json.Schema/blob/3.0.5/LICENSE.md

版本实装证据：
- `dotnet add package JsonSchema.Net` → 9.7.1，构建警告：`System.Collections.Immutable 11.0.0 doesn't support net6.0 and has not been tested with it. Consider upgrading your TargetFramework to net10.0 or later.`
- `dotnet add package JsonSchema.Net --version 6.0.3` → net6.0 构建干净通过（Probe.csproj 仅此一条 PackageReference）。

## 一致性：98/101

方法：C#（Probe/Program.cs，JsonSchema.Net 6.0.3，`EvaluationOptions{OutputFormat=List}`）产出 `csharp-results.json`；Python（py_probe.py，`Draft202012Validator.iter_errors`）产出 `python-results.json`；compare.py 逐条比对 schemaValid → `compare.json`。

```
dotnet run --project Probe                                 # → done 101
python py_probe.py                                         # → done 101
python compare.py                                          # → {"total":101,"agree":98,"disagree":["utf8-bom","encoding-gbk","duplicate-json-key"],...}
```

不一致的 3 条（均 kind=invalid，均为解析层差异）：

| 用例 id | C# 判定 | Python 判定 | C# 侧行为/错误 | 原因 |
|---|---|---|---|---|
| utf8-bom | 通过 | 不通过 | 无错误，Schema 通过 | C# JsonNode.Parse 容忍 UTF-8 BOM；Python 报 `Unexpected UTF-8 BOM (decode using utf-8-sig)` |
| encoding-gbk | 通过 | 不通过 | 无错误，Schema 通过（U+FFFD 替换） | C# File.ReadAllText 对非法 UTF-8 静默替换；Python read_text(encoding='utf-8') 抛 UnicodeDecodeError |
| duplicate-json-key | 不通过 | 通过 | `ENGINE: ArgumentException: An item with the same key has already been added. Key: schemaVersion` | C# JsonObject 禁止重复键；Python json.loads 接受（后者覆盖前者） |

**kind=valid 用例两侧 0 条误拒**（valid/ 全部通过）→ 纯 Schema 不会过严。

## Schema 之外需要手写的规则

期望方向（valid 应通过、invalid 应不通过）与纯 Schema 判定的差异：**C# 44 条、Python 43 条**（compare.json 的 exp_diff_csharp / exp_diff_python）。对称差只有 3 条编码/解析层用例（上表）。共同核心 **42 条 kind=invalid 业务规则用例纯 Schema 覆盖不到**：路径存在性与越界、插件 GUID/版本与 DLL 对应、依赖环、版本范围合法性、任务 v1 内容校验（zones、表达式、selector、checkpoint 等）、重复项（authors/depends/dup-id）、64KB 上限、图标格式、content 冲突键等——这就是「导入校验 = Schema + 手写规则」里手写部分的量。另：BOM / 非 UTF-8 / 重复键在 C# 侧必须靠 Schema 库之前的解析预检拒绝。

## 对启动器的三条要求（在调 Schema 库之前自己做）

1. **严格 UTF-8 解码**：读 mod.json 字节后用 throwOnInvalid 的 UTF-8 解码，非法字节直接判「文件不是 UTF-8」并拒绝——不能依赖 File.ReadAllText（会静默替换成 U+FFFD）。
2. **拒绝 BOM**：字节流以 EF BB BF 开头即拒绝（Python jsonschema 侧天然拒绝，两侧要对齐就按严的一侧来）。
3. **拒绝重复键**：解析层检测到重复 JSON 键即拒绝（C# JsonObject 抛 ArgumentException 的行为方向是对的，但要变成明确的错误码而不是异常逃逸）。

之后再交给 JsonSchema.Net 做纯 Schema 校验，即可与 Python jsonschema 判定完全一致。

## 未测清单

- NJsonSchema：未实跑（2020-12 支持不全已有公开佐证，且 JsonSchema.Net 已全对齐，无动机）。
- Newtonsoft.Json.Schema：未实跑（许可证排除）。
- JsonSchema.Net 9.7.1：仅验证了能在 net6.0 上 add 并构建出官方警告，未完成运行时验证。
- JsonSchema.Net 6.0.3 这个具体版本：未做漏洞公告核对——正式实现时跑一次 `dotnet list package --vulnerable`。
- 用例集只覆盖现有 101 条；\$dynamicRef、unevaluatedProperties 等 2020-12 边界特性未另造用例（本 Schema 未用到）。
- 启动器原型代码未触碰、未运行；仓库除本文档外无写入。
