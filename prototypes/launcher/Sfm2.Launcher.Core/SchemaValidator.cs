using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;

namespace Sfm2.Launcher.Core;

/// <summary>
/// 用 JsonSchema.Net 6.0.3（MIT，支持 net6.0）按仓库 schemas/mod-json/v1.schema.json（draft 2020-12）校验 mod.json。
/// 错误码 = "E_SCHEMA_" + 关键字大写，与 skill 校验器同名。与参考实现一样：根级 required / anyOf 与所有 uniqueItems 不在这里报
/// （根级必填由 ManifestRules 分档报更准确的码，数组重复统一报 E_MANIFEST_DUPLICATE），anyOf / oneOf 的子模式不下钻。
/// 调用前必须先过 StrictJsonReader 的三项预检（严格 UTF-8、拒绝 BOM、拒绝重复键）。
/// </summary>
public static class SchemaValidator
{
    private static readonly Dictionary<string, JsonSchema> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static JsonSchema GetSchema(string schemaPath)
    {
        var full = Path.GetFullPath(schemaPath);
        lock (Cache)
        {
            if (Cache.TryGetValue(full, out var s)) return s;
            try { s = JsonSchema.FromFile(full); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
            { throw new LauncherException("E_TOOL_SCHEMA", "JSON Schema 读不出：" + full + " — " + ex.Message); }
            Cache[full] = s;
            return s;
        }
    }

    public static List<Finding> Evaluate(string schemaPath, JsonElement root)
    {
        var list = new List<Finding>();
        var rows = new List<(string Loc, string Kw, string Msg)>();
        foreach (var (loc, evalPath, kw, msg) in RawDetails(schemaPath, root))
        {
            if (IsSkipped(loc, evalPath, kw)) continue;
            rows.Add((loc, kw, Describe(kw, msg, At(root, loc))));
        }
        foreach (var row in rows.OrderBy(x => x.Loc, StringComparer.Ordinal).ThenBy(x => x.Kw, StringComparer.Ordinal))
            list.Add(new Finding(Severity.Error, "E_SCHEMA_" + row.Kw.ToUpperInvariant(), "mod.json#" + row.Loc, row.Msg));
        return list;
    }

    /// <summary>原始判定（实例位置、schema 内位置、关键字、库的原话），供 Evaluate 过滤与 schemadump 诊断。</summary>
    public static List<(string Loc, string EvalPath, string Kw, string Msg)> RawDetails(string schemaPath, JsonElement root)
    {
        var rows = new List<(string, string, string, string)>();
        var schema = GetSchema(schemaPath);
        var node = ToNode(root);
        var res = schema.Evaluate(node, new EvaluationOptions { OutputFormat = OutputFormat.List });
        if (res.IsValid) return rows;
        foreach (var d in res.Details)
        {
            if (!d.HasErrors || d.Errors is null) continue;
            foreach (var kv in d.Errors)
                rows.Add((d.InstanceLocation.ToString(), d.EvaluationPath.ToString(), kv.Key, kv.Value));
        }
        return rows;
    }

    /// <summary>
    /// 与参考实现（Python jsonschema）保持一致的过滤：
    /// - 根级 required / anyOf 不报（根级必填由 ManifestRules 分三档报更准的码；plugins/content 二选一由 E_EMPTY_NO_PLUGIN_NO_CONTENT 管）；
    /// - uniqueItems 不报（数组重复统一由 ManifestRules 报 E_MANIFEST_DUPLICATE）；
    /// - anyOf / oneOf 子模式不下钻；
    /// - if 子模式里的错误不算：JsonSchema.Net 会把「条件不成立」的 if 内部失败（如 format 的 const / enum 不匹配）也列出来，
    ///   而 Python jsonschema 对 if 只看条件是否成立，不把 if 内部的失败当错误（then / else 里的错误照常报）。
    /// </summary>
    /// <summary>
    /// JsonElement → JsonNode。对象里重复的键保留最后一个（与 Python json.loads、与启动器自己的模型解析一致）：
    /// 直接 JsonNode.Parse 原文得到的 JsonObject 在枚举时会因重复键抛异常。重复键本身已由 StrictJsonReader 报 E_MANIFEST_DUP_KEY。
    /// </summary>
    private static JsonNode ToNode(JsonElement el)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
                {
                    var o = new JsonObject();
                    foreach (var p in el.EnumerateObject()) o[p.Name] = ToNode(p.Value);
                    return o;
                }
            case JsonValueKind.Array:
                {
                    var a = new JsonArray();
                    foreach (var x in el.EnumerateArray()) a.Add(ToNode(x));
                    return a;
                }
            case JsonValueKind.String:
                return JsonValue.Create(el.GetString());
            case JsonValueKind.Null:
                return null!; // JSON null 在 JsonNode 里就是 null 引用（JsonObject / JsonArray 都接受）
            case JsonValueKind.Number:
            case JsonValueKind.True or JsonValueKind.False:
                return JsonNode.Parse(el.GetRawText()) ?? throw new LauncherException("mod.json 的值无法转成 JsonNode");
            default:
                throw new LauncherException("mod.json 的值无法转成 JsonNode");
        }
    }

    private static bool IsSkipped(string loc, string evalPath, string kw)
    {
        var l = loc.TrimStart('#');
        if (l.Length == 0 && (kw == "required" || kw == "anyOf")) return true;
        if (kw == "uniqueItems" || kw == "anyOf" || kw == "oneOf") return true;
        var segs = evalPath.TrimStart('#').Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segs.Any(s => s == "anyOf" || s == "oneOf" || s == "if");
    }

    private static string Describe(string kw, string libMsg, JsonElement inst)
    {
        var shown = inst.ValueKind == JsonValueKind.String ? "'" + inst.GetString() + "'" : inst.ValueKind == JsonValueKind.Undefined ? "" : inst.GetRawText();
        switch (kw)
        {
            case "type": return "类型不对：" + libMsg;
            case "pattern": return "值 " + shown + " 不符合格式要求";
            case "enum": return "取值 " + shown + " 不在允许的范围里";
            case "const": return "取值 " + shown + " 不符合规定的固定值";
            case "minLength": case "maxLength": return "字符串 " + shown + " 的长度超出限制（" + kw + "）";
            case "minItems": case "maxItems": return inst.ValueKind == JsonValueKind.Array ? "数组有 " + inst.GetArrayLength() + " 项，超出限制（" + kw + "）" : "数组项数超出限制（" + kw + "）";
            case "minProperties": case "maxProperties": return "对象的键数超出限制（" + kw + "）";
            case "required": return "缺少必填字段（" + libMsg + "）";
            default: return libMsg;
        }
    }

    private static JsonElement At(JsonElement root, string pointer)
    {
        var cur = root;
        foreach (var raw in pointer.TrimStart('#').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var seg = raw.Replace("~1", "/").Replace("~0", "~");
            if (cur.ValueKind == JsonValueKind.Object) { if (!cur.TryGetProperty(seg, out cur)) return default; }
            else if (cur.ValueKind == JsonValueKind.Array && int.TryParse(seg, out var i)) { if (i >= cur.GetArrayLength()) return default; cur = cur[i]; }
            else return default;
        }
        return cur;
    }
}
