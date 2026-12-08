using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sfm2.Launcher.Core;

public sealed class LocalizedText
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string? Get(string lang) => Values.TryGetValue(lang, out var v) ? v : null;
    /// <summary>取界面语言，没有就退回英文，再退回任意第一条。</summary>
    public string Best(string uiLang = "zh-CN")
    {
        if (Values.Count == 0) return "";
        if (Values.TryGetValue(uiLang, out var v)) return v;
        if (Values.TryGetValue("en", out v)) return v;
        if (Values.TryGetValue("en-US", out v)) return v;
        foreach (var kv in Values) { if (kv.Key.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return kv.Value; }
        return Values.First().Value;
    }
    public override string ToString() => Best();
}

// 下面四个是会进状态文件的类型，必须用属性（System.Text.Json 默认不序列化字段）
public sealed class DependsEntry
{
    public string Guid { get; set; } = "";
    public string? Version { get; set; }
    /// <summary>由 Version 推出的范围；省略 = 任意。不进 JSON。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public VersionRange Range => Version is null ? VersionRange.Any
        : VersionRange.TryParse(Version, out var r, out _) ? r : VersionRange.Any;
}
public sealed class ConflictsEntry { public string Guid { get; set; } = ""; public string? Reason { get; set; } }
public sealed class PluginEntry { public string Path { get; set; } = ""; public string Guid { get; set; } = ""; public string Version { get; set; } = ""; }
public sealed class ContentEntry { public string Type { get; set; } = ""; public string Format { get; set; } = ""; public string Path { get; set; } = ""; public string Name { get; set; } = ""; }

/// <summary>mod.json 的内存模型（mod-json-v1 §3）。只装解析后的数据；校验规则在 ManifestValidator。</summary>
public sealed class ModManifest
{
    public string SourcePath = "";
    public int SchemaVersion;
    public string Id = "";
    public string Version = "";
    public LocalizedText Name = new();
    public LocalizedText? Description;
    public List<string> Authors = new();
    public string? License;
    public string? Homepage;
    public List<string> Tags = new();
    public string PrimaryTag = "";
    public bool ExplicitContent;
    public List<string> Languages = new();
    public bool SaveRisk;
    public List<string> GameVersions = new();
    public List<DependsEntry> Depends = new();
    public List<ConflictsEntry> Conflicts = new();
    public List<PluginEntry> Plugins = new();
    public List<ContentEntry> Content = new();
    public List<string> UnknownFields = new();

    public IEnumerable<string> PluginGuids => Plugins.Select(p => p.Guid).Distinct(StringComparer.Ordinal);
}

/// <summary>mod.json 的读取与校验结果。Manifest 在文件能读出对象时非 null（即便带 Error 级结论，好让文件层继续查完）；Ok = 清单层没有错误。</summary>
public sealed class ManifestLoadResult
{
    public List<Finding> Findings { get; } = new();
    public ModManifest? Manifest;
    public string ManifestPath = "";
    public string SchemaPath = "";
    public bool Ok => Manifest is not null && !Findings.HasErrors();
}

/// <summary>
/// mod.json 读取与清单层校验（mod-json-v1 §6）：三项预检（严格 UTF-8、拒绝 BOM、拒绝重复键）→ JSON Schema（仓库 schemas/mod-json/v1.schema.json）
/// → 手写条款（Schema 表达不了的：根级必填分档、数组重复、primaryTag、depends 写法等）。文件层检查在 PackageInspector。
/// </summary>
public static class ManifestLoader
{
    public const string SchemaDefaultRelative = "schemas/mod-json/v1.schema.json";
    public const string SchemaEnvVar = "SFM2_LAUNCHER_SCHEMA";
    public const int MaxBytes = PackTables.MaxManifestBytes;

    public static readonly string[] KnownFields =
        { "schemaVersion", "id", "version", "name", "description", "authors", "license", "homepage", "tags", "primaryTag", "explicitContent", "languages", "saveRisk", "gameVersions", "depends", "conflicts", "plugins", "content" };

    /// <summary>Schema 文件位置：--schema 指定 &gt; 环境变量 SFM2_LAUNCHER_SCHEMA &gt; 程序目录下 schemas/mod-json/v1.schema.json（构建时从仓库拷来）。</summary>
    public static string ResolveSchemaPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            if (!File.Exists(explicitPath)) throw new LauncherException("E_TOOL_SCHEMA", "--schema 指定的文件不存在：" + explicitPath);
            return Path.GetFullPath(explicitPath);
        }
        var env = Environment.GetEnvironmentVariable(SchemaEnvVar);
        if (!string.IsNullOrWhiteSpace(env))
        {
            if (!File.Exists(env)) throw new LauncherException("E_TOOL_SCHEMA", "环境变量 " + SchemaEnvVar + " 指向的文件不存在：" + env);
            return Path.GetFullPath(env);
        }
        var d = Path.Combine(AppContext.BaseDirectory, SchemaDefaultRelative.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(d)) return d;
        throw new LauncherException("E_TOOL_SCHEMA", "找不到 mod.json 的 JSON Schema（" + d + "）；请用 --schema 指定仓库里的 schemas/mod-json/v1.schema.json");
    }

    public static ManifestLoadResult Load(string packageDir, string schemaPath, string? gameVersion)
    {
        var r = new ManifestLoadResult { SchemaPath = schemaPath };
        var path = Path.Combine(packageDir, PackTables.Manifest);
        r.ManifestPath = path;
        if (!File.Exists(path))
        { r.Findings.Add(new Finding(Severity.Error, "E_MANIFEST_MISSING", "mod.json", "包目录里没有 mod.json")); return r; }

        var sj = StrictJsonReader.ReadFile(path, MaxBytes);
        if (sj.Document is null && sj.Kind == "IO")
            throw new LauncherException("E_TOOL_IO", "读 mod.json 时系统 I/O 失败：" + sj.Problems[0] + "（" + path + "）");
        if (sj.Document is null)
        {
            var code = sj.Kind == "ENCODING" ? "E_MANIFEST_ENCODING" : sj.Kind == "SIZE" ? "E_MANIFEST_SIZE" : "E_MANIFEST_JSON";
            r.Findings.Add(new Finding(Severity.Error, code, "mod.json", sj.Problems[0]));
            return r;
        }
        foreach (var p in sj.Problems) r.Findings.Add(new Finding(Severity.Error, "E_MANIFEST_DUP_KEY", "mod.json", p));
        var root = sj.Document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            r.Findings.Add(new Finding(Severity.Error, "E_MANIFEST_ROOT", "mod.json", "mod.json 的根必须是对象，实际是 " + TypeName(root)));
            return r;
        }
        r.Findings.AddRange(SchemaValidator.Evaluate(schemaPath, root));
        var m = Parse(root, path);
        r.Manifest = m;
        r.Findings.AddRange(ManifestRules.Check(root, m, gameVersion));
        return r;
    }

    public static string TypeName(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Object => "对象", JsonValueKind.Array => "数组", JsonValueKind.String => "字符串", JsonValueKind.Number => "数字",
        JsonValueKind.True or JsonValueKind.False => "布尔值", JsonValueKind.Null => "null", _ => "（未知）",
    };

    /// <summary>宽松地把 JSON 装进模型：类型不对的项跳过（Schema 已经报错），重复键取最后一个（与 Python json.loads 一致）。</summary>
    private static ModManifest Parse(JsonElement root, string path)
    {
        var m = new ModManifest { SourcePath = path };
        m.SchemaVersion = Int(root, "schemaVersion") ?? 0;
        m.Id = Str(root, "id") ?? "";
        m.Version = Str(root, "version") ?? "";
        if (root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.Object) m.Name = Localized(n);
        if (root.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.Object) m.Description = Localized(d);
        m.Authors = StrArray(root, "authors");
        m.License = Str(root, "license");
        m.Homepage = Str(root, "homepage");
        m.Tags = StrArray(root, "tags");
        m.PrimaryTag = Str(root, "primaryTag") ?? "";
        m.ExplicitContent = Bool(root, "explicitContent") ?? false;
        m.Languages = StrArray(root, "languages");
        m.SaveRisk = Bool(root, "saveRisk") ?? false;
        m.GameVersions = StrArray(root, "gameVersions");
        m.Depends = Objects(root, "depends").Select(o => new DependsEntry { Guid = Str(o, "guid") ?? "", Version = Str(o, "version") }).ToList();
        m.Conflicts = Objects(root, "conflicts").Select(o => new ConflictsEntry { Guid = Str(o, "guid") ?? "", Reason = Str(o, "reason") }).ToList();
        m.Plugins = Objects(root, "plugins").Select(o => new PluginEntry { Path = Str(o, "path") ?? "", Guid = Str(o, "guid") ?? "", Version = Str(o, "version") ?? "" }).ToList();
        m.Content = Objects(root, "content").Select(o => new ContentEntry { Type = Str(o, "type") ?? "", Format = Str(o, "format") ?? "", Path = Str(o, "path") ?? "", Name = Str(o, "name") ?? "" }).ToList();
        m.UnknownFields = root.EnumerateObject().Select(p => p.Name).Where(k => !KnownFields.Contains(k, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
        return m;
    }

    public static string? Str(JsonElement o, string name)
        => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    public static int? Int(JsonElement o, string name)
        => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;
    public static bool? Bool(JsonElement o, string name)
        => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
    public static List<string> StrArray(JsonElement o, string name)
        => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
           ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString() ?? "").ToList() : new List<string>();
    public static List<JsonElement> Objects(JsonElement o, string name)
        => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
           ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).ToList() : new List<JsonElement>();
    private static LocalizedText Localized(JsonElement o)
    {
        var t = new LocalizedText();
        foreach (var p in o.EnumerateObject()) if (p.Value.ValueKind == JsonValueKind.String) t.Values.TryAdd(p.Name, p.Value.GetString() ?? "");
        return t;
    }
}
