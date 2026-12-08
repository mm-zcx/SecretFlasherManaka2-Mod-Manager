using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Sfm2.Launcher.Core;

public sealed class PackageInspection
{
    public List<string> Errors { get; } = new();
    public List<string> Warnings { get; } = new();
    public List<string> Notes { get; } = new();
    /// <summary>包内全部 BepInPlugin（按 DLL）。</summary>
    public List<PluginMetadata> FoundPlugins { get; } = new();
    /// <summary>内容事实（落点、stageType、sceneName）。</summary>
    public List<ContentFact> Facts { get; } = new();
    public List<string> UndeployedFormats { get; } = new();
    public bool Ok => Errors.Count == 0;
}

/// <summary>装前静态校验（mod-json-v1 §6 的文件系统部分 + §7「以 DLL 为准」）。</summary>
public static class PackageInspector
{
    public static PackageInspection Inspect(string packageDir, ModManifest m)
    {
        var r = new PackageInspection();
        packageDir = PathUtil.Normalize(packageDir);

        // ---- plugins ----
        var declared = new Dictionary<string, List<string>>(StringComparer.Ordinal); // guid -> dll paths
        var scanned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in m.Plugins)
        {
            var full = Path.Combine(packageDir, ContentFormats.ToWindows(p.Path));
            List<string> dlls;
            if (Directory.Exists(full))
                dlls = Directory.EnumerateFiles(full, "*.dll", SearchOption.AllDirectories).ToList();
            else if (File.Exists(full))
                dlls = full.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? new List<string> { full } : new List<string>();
            else
            {
                r.Errors.Add("plugins[].path 指不到 dll 或目录: " + p.Path);
                continue;
            }
            if (dlls.Count == 0) { r.Errors.Add("plugins[].path 下没有 DLL: " + p.Path); continue; }
            foreach (var d in dlls) scanned.Add(d);
            foreach (var d in dlls) ReadDll(d, r);
            var mine = r.FoundPlugins.Where(x => dlls.Contains(x.DllPath, StringComparer.OrdinalIgnoreCase) && x.Guid == p.Guid).ToList();
            if (mine.Count == 0) r.Errors.Add("plugins[] 声明的 GUID 在 " + p.Path + " 的 DLL 里找不到: " + p.Guid);
            foreach (var x in mine)
            {
                if (!SemanticVersion.TryParse(x.Version, out var dllVer) || !SemanticVersion.TryParse(p.Version, out var manVer) || !dllVer.Equals(manVer))
                    r.Errors.Add("plugins[].version 与 DLL 不符（以 DLL 为准）: " + p.Guid + " 清单 " + p.Version + " / DLL " + x.Version + "（" + PathUtil.Rel(packageDir, x.DllPath) + "）");
                declared.TryGetValue(p.Guid, out var l); declared[p.Guid] = l ?? new List<string>();
                declared[p.Guid].Add(PathUtil.Rel(packageDir, x.DllPath));
            }
        }
        // plugins/ 下未声明的插件 DLL
        var pluginsRoot = Path.Combine(packageDir, "plugins");
        if (Directory.Exists(pluginsRoot))
        {
            foreach (var d in Directory.EnumerateFiles(pluginsRoot, "*.dll", SearchOption.AllDirectories))
            {
                if (!scanned.Contains(d))
                {
                    var metas = ReadDll(d, r);
                    if (metas.Count > 0) r.Errors.Add("plugins/ 下的插件 DLL 未在 plugins[] 声明: " + PathUtil.Rel(packageDir, d) + "（GUID " + string.Join(",", metas.Select(x => x.Guid)) + "）");
                }
            }
        }
        var byGuid = new Dictionary<string, List<PluginMetadata>>(StringComparer.Ordinal);
        foreach (var x in r.FoundPlugins) { byGuid.TryGetValue(x.Guid, out var l); byGuid[x.Guid] = l ?? new(); byGuid[x.Guid].Add(x); }
        foreach (var kv in byGuid)
        {
            if (kv.Value.Count > 1)
                r.Errors.Add("同一插件 GUID 出现在多个类型/DLL 里: " + kv.Key + "（" + string.Join(", ", kv.Value.Select(x => PathUtil.Rel(packageDir, x.DllPath) + "!" + x.TypeFullName)) + "）");
            if (!m.PluginGuids.Contains(kv.Key))
                r.Errors.Add("DLL 里的插件未在 plugins[] 声明: " + kv.Key + "（" + PathUtil.Rel(packageDir, kv.Value[0].DllPath) + "）");
        }

        // ---- 以 DLL 为准：depends 须覆盖全部硬依赖 ----
        var own = new HashSet<string>(m.PluginGuids, StringComparer.Ordinal);
        foreach (var x in r.FoundPlugins)
        {
            foreach (var d in x.Dependencies)
            {
                if (own.Contains(d.Guid)) continue;
                var dep = m.Depends.FirstOrDefault(e => e.Guid == d.Guid);
                if (d.IsSoft)
                {
                    r.Notes.Add("软依赖（不强制）: " + d.Guid + (d.MinimumVersion is null ? "" : " >= " + d.MinimumVersion) + "（" + PathUtil.Rel(packageDir, x.DllPath) + "）");
                    continue;
                }
                if (dep is null)
                {
                    r.Errors.Add("DLL 硬依赖未在 depends 声明: " + d.Guid + (d.MinimumVersion is null ? "" : " >= " + d.MinimumVersion) + "（" + PathUtil.Rel(packageDir, x.DllPath) + "）");
                    continue;
                }
                if (d.MinimumVersion is not null && SemanticVersion.TryParse(d.MinimumVersion, out var minVer) && dep.Range is not null && !dep.Range.IsAny && !dep.Range.IsSatisfiedBy(minVer))
                    r.Errors.Add("depends[" + d.Guid + "].version「" + dep.Range + "」不包含 DLL 要求的最低版本 " + d.MinimumVersion + "（" + PathUtil.Rel(packageDir, x.DllPath) + "）");
            }
        }

        // ---- content ----
        foreach (var c in m.Content)
        {
            var full = Path.Combine(packageDir, ContentFormats.ToWindows(c.Path));
            if (!ContentFormats.TryGet(c.Format, out var fmt)) { r.Errors.Add("未知内容格式: " + c.Format); continue; }
            if (c.Format == "more-actions")
            {
                if (!Directory.Exists(full)) { r.Errors.Add("content[].path 不存在: " + c.Path); continue; }
                if (!File.Exists(Path.Combine(full, "action.json"))) r.Warnings.Add("more-actions 目录缺 action.json: " + c.Path);
                r.Facts.Add(new ContentFact { Format = c.Format, Name = c.Name, SourcePath = c.Path, Landing = "plugins/" + c.Path.Substring("plugins/".Length) });
                continue;
            }
            if (fmt.Granularity == "file-symlink")
            {
                if (!File.Exists(full)) { r.Errors.Add("content[].path 不存在（应为文件）: " + c.Path); continue; }
                if (!full.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) r.Errors.Add("custom-missions-v1 的内容必须是 .json 文件: " + c.Path);
                try { using var doc = JsonDocument.Parse(File.ReadAllText(full), new JsonDocumentOptions { MaxDepth = 64 }); }
                catch (JsonException ex) { r.Errors.Add("content[].path 不是合法 JSON: " + c.Path + "（" + ex.Message + "）"); }
                r.Facts.Add(new ContentFact { Format = c.Format, Name = c.Name, SourcePath = c.Path, Landing = ContentFormats.RelativeLanding(fmt, c.Name) });
            }
            else
            {
                if (!Directory.Exists(full)) { r.Errors.Add("content[].path 不存在（应为目录）: " + c.Path); continue; }
                if (c.Format == "sfmpoc-map")
                {
                    var mj = Path.Combine(full, "map.json");
                    if (!File.Exists(mj)) { r.Errors.Add("sfmpoc-map 缺 map.json: " + c.Path); }
                    else
                    {
                        var f = ReadJsonFields(mj, "id", "stageType", "sceneName", r, c.Path);
                        if (f.TryGetValue("id", out var id) && id != c.Name) r.Errors.Add("sfmpoc-map 的 name「" + c.Name + "」必须等于 map.json 的 id「" + id + "」");
                        r.Facts.Add(new ContentFact { Format = c.Format, Name = c.Name, SourcePath = c.Path, StageType = f.GetValueOrDefault("stageType"), SceneName = f.GetValueOrDefault("sceneName"), Landing = ContentFormats.RelativeLanding(fmt, c.Name) });
                    }
                }
                else if (c.Format == "customstage")
                {
                    var sj = Path.Combine(full, "stage.json");
                    if (!File.Exists(sj)) r.Errors.Add("customstage 缺 stage.json: " + c.Path);
                    else
                    {
                        var f = ReadJsonFields(sj, "id", "templateStage", r, c.Path);
                        if (f.TryGetValue("id", out var id) && int.TryParse(id, out var n) && n < 16) r.Errors.Add("customstage 关卡 id 必须 ≥ 16: " + id);
                        r.Facts.Add(new ContentFact { Format = c.Format, Name = c.Name, SourcePath = c.Path, StageType = f.GetValueOrDefault("id"), SceneName = f.GetValueOrDefault("templateStage"), Landing = ContentFormats.RelativeLanding(fmt, c.Name) });
                    }
                }
                else
                    r.Facts.Add(new ContentFact { Format = c.Format, Name = c.Name, SourcePath = c.Path, Landing = ContentFormats.RelativeLanding(fmt, c.Name, c.Path) });
            }
            if (!fmt.Deployable)
            {
                r.Warnings.Add("内容格式「" + c.Format + "」闸门未通过，本版只导入不部署: " + c.Path + "（" + fmt.GateNote + "）");
                if (!r.UndeployedFormats.Contains(c.Format)) r.UndeployedFormats.Add(c.Format);
            }
        }
        if (m.Plugins.Count > 0 && !Directory.Exists(pluginsRoot))
            r.Warnings.Add("声明了 plugins 但包内没有 plugins/ 目录");
        return r;
    }

    private static List<PluginMetadata> ReadDll(string dll, PackageInspection r)
    {
        var before = r.FoundPlugins.Count;
        if (!SrmMetadataReader.TryRead(dll, out var metas, out var err))
        {
            if (err is not null) r.Warnings.Add("DLL 读不出 .NET 元数据（按原生/非托管 DLL 处理，不参与依赖判断）: " + Path.GetFileName(dll) + " — " + err);
            return new();
        }
        foreach (var p in metas) r.FoundPlugins.Add(p);
        if (metas.Count == 0) r.Notes.Add("DLL 里没有 BepInPlugin（依赖库或资源程序集）: " + Path.GetFileName(dll));
        return r.FoundPlugins.Skip(before).ToList();
    }

    private static Dictionary<string, string> ReadJsonFields(string path, params string[] fields)
    {
        var d = new Dictionary<string, string>();
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 128, AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return d;
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (Array.IndexOf(fields, p.Name) < 0) continue;
                d[p.Name] = p.Value.ValueKind switch
                {
                    JsonValueKind.String => p.Value.GetString() ?? "",
                    JsonValueKind.Number => p.Value.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => p.Value.ValueKind.ToString(),
                };
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            d["__error"] = ex.Message;
        }
        return d;
    }

    private static Dictionary<string, string> ReadJsonFields(string path, string a, string b, string c, PackageInspection r, string rel)
    {
        var d = ReadJsonFields(path, a, b, c);
        if (d.TryGetValue("__error", out var e)) r.Errors.Add("JSON 无法解析: " + rel + "/map.json — " + e);
        return d;
    }

    private static Dictionary<string, string> ReadJsonFields(string path, string a, string b, PackageInspection r, string rel)
    {
        var d = ReadJsonFields(path, a, b);
        if (d.TryGetValue("__error", out var e)) r.Errors.Add("JSON 无法解析: " + rel + "/stage.json — " + e);
        return d;
    }
}
