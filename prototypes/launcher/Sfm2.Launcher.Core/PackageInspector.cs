using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Sfm2.Launcher.Core;

public sealed class PackageInspection
{
    public List<Finding> Findings { get; } = new();
    public List<PluginMetadata> FoundPlugins { get; } = new();
    public List<ContentFact> Facts { get; } = new();
    public List<string> UndeployedFormats { get; } = new();
    public bool Ok => !Findings.HasErrors();
}

/// <summary>
/// 文件层检查（launcher-requirements M16、mod-json-v1 §6）：plugins/ 的路径与 DLL 元数据（以 DLL 为准）、content/ 的路径与文件类型白名单、
/// bundle 头、icon.png、内容 JSON 可解析、落点冲突、包内未引用文件。内容内部规则（任务 v1 字段等）不在这里查，由 skill 校验器负责。
/// </summary>
public static class PackageInspector
{
    private static Finding Err(string code, string loc, string msg) => new(Severity.Error, code, loc, msg);
    private static Finding Warn(string code, string loc, string msg) => new(Severity.Warning, code, loc, msg);
    private static Finding Note(string code, string loc, string msg) => new(Severity.Note, code, loc, msg);

    private static bool IsFileFormat(string format) => format == "custom-missions-v1";
    private static bool IsJunk(string lowerRel)
    {
        var name = lowerRel.Substring(lowerRel.LastIndexOf('/') + 1);
        return PackTables.SystemJunk.Contains(name);
    }
    private static bool HasMz(string dll)
    {
        try { using var fs = File.OpenRead(dll); return fs.ReadByte() == 'M' && fs.ReadByte() == 'Z'; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
    private static string Field(JsonElement o, string name)
        => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    /// <summary>递归列文件（排序），不跟重解析点（目录联接 / 符号链接）。只读。</summary>
    public static List<string> Walk(string dir)
    {
        var files = new List<string>();
        var stack = new Stack<string>();
        stack.Push(dir);
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            string[] entries;
            try { entries = Directory.GetFileSystemEntries(d); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            Array.Sort(entries, StringComparer.OrdinalIgnoreCase);
            foreach (var e in entries)
            {
                FileAttributes attr;
                try { attr = File.GetAttributes(e); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                if ((attr & FileAttributes.ReparsePoint) != 0) continue;
                if ((attr & FileAttributes.Directory) != 0) stack.Push(e); else files.Add(e);
            }
        }
        return files;
    }

    public static PackageInspection Inspect(string packageDir, ModManifest m)
    {
        var r = new PackageInspection();
        var f = r.Findings;
        packageDir = PathUtil.Normalize(packageDir);

        string? SafeAbs(string rel)
        {
            try
            {
                var full = Path.GetFullPath(Path.Combine(packageDir, ContentFormats.ToWindows(rel)));
                return PathUtil.Rel(packageDir, full).StartsWith("..", StringComparison.Ordinal) ? null : full;
            }
            catch (Exception ex) when (ex is ArgumentException or PathTooLongException or NotSupportedException) { return null; }
        }
        string Rel(string abs) => PathUtil.Rel(packageDir, abs);
        string LowerRel(string abs) => Rel(abs).ToLowerInvariant();

        // ================= plugins/（§6.5 §6.7）：以 DLL 为准 =================
        var pluginsDir = SafeAbs("plugins");
        var declaredGuids = new HashSet<string>(m.Plugins.Select(p => p.Guid).Where(g => g.Length > 0), StringComparer.Ordinal);
        var declaredFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<(int I, PluginEntry E, List<string> Dlls)>();
        for (int i = 0; i < m.Plugins.Count; i++)
        {
            var e = m.Plugins[i];
            var loc = "#/plugins/" + i + "/path";
            var full = SafeAbs(e.Path);
            if (full is null || !(File.Exists(full) || Directory.Exists(full)))
            { f.Add(Err("E_PLUGIN_PATH_MISSING", loc, "plugins[" + i + "].path='" + e.Path + "' 在包里不存在")); continue; }
            var dlls = new List<string>();
            if (Directory.Exists(full))
            {
                dlls.AddRange(Walk(full).Where(p => p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)));
                if (dlls.Count == 0)
                { f.Add(Err("E_PLUGIN_PATH_NOT_DLL", loc, "plugins[" + i + "].path='" + e.Path + "' 是目录，但里面没有 .dll")); continue; }   // 路径本身不成立就不再查 GUID / 版本
                if (dlls.Count > 1) f.Add(Warn("W_PLUGIN_DIR_MULTIPLE_DLL", loc, "目录里有 " + dlls.Count + " 个 .dll，GUID/版本只要有一个匹配即算通过；建议一条声明对应一个 DLL"));
            }
            else
            {
                if (!full.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                { f.Add(Err("E_PLUGIN_PATH_NOT_DLL", loc, "plugins[" + i + "].path='" + e.Path + "' 不是 .dll 文件")); continue; }
                dlls.Add(full);
            }
            declaredFiles.UnionWith(dlls);
            foreach (var dll in dlls) if (!HasMz(dll)) f.Add(Err("E_PLUGIN_PATH_NOT_DLL", Rel(dll), "没有 MZ 文件头，不是 DLL"));
            entries.Add((i, e, dlls));
        }

        var allDlls = pluginsDir is not null && Directory.Exists(pluginsDir)
            ? Walk(pluginsDir).Where(p => p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToList() : new List<string>();
        var dllSet = new HashSet<string>(allDlls, StringComparer.OrdinalIgnoreCase);
        dllSet.UnionWith(entries.SelectMany(x => x.Dlls));
        var read = new Dictionary<string, List<PluginMetadata>>(StringComparer.OrdinalIgnoreCase);
        var native = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unreadable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dll in dllSet)
        {
            if (!SrmMetadataReader.TryRead(dll, out var metas, out var err))
            {
                if (err is null) native.Add(dll); else unreadable[dll] = err;
                continue;
            }
            read[dll] = metas.ToList();
            r.FoundPlugins.AddRange(metas);
        }
        foreach (var dll in native) f.Add(Note("N_PLUGIN_NATIVE_DLL", Rel(dll), "非 .NET DLL（原生库），不参与插件 GUID 与依赖判断"));
        foreach (var kv in unreadable) f.Add(declaredFiles.Contains(kv.Key)
            ? Warn("W_PLUGIN_DLL_UNREADABLE", Rel(kv.Key), "DLL 读不出 .NET 元数据：" + kv.Value)
            : Note("N_PLUGIN_DLL_UNREADABLE", Rel(kv.Key), "DLL 读不出 .NET 元数据，按原生库处理：" + kv.Value));

        // 每条声明：GUID / 版本要与 DLL 里读到的一致
        var matchedDlls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // 声明的 GUID 在其中读到的 DLL
        foreach (var (i, e, dlls) in entries)
        {
            var metas = dlls.SelectMany(d => read.TryGetValue(d, out var x) ? x : Enumerable.Empty<PluginMetadata>()).ToList();
            var byGuid = metas.Where(p => p.Guid == e.Guid).ToList();
            foreach (var p in byGuid) matchedDlls.Add(p.DllPath);
            var notRead = dlls.Where(d => !read.ContainsKey(d)).Select(d => Rel(d)).ToList();
            if (byGuid.Count == 0)
                f.Add(Err("E_PLUGIN_GUID_MISMATCH", "#/plugins/" + i + "/guid", "声明的 GUID " + e.Guid + " 在 DLL 里读不到：" + string.Join(", ", dlls.Select(Rel)) + (notRead.Count > 0 ? "（其中读不出元数据：" + string.Join(", ", notRead) + "）" : "")));
            else if (!byGuid.Any(p => p.Version == e.Version))
                f.Add(Err("E_PLUGIN_VERSION_MISMATCH", "#/plugins/" + i + "/version", "声明的版本 " + e.Version + " 与 DLL 里读到的 " + string.Join(" / ", byGuid.Select(p => p.Version).Distinct()) + " 不一致（" + string.Join(", ", byGuid.Select(p => Rel(p.DllPath)).Distinct()) + "）"));
        }

        // plugins/ 下未声明的 DLL（只警告：导入照常成功，BepInEx 会加载它）
        foreach (var dll in allDlls)
            if (!declaredFiles.Contains(dll))
                f.Add(Warn("W_PLUGIN_UNDECLARED_DLL", Rel(dll), "plugins/ 下的 DLL 不在任一 plugins[].path 的覆盖范围内；它随 plugins/ 目录联接一起进入游戏，但启动器不核对它的 GUID/版本/依赖"));
        // 已声明的 DLL 里还藏着别的插件（例如一个 DLL 含多个 BepInPlugin）才提醒；声明本身 GUID 不符的那条 DLL 已经由 E_PLUGIN_GUID_MISMATCH 报错，不再重复
        foreach (var p in r.FoundPlugins)
            if (!declaredGuids.Contains(p.Guid) && matchedDlls.Contains(p.DllPath))
                f.Add(Warn("W_PLUGIN_UNDECLARED_DLL", Rel(p.DllPath), "DLL 里的插件 " + p.Guid + "（" + p.Name + " " + p.Version + "）未在 plugins[] 声明；启动器只按已声明的插件做依赖检查"));
        foreach (var g in r.FoundPlugins.GroupBy(p => p.Guid, StringComparer.Ordinal))
            if (g.Select(p => p.DllPath).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
                f.Add(Err("E_PLUGIN_GUID_DUP", string.Join(", ", g.Select(p => Rel(p.DllPath)).Distinct(StringComparer.OrdinalIgnoreCase)), "同一插件 GUID " + g.Key + " 出现在多个 DLL 里，启动器无法判断该用哪个"));

        // 硬依赖必须写进 depends（§6.7，以 DLL 为准）；软依赖未声明只提醒。软硬以 BepInDependency 的 flags 为准：
        // HardDependency = 1（不写也是它）、SoftDependency = 2（SrmMetadataReader.DependencyFlags）
        var ownAll = new HashSet<string>(declaredGuids, StringComparer.Ordinal);
        foreach (var p in r.FoundPlugins) ownAll.Add(p.Guid);
        foreach (var p in r.FoundPlugins)
        {
            var where = Rel(p.DllPath);
            foreach (var d in p.Dependencies)
            {
                if (d.IsSoft)
                {
                    // 软依赖：不强制写进 depends，也不参与「依赖缺失 → 无法生效」，只提醒（与参考实现同码）。
                    // 目标是同包插件时同样提醒（参考实现的字节扫描分不出来），但注明已满足。
                    if (!m.Depends.Any(x => x.Guid == d.Guid))
                        f.Add(Warn("W_PLUGIN_DLL_DEP_UNDECLARED", where, p.Name + " 软依赖 " + d.Guid + " 未在 depends 声明" + (ownAll.Contains(d.Guid) ? "（该 GUID 是同包插件，已满足）" : "（宿主不在时插件一般自己跳过）")));
                    continue;
                }
                if (ownAll.Contains(d.Guid)) continue;
                var idx = m.Depends.FindIndex(x => x.Guid == d.Guid);
                if (idx < 0)
                {
                    f.Add(Err("E_PLUGIN_HARD_DEP_UNDECLARED", where, p.Name + " 的硬依赖 " + d.Guid + (d.MinimumVersion is null ? "" : " ≥ " + d.MinimumVersion) + " 未在 depends 声明（以 DLL 为准）"));
                    continue;
                }
                var dep = m.Depends[idx];
                if (!d.IsSoft && d.MinimumVersion is not null && SemanticVersion.TryParse(d.MinimumVersion, out var minVer) && !dep.Range.IsAny && !dep.Range.IsSatisfiedBy(minVer))
                    f.Add(Err("E_DEP_RANGE_EXCLUDES_DLL_MIN", "#/depends/" + idx + "/version", "depends[" + idx + "].version「" + dep.Version + "」不包含 DLL 要求的最低版本 " + d.MinimumVersion + "（" + where + "）"));
            }
        }
        // 包内插件互相硬依赖 = 成环
        for (int a = 0; a < r.FoundPlugins.Count; a++)
            for (int b = a + 1; b < r.FoundPlugins.Count; b++)
            {
                var pa = r.FoundPlugins[a]; var pb = r.FoundPlugins[b];
                if (pa.Guid == pb.Guid) continue;
                if (pa.Dependencies.Any(d => d.Guid == pb.Guid && !d.IsSoft) && pb.Dependencies.Any(d => d.Guid == pa.Guid && !d.IsSoft))
                    f.Add(Err("E_DEP_CYCLE", Rel(pa.DllPath) + ", " + Rel(pb.DllPath), "插件 " + pa.Guid + " 与 " + pb.Guid + " 互相硬依赖，成环"));
            }

        // ================= content/（§6.8）=================
        var depGuids = new HashSet<string>(m.Depends.Select(d => d.Guid), StringComparer.Ordinal);
        var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // 小写相对路径（文件或目录）
        var stageTypes = new Dictionary<string, string>(StringComparer.Ordinal);
        var targets = new Dictionary<string, string>(StringComparer.Ordinal);
        var formats = new HashSet<string>(StringComparer.Ordinal);
        int assetCount = 0;
        bool contentJson( string path, string code, string loc, out JsonDocument? doc)
        {
            var sj = StrictJsonReader.ReadFile(path, null);
            doc = sj.Document;
            if (sj.Document is null) f.Add(Err(sj.Kind == "ENCODING" ? "E_CONTENT_ENCODING" : code, loc, sj.Problems[0]));
            else foreach (var p in sj.Problems) f.Add(Err(code, loc, p));
            return sj.Document is not null;
        }
        // 任务 v1 内容文件只查文件层（编码 / 大小 / 语法 / 重复键 / 根是对象），错误码与参考实现同名；字段级规则（E_MISSION1_FIELD 等）不查
        void missionV1Json(string file)
        {
            var sj = StrictJsonReader.ReadFile(file, null);
            var loc = Rel(file);
            if (sj.Document is null)
            {
                var code = sj.Kind == "ENCODING" ? "E_MISSION1_ENCODING" : sj.Kind == "SIZE" ? "E_MISSION1_SIZE" : sj.Kind == "IO" ? "E_MISSION1_IO" : "E_MISSION1_JSON";
                f.Add(Err(code, loc, sj.Problems[0]));
                return;
            }
            foreach (var p in sj.Problems) f.Add(Err("E_MISSION1_DUP_KEY", loc, p));
            if (sj.Document.RootElement.ValueKind != JsonValueKind.Object)
                f.Add(Err("E_MISSION1_ROOT", loc, "任务 v1 文件的根必须是对象，实际是 " + ManifestLoader.TypeName(sj.Document.RootElement) + "（任务内部字段由 skill 校验器查，启动器不查）"));
        }
        void bundle(string file)
        {
            // 负责人定案 L13：签名不是 UnityFS / 头解析不了 / size 字段 ≠ 文件大小 → 错误；格式版本 ≠ 8 或修订号不在已知列表 → 警告；两者同时不符只报错误
            var bc = BundleHeader.Check(file);
            if (!bc.HeaderOk) { f.Add(Err("E_BUNDLE_HEADER", Rel(file), "不是 UnityFS bundle：" + bc.Message)); return; }
            if (!bc.SizeOk) { f.Add(Err("E_BUNDLE_HEADER", Rel(file), bc.SizeProblem + "（bundle 头的 size 字段必须等于文件大小，文件可能不完整或不是这个 bundle）")); return; }
            if (!bc.VersionOk) f.Add(Warn("W_BUNDLE_HEADER_MISMATCH", Rel(file), bc.VersionProblem + "；游戏是 2022.3.62f2、格式版本 8"));
        }

        // 定案 L25/L26：「独立动作包」= 声明了 more-actions 内容、且包内 plugins[] 为空的包。
        // 独立包里的 action.json 必须带 bundle 或 clipAsset（键名不分大小写），否则宿主静默跳过（E_MORE_ACTIONS_INERT）；
        // 独立包的 more-actions 内容不由启动器部署，导入与启用都给 W_CONTENT_MANUAL_INSTALL。
        var standalone = m.Plugins.Count == 0 && m.Content.Any(c => c.Format == "more-actions");
        for (int i = 0; i < m.Content.Count; i++)
        {
            var c = m.Content[i];
            if (!ContentFormats.TryGet(c.Format, out var fmt)) continue;   // Schema 已报
            var loc = "#/content/" + i;
            var full = SafeAbs(c.Path);
            if (full is null || !(File.Exists(full) || Directory.Exists(full)))
            { f.Add(Err("E_CONTENT_PATH_MISSING", loc + "/path", "content[" + i + "].path='" + c.Path + "' 在包里不存在")); continue; }
            var isFile = File.Exists(full);
            if (isFile != IsFileFormat(c.Format))
                f.Add(Err("E_CONTENT_PATH_KIND", loc + "/path", c.Format + " 的 path 应指向一个" + (IsFileFormat(c.Format) ? "文件" : "目录") + "，实际是" + (isFile ? "文件" : "目录") + "：" + c.Path));
            covered.Add(LowerRel(full));
            formats.Add(c.Format);
            if (fmt.HostGuid is null) f.Add(Warn("W_CONTENT_HOST_GUID_UNKNOWN", loc, c.Format + " 的宿主插件 GUID 规范里还没定，启动器无法检查宿主是否在"));
            else if (!depGuids.Contains(fmt.HostGuid) && !ownAll.Contains(fmt.HostGuid))
                f.Add(Warn("W_DEP_HOST_NOT_DECLARED", loc, c.Format + " 的宿主插件 " + fmt.HostGuid + " 没写进 depends；宿主不在时这条内容不会生效"));

            var fact = new ContentFact { Format = c.Format, Name = c.Name, SourcePath = c.Path };
            switch (c.Format)
            {
                case "more-actions":
                    fact.Landing = ContentFormats.NormalizeRelative(c.Path);
                    {
                        var aj = Path.Combine(full, "action.json");
                        if (!File.Exists(aj)) f.Add(Err("E_CONTENT_FILE_MISSING", loc, "more-actions 目录缺 action.json：" + c.Path));
                        else if (contentJson(aj, "E_CONTENT_JSON", Rel(aj), out var ajDoc))
                        {
                            if (!string.Equals(Path.GetFileName(full), c.Name, StringComparison.Ordinal))
                                f.Add(Err("E_CONTENT_NAME_MISMATCH", loc + "/name", "more-actions 的 name 必须等于目录名：name='" + c.Name + "'，目录 '" + Path.GetFileName(full) + "'"));
                            // 定案 L25：独立动作包（声明了 more-actions 内容且 plugins[] 为空）里的 action.json
                            // 若顶层既没有有效的 bundle 也没有有效的 clipAsset 键（键名不分大小写），MoreActions 宿主会静默跳过、装了也不生效 → 拒绝导入。
                            // 自带插件 DLL 的包（Bicycle 型）不查 action.json 内部（宿主插件自读，属调参覆盖）。
                            if (standalone && (ajDoc!.RootElement.ValueKind != JsonValueKind.Object || !HasDiscoverableKey(ajDoc.RootElement)))
                                f.Add(Err("E_MORE_ACTIONS_INERT", Rel(aj), "action.json 顶层既没有有效的 bundle 也没有 clipAsset 键：MoreActions 宿主会静默跳过，装了也不会生效"));
                        }
                        if (standalone)
                            f.Add(Warn("W_CONTENT_MANUAL_INSTALL", loc, "该内容需手动安装：放到 MoreActions 插件目录下的 Actions/" + c.Name + "/（启动器 v1 不自动部署独立动作包）"));
                    }
                    break;
                case "sfmpoc-map":
                    fact.Landing = ContentFormats.RelativeLanding(fmt, c.Name);
                    {
                        var mj = Path.Combine(full, "map.json");
                        if (!File.Exists(mj)) f.Add(Err("E_CONTENT_FILE_MISSING", loc, "sfmpoc-map 缺 map.json：" + c.Path));
                        else if (contentJson(mj, "E_CONTENT_JSON", Rel(mj), out var doc))
                        {
                            var rootEl = doc!.RootElement;
                            var id = Field(rootEl, "id"); var stage = Field(rootEl, "stageType"); var scene = Field(rootEl, "sceneName");
                            if (id.Length > 0 && id != c.Name) f.Add(Err("E_CONTENT_NAME_MISMATCH", loc + "/name", "sfmpoc-map 的 name 必须等于 map.json 的 id：name='" + c.Name + "'，id='" + id + "'"));
                            if (stage.Length > 0)
                            {
                                fact.StageType = stage;
                                if (stageTypes.TryGetValue(stage.ToLowerInvariant(), out var other)) f.Add(Err("E_CONTENT_CONFLICT_KEY", loc, "stageType '" + stage + "' 与 content[" + other + "] 重复"));
                                else stageTypes[stage.ToLowerInvariant()] = i.ToString();
                            }
                            fact.SceneName = scene.Length > 0 ? scene : null;
                        }
                    }
                    break;
                case "customstage":
                    fact.Landing = ContentFormats.RelativeLanding(fmt, c.Name);
                    {
                        var sj2 = Path.Combine(full, "stage.json");
                        if (File.Exists(sj2) && contentJson(sj2, "E_CONTENT_JSON", Rel(sj2), out var doc))
                        { var st = Field(doc!.RootElement, "id"); fact.StageType = st.Length > 0 ? st : null; var ts = Field(doc!.RootElement, "templateStage"); fact.SceneName = ts.Length > 0 ? ts : null; }
                    }
                    break;
                case "custom-missions-v1":
                    fact.Landing = ContentFormats.RelativeLanding(fmt, c.Name);
                    if (!string.Equals(Path.GetFileNameWithoutExtension(full), c.Name, StringComparison.Ordinal))
                        f.Add(Warn("W_CONTENT_NAME_DIFFERS", loc + "/name", "name='" + c.Name + "' 与文件名 '" + Path.GetFileName(full) + "' 不同；游戏里显示的是文件名"));
                    break;
                default:
                    fact.Landing = ContentFormats.RelativeLanding(fmt, c.Name, c.Path);
                    if (c.Format != "texture-replacer" && c.Format != "anim-replacer" && !string.Equals(Path.GetFileName(full.TrimEnd('\\', '/')), c.Name, StringComparison.Ordinal))
                        f.Add(Warn("W_CONTENT_NAME_DIFFERS", loc + "/name", "name='" + c.Name + "' 与目录名 '" + Path.GetFileName(full.TrimEnd('\\', '/')) + "' 不同"));
                    break;
            }
            r.Facts.Add(fact);
            if (!fmt.Deployable && !r.UndeployedFormats.Contains(c.Format))
            {
                r.UndeployedFormats.Add(c.Format);
                f.Add(Warn("W_CONTENT_GATE_UNVERIFIED", Rel(full), "内容格式「" + c.Format + "」闸门未通过，本版只导入不部署（" + fmt.GateNote + "）"));
            }

            // 文件层：白名单 / 系统垃圾 / JSON 可解析 / bundle 头
            var files = isFile ? new List<string> { full } : Walk(full);
            foreach (var file in files)
            {
                var lr = LowerRel(file);
                if (IsJunk(lr)) { f.Add(Warn("W_FILETYPE_SYSTEM_JUNK", Rel(file), "系统垃圾文件；部署时会一起进入游戏，建议删除")); continue; }
                if (PackTables.AssetExts.Contains(Path.GetExtension(lr), StringComparer.Ordinal)) assetCount++;
                if (!PackTables.FileAllowed(lr, PackTables.ContentExts.TryGetValue(c.Format, out var exts) ? exts : null, c.Format))
                { f.Add(Err("E_FILETYPE_NOT_ALLOWED", Rel(file), c.Format + " 不允许此后缀（mod-json-v1 §4 白名单：" + JoinExts(c.Format) + "）")); continue; }
                if (lr.EndsWith(".json", StringComparison.Ordinal))
                {
                    if (c.Format == "custom-missions-v1") missionV1Json(file);   // 文件层：可解析、根是对象；任务内部字段由 skill 查（M16）
                    else contentJson(file, "E_CONTENT_JSON", Rel(file), out _);
                }
                else if (lr.EndsWith(".bundle", StringComparison.Ordinal)) bundle(file);
            }

            // 落点冲突（§4 对照表；小写比较）
            var targetBase = c.Format is "texture-replacer" or "anim-replacer" ? null : c.Format == "more-actions" ? fact.Landing : ContentFormats.RelativeLanding(fmt, c.Name);
            IEnumerable<string> targetsHere = targetBase is null
                ? files.Select(file => ContentFormats.RelativeLanding(fmt, c.Name, Rel(file)))
                : new List<string> { targetBase };
            foreach (var t in targetsHere)
            {
                if (t.Length == 0) continue;
                var key = ContentFormats.NormalizeRelative(t).ToLowerInvariant();
                if (targets.TryGetValue(key, out var first)) f.Add(Err("E_CONTENT_CONFLICT_KEY", loc, "落点 " + ContentFormats.NormalizeRelative(t) + " 与 content[" + first + "] 相同"));
                else targets[key] = i.ToString();
            }
        }
        if (formats.Contains("custom-missions-v1") && formats.Contains("custom-missions-v2"))
            f.Add(Warn("W_MISSION_V1_V2_BOTH", "", "同一包里同时有 custom-missions-v1 与 custom-missions-v2 的任务；两代宿主同时在场时以哪一代为准未定"));
        if (!m.SaveRisk && (formats.Contains("custom-missions-v1") || formats.Contains("custom-missions-v2") || formats.Contains("cosplay-part") || formats.Contains("cosplay-material")))
            f.Add(Warn("W_REDLINE_SAVERISK_FALSE", "", "saveRisk=false 但包里有任务 / 换装内容：换装与带选项的任务可能写入存档，请确认"));

        // ================= 包级：plugins/ 白名单、未引用文件、icon.png、资源（§6.8 §6.9）=================
        if (pluginsDir is not null && Directory.Exists(pluginsDir))
            foreach (var file in Walk(pluginsDir))
            {
                var lr = LowerRel(file);
                if (IsJunk(lr)) { f.Add(Warn("W_FILETYPE_SYSTEM_JUNK", Rel(file), "系统垃圾文件；部署时会一起进入游戏，建议删除")); continue; }
                if (!PackTables.FileAllowed(lr, null, null))
                    f.Add(Err("E_FILETYPE_NOT_ALLOWED", Rel(file), "plugins/ 下不允许此后缀（mod-json-v1 §4 白名单：" + string.Join(" ", PackTables.PluginDirExts) + "）"));
                else if (lr.EndsWith(".bundle", StringComparison.Ordinal)) bundle(file);
            }
        var allContentExts = PackTables.AllContentExts;
        foreach (var file in Walk(packageDir))
        {
            var lr = LowerRel(file);
            if (PackTables.RootFiles.Contains(lr, StringComparer.OrdinalIgnoreCase) || lr.StartsWith("plugins/", StringComparison.Ordinal)) continue;
            if (covered.Any(c => lr == c || lr.StartsWith(c + "/", StringComparison.Ordinal))) continue;
            if (IsJunk(lr)) { f.Add(Warn("W_FILETYPE_SYSTEM_JUNK", Rel(file), "系统垃圾文件，不会进入游戏；建议删除")); continue; }
            if (!PackTables.FileAllowed(lr, null, null) && !PackTables.FileAllowed(lr, allContentExts, null))
                f.Add(Err("E_FILETYPE_NOT_ALLOWED", Rel(file), "包里出现规范没有定义的文件类型（不在 plugins/ 白名单，也不在任何内容格式的白名单）"));
            else f.Add(Warn("W_PACK_UNREFERENCED_FILE", Rel(file), "不在 mod.json 任何一条声明的覆盖范围内，部署时不会被带上"));
        }
        var icon = Path.Combine(packageDir, "icon.png");
        if (File.Exists(icon))
        {
            var pc = PngStructure.Check(icon);
            if (!pc.Ok) f.Add(Err("E_ICON_INVALID", "icon.png", "icon.png 不是可解码的 PNG：" + pc.Message));
            else if (pc.Width != 256 || pc.Height != 256) f.Add(Warn("W_ICON_SIZE", "icon.png", "icon.png 是 " + pc.Width + "×" + pc.Height + "，建议 256×256"));
        }
        if (assetCount > 0)
        {
            f.Add(Warn("W_REDLINE_ASSETS_PROVENANCE", "", "包里带 " + assetCount + " 个资源文件（贴图 / 模型 / 音频 / 字体 / bundle）；来源与授权由维护者负责，请核对 README 与 CREDITS"));
            if (!File.Exists(Path.Combine(packageDir, "README.md"))) f.Add(Warn("W_REDLINE_NO_README", "", "带资源的包没有 README.md"));
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var x in f.ToList()) if (!seen.Add(x.ToString())) f.Remove(x);
        return r;
    }

    /// <summary>定案 L25/F3：action.json 顶层带非空字符串键 bundle 或 clipAsset（键名不分大小写）才会被 MoreActions 宿主注册。</summary>
    private static bool HasDiscoverableKey(JsonElement root)
    {
        foreach (var prop in root.EnumerateObject())
        {
            if (!prop.Name.Equals("bundle", StringComparison.OrdinalIgnoreCase) && !prop.Name.Equals("clipAsset", StringComparison.OrdinalIgnoreCase))
                continue;
            if (prop.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(prop.Value.GetString()))
                return true;
        }
        return false;
    }

    private static string JoinExts(string format)
        => PackTables.ContentExts.TryGetValue(format, out var e) && e is not null ? string.Join(" ", e) : "animbundle / *.animbundle";
}
