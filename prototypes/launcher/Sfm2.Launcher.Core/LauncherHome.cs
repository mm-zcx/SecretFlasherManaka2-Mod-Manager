using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sfm2.Launcher.Core;

public static class Json
{
    public static readonly JsonSerializerOptions Opts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
    };

    public static string Stringify<T>(T value) => JsonSerializer.Serialize(value, Opts);

    /// <summary>UTF-8 无 BOM；先写 .tmp 再替换，避免半截文件。</summary>
    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, Stringify(value) + "\n", new UTF8Encoding(false));
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }

    public static T? Load<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path, Encoding.UTF8), Opts);
    }
}

public static class PathUtil
{
    public static string Normalize(string p)
    {
        var full = Path.GetFullPath(p);
        return full.TrimEnd('\\', '/');
    }

    public static string RelKey(string root, string path)
    {
        var rel = Path.GetRelativePath(Normalize(root), Normalize(path));
        return rel.Replace('\\', '/').ToLowerInvariant();
    }

    public static string Rel(string root, string path) => Path.GetRelativePath(Normalize(root), Normalize(path)).Replace('\\', '/');

    public static bool IsUnder(string child, string parent)
    {
        var c = Normalize(child); var p = Normalize(parent);
        if (c.Equals(p, StringComparison.OrdinalIgnoreCase)) return false;
        return c.StartsWith(p + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static string? FileName(string path) => Path.GetFileName(path);

    public static bool IsReparsePoint(FileSystemInfo info)
        => (info.Attributes & FileAttributes.ReparsePoint) != 0;

    public static bool IsReparsePoint(string path)
    {
        try
        {
            var attr = File.GetAttributes(path);
            return (attr & FileAttributes.ReparsePoint) != 0;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
        catch (IOException) { return false; }
    }
}

public sealed class Settings
{
    public string? GameRoot { get; set; }
    public string? BaselineDir { get; set; }
    public string UiLanguage { get; set; } = "zh-CN";
}

public sealed class LedgerEntry
{
    public string Type { get; set; } = "junction";   // junction | symlink | directory
    public string Path { get; set; } = "";            // 绝对路径
    public string? Target { get; set; }               // 链接目标（directory 为 null）
    public string ModId { get; set; } = "";
    public string CreatedAt { get; set; } = "";
}

public sealed class Ledger
{
    public int SchemaVersion { get; set; } = 1;
    public string? GameRoot { get; set; }
    public List<LedgerEntry> Entries { get; set; } = new();
}

/// <summary>从包里读出来、用于冲突检查的事实（map.json 的 stageType / sceneName、stage.json 的 id）。</summary>
public sealed class ContentFact
{
    public string Format { get; set; } = "";
    public string Name { get; set; } = "";
    public string? StageType { get; set; }
    public string? SceneName { get; set; }
    public string? Landing { get; set; }   // 相对游戏根
    public string SourcePath { get; set; } = "";   // 包内相对路径
}

public sealed class ModState
{
    public string Id { get; set; } = "";
    public string Version { get; set; } = "";
    public string Status { get; set; } = "disabled";   // disabled | enabled | blocked
    public string? Name { get; set; }
    public string? PrimaryTag { get; set; }
    public string? SourcePackage { get; set; }
    public string ImportedAt { get; set; } = "";
    public string? DeployedAt { get; set; }
    public List<string> BlockedReasons { get; set; } = new();
    public List<string> EnableHints { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public List<DependsEntry> Depends { get; set; } = new();
    public List<ConflictsEntry> Conflicts { get; set; } = new();
    public List<PluginEntry> Plugins { get; set; } = new();
    public List<ContentFact> Content { get; set; } = new();
    public string? LastCheckAt { get; set; }
    public List<string> UndeployedFormats { get; set; } = new();
    /// <summary>包内 DLL 的文件名（小写），供内置规则表按 DLL 文件名匹配。</summary>
    public List<string> DllFiles { get; set; } = new();

    [JsonIgnore] public bool IsEnabled => Status == "enabled";
    [JsonIgnore] public bool IsBlocked => Status == "blocked";
}

/// <summary>启动器安装位置（home）下的目录布局：mods/&lt;id&gt;/&lt;version&gt;/、state/&lt;id&gt;.json、state/ledger.json、settings.json。</summary>
public sealed class LauncherHome
{
    public string Home { get; }
    public string RulesPath { get; }
    public Settings Settings { get; private set; }
    public RuleTable Rules { get; private set; }

    public string ModsDir => Path.Combine(Home, "mods");
    public string StateDir => Path.Combine(Home, "state");
    public string LedgerPath => Path.Combine(StateDir, "ledger.json");
    public string SettingsPath => Path.Combine(Home, "settings.json");

    public string? GameRoot
    {
        get => string.IsNullOrWhiteSpace(Settings.GameRoot) ? null : PathUtil.Normalize(Settings.GameRoot!);
        set { Settings.GameRoot = value; SaveSettings(); }
    }
    public string? BaselineDir
    {
        get => string.IsNullOrWhiteSpace(Settings.BaselineDir) ? null : PathUtil.Normalize(Settings.BaselineDir!);
        set { Settings.BaselineDir = value; SaveSettings(); }
    }

    private LauncherHome(string home, string rulesPath)
    {
        Home = PathUtil.Normalize(home);
        RulesPath = rulesPath;
        Settings = new Settings();
        Rules = new RuleTable();
    }

    public static LauncherHome Open(string homeDir, string? rulesPath)
    {
        var h = new LauncherHome(homeDir, rulesPath ?? RuleTable.DefaultPath);
        Directory.CreateDirectory(h.ModsDir);
        Directory.CreateDirectory(h.StateDir);
        var s = Json.Load<Settings>(h.SettingsPath);
        if (s is not null) h.Settings = s;
        if (!File.Exists(h.RulesPath))
            throw new FileNotFoundException("找不到内置规则表 rules.json（应与启动器 exe 同目录）", h.RulesPath);
        h.Rules = RuleTable.Load(h.RulesPath);
        return h;
    }

    public void SaveSettings() => Json.Save(SettingsPath, Settings);
    public string PackageDir(string id, string version) => Path.Combine(ModsDir, id, version);
    public string StatePath(string id) => Path.Combine(StateDir, id + ".json");
    public string LedgerRelPath => "state/ledger.json";

    public Ledger LoadLedger()
    {
        var l = Json.Load<Ledger>(LedgerPath);
        if (l is null) { l = new Ledger(); Json.Save(LedgerPath, l); }
        else if (!File.Exists(LedgerPath)) Json.Save(LedgerPath, l);
        return l;
    }

    public void SaveLedger(Ledger l)
    {
        l.GameRoot = GameRoot;
        Json.Save(LedgerPath, l);
    }

    public ModState? LoadState(string id) => Json.Load<ModState>(StatePath(id));

    public void SaveState(ModState s) => Json.Save(StatePath(s.Id), s);

    public void DeleteState(string id)
    {
        var p = StatePath(id);
        if (File.Exists(p)) File.Delete(p);
    }

    /// <summary>全部状态文件，按 id 排序。</summary>
    public List<ModState> LoadAllStates()
    {
        var list = new List<ModState>();
        foreach (var f in Directory.EnumerateFiles(StateDir, "*.json"))
        {
            if (f.EndsWith("ledger.json", StringComparison.OrdinalIgnoreCase)) continue;
            var s = Json.Load<ModState>(f);
            if (s is not null && s.Id.Length > 0) list.Add(s);
        }
        return list.OrderBy(s => s.Id, StringComparer.Ordinal).ToList();
    }
}

/// <summary>失败。带 code 的构造函数表示工具自损（退出码 2、RESULT: TOOL_FAIL），code 是登记表里的 E_TOOL_* 码，入口原样打印。</summary>
public sealed class LauncherException : Exception
{
    public int ExitCode { get; }
    /// <summary>工具自损码（E_TOOL_ARGS / E_TOOL_ENV / E_TOOL_SCHEMA / E_TOOL_IO）；null = 没有登记码的失败。</summary>
    public string? Code { get; }
    public LauncherException(string message, int exitCode = 1) : base(message) { ExitCode = exitCode; }
    public LauncherException(string code, string message) : base(message) { ExitCode = 2; Code = code; }
}
