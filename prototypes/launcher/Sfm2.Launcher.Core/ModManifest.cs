using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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

public sealed class ManifestLoadResult
{
    public ModManifest? Manifest;
    public List<string> Errors = new();
    public List<string> Warnings = new();
    public bool Ok => Errors.Count == 0 && Manifest is not null;
}

/// <summary>
/// mod.json 解析与 §6 校验。这是 schemas/mod-json/v1.schema.json 里能机检条款的等价 C# 实现；
/// 生产版应改用真正的 JSON Schema 校验器（见 README）。
/// </summary>
public static class ManifestLoader
{
    public const int MaxBytes = 64 * 1024;

    public static readonly string[] TagEnum =
        { "mission", "map", "costume", "texture", "animation", "translation", "character", "item", "vehicle", "ui", "tweak", "fix" };

    public static readonly Dictionary<string, string[]> TypeForFormat = new(StringComparer.Ordinal)
    {
        ["custom-missions-v1"] = new[] { "mission" },
        ["custom-missions-v2"] = new[] { "mission" },
        ["sfmpoc-map"] = new[] { "map" },
        ["customstage"] = new[] { "map" },
        ["cosplay-part"] = new[] { "costume" },
        ["cosplay-material"] = new[] { "costume" },
        ["texture-replacer"] = new[] { "texture" },
        ["more-actions"] = new[] { "animation" },
        ["anim-replacer"] = new[] { "animation" },
    };

    private static readonly Regex RxId = new(@"^[a-z0-9][a-z0-9_-]{0,63}(\.[a-z0-9][a-z0-9_-]{0,63})+$", RegexOptions.CultureInvariant);
    private static readonly Regex RxLang = new(@"^[a-zA-Z]{2,3}(-[a-zA-Z]{4})?(-([a-zA-Z]{2}|\d{3}))?$", RegexOptions.CultureInvariant);
    private static readonly Regex RxGuid = new(@"^[a-zA-Z0-9._-]+$", RegexOptions.CultureInvariant);
    private static readonly Regex RxPath = new(@"^(?!/)(?!.*(?:^|/)\.\.?(?:/|$))(?!.*[\\:])(?!.*//)[^\x00-\x1f]+$", RegexOptions.CultureInvariant);
    private static readonly Regex RxPluginPath = new(@"^plugins/.+$", RegexOptions.CultureInvariant);
    private static readonly Regex RxName = new(@"^[A-Za-z0-9][A-Za-z0-9 ._()-]*$", RegexOptions.CultureInvariant);
    private static readonly Regex RxHomepage = new(@"^https?://", RegexOptions.CultureInvariant);
    private static readonly Regex RxGameVersion = new(@"^\d+\.\d+\.\d+", RegexOptions.CultureInvariant);
    private static readonly Regex RxMoreActionsPath = new(@"^plugins/[^/]+/Actions/[^/]+$", RegexOptions.CultureInvariant);

    private static readonly HashSet<string> KnownFields = new(StringComparer.Ordinal)
    {
        "schemaVersion", "id", "version", "name", "description", "authors", "license", "homepage",
        "tags", "primaryTag", "explicitContent", "languages", "saveRisk", "gameVersions",
        "depends", "conflicts", "plugins", "content"
    };

    public static ManifestLoadResult LoadFromFile(string path)
    {
        var r = new ManifestLoadResult();
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length > MaxBytes) r.Errors.Add("mod.json 超过 64KB（" + bytes.Length + " 字节）");
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) r.Errors.Add("mod.json 带 UTF-8 BOM，规格要求无 BOM");
            string text;
            try { text = new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { r.Errors.Add("mod.json 不是合法的 UTF-8 文本"); return r; }
            if (r.Errors.Count > 0) return r;
            Parse(text, r);
            if (r.Manifest is not null) r.Manifest.SourcePath = path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            r.Errors.Add("读取 mod.json 失败: " + ex.Message);
        }
        return r;
    }

    public static ManifestLoadResult Parse(string text)
    {
        var r = new ManifestLoadResult();
        Parse(text, r);
        return r;
    }

    private static void Parse(string text, ManifestLoadResult r)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow, MaxDepth = 64 }); }
        catch (JsonException ex) { r.Errors.Add("mod.json 不是合法 JSON: " + ex.Message); return; }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { r.Errors.Add("mod.json 顶层必须是对象"); return; }
            var m = new ModManifest();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var prop in root.EnumerateObject())
            {
                if (!seen.Add(prop.Name)) r.Errors.Add("字段重复: " + prop.Name);
                var v = prop.Value;
                string F = prop.Name;
                try
                {
                    switch (F)
                    {
                        case "schemaVersion": m.SchemaVersion = ReqInt(v, F, r); break;
                        case "id": m.Id = ReqString(v, F, r); break;
                        case "version": m.Version = ReqString(v, F, r); break;
                        case "name": m.Name = ReqLocalized(v, F, r, 64); break;
                        case "description": m.Description = v.ValueKind == JsonValueKind.Null ? null : OptLocalized(v, F, r, 500); break;
                        case "authors": m.Authors = ReqStringArray(v, F, r, 1, 16, 64); break;
                        case "license": m.License = OptString(v, F, r, 64); break;
                        case "homepage": m.Homepage = OptString(v, F, r, 500); break;
                        case "tags": m.Tags = ReqStringArray(v, F, r, 1, 12, 32); break;
                        case "primaryTag": m.PrimaryTag = ReqString(v, F, r); break;
                        case "explicitContent": if (v.ValueKind != JsonValueKind.True && v.ValueKind != JsonValueKind.False) r.Errors.Add("explicitContent 必须是布尔值"); else m.ExplicitContent = v.GetBoolean(); break;
                        case "languages": m.Languages = ReqStringArray(v, F, r, 1, 64, 35); break;
                        case "saveRisk": if (v.ValueKind != JsonValueKind.True && v.ValueKind != JsonValueKind.False) r.Errors.Add("saveRisk 必须是布尔值"); else m.SaveRisk = v.GetBoolean(); break;
                        case "gameVersions": m.GameVersions = ReqStringArray(v, F, r, 1, 64, 64); break;
                        case "depends": m.Depends = ParseDepends(v, r); break;
                        case "conflicts": m.Conflicts = ParseConflicts(v, r); break;
                        case "plugins": m.Plugins = ParsePlugins(v, r); break;
                        case "content": m.Content = ParseContent(v, r); break;
                        default: m.UnknownFields.Add(F); break;
                    }
                }
                catch (InvalidOperationException) { r.Errors.Add("字段 " + F + " 的类型不正确"); }
            }
            r.Manifest = m;
            Validate(m, r);
        }
    }

    private static void Validate(ModManifest m, ManifestLoadResult r)
    {
        foreach (var u in m.UnknownFields) r.Warnings.Add("未知字段: " + u + "（按规格只警告）");
        if (m.SchemaVersion != 1) r.Errors.Add("schemaVersion 必须是 1，实际 " + m.SchemaVersion);
        if (m.Id.Length > 128 || !RxId.IsMatch(m.Id)) r.Errors.Add("id 不合法（须小写、点分 ≥2 段、每段 1–64 字符）: " + m.Id);
        if (m.Version.Length > 64 || !SemanticVersion.IsWellFormed(m.Version)) r.Errors.Add("version 不是合法 SemVer: " + m.Version);
        if (m.Name.Values.Count == 0) r.Errors.Add("缺必填字段 name");
        if (m.Authors.Count == 0) r.Errors.Add("缺必填字段 authors");
        if (m.Tags.Count == 0) r.Errors.Add("缺必填字段 tags");
        if (m.Tags.Count > 12) r.Errors.Add("tags 最多 12 个");
        foreach (var t in m.Tags) if (!TagEnum.Contains(t)) r.Errors.Add("tags 含封闭集合之外的值: " + t);
        CheckDup(m.Tags, "tags", r);
        if (m.PrimaryTag.Length == 0) r.Errors.Add("缺必填字段 primaryTag");
        else if (!m.Tags.Contains(m.PrimaryTag)) r.Errors.Add("primaryTag 不在 tags 里: " + m.PrimaryTag);
        if (m.Languages.Count == 0) r.Errors.Add("缺必填字段 languages");
        foreach (var l in m.Languages) if (!RxLang.IsMatch(l)) r.Errors.Add("languages 含不合法的 BCP-47 代码: " + l);
        CheckDup(m.Languages, "languages", r);
        if (m.GameVersions.Count == 0) r.Errors.Add("缺必填字段 gameVersions");
        foreach (var g in m.GameVersions) if (!RxGameVersion.IsMatch(g)) r.Errors.Add("gameVersions 项须形如 1.1.3: " + g);
        CheckDup(m.GameVersions, "gameVersions", r);
        if (m.Homepage is not null && (!RxHomepage.IsMatch(m.Homepage) || m.Homepage.Length > 500)) r.Errors.Add("homepage 须以 http(s):// 开头");
        if (m.License is not null && (m.License.Length < 1 || m.License.Length > 64)) r.Errors.Add("license 长度须 1–64");
        if (m.Plugins.Count == 0 && m.Content.Count == 0) r.Errors.Add("plugins 与 content 不能都为空");
        if (m.Plugins.Count > 256) r.Warnings.Add("plugins 条目很多（" + m.Plugins.Count + "）");
        if (m.Content.Count > 256) r.Warnings.Add("content 条目很多（" + m.Content.Count + "）");

        var depGuids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in m.Depends)
        {
            if (!depGuids.Add(d.Guid)) r.Errors.Add("depends 重复引用 GUID: " + d.Guid);
            if (d.Guid.Length == 0 || d.Guid.Length > 128 || !RxGuid.IsMatch(d.Guid)) r.Errors.Add("depends.guid 不合法: " + d.Guid);
            if (d.Version is not null)
            {
                if (!VersionRange.TryParse(d.Version, out _, out var err)) r.Errors.Add("depends[" + d.Guid + "].version 不合法: " + err);
            }
        }
        var cfGuids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in m.Conflicts)
        {
            if (!cfGuids.Add(c.Guid)) r.Errors.Add("conflicts 重复引用 GUID: " + c.Guid);
            if (c.Guid.Length == 0 || c.Guid.Length > 128 || !RxGuid.IsMatch(c.Guid)) r.Errors.Add("conflicts.guid 不合法: " + c.Guid);
            if (c.Reason is not null && (c.Reason.Length < 1 || c.Reason.Length > 200)) r.Errors.Add("conflicts.reason 长度须 1–200");
            if (m.PluginGuids.Contains(c.Guid)) r.Errors.Add("conflicts 指向包内自己的插件 GUID: " + c.Guid);
            if (depGuids.Contains(c.Guid)) r.Errors.Add("同一 GUID 既在 depends 又在 conflicts: " + c.Guid);
        }
        var pluginGuids = new HashSet<string>(StringComparer.Ordinal);
        var pluginPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in m.Plugins)
        {
            if (!RxPluginPath.IsMatch(p.Path) || p.Path.Length > 500 || !RxPath.IsMatch(p.Path)) r.Errors.Add("plugins[].path 必须是 plugins/ 下的相对路径: " + p.Path);
            if (!pluginPaths.Add(p.Path)) r.Errors.Add("plugins[].path 重复: " + p.Path);
            if (p.Guid.Length == 0 || p.Guid.Length > 128 || !RxGuid.IsMatch(p.Guid)) r.Errors.Add("plugins[].guid 不合法: " + p.Guid);
            if (!pluginGuids.Add(p.Guid)) r.Errors.Add("plugins[].guid 重复: " + p.Guid);
            if (!SemanticVersion.IsWellFormed(p.Version)) r.Errors.Add("plugins[].version 不是合法 SemVer: " + p.Version);
        }
        var landingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in m.Content)
        {
            if (!TypeForFormat.TryGetValue(c.Format, out var types)) r.Errors.Add("content.format 不在 9 个格式之内: " + c.Format);
            else if (!types.Contains(c.Type)) r.Errors.Add("content.type 与 format 不对应: " + c.Type + " / " + c.Format);
            if (!RxPath.IsMatch(c.Path) || c.Path.Length > 500) r.Errors.Add("content[].path 不合法（正斜杠、无 ..、无反斜杠）: " + c.Path);
            if (c.Name.Length == 0 || c.Name.Length > 64 || !RxName.IsMatch(c.Name)) r.Errors.Add("content[].name 不合法: " + c.Name);
            if (c.Format == "more-actions")
            {
                if (!RxMoreActionsPath.IsMatch(c.Path)) r.Errors.Add("more-actions 的 content.path 须形如 plugins/<子目录>/Actions/<名>/: " + c.Path);
            }
            else if (c.Path.StartsWith("plugins/", StringComparison.Ordinal))
                r.Warnings.Add("content[].path 落在 plugins/ 下但格式不是 more-actions（会随 plugins/ 联接一起出现，可能重复）: " + c.Path);
            if (types is not null && !landingKeys.Add(c.Format + "|" + c.Name)) r.Errors.Add("包内 content 落点重复: " + c.Format + "/" + c.Name);
        }
        // 依赖成环（包内自引用）
        foreach (var d in m.Depends) if (pluginGuids.Contains(d.Guid)) r.Errors.Add("depends 指向包内自己的插件 GUID（成环）: " + d.Guid);
        // 警告项
        if (!m.Name.Values.ContainsKey("en")) r.Warnings.Add("name 缺英文");
        if (!m.GameVersions.Any(g => g.StartsWith("1.1.", StringComparison.Ordinal))) r.Warnings.Add("gameVersions 不含本机游戏版本 1.1.3（只警告）");
    }

    private static void CheckDup(List<string> list, string field, ManifestLoadResult r)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in list) if (!seen.Add(s)) r.Errors.Add(field + " 含重复项: " + s);
    }

    private static string ReqString(JsonElement v, string f, ManifestLoadResult r)
    {
        if (v.ValueKind != JsonValueKind.String) { r.Errors.Add(f + " 必须是字符串"); return ""; }
        var s = v.GetString() ?? "";
        if (s.Length == 0) r.Errors.Add(f + " 不能为空");
        if (f == "id" && s.Length > 128) r.Errors.Add("id 超过 128 字符");
        return s;
    }

    private static string? OptString(JsonElement v, string f, ManifestLoadResult r, int max)
    {
        if (v.ValueKind == JsonValueKind.Null) return null;
        if (v.ValueKind != JsonValueKind.String) { r.Errors.Add(f + " 必须是字符串"); return null; }
        var s = v.GetString() ?? "";
        if (s.Length == 0 || s.Length > max) r.Errors.Add(f + " 长度须 1–" + max);
        return s;
    }

    private static int ReqInt(JsonElement v, string f, ManifestLoadResult r)
    {
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var i)) { r.Errors.Add(f + " 必须是整数"); return 0; }
        return i;
    }

    private static List<string> ReqStringArray(JsonElement v, string f, ManifestLoadResult r, int min, int max, int itemMax)
    {
        var list = new List<string>();
        if (v.ValueKind != JsonValueKind.Array) { r.Errors.Add(f + " 必须是数组"); return list; }
        foreach (var e in v.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.String) { r.Errors.Add(f + " 的项必须是字符串"); continue; }
            var s = e.GetString() ?? "";
            if (s.Length == 0) r.Errors.Add(f + " 含空字符串");
            else if (s.Length > itemMax) r.Errors.Add(f + " 含超过 " + itemMax + " 字符的项");
            list.Add(s);
        }
        if (list.Count < min) r.Errors.Add(f + " 至少 " + min + " 项");
        if (list.Count > max) r.Errors.Add(f + " 最多 " + max + " 项");
        return list;
    }

    private static LocalizedText ReqLocalized(JsonElement v, string f, ManifestLoadResult r, int valueMax)
    {
        var lt = OptLocalized(v, f, r, valueMax) ?? new LocalizedText();
        if (lt.Values.Count == 0) r.Errors.Add(f + " 至少一种语言");
        return lt;
    }

    private static LocalizedText? OptLocalized(JsonElement v, string f, ManifestLoadResult r, int valueMax)
    {
        if (v.ValueKind != JsonValueKind.Object) { r.Errors.Add(f + " 必须是语言代码到文本的对象"); return null; }
        var lt = new LocalizedText();
        foreach (var p in v.EnumerateObject())
        {
            if (!RxLang.IsMatch(p.Name)) r.Errors.Add(f + " 的语言代码不合法: " + p.Name);
            if (p.Value.ValueKind != JsonValueKind.String) { r.Errors.Add(f + "." + p.Name + " 必须是字符串"); continue; }
            var s = p.Value.GetString() ?? "";
            if (s.Length < 1 || s.Length > valueMax) r.Errors.Add(f + "." + p.Name + " 长度须 1–" + valueMax);
            if (!lt.Values.TryAdd(p.Name, s)) r.Errors.Add(f + " 语言代码重复: " + p.Name);
        }
        return lt;
    }

    private static List<DependsEntry> ParseDepends(JsonElement v, ManifestLoadResult r)
    {
        var list = new List<DependsEntry>();
        if (v.ValueKind != JsonValueKind.Array) { r.Errors.Add("depends 必须是数组"); return list; }
        foreach (var e in v.EnumerateArray())
        {
            var d = new DependsEntry();
            if (e.ValueKind != JsonValueKind.Object) { r.Errors.Add("depends 的项必须是对象"); continue; }
            foreach (var p in e.EnumerateObject())
            {
                if (p.Name == "guid") d.Guid = ReqString(p.Value, "depends.guid", r);
                else if (p.Name == "version") d.Version = OptString(p.Value, "depends.version", r, 100);
                else r.Warnings.Add("depends 含未知字段: " + p.Name);
            }
            if (d.Guid.Length == 0) r.Errors.Add("depends 项缺 guid");
            list.Add(d);
        }
        return list;
    }

    private static List<ConflictsEntry> ParseConflicts(JsonElement v, ManifestLoadResult r)
    {
        var list = new List<ConflictsEntry>();
        if (v.ValueKind != JsonValueKind.Array) { r.Errors.Add("conflicts 必须是数组"); return list; }
        foreach (var e in v.EnumerateArray())
        {
            var c = new ConflictsEntry();
            if (e.ValueKind != JsonValueKind.Object) { r.Errors.Add("conflicts 的项必须是对象"); continue; }
            foreach (var p in e.EnumerateObject())
            {
                if (p.Name == "guid") c.Guid = ReqString(p.Value, "conflicts.guid", r);
                else if (p.Name == "reason") c.Reason = OptString(p.Value, "conflicts.reason", r, 200);
                else r.Warnings.Add("conflicts 含未知字段: " + p.Name);
            }
            if (c.Guid.Length == 0) r.Errors.Add("conflicts 项缺 guid");
            list.Add(c);
        }
        return list;
    }

    private static List<PluginEntry> ParsePlugins(JsonElement v, ManifestLoadResult r)
    {
        var list = new List<PluginEntry>();
        if (v.ValueKind != JsonValueKind.Array) { r.Errors.Add("plugins 必须是数组"); return list; }
        foreach (var e in v.EnumerateArray())
        {
            var p = new PluginEntry();
            if (e.ValueKind != JsonValueKind.Object) { r.Errors.Add("plugins 的项必须是对象"); continue; }
            foreach (var f in e.EnumerateObject())
            {
                if (f.Name == "path") p.Path = ReqString(f.Value, "plugins.path", r);
                else if (f.Name == "guid") p.Guid = ReqString(f.Value, "plugins.guid", r);
                else if (f.Name == "version") p.Version = ReqString(f.Value, "plugins.version", r);
                else r.Warnings.Add("plugins 含未知字段: " + f.Name);
            }
            list.Add(p);
        }
        return list;
    }

    private static List<ContentEntry> ParseContent(JsonElement v, ManifestLoadResult r)
    {
        var list = new List<ContentEntry>();
        if (v.ValueKind != JsonValueKind.Array) { r.Errors.Add("content 必须是数组"); return list; }
        foreach (var e in v.EnumerateArray())
        {
            var c = new ContentEntry();
            if (e.ValueKind != JsonValueKind.Object) { r.Errors.Add("content 的项必须是对象"); continue; }
            foreach (var f in e.EnumerateObject())
            {
                if (f.Name == "type") c.Type = ReqString(f.Value, "content.type", r);
                else if (f.Name == "format") c.Format = ReqString(f.Value, "content.format", r);
                else if (f.Name == "path") c.Path = ReqString(f.Value, "content.path", r);
                else if (f.Name == "name") c.Name = ReqString(f.Value, "content.name", r);
                else r.Warnings.Add("content 含未知字段: " + f.Name);
            }
            list.Add(c);
        }
        return list;
    }
}
