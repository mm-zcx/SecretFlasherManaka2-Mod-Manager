using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sfm2.Launcher.Core;

/// <summary>
/// mod.json 清单层里 Schema 表达不了的条款（mod-json-v1 §3 §6 §7；与 skill 校验器 validate_mod.py 第 3、4 节同规则）：
/// 根级必填分三档、数组重复、primaryTag ∈ tags、二者非空、name 长度、语言码、gameVersions、depends 写法与自环、conflicts 自相矛盾。
/// </summary>
public static class ManifestRules
{
    /// <summary>v1.schema.json 根级的 required（schemaVersion 是 const 1，这份表随它走）。</summary>
    public static readonly string[] SchemaRequiredKeys =
        { "schemaVersion", "id", "version", "name", "authors", "tags", "primaryTag", "explicitContent", "languages", "saveRisk", "gameVersions", "plugins", "content" };

    private static readonly Regex LangRe = new(@"^([A-Za-z]{2,3})(?:-([A-Za-z]{4}))?(?:-([A-Za-z]{2}|\d{3}))?$", RegexOptions.CultureInvariant);

    /// <param name="gameVersion">本机游戏版本（--game-version / 环境变量 SFM2_GAME_VERSION）； null 或空白 = 不比对 gameVersions。</param>
    public static List<Finding> Check(JsonElement root, ModManifest m, string? gameVersion)
    {
        var f = new List<Finding>();
        void E(string code, string loc, string msg) => f.Add(new Finding(Severity.Error, code, "mod.json#" + loc, msg));
        void W(string code, string loc, string msg) => f.Add(new Finding(Severity.Warning, code, "mod.json#" + loc, msg));

        // ---- 根级必填（Schema 的根级 required 不报，这里分三档）----
        var present = new HashSet<string>(root.EnumerateObject().Select(p => p.Name), StringComparer.Ordinal);
        var missing = SchemaRequiredKeys.Where(k => !present.Contains(k)).ToList();
        if (missing.Contains("explicitContent")) E("E_REDLINE_EXPLICIT_MISSING", "explicitContent", "mod.json 缺少 explicitContent；红线 2 要求它必须写出（true / false），不能省略");
        if (missing.Contains("saveRisk")) E("E_REDLINE_SAVERISK_MISSING", "saveRisk", "mod.json 缺少 saveRisk；红线 2 要求它必须写出（true / false），不能省略");
        var others = missing.Where(k => k != "explicitContent" && k != "saveRisk").ToList();
        if (others.Count > 0) E("E_SCHEMA_REQUIRED", "", "缺少必填字段：" + string.Join(", ", others));
        foreach (var k in m.UnknownFields) W("W_MANIFEST_UNKNOWN_FIELD", k, "mod.json 有规范未定义的字段 " + k + "；启动器会保留它但不解释");

        // ---- 数组重复（§6.3）----
        void Dups(string key, Func<JsonElement, string?> keyfn)
        {
            var arr = Arr(root, key);
            if (arr is null) return;
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            int i = 0;
            foreach (var item in arr.Value.EnumerateArray())
            {
                var k = keyfn(item);
                if (k is not null)
                {
                    if (seen.TryGetValue(k, out var first)) E("E_MANIFEST_DUPLICATE", key + "/" + i, key + "[" + i + "] 与 " + key + "[" + first + "] 重复：'" + k + "'");
                    else seen[k] = i;
                }
                i++;
            }
        }
        Dups("authors", S);
        Dups("tags", S);
        Dups("languages", v => S(v)?.ToLowerInvariant());
        Dups("gameVersions", S);
        Dups("depends", v => ManifestLoader.Str(v, "guid"));
        Dups("conflicts", v => ManifestLoader.Str(v, "guid"));

        // ---- primaryTag ∈ tags ----
        if (root.TryGetProperty("primaryTag", out var pt) && pt.ValueKind == JsonValueKind.String && (m.Tags.Count == 0 || !m.Tags.Contains(m.PrimaryTag, StringComparer.Ordinal)))
            E("E_TAG_PRIMARY_NOT_IN_TAGS", "primaryTag", "primaryTag='" + m.PrimaryTag + "' 不在 tags [" + string.Join(", ", m.Tags) + "] 里");

        // ---- plugins 与 content 同时为空（§6.4）----
        var pluginsArr = Arr(root, "plugins");
        var contentArr = Arr(root, "content");
        if (pluginsArr is not null && contentArr is not null && pluginsArr.Value.GetArrayLength() == 0 && contentArr.Value.GetArrayLength() == 0)
            E("E_EMPTY_NO_PLUGIN_NO_CONTENT", "", "plugins 与 content 不能同时为空：包里至少要有一个插件或一条内容");

        // ---- name（§3：每语言 ≤ 64 字符；界面语言要有名字）----
        if (root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.Object)
        {
            bool ui = false, any = false;
            foreach (var p in nameEl.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.String) continue;
                any = true;
                var text = p.Value.GetString() ?? "";
                var chars = text.EnumerateRunes().Count();
                if (chars > PackTables.NameMaxChars) E("E_MANIFEST_NAME_LENGTH", "name/" + p.Name, "name." + p.Name + " 有 " + chars + " 个字符，超过 64");
                if (PackTables.UiLangs.Contains(p.Name.ToLowerInvariant(), StringComparer.Ordinal)) ui = true;
            }
            if (any && !ui) W("W_NAME_LANG_MISSING", "name", "name 里没有 zh-CN 或 en；界面语言缺名时显示会退回其它语言");
        }

        // ---- 语言码规范写法（§3）----
        var langs = Arr(root, "languages");
        if (langs is not null)
        {
            int i = 0;
            foreach (var item in langs.Value.EnumerateArray())
            {
                var code = S(item);
                if (code is not null && CanonicalLang(code) != code) W("W_LANG_CASE", "languages/" + i, "语言码 '" + code + "' 建议写成规范形式 '" + CanonicalLang(code) + "'");
                i++;
            }
        }

        // ---- gameVersions 含本机版本（警告）。#3 定案 L4：本机版本由 --game-version / 环境变量 SFM2_GAME_VERSION 给；没给就不比对、不发这个警告 ----
        if (!string.IsNullOrWhiteSpace(gameVersion) && m.GameVersions.Count > 0 && !m.GameVersions.Contains(gameVersion, StringComparer.Ordinal))
            W("W_GAMEVERSIONS_LACKS_LOCAL", "gameVersions", "gameVersions [" + string.Join(", ", m.GameVersions) + "] 不含本机游戏版本 " + gameVersion);

        // ---- depends / conflicts（§6.6 §6.7 §7）----
        var ownGuids = new HashSet<string>(m.Plugins.Select(p => p.Guid).Where(g => g.Length > 0), StringComparer.Ordinal);
        var hostGuids = new HashSet<string>(ContentFormats.All.Values.Where(x => x.HostGuid is not null).Select(x => x.HostGuid!), StringComparer.Ordinal);
        var depGuids = new Dictionary<string, int>(StringComparer.Ordinal);
        var deps = Arr(root, "depends");
        if (deps is not null)
        {
            int i = 0;
            foreach (var item in deps.Value.EnumerateArray())
            {
                var guid = ManifestLoader.Str(item, "guid");
                if (guid is not null)
                {
                    depGuids.TryAdd(guid, i);
                    if (ownGuids.Contains(guid)) E("E_DEP_CYCLE", "depends/" + i, "depends 指向本包自己的插件 " + guid + "：单包自环，启动器会拒绝导入");
                    else if (!hostGuids.Contains(guid)) W("W_DEP_EXTERNAL", "depends/" + i, "depends 指向包外插件 " + guid + "：启用时按 mod 库与副本里的非受管插件检查是否满足，缺失则无法生效");
                }
                var ver = ManifestLoader.Str(item, "version");
                if (ver is not null && VersionRangeSyntax.Check(ver) is string problem)
                    E("E_DEP_VERSION_RANGE_INVALID", "depends/" + i + "/version", "版本范围 \"" + ver + "\"：" + problem);
                i++;
            }
        }
        var cons = Arr(root, "conflicts");
        if (cons is not null)
        {
            int i = 0;
            foreach (var item in cons.Value.EnumerateArray())
            {
                var guid = ManifestLoader.Str(item, "guid");
                if (guid is not null && (ownGuids.Contains(guid) || depGuids.ContainsKey(guid)))
                    W("W_DEP_CONFLICT_SELF", "conflicts/" + i, "conflicts 里的 " + guid + " 同时出现在本包的 " + (ownGuids.Contains(guid) ? "plugins" : "depends") + " 里，自相矛盾");
                i++;
            }
        }
        return f;
    }

    private static JsonElement? Arr(JsonElement root, string key)
        => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? v : null;
    private static string? S(JsonElement v) => v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>语言码规范形式（packutil.canonical_lang）：语言小写、脚本首字母大写、地区大写；不是语言码形状就原样返回。</summary>
    public static string CanonicalLang(string code)
    {
        var mt = LangRe.Match(code);
        if (!mt.Success) return code;
        var s = mt.Groups[1].Value.ToLowerInvariant();
        if (mt.Groups[2].Success) s += "-" + char.ToUpperInvariant(mt.Groups[2].Value[0]) + mt.Groups[2].Value.Substring(1).ToLowerInvariant();
        if (mt.Groups[3].Success) s += "-" + mt.Groups[3].Value.ToUpperInvariant();
        return s;
    }
}
