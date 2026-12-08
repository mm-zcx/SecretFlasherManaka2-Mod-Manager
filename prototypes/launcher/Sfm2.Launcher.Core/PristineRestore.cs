using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Sfm2.Launcher.Core;

public sealed class ExtraItem
{
    public string Rel = "";
    public string Kind = "";       // file | directory | link
    public int FileCount;
    public int LinkCount;      // 折叠在该条目下的链接（目录联接 / 文件符号链接）；删除时只摘链接，不穿入目标
    public long Bytes;
    public override string ToString() => Rel + "（" + Kind + (FileCount > 0 ? "，" + FileCount + " 个文件" : "") + (LinkCount > 0 ? "，" + LinkCount + " 个链接（只摘链接，不动目标）" : "") + "）";
}

public sealed class RestorePlan
{
    public List<string> BaselineFiles = new();
    public List<string> GameFiles = new();
    public List<ExtraItem> Extras = new();
    public List<string> Missing = new();
}

public sealed class VerifyResult
{
    public List<string> Extras = new();
    public List<string> Missing = new();
    public List<string> HashMismatch = new();
    public int Hashed;
    public bool Ok => Extras.Count == 0 && Missing.Count == 0 && HashMismatch.Count == 0;
}

/// <summary>还原纯原版：对照基线清单列出多出来的条目，逐项确认后删除；不拷贝、不覆盖、不穿入重解析点。</summary>
public static class PristineRestore
{
    /// <summary>枚举 root 下全部文件（相对路径，正斜杠）；遇到重解析点不穿入，单独作为条目报告。</summary>
    public static void Enumerate(string root, List<string> files, List<string>? links)
    {
        var rootFull = PathUtil.Normalize(root);
        Walk(rootFull, rootFull, files, links);
    }

    private static void Walk(string root, string dir, List<string> files, List<string>? links)
    {
        IEnumerable<string> entries;
        try { entries = Directory.EnumerateFileSystemEntries(dir); }
        catch (UnauthorizedAccessException) { return; }
        foreach (var e in entries)
        {
            if (PathUtil.IsReparsePoint(e)) { links?.Add(PathUtil.Rel(root, e)); continue; }
            if (Directory.Exists(e)) Walk(root, e, files, links);
            else files.Add(PathUtil.Rel(root, e));
        }
    }

    public static RestorePlan Plan(string gameRoot, string baselineDir)
    {
        var p = new RestorePlan();
        Enumerate(baselineDir, p.BaselineFiles, null);
        var links = new List<string>();
        Enumerate(gameRoot, p.GameFiles, links);
        var baselineSet = new HashSet<string>(p.BaselineFiles, StringComparer.OrdinalIgnoreCase);
        var baselineDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "" };
        foreach (var f in p.BaselineFiles)
        {
            var parts = f.Split('/');
            for (var i = 1; i < parts.Length; i++) baselineDirs.Add(string.Join('/', parts.Take(i)));
        }
        p.Missing = p.BaselineFiles.Where(f => !p.GameFiles.Contains(f, StringComparer.OrdinalIgnoreCase)).ToList();

        var extraEntries = p.GameFiles.Where(f => !baselineSet.Contains(f)).Select(f => new { Rel = f, Kind = "file" })
            .Concat(links.Select(l => new { Rel = l, Kind = "link" })).ToList();
        var tops = new Dictionary<string, ExtraItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in extraEntries)
        {
            var parts = e.Rel.Split('/');
            int i = parts.Length - 1;
            while (i > 0 && !baselineDirs.Contains(string.Join('/', parts.Take(i)))) i--;
            var top = string.Join('/', parts.Take(i + 1));
            if (!tops.TryGetValue(top, out var item)) tops[top] = item = new ExtraItem { Rel = top, Kind = parts.Length == i + 1 ? e.Kind : "directory" };
            if (e.Kind == "link") item.LinkCount++; else item.FileCount++;
            if (e.Kind == "link" && parts.Length == i + 1) item.Kind = "link";
        }
        foreach (var it in tops.Values)
        {
            var full = Path.Combine(gameRoot, ContentFormats.ToWindows(it.Rel));
            try { it.Bytes = it.Kind == "file" ? new FileInfo(full).Length : DirSize(full); } catch { }
        }
        p.Extras = tops.Values.OrderBy(x => x.Rel, StringComparer.OrdinalIgnoreCase).ToList();
        return p;
    }

    private static long DirSize(string dir)
    {
        long n = 0;
        var files = new List<string>(); var links = new List<string>();
        Walk(dir, dir, files, links);
        foreach (var f in files) { try { n += new FileInfo(Path.Combine(dir, ContentFormats.ToWindows(f))).Length; } catch { } }
        return n;
    }

    /// <summary>逐项确认后删除。confirm 返回 true 才删；--yes 时传 null。</summary>
    public static Outcome Apply(string gameRoot, RestorePlan plan, Func<ExtraItem, bool>? confirm, Func<ExtraItem, bool>? skip)
    {
        var o = new Outcome();
        var root = PathUtil.Normalize(gameRoot);
        var baselineSet = new HashSet<string>(plan.BaselineFiles, StringComparer.OrdinalIgnoreCase);
        foreach (var item in plan.Extras)
        {
            if (skip?.Invoke(item) == true) { o.Lines.Add("[信息] SKIPPED " + item.Rel); continue; }
            if (confirm is not null && !confirm(item)) { o.Lines.Add("[信息] SKIPPED " + item.Rel); continue; }
            var full = PathUtil.Normalize(Path.Combine(root, ContentFormats.ToWindows(item.Rel)));
            if (!PathUtil.IsUnder(full, root) || string.Equals(full, root, StringComparison.OrdinalIgnoreCase) || baselineSet.Contains(item.Rel))
            { o.Warnings.Add("拒绝删除（不在副本内或属于基线）：" + item.Rel); continue; }
            int n = 0;
            DeleteNoFollow(root, full, baselineSet, ref n, o);
            o.Lines.Add("[OK] REMOVED " + item.Rel + " files=" + n);
        }
        return o;
    }

    private static void DeleteNoFollow(string root, string full, HashSet<string> baselineSet, ref int n, Outcome o)
    {
        if (PathUtil.IsReparsePoint(full)) { if (Directory.Exists(full)) Directory.Delete(full); else File.Delete(full); n++; return; }
        if (Directory.Exists(full))
        {
            foreach (var e in Directory.EnumerateFileSystemEntries(full)) DeleteNoFollow(root, e, baselineSet, ref n, o);
            try { Directory.Delete(full); } catch (Exception ex) { o.Warnings.Add("删目录失败 " + full + "：" + ex.Message); }
            return;
        }
        if (baselineSet.Contains(PathUtil.Rel(root, full))) { o.Warnings.Add("拒绝删除基线文件 " + full); return; }
        if (File.Exists(full)) { File.Delete(full); n++; }
    }

    public static string Sha256(string path)
    {
        using var s = File.OpenRead(path);
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(s)).ToLowerInvariant();
    }

    /// <summary>还原后核对：清单一致（必需）+ 每个基线文件哈希一致（--verify-hashes）。</summary>
    public static VerifyResult Verify(string gameRoot, string baselineDir, bool hash)
    {
        var v = new VerifyResult();
        var p = Plan(gameRoot, baselineDir);
        v.Extras = p.Extras.Select(x => x.Rel).ToList();
        v.Missing = p.Missing;
        if (hash)
        {
            foreach (var f in p.BaselineFiles)
            {
                var g = Path.Combine(gameRoot, ContentFormats.ToWindows(f));
                if (!File.Exists(g)) continue;
                var a = Sha256(Path.Combine(baselineDir, ContentFormats.ToWindows(f)));
                var b = Sha256(g);
                v.Hashed++;
                if (a != b) v.HashMismatch.Add(f);
            }
        }
        return v;
    }
}
