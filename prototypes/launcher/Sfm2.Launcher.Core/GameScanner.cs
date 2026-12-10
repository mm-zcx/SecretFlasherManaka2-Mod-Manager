using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sfm2.Launcher.Core;

public enum UnmanagedKind { PluginDll, PlainDll, ContentFile, ContentDir, ForeignLink }

/// <summary>副本里原本就有、启动器不接管的内容（M6：只读、只警告、绝不删）。</summary>
public sealed class UnmanagedItem
{
    public UnmanagedKind Kind;
    public string Path = "";
    public string Rel = "";
    public string? Guid, Name, Version;
    public List<PluginDependency> Deps = new();
    public string? LinkTarget;
    public string? StageType, SceneName;
    public string? Error;
    public string Display => Guid ?? System.IO.Path.GetFileName(Path);
}

/// <summary>扫描副本三个根下的非受管内容；跳过台账里登记的自建链接，不穿入自建链接。</summary>
public static class GameScanner
{
    public static List<UnmanagedItem> Scan(string gameRoot, Ledger ledger, IReadOnlyCollection<ModState> states)
    {
        var ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in ledger.Entries) ours.Add(PathUtil.Normalize(e.Path));
        foreach (var s in states)
            if (s.IsEnabled && s.Plugins.Count > 0) ours.Add(PathUtil.Normalize(Path.Combine(gameRoot, "BepInEx", "plugins", s.Id)));

        var items = new List<UnmanagedItem>();
        var visitedTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pluginsRoot = Path.Combine(gameRoot, "BepInEx", "plugins");
        if (Directory.Exists(pluginsRoot)) Walk(pluginsRoot, pluginsRoot, items, ours, visitedTargets);

        foreach (var rootName in new[] { "CustomMissions", "CustomMissions2" })
        {
            var root = Path.Combine(gameRoot, rootName);
            if (!Directory.Exists(root)) continue;
            foreach (var f in Directory.EnumerateFiles(root))
            {
                if (ours.Contains(PathUtil.Normalize(f))) continue;
                items.Add(new UnmanagedItem { Kind = UnmanagedKind.ContentFile, Path = f, Rel = rootName + "/" + Path.GetFileName(f) });
            }
            foreach (var d in Directory.EnumerateDirectories(root))
            {
                var di = new DirectoryInfo(d);
                if (ours.Contains(PathUtil.Normalize(d))) continue;
                var it = new UnmanagedItem { Kind = UnmanagedKind.ContentDir, Path = d, Rel = rootName + "/" + di.Name };
                if (PathUtil.IsReparsePoint(di)) { it.LinkTarget = SafeTarget(di); }
                items.Add(it);
            }
        }
        return items;
    }

    private static void Walk(string dir, string pluginsRoot, List<UnmanagedItem> items, HashSet<string> ours, HashSet<string> visited)
    {
        var di = new DirectoryInfo(dir);
        if (PathUtil.IsReparsePoint(di))
        {
            var target = SafeTarget(di);
            items.Add(new UnmanagedItem { Kind = UnmanagedKind.ForeignLink, Path = dir, Rel = PathUtil.Rel(Parent(pluginsRoot), dir), LinkTarget = target });
            if (target is null) return;
            var tn = PathUtil.Normalize(target);
            if (!visited.Add(tn)) return;      // 环或重复
        }
        IEnumerable<FileSystemInfo> entries;
        try { entries = di.EnumerateFileSystemInfos(); }
        catch (UnauthorizedAccessException) { return; }
        foreach (var e in entries)
        {
            var full = PathUtil.Normalize(e.FullName);
            if (ours.Contains(full)) continue;
            if (e is DirectoryInfo d)
            {
                if (PathUtil.IsReparsePoint(d))
                {
                    var target = SafeTarget(d);
                    items.Add(new UnmanagedItem { Kind = UnmanagedKind.ForeignLink, Path = d.FullName, Rel = PathUtil.Rel(Parent(pluginsRoot), d.FullName), LinkTarget = target });
                    var tn = target is null ? null : PathUtil.Normalize(target);
                    if (tn is null || !visited.Add(tn)) continue;
                    if (IsUnderMapsRoot(d.FullName, pluginsRoot)) AddContentDir(d, items, pluginsRoot);
                    Walk(d.FullName, pluginsRoot, items, ours, visited);
                    continue;
                }
                if (IsUnderMapsRoot(d.FullName, pluginsRoot)) AddContentDir(d, items, pluginsRoot);
                Walk(d.FullName, pluginsRoot, items, ours, visited);
            }
            else if (e is FileInfo f)
            {
                if (!f.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
                var item = new UnmanagedItem { Path = f.FullName, Rel = PathUtil.Rel(Parent(pluginsRoot), f.FullName) };
                if (SrmMetadataReader.TryRead(f.FullName, out var metas, out var err))
                {
                    if (metas.Count == 0) item.Kind = UnmanagedKind.PlainDll;
                    else
                    {
                        item.Kind = UnmanagedKind.PluginDll;
                        var first = metas[0];
                        item.Guid = first.Guid; item.Name = first.Name; item.Version = first.Version; item.Deps.AddRange(first.Dependencies);
                        items.Add(item);
                        foreach (var extra in metas.Skip(1))
                            items.Add(new UnmanagedItem { Kind = UnmanagedKind.PluginDll, Path = f.FullName, Rel = item.Rel, Guid = extra.Guid, Name = extra.Name, Version = extra.Version, Deps = new List<PluginDependency>(extra.Dependencies) });
                        continue;
                    }
                }
                else item.Error = err;
                items.Add(item);
            }
        }
    }

    private static string Parent(string p) => Path.GetDirectoryName(p.TrimEnd('\\', '/')) ?? p;

    private static bool IsUnderMapsRoot(string dir, string pluginsRoot)
    {
        var maps = Path.Combine(pluginsRoot, "SfmPoC", "Maps");
        var stages = Path.Combine(pluginsRoot, "SFM_CustomStage", "stages");
        return PathUtil.IsUnder(dir, maps) || PathUtil.IsUnder(dir, stages);
    }

    private static void AddContentDir(DirectoryInfo d, List<UnmanagedItem> items, string pluginsRoot)
    {
        var it = new UnmanagedItem { Kind = UnmanagedKind.ContentDir, Path = d.FullName, Rel = PathUtil.Rel(Parent(pluginsRoot), d.FullName) };
        var mj = Path.Combine(d.FullName, "map.json");
        var sj = Path.Combine(d.FullName, "stage.json");
        var f = File.Exists(mj) ? mj : File.Exists(sj) ? sj : null;
        if (f is not null)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(f), new System.Text.Json.JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = System.Text.Json.JsonCommentHandling.Skip });
                if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object)
                    foreach (var p in doc.RootElement.EnumerateObject())
                    {
                        var v = p.Value.ValueKind == System.Text.Json.JsonValueKind.String ? p.Value.GetString() : p.Value.GetRawText();
                        if (p.Name == "stageType") it.StageType = v;
                        else if (p.Name == "sceneName") it.SceneName = v;
                        else if (p.Name == "id" && f == sj) it.StageType = v;
                    }
            }
            catch (Exception) { }
        }
        items.Add(it);
    }

    private static string? SafeTarget(FileSystemInfo info)
    {
        try { return info.LinkTarget ?? info.ResolveLinkTarget(true)?.FullName; }
        catch (Exception) { return null; }
    }
}
