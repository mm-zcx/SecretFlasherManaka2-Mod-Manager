using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Sfm2.Launcher.Core;

/// <summary>命令编排：导入 / 启用 / 禁用 / 卸载 / 检查 / 撤下全部 / 还原纯原版。每条命令返回 Outcome，由入口负责打印与退出码。</summary>
public sealed class LauncherService
{
    public readonly LauncherHome Home;
    /// <summary>交互确认：收到问题，返回用户输入的原话（y/n/a）；自动化时为 null（视为「否」）。</summary>
    public Func<string, string?>? Confirm;
    /// <summary>mod.json 的 JSON Schema 文件；null = ManifestLoader.ResolveSchemaPath 的默认查找（--schema &gt; 环境变量 &gt; 程序目录）。</summary>
    public string? SchemaPath;
    /// <summary>本机游戏版本（#3 定案 L4）：--game-version 指定 &gt; 环境变量 SFM2_GAME_VERSION &gt; 空。空 = 不比对 gameVersions、不发 W_GAMEVERSIONS_LACKS_LOCAL；不记进 settings.json。</summary>
    public string? GameVersion = Environment.GetEnvironmentVariable(PackTables.GameVersionEnvVar);
    private static bool Yes(string? ans) => string.Equals(ans?.Trim(), "y", StringComparison.OrdinalIgnoreCase) || string.Equals(ans?.Trim(), "yes", StringComparison.OrdinalIgnoreCase);

    public LauncherService(LauncherHome home) { Home = home; }

    private string Game()
    {
        var g = Home.GameRoot;
        if (g is null) throw new LauncherException("E_TOOL_ARGS", "没有指定游戏副本目录：用 --game <目录> 指定，或先运行 doctor --game <目录>");
        if (!Directory.Exists(g)) throw new LauncherException("E_TOOL_ENV", "游戏副本目录不存在：" + g);
        return g;
    }

    private static string Now() => DateTime.Now.ToString("o");

    // ------------------------------------------------------------------ doctor
    public Outcome Doctor()
    {
        var o = new Outcome();
        o.Lines.Add("[信息] LAUNCHER_HOME " + Home.Home);
        o.Lines.Add("[信息] MODS_DIR " + Home.ModsDir);
        o.Lines.Add("[信息] STATE_DIR " + Home.StateDir);
        o.Lines.Add("[信息] RULES " + Home.RulesPath + " mutexPairs=" + Home.Rules.LoaderMutexPairs.Count + " knownPairs=" + Home.Rules.KnownConflictPairs.Count);
        o.Lines.Add("[信息] RUNTIME " + RuntimeInformation.FrameworkDescription + " os=" + RuntimeInformation.OSDescription + " elevated=" + Deployer.IsElevated());
        var probe = Deployer.ProbeFileSymlink(Home.Home);
        o.Lines.Add((probe.CanCreateFileSymlink ? "[OK] " : "[警告] ") + "PRIVILEGE file-symlink=" + (probe.CanCreateFileSymlink ? "yes" : "no") + " " + probe.Hint);
        o.Lines.Add("[信息] GAME_VERSION " + (string.IsNullOrWhiteSpace(GameVersion) ? "未指定（不比对 gameVersions；用 --game-version <版本> 或环境变量 " + PackTables.GameVersionEnvVar + " 指定）" : GameVersion));
        var g = Home.GameRoot;
        if (g is null) { o.Lines.Add("[警告] GAME_ROOT 未指定（--game <目录>）"); return o; }
        o.Lines.Add("[信息] GAME_ROOT " + g + " exists=" + Directory.Exists(g));
        if (!Directory.Exists(g)) { o.ToolFailure = new LauncherException("E_TOOL_ENV", "游戏副本目录不存在：" + g); return o; }
        o.Lines.Add("[信息] BASELINE_DIR " + (Home.BaselineDir ?? "未指定（restore-pristine --baseline 时再给）"));
        foreach (var root in ContentFormats.WritableRoots)
        {
            var full = Path.Combine(g, ContentFormats.ToWindows(root));
            int n = 0; try { n = Directory.Exists(full) ? Directory.EnumerateFileSystemEntries(full).Count() : 0; } catch { }
            o.Lines.Add("[信息] ROOT " + root + " exists=" + Directory.Exists(full) + " entries=" + n);
        }
        var core6 = File.Exists(Path.Combine(g, "BepInEx", "core", "BepInEx.Core.dll"));
        var core5 = File.Exists(Path.Combine(g, "BepInEx", "core", "BepInEx.dll"));
        if (core6) o.Lines.Add("[信息] BEPINEX 6 (BepInEx.Core.dll) detected");
        else if (core5) o.Lines.Add("[警告] BEPINEX 5 变体（BepInEx.dll）：本原型未测，部署落点可能不同");
        else o.Lines.Add("[警告] BEPINEX 未检测到 BepInEx/core：联接建了也不会被加载");
        var all = Home.LoadAllStates();
        var ledger = Home.LoadLedger();
        var un = GameScanner.Scan(g, ledger, all);
        o.Lines.Add("[信息] LIBRARY mods=" + all.Count + " enabled=" + all.Count(s => s.IsEnabled) + " blocked=" + all.Count(s => s.IsBlocked) + " ledgerEntries=" + ledger.Entries.Count);
        o.Lines.Add("[信息] UNMANAGED plugins=" + un.Count(u => u.Kind == UnmanagedKind.PluginDll) + " content=" + un.Count(u => u.Kind == UnmanagedKind.ContentFile || u.Kind == UnmanagedKind.ContentDir) + " foreignLinks=" + un.Count(u => u.Kind == UnmanagedKind.ForeignLink) + " (只读，不删)");
        return o;
    }

    // ------------------------------------------------------------------ import
    public Outcome Import(string packagePath, bool yes)
    {
        var o = new Outcome();
        packagePath = PathUtil.Normalize(packagePath);
        if (!Directory.Exists(packagePath)) { o.Ok = false; o.Error = "包目录不存在：" + packagePath; return o; }
        var schemaPath = ManifestLoader.ResolveSchemaPath(SchemaPath);
        var ml = ManifestLoader.Load(packagePath, schemaPath, GameVersion);
        foreach (var x in ml.Findings) o.Lines.Add(Tag(x) + "MANIFEST " + x);
        if (ml.Manifest is null) { o.Ok = false; o.Error = "mod.json 读不出，拒绝导入：" + ml.ManifestPath; return o; }
        var m = ml.Manifest;
        // 清单层有错也把文件层查完：一次给出全部问题（与 skill 校验器一致）
        var insp = PackageInspector.Inspect(packagePath, m);
        foreach (var x in insp.Findings) o.Lines.Add(Tag(x) + "PACKAGE " + x);
        if (ml.Findings.HasErrors() || !insp.Ok) { o.Ok = false; o.Error = "包校验未通过（清单层 " + ml.Findings.Errors().Count() + " 个错误，文件层 " + insp.Findings.Errors().Count() + " 个错误），拒绝导入：" + m.Id; return o; }

        var game = Game();
        var existing = Home.LoadState(m.Id);
        var dest = Home.PackageDir(m.Id, m.Version);
        if (existing is not null)
        {
            var cmp = SemanticVersion.Parse(m.Version).CompareTo(SemanticVersion.Parse(existing.Version));
            if (cmp == 0)
            {
                if (string.Equals(PathUtil.Normalize(existing.SourcePackage ?? ""), packagePath, StringComparison.OrdinalIgnoreCase) || Directory.Exists(dest))
                { o.Lines.Add("[信息] IMPORT_SKIPPED mod=" + m.Id + " 同版本 " + m.Version + " 已在库中"); return o; }
            }
            else if (cmp < 0) { o.Ok = false; o.Error = "拒绝导入：库里 " + m.Id + " 已是 " + existing.Version + "，高于包的 " + m.Version + "（不支持降级）"; return o; }
            else
            {
                if (Confirm is not null && !yes && !Yes(Confirm("库里 " + m.Id + " 是 " + existing.Version + "，要用 " + m.Version + " 替换？[y/N]")))
                { o.Ok = false; o.Error = "已取消：未替换"; return o; }
                var ledger = Home.LoadLedger();
                if (existing.IsEnabled || existing.IsBlocked)
                {
                    var u = Deployer.Undeploy(Home, existing.Id, ledger); o.Lines.AddRange(u.Lines);
                    Home.SaveLedger(ledger);
                }
                var oldDir = Home.PackageDir(existing.Id, existing.Version);
                if (Directory.Exists(oldDir) && !string.Equals(oldDir, dest, StringComparison.OrdinalIgnoreCase)) Directory.Delete(oldDir, true);
                o.Lines.Add("[信息] REPLACE mod=" + m.Id + " " + existing.Version + " -> " + m.Version);
            }
        }
        if (!string.Equals(PathUtil.Normalize(packagePath), PathUtil.Normalize(dest), StringComparison.OrdinalIgnoreCase) && !Directory.Exists(dest))
        {
            CopyDir(packagePath, dest);
            o.Lines.Add("[OK] IMPORTED mod=" + m.Id + " version=" + m.Version + " files=" + Directory.EnumerateFiles(dest, "*", SearchOption.AllDirectories).Count() + " -> " + dest);
        }
        else o.Lines.Add("[信息] IMPORTED_IN_PLACE mod=" + m.Id + " version=" + m.Version + " -> " + dest);

        var st = new ModState
        {
            Id = m.Id, Version = m.Version, Status = "disabled",
            Name = m.Name.Best(Home.Settings.UiLanguage), PrimaryTag = m.PrimaryTag, SourcePackage = dest, ImportedAt = Now(),
            Depends = m.Depends.Select(d => new DependsEntry { Guid = d.Guid, Version = d.Version }).ToList(),
            Conflicts = m.Conflicts.Select(c => new ConflictsEntry { Guid = c.Guid, Reason = c.Reason }).ToList(),
            Plugins = m.Plugins.Select(p => new PluginEntry { Path = p.Path, Guid = p.Guid, Version = p.Version }).ToList(),
            Content = insp.Facts, UndeployedFormats = insp.UndeployedFormats,
            DllFiles = insp.FoundPlugins.Select(p => Path.GetFileName(p.DllPath).ToLowerInvariant()).Distinct().ToList(),
            Warnings = ml.Findings.Warnings().Concat(insp.Findings.Warnings()).Select(x => x.ToString()).ToList(),
        };
        Home.SaveState(st);
        o.Lines.Add("[OK] STATE_WRITTEN " + Home.StatePath(m.Id) + " status=disabled");
        // 导入后全量检查（只报告，不改部署）
        var all = Home.LoadAllStates();
        var set = ActiveSet(all);
        var ledger2 = Home.LoadLedger();
        var check = RunCheck(all, set, ledger2, out _);
        PrintCheck(check, o);
        SaveCheckHints(all, check);
        return o;
    }

    /// <summary>定案 L26：独立动作包 = 声明了 more-actions 内容、且包内 plugins[] 为空的包（其 more-actions 内容不由启动器部署）。</summary>
    internal static bool IsStandaloneActionPack(ModState s) => s.Plugins.Count == 0 && s.Content.Any(c => c.Format == "more-actions");

    private static void ManualInstallWarning(ModState s, Outcome o)
    {
        foreach (var c in s.Content.Where(c => c.Format == "more-actions"))
            o.Lines.Add("[警告] W_CONTENT_MANUAL_INSTALL mod=" + s.Id + " 该内容需手动安装：放到 MoreActions 插件目录下的 Actions/" + c.Name + "/（启动器 v1 不自动部署独立动作包）");
    }

    private static string Tag(Finding x) => x.Severity == Severity.Error ? "[错误] " : x.Severity == Severity.Warning ? "[警告] " : "[信息] ";

    private static void CopyDir(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(src, f);
            var to = Path.Combine(dst, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(f, to, false);
        }
    }

    // ------------------------------------------------------------------ enable
    public Outcome Enable(string id, bool withDeps)
    {
        var o = new Outcome();
        var game = Game();
        var target = Home.LoadState(id);
        if (target is null) { o.Ok = false; o.Error = "mod 库里没有 " + id + "（先 import）"; return o; }
        var all = Home.LoadAllStates();
        var ledger = Home.LoadLedger();
        var set = ActiveSet(all);
        set.Add(id);
        CheckResult check;
        if (withDeps)
        {
            // 一键启用已导入的依赖：沿「依赖未启用」提示做闭包
            for (int round = 0; round < 8; round++)
            {
                check = RunCheck(all, set, ledger, out _);
                bool grew = false;
                foreach (var b in check.Blocked.Values)
                    foreach (var hint in b.EnableHints)
                        if (all.Any(s => s.Id == hint) && set.Add(hint)) grew = true;
                if (!grew) break;
            }
        }
        check = RunCheck(all, set, ledger, out _);
        o.Check = check;
        PrintCheck(check, o);
        if (check.HasErrors)
        {
            o.Ok = false;
            o.Error = "拒绝本次操作：启用集合保持操作前（" + string.Join("、", ActiveSet(all).OrderBy(x => x, StringComparer.Ordinal)) + "）";
            o.Lines.Add("[错误] REJECTED command=enable mod=" + id + " 集合保持不变");
            return o;
        }
        var hintMods = set.Except(ActiveSet(all)).Where(x => x != id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        if (hintMods.Count > 0) o.Lines.Add("[信息] DEPS_ENABLED " + string.Join("、", hintMods) + "（随 " + id + " 一并启用）");
        Reconcile(all, set, check, ledger, o, deploy: true);
        Home.SaveLedger(ledger);
        return o;
    }

    // ------------------------------------------------------------------ disable
    public Outcome Disable(string id)
    {
        var o = new Outcome();
        var game = Game();
        var target = Home.LoadState(id);
        if (target is null) { o.Ok = false; o.Error = "mod 库里没有 " + id; return o; }
        var all = Home.LoadAllStates();
        var ledger = Home.LoadLedger();
        var set = ActiveSet(all);
        set.Remove(id);
        var check = RunCheck(all, set, ledger, out _);
        o.Check = check;
        PrintCheck(check, o);
        // 禁用只会缩小集合，已有的错误不是本次造成的：照常执行
        Reconcile(all, set, check, ledger, o, deploy: true);
        Home.SaveLedger(ledger);
        return o;
    }

    // ------------------------------------------------------------------ uninstall
    public Outcome Uninstall(string id, bool yes)
    {
        var o = new Outcome();
        var target = Home.LoadState(id);
        if (target is null) { o.Ok = false; o.Error = "mod 库里没有 " + id; return o; }
        if (Confirm is not null && !yes && !Yes(Confirm("卸载 " + id + "@" + target.Version + "（先撤下链接，再删除库里的包与状态）？[y/N]")))
        { o.Ok = false; o.Error = "已取消"; return o; }
        var d = Disable(id);
        o.Lines.AddRange(d.Lines);
        Home.DeleteState(id);
        var dir = Path.Combine(Home.ModsDir, id);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        o.Lines.Add("[OK] UNINSTALLED mod=" + id + " removed=" + dir);
        return o;
    }

    // ------------------------------------------------------------------ list / unmanaged / check
    public Outcome List()
    {
        var o = new Outcome();
        var all = Home.LoadAllStates();
        var ledger = Home.LoadLedger();
        if (all.Count == 0) o.Lines.Add("[信息] MODS (empty)");
        foreach (var s in all)
        {
            var links = ledger.Entries.Where(e => e.ModId == s.Id && e.Type != "directory").Select(e => PathUtil.Rel(Home.GameRoot ?? "", e.Path) + ":" + e.Type).ToList();
            o.Lines.Add("[信息] MOD id=" + s.Id + " version=" + s.Version + " status=" + s.Status + " name=" + (s.Name ?? "") + " deployed=" + (links.Count > 0 ? "yes" : "no") + " primaryTag=" + s.PrimaryTag);
            foreach (var l in links) o.Lines.Add("[信息]   link " + l);
            if (s.IsEnabled && IsStandaloneActionPack(s))
                foreach (var c in s.Content.Where(c => c.Format == "more-actions"))
                    o.Lines.Add("[警告] W_CONTENT_MANUAL_INSTALL mod=" + s.Id + (links.Count > 0 ? " more-actions 内容未部署" : " 已启用但未部署") + "：该内容需手动安装，放到 MoreActions 插件目录下的 Actions/" + c.Name + "/（启动器 v1 不自动部署独立动作包）");
            foreach (var r in s.BlockedReasons) o.Lines.Add("[无法生效]   mod=" + s.Id + " " + r);
            if (s.EnableHints.Count > 0) o.Lines.Add("[信息]   hint: sfm2-launcher enable " + s.Id + " --with-deps （将启用 " + string.Join("、", s.EnableHints) + "）");
        }
        return o;
    }

    public Outcome Unmanaged()
    {
        var o = new Outcome();
        var g = Game();
        var all = Home.LoadAllStates();
        var ledger = Home.LoadLedger();
        var un = GameScanner.Scan(g, ledger, all);
        int n = 0;
        foreach (var u in un)
        {
            n++;
            o.Lines.Add("[信息] UNMANAGED kind=" + u.Kind + " guid=" + (u.Guid ?? "-") + " dll=" + Path.GetFileName(u.Path) + " version=" + (u.Version ?? "-") + " path=" + u.Rel + (u.LinkTarget is not null ? " linkTarget=" + u.LinkTarget : "") + (u.Error is not null ? " error=" + u.Error : ""));
        }
        o.Lines.Add("[信息] UNMANAGED_TOTAL " + n + " (只读、只警告、不删)");
        return o;
    }

    public Outcome Check()
    {
        var o = new Outcome();
        var all = Home.LoadAllStates();
        var ledger = Home.LoadLedger();
        var set = ActiveSet(all);
        var check = RunCheck(all, set, ledger, out _);
        o.Check = check;
        o.Lines.Add("[信息] CHECK enabledSet=" + (set.Count == 0 ? "(empty)" : string.Join("、", set.OrderBy(x => x, StringComparer.Ordinal))) + " effective=" + check.Effective.Count);
        PrintCheck(check, o);
        SaveCheckHints(all, check);
        o.Lines.Add(check.HasErrors ? "[错误] CHECK_RESULT errors=" + check.Errors.Count : "[OK] CHECK_RESULT errors=0 warnings=" + check.Warnings.Count);
        if (check.HasErrors) { o.Ok = false; o.Error = "检查发现错误 " + check.Errors.Count + " 条（见上）"; }
        return o;
    }

    // ------------------------------------------------------------------ remove-all
    public Outcome RemoveAll(bool yes, bool quiet = false)
    {
        var o = new Outcome();
        var all = Home.LoadAllStates();
        var ledger = Home.LoadLedger();
        if (!quiet && Confirm is not null && !yes && !Yes(Confirm("撤下全部 mod（只删启动器自建的链接与自建目录，不碰任何真实文件）？[y/N]")))
        { o.Ok = false; o.Error = "已取消"; return o; }
        int removed = 0;
        foreach (var grp in ledger.Entries.GroupBy(e => e.ModId))
        {
            var u = Deployer.Undeploy(Home, grp.Key, ledger);
            o.Lines.AddRange(u.Lines); removed += u.Removed.Count;
        }
        // 台账里登记的目录（ModId 可能为 launcher）也按空目录清理
        foreach (var e in ledger.Entries.Where(e => e.Type == "directory").OrderByDescending(e => e.Path.Length).ToList())
        {
            if (Directory.Exists(e.Path) && !PathUtil.IsReparsePoint(e.Path) && !Directory.EnumerateFileSystemEntries(e.Path).Any()) { Directory.Delete(e.Path); o.Lines.Add("[OK] DIR_REMOVED " + PathUtil.Rel(Home.GameRoot ?? "", e.Path)); }
            ledger.Entries.Remove(e);
        }
        Home.SaveLedger(ledger);
        foreach (var s in all)
        {
            if (s.IsEnabled || s.IsBlocked)
            {
                s.Status = "disabled"; s.DeployedAt = null; s.BlockedReasons.Clear(); s.EnableHints.Clear(); s.Warnings.Clear();
                Home.SaveState(s); o.Lines.Add("[OK] DISABLED mod=" + s.Id);
            }
        }
        o.Lines.Add("[OK] REMOVE_ALL removed=" + removed + " ledgerEntries=" + ledger.Entries.Count);
        return o;
    }

    // ------------------------------------------------------------------ restore-pristine
    public Outcome RestorePristine(string baselineDir, bool yes, bool verifyHashes)
    {
        var o = new Outcome();
        var game = Game();
        baselineDir = PathUtil.Normalize(baselineDir);
        if (!Directory.Exists(baselineDir)) { o.Ok = false; o.Error = "基线目录不存在：" + baselineDir; return o; }
        o.Lines.Add("[信息] STEP1 撤下全部启动器自建链接");
        var ra = RemoveAll(yes, quiet: true);
        o.Lines.AddRange(ra.Lines);
        o.Lines.Add("[信息] BASELINE " + baselineDir);
        var plan = PristineRestore.Plan(game, baselineDir);
        o.Lines.Add("[信息] MANIFEST baselineFiles=" + plan.BaselineFiles.Count + " gameFiles=" + plan.GameFiles.Count + " extraItems=" + plan.Extras.Count + " extraFiles=" + plan.Extras.Sum(x => x.FileCount) + " extraLinks=" + plan.Extras.Sum(x => x.LinkCount) + " missing=" + plan.Missing.Count);
        foreach (var x in plan.Extras) o.Lines.Add("[待确认] EXTRA " + x.Rel + " kind=" + x.Kind + " files=" + x.FileCount + (x.LinkCount > 0 ? " links=" + x.LinkCount : "") + " bytes=" + x.Bytes);
        foreach (var miss in plan.Missing) o.Lines.Add("[警告] MISSING 基线有、副本没有（启动器不拷贝，需手动处理）：" + miss);
        if (plan.Extras.Count == 0) o.Lines.Add("[信息] EXTRA (none)");
        bool all = yes;
        var apply = PristineRestore.Apply(game, plan, item =>
        {
            if (all) return true;
            if (Confirm is null) return false;
            var ans = Confirm("删除 " + item.Rel + "（" + item.Kind + "，" + item.FileCount + " 个文件）？[y/N/a]")?.Trim();
            if (string.Equals(ans, "a", StringComparison.OrdinalIgnoreCase) || string.Equals(ans, "all", StringComparison.OrdinalIgnoreCase)) { all = true; return true; }
            return Yes(ans);
        }, null);
        o.Lines.AddRange(apply.Lines);
        foreach (var w in apply.Warnings) o.Lines.Add("[警告] " + w);
        var v = PristineRestore.Verify(game, baselineDir, verifyHashes);
        o.Lines.Add("[信息] VERIFY extras=" + v.Extras.Count + " missing=" + v.Missing.Count + (verifyHashes ? " hashed=" + v.Hashed + " hashMismatch=" + v.HashMismatch.Count : ""));
        foreach (var e in v.Extras) o.Lines.Add("[错误] EXTRA_REMAIN " + e);
        foreach (var e in v.Missing) o.Lines.Add("[错误] STILL_MISSING " + e);
        foreach (var e in v.HashMismatch) o.Lines.Add("[错误] HASH_MISMATCH " + e);
        if (!v.Ok) { o.Ok = false; o.Error = "还原后与基线不一致"; }
        else o.Lines.Add("[OK] RESTORED 副本文件清单与基线一致" + (verifyHashes ? "，基线内每个文件哈希一致" : "（未核对哈希；加 --verify-hashes 核对）"));
        Home.BaselineDir = baselineDir;
        return o;
    }

    // ------------------------------------------------------------------ 共用
    private static HashSet<string> ActiveSet(List<ModState> all) => all.Where(s => s.IsEnabled || s.IsBlocked).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);

    private CheckResult RunCheck(List<ModState> all, HashSet<string> set, Ledger ledger, out List<UnmanagedItem> unmanaged)
    {
        unmanaged = GameScanner.Scan(Home.GameRoot!, ledger, all);
        return DependencyChecker.Check(all, set, unmanaged, Home.Rules, Home.GameRoot, ledger);
    }

    private static void PrintCheck(CheckResult r, Outcome o)
    {
        foreach (var e in r.Errors) o.Lines.Add("[错误] " + e.Code + (e.Mods.Count > 0 ? " mods=" + string.Join(",", e.Mods) : "") + " " + e.Message);
        foreach (var w in r.Warnings) o.Lines.Add("[警告] " + w.Code + (w.Mods.Count > 0 ? " mods=" + string.Join(",", w.Mods) : "") + " " + w.Message);
        foreach (var n in r.Notices) o.Lines.Add("[提示] " + n.Code + " " + n.Message);
    }

    private static void SaveCheckHints(List<ModState> all, CheckResult check)
    {
        foreach (var s in all)
        {
            if (check.Blocked.TryGetValue(s.Id, out var b)) { s.BlockedReasons = b.Reasons; s.EnableHints = b.EnableHints; }
            else if (s.IsBlocked) { s.BlockedReasons.Clear(); s.EnableHints.Clear(); }
            s.LastCheckAt = Now();
        }
    }

    /// <summary>把检查结果落到状态与部署上：无法生效 → 撤下并标 blocked；有效 → 建链接标 enabled；不在集合里 → 撤下标 disabled。</summary>
    private void Reconcile(List<ModState> all, HashSet<string> set, CheckResult check, Ledger ledger, Outcome o, bool deploy)
    {
        foreach (var s in all)
        {
            if (!set.Contains(s.Id))
            {
                if (s.IsEnabled || s.IsBlocked)
                {
                    var u = Deployer.Undeploy(Home, s.Id, ledger); o.Lines.AddRange(u.Lines); o.Warnings.AddRange(u.Warnings);
                    s.Status = "disabled"; s.DeployedAt = null; s.BlockedReasons.Clear(); s.EnableHints.Clear();
                    o.Lines.Add("[OK] DISABLED mod=" + s.Id);
                }
            }
            else if (check.Blocked.TryGetValue(s.Id, out var b))
            {
                if (s.IsEnabled) { var u = Deployer.Undeploy(Home, s.Id, ledger); o.Lines.AddRange(u.Lines); o.Warnings.AddRange(u.Warnings); s.DeployedAt = null; }
                s.Status = "blocked"; s.BlockedReasons = b.Reasons; s.EnableHints = b.EnableHints;
                o.Lines.Add("[无法生效] mod=" + s.Id + " status=blocked deployed=no" + (b.EnableHints.Count > 0 ? " hint=enable-with-deps" : ""));
                foreach (var r in b.Reasons) o.Lines.Add("[无法生效]   reason=" + r);
                if (b.EnableHints.Count > 0) o.Lines.Add("[信息]   一键启用已导入的依赖：sfm2-launcher enable " + s.Id + " --with-deps（将启用 " + string.Join("、", b.EnableHints) + "）");
                o.Blocked = true;
            }
            else
            {
                s.BlockedReasons.Clear(); s.EnableHints.Clear();
                if (!s.IsEnabled)
                {
                    if (deploy)
                    {
                        var d = Deployer.Deploy(Home, s, ledger);
                        o.Lines.AddRange(d.Lines); o.Warnings.AddRange(d.Warnings);
                        if (!d.Ok) { o.Ok = false; o.Error = d.Error; return; }
                        if (d.Created.Count > 0 || ledger.Entries.Any(e => e.ModId == s.Id && e.Type != "directory")) s.DeployedAt = Now();
                    }
                    s.Status = "enabled";
                    o.Lines.Add("[OK] ENABLED mod=" + s.Id + " version=" + s.Version);
                    if (IsStandaloneActionPack(s)) ManualInstallWarning(s, o);
                }
                else if (deploy)
                {
                    // 已启用的 mod 每次都重新核对链接；没有变化时不刷屏
                    var d = Deployer.Deploy(Home, s, ledger);
                    if (!d.Ok || d.Created.Count > 0 || d.Removed.Count > 0 || d.Warnings.Count > 0) { o.Lines.AddRange(d.Lines); o.Warnings.AddRange(d.Warnings); }
                    if (!d.Ok) { o.Ok = false; o.Error = d.Error; return; }
                    if (d.Created.Count > 0) s.DeployedAt = Now();
                }
            }
            s.LastCheckAt = Now();
            Home.SaveState(s);
        }
    }
}
