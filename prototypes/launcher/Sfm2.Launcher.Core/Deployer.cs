using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Sfm2.Launcher.Core;

public sealed record CommandRun(int ExitCode, string Output);

/// <summary>特权探测结果：实际试建一个文件符号链接得出的结论。</summary>
public sealed record PrivilegeProbe(bool CanCreateFileSymlink, bool IsElevated, string Detail)
{
    public string Hint => CanCreateFileSymlink
        ? "文件符号链接可用" + (IsElevated ? "（当前进程已提权）" : "（开发者模式或组策略已允许）")
        : "需要管理员权限或开启 Windows 开发者模式；启动器不会改用复制。mklink 原话：" + Detail;
}

public sealed record DeployItem(string LandingRel, string LandingFull, string TargetFull, string Kind);

public sealed class Outcome
{
    public bool Ok = true;
    public string? Error;
    public List<string> Lines { get; } = new();
    public List<LedgerEntry> Created { get; } = new();
    public List<LedgerEntry> Removed { get; } = new();
    public List<string> Warnings { get; } = new();
    public CheckResult? Check;
    public bool Blocked;
    /// <summary>工具自损（退出码 2、RESULT: TOOL_FAIL）：命令已经打印的行照常算数，入口再打印这一条；null = 没有工具自损。</summary>
    public LauncherException? ToolFailure;
}

/// <summary>部署器：目录联接、文件符号链接、特权检测、落点被占则拒绝、台账登记、撤下。</summary>
public static class Deployer
{
    public const string PrivilegeHint = "需要管理员权限或开启 Windows 开发者模式；启动器不会改用复制。";

    static Deployer() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static bool IsElevated()
    {
        try
        {
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    public static string Q(string s) => "\"" + s.TrimEnd('\\') + "\"";

    public static CommandRun RunCmd(string commandLine)
    {
        var psi = new ProcessStartInfo("cmd.exe", "/d /c " + commandLine)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            StandardOutputEncoding = Encoding.GetEncoding(936), StandardErrorEncoding = Encoding.GetEncoding(936),
        };
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEnd();
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        return new CommandRun(p.ExitCode, (stdout + stderr).Trim());
    }

    public static bool TryCreateJunction(string link, string target, out string? error) => Mklink("/J", link, target, out error);
    public static bool TryCreateFileSymlink(string link, string target, out string? error) => Mklink("", link, target, out error);

    private static bool Mklink(string flag, string link, string target, out string? error)
    {
        error = null;
        if (PathUtil.IsReparsePoint(link) || File.Exists(link) || Directory.Exists(link)) { error = "落点已存在：" + link; return false; }
        if (!File.Exists(target) && !Directory.Exists(target)) { error = "目标不存在：" + target; return false; }
        var run = RunCmd("mklink " + (flag.Length > 0 ? flag + " " : "") + Q(link) + " " + Q(target));
        if (run.ExitCode != 0) { error = run.Output; return false; }
        FileSystemInfo info = flag == "/J" ? new DirectoryInfo(link) : new FileInfo(link);
        if (!info.Exists || !PathUtil.IsReparsePoint(info))
        {
            error = "mklink 返回 0 但落点不是重解析点：" + link;
            return false;
        }
        return true;
    }

    /// <summary>在 home 下实际试建一个临时文件符号链接（随即删除）。</summary>
    public static PrivilegeProbe ProbeFileSymlink(string homeDir)
    {
        var elevated = IsElevated();
        var dir = Path.Combine(homeDir, ".probe");
        try
        {
            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, "target.txt");
            File.WriteAllText(target, "probe");
            var link = Path.Combine(dir, "link.txt");
            var ok = Mklink("", link, target, out var error);
            try { if (File.Exists(link)) File.Delete(link); } catch { }
            return new PrivilegeProbe(ok, elevated, ok ? "" : (error ?? "未知错误").Replace("\r", " ").Replace("\n", " "));
        }
        finally { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { } }
    }

    public static string Full(LauncherHome h, string landingRel) => PathUtil.Normalize(Path.Combine(h.GameRoot, ContentFormats.ToWindows(landingRel)));

    private static IEnumerable<(string LandingRel, string SourceRel, string Kind)> PlannedSpecs(ModState s)
    {
        // 定案 L26：只有 plugins[] 非空时才建 BepInEx/plugins/<id> 联接；独立动作包（plugins[] 为空 + more-actions）不建 plugins/ 联接。
        if (s.Plugins.Count > 0)
            yield return ("BepInEx/plugins/" + s.Id, "plugins", "junction");
        foreach (var c in s.Content)
        {
            if (!ContentFormats.TryGet(c.Format, out var fmt) || !fmt.Deployable || fmt.Granularity == "none") continue;
            if (s.UndeployedFormats.Contains(c.Format) || string.IsNullOrEmpty(c.Landing) || string.IsNullOrEmpty(c.SourcePath)) continue;
            yield return (c.Landing, ContentFormats.ToWindows(c.SourcePath), fmt.Granularity == "file-symlink" ? "symlink" : "junction");
        }
    }

    /// <summary>该 mod 实际会部署到游戏目录的相对落点（供 DependencyChecker 判重与占坑检查共用）。</summary>
    public static IEnumerable<string> PlannedLandings(ModState s) => PlannedSpecs(s).Select(x => x.LandingRel);

    /// <summary>按对照表算出这个 mod 的全部链接：plugins[] 非空 → 一条目录联接；可部署内容按粒度。</summary>
    public static List<DeployItem> Plan(LauncherHome h, ModState s)
    {
        var pkg = h.PackageDir(s.Id, s.Version);
        return PlannedSpecs(s)
            .Select(x => new DeployItem(x.LandingRel, Full(h, x.LandingRel), Path.Combine(pkg, x.SourceRel), x.Kind))
            .ToList();
    }

    public static Outcome Deploy(LauncherHome h, ModState s, Ledger ledger)
    {
        var o = new Outcome();
        var plan = Plan(h, s);
        foreach (var item in plan)
        {
            var existing = ledger.Entries.FirstOrDefault(e => string.Equals(PathUtil.Normalize(e.Path), item.LandingFull, StringComparison.OrdinalIgnoreCase));
            if (existing is not null && !PathUtil.IsReparsePoint(item.LandingFull)) ledger.Entries.Remove(existing); // 上次被手动删掉的链接：丢掉旧台账再重建
            if (File.Exists(item.LandingFull) || Directory.Exists(item.LandingFull))
            {
                if (existing is not null && existing.ModId == s.Id && PathUtil.IsReparsePoint(item.LandingFull)) { o.Lines.Add("[信息] LINK_EXISTS " + item.Kind + " " + item.LandingRel + " -> " + item.TargetFull); continue; }
                o.Error = "落点被占：" + item.LandingRel + " 已存在非启动器创建的内容，拒绝覆盖"; o.Ok = false; Rollback(h, ledger, o); return o;
            }
            if (!File.Exists(item.TargetFull) && !Directory.Exists(item.TargetFull)) { o.Error = "目标不存在：" + item.TargetFull; o.Ok = false; Rollback(h, ledger, o); return o; }
            // 上级目录不存在由启动器创建并登记
            var missing = new List<string>();
            for (var d = Path.GetDirectoryName(item.LandingFull)!; !Directory.Exists(d) && !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d))
                if (string.Equals(PathUtil.Normalize(d), PathUtil.Normalize(h.GameRoot), StringComparison.OrdinalIgnoreCase)) break; else missing.Add(d);
            foreach (var d in missing.Reverse<string>())
            {
                Directory.CreateDirectory(d);
                var de = new LedgerEntry { Type = "directory", Path = PathUtil.Normalize(d), ModId = s.Id, CreatedAt = DateTime.Now.ToString("o") };
                ledger.Entries.Add(de); o.Created.Add(de);
                o.Lines.Add("[OK] DIR_CREATED " + PathUtil.Rel(h.GameRoot, d));
            }
            var ok = item.Kind == "junction" ? TryCreateJunction(item.LandingFull, item.TargetFull, out var err) : TryCreateFileSymlink(item.LandingFull, item.TargetFull, out err);
            if (!ok)
            {
                o.Error = (item.Kind == "symlink" ? "LINK_FAILED 建文件符号链接失败：" + PrivilegeHint + " mklink 原话：" : "LINK_FAILED 建目录联接失败：") + err;
                o.Ok = false; Rollback(h, ledger, o); return o;
            }
            var le = new LedgerEntry { Type = item.Kind, Path = item.LandingFull, Target = PathUtil.Normalize(item.TargetFull), ModId = s.Id, CreatedAt = DateTime.Now.ToString("o") };
            ledger.Entries.Add(le); o.Created.Add(le);
            var lt = item.Kind == "junction" ? new DirectoryInfo(item.LandingFull).LinkTarget : new FileInfo(item.LandingFull).LinkTarget;
            o.Lines.Add("[OK] LINK_CREATED type=" + item.Kind + " path=" + item.LandingRel + " target=" + item.TargetFull + " linkTarget=" + lt);
        }
        return o;
    }

    private static void Rollback(LauncherHome h, Ledger ledger, Outcome o)
    {
        foreach (var e in o.Created.Where(e => e.Type != "directory").Reverse<LedgerEntry>()) TryRemoveLink(h, ledger, e, o, silent: true);
        foreach (var e in o.Created.Where(e => e.Type == "directory").Reverse<LedgerEntry>())
        {
            if (Directory.Exists(e.Path) && !PathUtil.IsReparsePoint(e.Path) && !Directory.EnumerateFileSystemEntries(e.Path).Any()) Directory.Delete(e.Path);
            ledger.Entries.Remove(e);
        }
        o.Lines.Add("[信息] ROLLBACK 已撤回本次创建的 " + o.Created.Count + " 条台账项，启用集合保持不变");
    }

    /// <summary>只删链接本身，绝不碰目标；删前记录目标，删后核对目标完好。</summary>
    private static bool TryRemoveLink(LauncherHome h, Ledger ledger, LedgerEntry e, Outcome o, bool silent)
    {
        var path = PathUtil.Normalize(e.Path);
        if (!PathUtil.IsReparsePoint(path))
        {
            if (File.Exists(path) || Directory.Exists(path))
            {
                o.Warnings.Add("台账里的链接位置现在不是链接（已被真实内容替换），启动器不删：" + PathUtil.Rel(h.GameRoot, path));
            }
            ledger.Entries.Remove(e);
            return true;
        }
        var info = Directory.Exists(path) ? (FileSystemInfo)new DirectoryInfo(path) : new FileInfo(path);
        var target = info.LinkTarget ?? e.Target;
        if (Directory.Exists(path)) Directory.Delete(path); else File.Delete(path);
        bool gone = !File.Exists(path) && !Directory.Exists(path);
        bool intact = target is null || File.Exists(target) || Directory.Exists(target);
        o.Removed.Add(e);
        ledger.Entries.Remove(e);
        if (!silent) o.Lines.Add((gone && intact ? "[OK]" : "[警告]") + " LINK_REMOVED type=" + e.Type + " path=" + PathUtil.Rel(h.GameRoot, path) + " targetIntact=" + intact);
        return gone && intact;
    }

    public static Outcome Undeploy(LauncherHome h, string modId, Ledger ledger)
    {
        var o = new Outcome();
        foreach (var e in ledger.Entries.Where(e => e.ModId == modId && e.Type != "directory").ToList()) TryRemoveLink(h, ledger, e, o, silent: false);
        foreach (var e in ledger.Entries.Where(e => e.ModId == modId && e.Type == "directory").OrderByDescending(e => e.Path.Length).ToList())
        {
            if (Directory.Exists(e.Path) && !PathUtil.IsReparsePoint(e.Path))
            {
                if (!Directory.EnumerateFileSystemEntries(e.Path).Any()) { Directory.Delete(e.Path); o.Lines.Add("[OK] DIR_REMOVED " + PathUtil.Rel(h.GameRoot, e.Path)); }
                else o.Lines.Add("[信息] DIR_KEPT " + PathUtil.Rel(h.GameRoot, e.Path) + "（非空，别的 mod 或用户还在用）");
            }
            ledger.Entries.Remove(e); o.Removed.Add(e);
        }
        return o;
    }
}
