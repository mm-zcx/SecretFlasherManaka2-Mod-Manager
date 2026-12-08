using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sfm2.Launcher.Core;

/// <summary>一个可满足依赖的提供者：非受管 DLL 里的插件，或已启用 mod 声明的插件。</summary>
public sealed record Provider(string Guid, string Version, string? ModId, UnmanagedItem? Unmanaged, string Dll, string Source);

public sealed class Issue
{
    public string Level { get; set; } = "error";   // error | warning | notice
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
    public List<string> Mods { get; set; } = new();
    public override string ToString() => "[" + Level + "] " + Code + ": " + Message;
}

public sealed class ModBlockInfo
{
    public List<string> Reasons { get; set; } = new();
    public List<string> EnableHints { get; set; } = new();
    public List<string> Missing { get; set; } = new();
}

public sealed class CheckResult
{
    public List<Issue> Errors { get; } = new();
    public List<Issue> Warnings { get; } = new();
    public List<Issue> Notices { get; } = new();
    public Dictionary<string, ModBlockInfo> Blocked { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Effective { get; } = new(StringComparer.Ordinal);
    public HashSet<string> EnabledSet { get; } = new(StringComparer.Ordinal);
    public bool HasErrors => Errors.Count > 0;
    public IEnumerable<Issue> All => Errors.Concat(Warnings).Concat(Notices);
}

/// <summary>#16 规则表的实现：三档结果（错误=拒绝本次操作 / 警告=可继续需确认 / 提示）+ 无法生效。</summary>
public static class DependencyChecker
{
    private sealed record Req(string Guid, VersionRange Range, string Why);

    public static CheckResult Check(List<ModState> all, ISet<string> enabledIds, List<UnmanagedItem> unmanaged, RuleTable rules, string? gameRoot, Ledger? ledger)
    {
        var r = new CheckResult();
        foreach (var id in enabledIds) r.EnabledSet.Add(id);
        var byId = all.ToDictionary(s => s.Id, StringComparer.Ordinal);
        var enabled = all.Where(s => enabledIds.Contains(s.Id)).ToList();

        // ---- 提供者 ----
        var providers = new List<Provider>();
        foreach (var u in unmanaged.Where(u => u.Kind == UnmanagedKind.PluginDll))
            providers.Add(new Provider(u.Guid ?? "", u.Version ?? "", null, u, Path.GetFileName(u.Path), "非受管 " + u.Rel));
        foreach (var m in enabled)
            foreach (var p in m.Plugins)
                providers.Add(new Provider(p.Guid, p.Version, m.Id, null, m.DllFiles.FirstOrDefault() ?? (p.Path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(p.Path) : ""), m.Id + "（" + p.Path + "）"));

        // ---- 需求：depends + 内容格式隐含的宿主 ----
        var reqs = new Dictionary<string, List<Req>>(StringComparer.Ordinal);
        foreach (var m in enabled)
        {
            var list = new List<Req>();
            foreach (var d in m.Depends) list.Add(new Req(d.Guid, d.Range ?? VersionRange.Any, "depends"));
            foreach (var c in m.Content)
                if (ContentFormats.TryGet(c.Format, out var fmt) && fmt.HostGuid is not null && !list.Any(x => x.Guid == fmt.HostGuid))
                    list.Add(new Req(fmt.HostGuid, VersionRange.Any, "内容格式 " + c.Format + " 的宿主"));
            reqs[m.Id] = list;
        }

        // ---- 不动点：依赖不满足的 mod 退出有效集合，其提供的插件也随之消失 ----
        var effective = new HashSet<string>(enabledIds, StringComparer.Ordinal);
        bool changed = true;
        int guard = enabled.Count + 2;
        while (changed && guard-- > 0)
        {
            changed = false;
            var eff = providers.Where(p => p.ModId is null || effective.Contains(p.ModId)).ToList();
            foreach (var m in enabled)
            {
                if (!effective.Contains(m.Id)) continue;
                var bad = FirstUnsatisfied(reqs[m.Id], eff);
                if (bad is not null) { effective.Remove(m.Id); changed = true; }
            }
        }
        var effProviders = providers.Where(p => p.ModId is null || effective.Contains(p.ModId)).ToList();
        r.Effective.UnionWith(effective);

        // 依赖成环（#6 补充决定）= 错误
        DetectCycles(enabled, reqs, providers, r);

        // ---- 无法生效的原因 ----
        var disabledLib = all.Where(s => !enabledIds.Contains(s.Id)).ToList();
        foreach (var m in enabled)
        {
            if (effective.Contains(m.Id)) continue;
            var info = new ModBlockInfo();
            foreach (var q in reqs[m.Id])
            {
                var cands = effProviders.Where(p => string.Equals(p.Guid, q.Guid, StringComparison.OrdinalIgnoreCase)).ToList();
                if (cands.Any(p => Satisfies(p, q.Range))) continue;
                var anyVersion = providers.Where(p => string.Equals(p.Guid, q.Guid, StringComparison.OrdinalIgnoreCase)).ToList();
                string need = q.Guid + (q.Range.IsAny ? "" : " " + q.Range) + "（" + q.Why + "）";
                if (cands.Count > 0)
                    info.Reasons.Add("依赖版本不符：需要 " + need + "；现有 " + string.Join("、", cands.Select(p => p.Version + " ← " + p.Source)));
                else
                {
                    var lib = disabledLib.Where(s => s.Plugins.Any(p => string.Equals(p.Guid, q.Guid, StringComparison.OrdinalIgnoreCase))).ToList();
                    var viaBlocked = anyVersion.Where(p => p.ModId is not null && !effective.Contains(p.ModId)).ToList();
                    if (lib.Count > 0)
                    {
                        info.Reasons.Add("依赖未启用：" + need + "；mod 库里已有 " + string.Join("、", lib.Select(s => s.Id + "@" + s.Version)) + " → 可一键启用");
                        foreach (var s in lib) if (!info.EnableHints.Contains(s.Id)) info.EnableHints.Add(s.Id);
                    }
                    else if (viaBlocked.Count > 0)
                        info.Reasons.Add("依赖无法生效：" + need + " 由 " + string.Join("、", viaBlocked.Select(p => p.ModId).Distinct()) + " 提供，但它自己也无法生效");
                    else
                    {
                        info.Reasons.Add("依赖缺失：" + need + " 既不在 mod 库，也不在副本的非受管插件里（启动器不会自动下载）");
                        info.Missing.Add(q.Guid + (q.Range.IsAny ? "" : " " + q.Range));
                    }
                }
            }
            if (info.Reasons.Count == 0) info.Reasons.Add("依赖不满足");
            r.Blocked[m.Id] = info;
        }

        var effMods = enabled.Where(m => effective.Contains(m.Id)).ToList();

        // ---- 规则 6：同落点 → 错误 ----
        var landings = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in effMods)
        {
            Add(landings, "BepInEx/plugins/" + m.Id, m.Id);
            foreach (var c in m.Content) if (!string.IsNullOrEmpty(c.Landing) && m.UndeployedFormats.Count == 0 || !m.UndeployedFormats.Contains(c.Format)) Add(landings, c.Landing ?? "", m.Id);
        }
        foreach (var kv in landings.Where(kv => kv.Value.Distinct().Count() > 1))
            r.Errors.Add(new Issue { Code = "LANDING_DUP", Mods = kv.Value.Distinct().ToList(), Message = "同落点：" + kv.Key + " 同时属于 " + string.Join("、", kv.Value.Distinct()) + "；后果是后部署的覆盖先部署的。请只启用其中一个，或改其中一方的 name。" });

        // ---- 规则 7：同插件 GUID → 错误（涉及非受管则只警告）----
        foreach (var g in providers.GroupBy(p => p.Guid, StringComparer.OrdinalIgnoreCase))
        {
            var managed = g.Where(p => p.ModId is not null && effective.Contains(p.ModId)).ToList();
            var un = g.Where(p => p.ModId is null).ToList();
            if (managed.Select(p => p.ModId).Distinct().Count() > 1)
                r.Errors.Add(new Issue { Code = "GUID_DUP", Mods = managed.Select(p => p.ModId!).Distinct().ToList(), Message = "同插件 GUID " + g.Key + " 出现在 " + string.Join("、", managed.Select(p => p.Source)) + "；BepInEx 只加载最高版本，请只启用其中一个。" });
            else if (managed.Count > 0 && un.Count > 0)
                r.Warnings.Add(new Issue { Code = "GUID_UNMANAGED_DUP", Mods = managed.Select(p => p.ModId!).Distinct().ToList(), Message = "插件 GUID " + g.Key + " 既有受管（" + string.Join("、", managed.Select(p => p.Source)) + "）又有非受管（" + string.Join("、", un.Select(p => p.Source)) + "）；非受管内容只警告不动，BepInEx 会二选一加载。" });
        }

        // ---- 规则 3：清单 conflicts → 错误（对非受管只警告）----
        foreach (var m in effMods)
        {
            foreach (var c in m.Conflicts)
            {
                var others = effProviders.Where(p => p.ModId is not null && p.ModId != m.Id && string.Equals(p.Guid, c.Guid, StringComparison.OrdinalIgnoreCase)).ToList();
                if (others.Count > 0)
                    r.Errors.Add(new Issue { Code = "DECLARED_CONFLICT", Mods = new List<string> { m.Id }.Concat(others.Select(p => p.ModId!)).Distinct().ToList(), Message = m.Id + " 声明与 " + c.Guid + " 冲突" + (c.Reason is null ? "" : "（" + c.Reason + "）") + "，而 " + string.Join("、", others.Select(p => p.Source)) + " 已启用；后启用的会被拒绝。" });
                var un = unmanaged.Where(u => u.Kind == UnmanagedKind.PluginDll && string.Equals(u.Guid, c.Guid, StringComparison.OrdinalIgnoreCase)).ToList();
                if (un.Count > 0)
                    r.Warnings.Add(new Issue { Code = "DECLARED_CONFLICT_UNMANAGED", Mods = new List<string> { m.Id }, Message = m.Id + " 声明与 " + c.Guid + " 冲突" + (c.Reason is null ? "" : "（" + c.Reason + "）") + "，副本里有非受管的 " + string.Join("、", un.Select(u => u.Rel)) + "；非受管内容只警告不删，进游戏可能出问题。" });
            }
        }

        // ---- 规则 4：加载器互斥 ----
        foreach (var pair in rules.LoaderMutexPairs)
        {
            var aM = effProviders.Where(p => p.ModId is not null && RuleTable.Matches(pair.A, p.Guid, p.Dll)).ToList();
            var aU = unmanaged.Where(u => u.Kind == UnmanagedKind.PluginDll && RuleTable.Matches(pair.A, u.Guid, Path.GetFileName(u.Path))).ToList();
            var bM = effProviders.Where(p => p.ModId is not null && RuleTable.Matches(pair.B, p.Guid, p.Dll)).ToList();
            var bU = unmanaged.Where(u => u.Kind == UnmanagedKind.PluginDll && RuleTable.Matches(pair.B, u.Guid, Path.GetFileName(u.Path))).ToList();
            if ((aM.Count == 0 && aU.Count == 0) || (bM.Count == 0 && bU.Count == 0)) continue;
            var mods = aM.Concat(bM).Select(p => p.ModId!).Distinct().ToList();
            string who = string.Join("、", aM.Select(p => p.Source).Concat(aU.Select(u => "非受管 " + u.Rel))) + " × " + string.Join("、", bM.Select(p => p.Source).Concat(bU.Select(u => "非受管 " + u.Rel)));
            bool bothManaged = aM.Count > 0 && bM.Count > 0;
            var msg = "加载器互斥：" + pair.A.Display + " × " + pair.B.Display + " 同时在场（" + who + "）。" + pair.Reason + " 解法：二选一，禁用其中一个。";
            if (bothManaged) r.Errors.Add(new Issue { Code = "LOADER_MUTEX", Mods = mods, Message = msg });
            else r.Warnings.Add(new Issue { Code = "LOADER_MUTEX_UNMANAGED", Mods = mods, Message = msg + "（一侧是非受管内容，只警告不删；需手动移走）" });
        }

        // ---- 规则 8：已知冲突对 → 警告 ----
        foreach (var pair in rules.KnownConflictPairs)
        {
            var a = effProviders.Where(p => RuleTable.Matches(pair.A, p.Guid, p.Dll)).ToList();
            var b = effProviders.Where(p => RuleTable.Matches(pair.B, p.Guid, p.Dll)).ToList();
            if (a.Count == 0 || b.Count == 0) continue;
            r.Warnings.Add(new Issue { Code = "KNOWN_PAIR", Mods = a.Concat(b).Where(p => p.ModId is not null).Select(p => p.ModId!).Distinct().ToList(),
                Message = "已知冲突对：" + pair.A.Display + " × " + pair.B.Display + " 同时在场（" + string.Join("、", a.Select(p => p.Source)) + " / " + string.Join("、", b.Select(p => p.Source)) + "）。" + pair.Reason + " 来源：" + pair.Source });
        }

        // ---- 规则 5：跨包 stageType 重复 → 错误；规则 9：场景同名 → 警告 ----
        foreach (var fmt in rules.StageTypeFormats)
        {
            var groups = effMods.SelectMany(m => m.Content.Where(c => c.Format == fmt && !string.IsNullOrEmpty(c.StageType)).Select(c => new { m.Id, StageType = c.StageType!, c.Name }))
                .GroupBy(x => x.StageType.Trim().ToLowerInvariant(), StringComparer.OrdinalIgnoreCase);
            foreach (var g in groups.Where(g => g.Select(x => x.Id).Distinct().Count() > 1 || g.Count() > 1))
            {
                bool cross = g.Select(x => x.Id).Distinct().Count() > 1;
                (cross ? r.Errors : r.Warnings).Add(new Issue { Code = "STAGE_DUP", Mods = g.Select(x => x.Id).Distinct().ToList(), Message = "stageType「" + g.First().StageType + "」重复（" + string.Join("、", g.Select(x => x.Id + "/" + x.Name)) + "）；stageType 全游戏唯一，后果是后加载的覆盖先加载的。请改其中一方的 stageType。" });
            }
            foreach (var u in unmanaged.Where(u => u.Kind == UnmanagedKind.ContentDir && u.StageType is not null))
            {
                var hit = effMods.SelectMany(m => m.Content.Where(c => c.Format == fmt && string.Equals(c.StageType?.Trim(), u.StageType!.Trim(), StringComparison.OrdinalIgnoreCase)).Select(c => m.Id + "/" + c.Name)).ToList();
                if (hit.Count > 0) r.Warnings.Add(new Issue { Code = "STAGE_DUP_UNMANAGED", Message = "stageType「" + u.StageType + "」在受管 " + string.Join("、", hit) + " 与非受管 " + u.Rel + " 里重复；非受管只警告不删。" });
            }
        }
        var scenes = effMods.SelectMany(m => m.Content.Where(c => !string.IsNullOrEmpty(c.SceneName)).Select(c => new { m.Id, SceneName = c.SceneName!, c.Name }))
            .GroupBy(x => x.SceneName.Trim().ToLowerInvariant(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1);
        foreach (var g in scenes)
            r.Warnings.Add(new Issue { Code = "SCENE_SAME", Mods = g.Select(x => x.Id).Distinct().ToList(), Message = "场景同名「" + g.First().SceneName + "」：" + string.Join("、", g.Select(x => x.Id + "/" + x.Name)) + "；同一场景两张图，进入时只能到其一。" });

        // ---- 落点被非受管内容占用（部署前就报错，不等建链接失败）----
        if (gameRoot is not null && ledger is not null)
        {
            var ours = new HashSet<string>(ledger.Entries.Select(e => PathUtil.Normalize(e.Path)), StringComparer.OrdinalIgnoreCase);
            foreach (var m in effMods)
            {
                foreach (var rel in new[] { "BepInEx/plugins/" + m.Id }.Concat(m.Content.Where(c => !string.IsNullOrEmpty(c.Landing) && !m.UndeployedFormats.Contains(c.Format)).Select(c => c.Landing!)))
                {
                    var full = PathUtil.Normalize(Path.Combine(gameRoot, ContentFormats.ToWindows(rel)));
                    if ((File.Exists(full) || Directory.Exists(full)) && !ours.Contains(full))
                        r.Errors.Add(new Issue { Code = "LANDING_OCCUPIED", Mods = new List<string> { m.Id }, Message = "落点被占：" + rel + " 已存在非启动器创建的内容（" + (PathUtil.IsReparsePoint(full) ? "链接/目录" : "文件/目录") + "），启动器不会覆盖。请手动移走后再启用。" });
                }
            }
        }

        // ---- 闸门 ----
        foreach (var m in effMods.Where(m => m.UndeployedFormats.Count > 0))
            r.Warnings.Add(new Issue { Code = "GATE", Mods = new List<string> { m.Id }, Message = m.Id + " 含闸门未通过的内容格式（" + string.Join("、", m.UndeployedFormats) + "），本版只导入不部署这部分。" });

        // ---- 规则 11：非受管内容 → 提示 ----
        var unPlugins = unmanaged.Where(u => u.Kind == UnmanagedKind.PluginDll).ToList();
        if (unPlugins.Count > 0)
            r.Notices.Add(new Issue { Code = "UNMANAGED", Message = "非受管插件 " + unPlugins.Count + " 个（只读、不删；GUID 参与依赖满足与冲突判断）：" + string.Join("、", unPlugins.Select(u => u.Guid + "@" + u.Version + " ← " + u.Rel)) });
        return r;
    }

    private static void Add(Dictionary<string, List<string>> d, string k, string v)
    {
        if (!d.TryGetValue(k, out var l)) d[k] = l = new();
        if (!l.Contains(v)) l.Add(v);
    }

    private static bool Satisfies(Provider p, VersionRange range)
    {
        if (range.IsAny) return true;
        if (!SemanticVersion.TryParse(p.Version, out var v)) return false;
        return range.IsSatisfiedBy(v);
    }

    private static Req? FirstUnsatisfied(List<Req> reqs, List<Provider> eff)
    {
        foreach (var q in reqs)
        {
            var ok = eff.Any(p => string.Equals(p.Guid, q.Guid, StringComparison.OrdinalIgnoreCase) && Satisfies(p, q.Range));
            if (!ok) return q;
        }
        return null;
    }

    private static void DetectCycles(List<ModState> enabled, Dictionary<string, List<Req>> reqs, List<Provider> providers, CheckResult r)
    {
        var edges = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var m in enabled)
        {
            edges[m.Id] = new HashSet<string>(StringComparer.Ordinal);
            foreach (var q in reqs[m.Id])
                foreach (var p in providers.Where(p => p.ModId is not null && string.Equals(p.Guid, q.Guid, StringComparison.OrdinalIgnoreCase)))
                    edges[m.Id].Add(p.ModId!);
        }
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Dfs(string n)
        {
            state[n] = 1; stack.Add(n);
            foreach (var v in edges.TryGetValue(n, out var e) ? e : new HashSet<string>())
            {
                if (!state.TryGetValue(v, out var st)) Dfs(v);
                else if (st == 1)
                {
                    var cycle = stack.SkipWhile(x => x != v).Append(v).ToList();
                    var key = string.Join(">", cycle);
                    if (seen.Add(key))
                        r.Errors.Add(new Issue { Code = "CYCLE", Mods = cycle.Distinct().ToList(), Message = "依赖成环：" + string.Join(" → ", cycle) + "；BepInEx 会把整环都不加载。请拆掉其中一条依赖。" });
                }
            }
            stack.RemoveAt(stack.Count - 1); state[n] = 2;
        }
        foreach (var m in enabled) if (!state.ContainsKey(m.Id)) Dfs(m.Id);
    }
}
