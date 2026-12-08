using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sfm2.Launcher.Core;

public sealed class RuleSide
{
    [JsonPropertyName("guid")] public string? Guid { get; set; }
    [JsonPropertyName("dll")] public string? Dll { get; set; }
    [JsonPropertyName("label")] public string? Label { get; set; }
    public string Display => Label ?? Guid ?? Dll ?? "?";
}

public sealed class RulePair
{
    [JsonPropertyName("a")] public RuleSide A { get; set; } = new();
    [JsonPropertyName("b")] public RuleSide B { get; set; } = new();
    [JsonPropertyName("reason")] public string Reason { get; set; } = "";
    [JsonPropertyName("source")] public string Source { get; set; } = "";
}

public sealed class RuleTable
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("note")] public string? Note { get; set; }
    [JsonPropertyName("loaderMutexPairs")] public List<RulePair> LoaderMutexPairs { get; set; } = new();
    [JsonPropertyName("knownConflictPairs")] public List<RulePair> KnownConflictPairs { get; set; } = new();
    [JsonPropertyName("stageTypeFormats")] public List<string> StageTypeFormats { get; set; } = new() { "sfmpoc-map", "customstage" };
    [JsonPropertyName("sceneNameFormats")] public List<string> SceneNameFormats { get; set; } = new() { "sfmpoc-map" };
    [JsonPropertyName("knownHosts")] public Dictionary<string, string> KnownHosts { get; set; } = new();
    [JsonIgnore] public string SourcePath { get; set; } = "";

    private static readonly JsonSerializerOptions Opts = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "rules.json");

    public static RuleTable Load(string path)
    {
        var text = File.ReadAllText(path, new System.Text.UTF8Encoding(false, true));
        var t = JsonSerializer.Deserialize<RuleTable>(text, Opts) ?? throw new InvalidDataException("规则表为空: " + path);
        t.SourcePath = path;
        return t;
    }

    public string? HostLabel(string guid)
        => KnownHosts.TryGetValue(guid, out var l) ? l : null;

    /// <summary>规则一侧是否命中某条目（按 GUID 或 DLL 文件名，不区分大小写）。</summary>
    public static bool Matches(RuleSide side, string? guid, string? dll)
    {
        if (side.Guid is not null && guid is not null && string.Equals(side.Guid, guid, StringComparison.OrdinalIgnoreCase)) return true;
        if (side.Dll is not null && dll is not null && string.Equals(side.Dll, dll, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
