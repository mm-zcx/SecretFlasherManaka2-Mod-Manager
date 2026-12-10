using System;
using System.Collections.Generic;
using System.IO;

namespace Sfm2.Launcher.Core;

public enum LandingRoot { GameRoot, PluginsRoot, None }

/// <summary>一种内容格式在 mod-json-v1 §4 对照表里的部署规则。</summary>
public sealed record ContentFormat(
    string Code,
    string Type,
    LandingRoot Root,
    string Granularity,      // file-symlink | junction | none
    string? HostGuid,
    bool Deployable,         // 闸门：落点/扫描根已核实才允许部署
    string GateNote,
    string ConflictKey)
{
    public string DisplayHost => HostGuid ?? "（宿主 GUID 待补）";
}

/// <summary>§4 对照表。落点相对游戏根写（正斜杠），{name} 替换为 content.name。</summary>
public static class ContentFormats
{
    public static readonly IReadOnlyDictionary<string, ContentFormat> All = new Dictionary<string, ContentFormat>(StringComparer.Ordinal)
    {
        ["custom-missions-v1"] = new("custom-missions-v1", "mission", LandingRoot.GameRoot, "file-symlink", "SFM_custom_mission", true,
            "落点已核实（宿主扫游戏根 CustomMissions/*.json）", "同文件名"),
        ["custom-missions-v2"] = new("custom-missions-v2", "mission", LandingRoot.GameRoot, "junction", "SFM_custom_mission_v2", true,
            "落点已核实（宿主扫游戏根 CustomMissions2/<项目>/）", "同项目目录名"),
        ["sfmpoc-map"] = new("sfmpoc-map", "map", LandingRoot.PluginsRoot, "junction", "com.sfm.poc", true,
            "落点已核实（开发指南）", "stageType 全游戏唯一 + 场景名"),
        ["customstage"] = new("customstage", "map", LandingRoot.PluginsRoot, "junction", "local.sfm.customstage", true,
            "落点已核实（README）", "关卡 id（≥16）"),
        ["cosplay-part"] = new("cosplay-part", "costume", LandingRoot.PluginsRoot, "junction", "com.TetoraFetora.SFMCosplayLoaderMod", false,
            "粒度待实测，闸门未通过", "同目录名"),
        ["cosplay-material"] = new("cosplay-material", "costume", LandingRoot.PluginsRoot, "junction", "com.TetoraFetora.SFMCosplayLoaderMod", false,
            "粒度待实测，闸门未通过", "同目录名"),
        ["texture-replacer"] = new("texture-replacer", "texture", LandingRoot.PluginsRoot, "junction", "com.kumarin.Texture_Replacer", false,
            "待实测，闸门未通过", "同相对路径"),
        ["more-actions"] = new("more-actions", "animation", LandingRoot.None, "none", "local.sfm.moreactions", true,
            "不另建链接；plugins[] 非空时随 plugins/ 联接一起出现，独立动作包（plugins[] 为空）v1 不自动部署", "动作目录名"),
        ["anim-replacer"] = new("anim-replacer", "animation", LandingRoot.PluginsRoot, "junction", null, false,
            "宿主 GUID 未定，闸门未通过", "同相对路径"),
    };

    public static bool TryGet(string code, out ContentFormat f) => All.TryGetValue(code, out f!);

    /// <summary>落点（相对游戏根，正斜杠）。plugins/ 目录联接的落点不在此表（见 Deployer.PluginsJunctionRelative）。</summary>
    public static string RelativeLanding(ContentFormat f, string name, string? contentPath = null)
    {
        switch (f.Code)
        {
            case "custom-missions-v1": return "CustomMissions/" + name + ".json";
            case "custom-missions-v2": return "CustomMissions2/" + name;
            case "sfmpoc-map": return "BepInEx/plugins/SfmPoC/Maps/" + name;
            case "customstage": return "BepInEx/plugins/SFM_CustomStage/stages/" + name;
            case "cosplay-part": return "BepInEx/plugins/ModCosplays/" + name;
            case "cosplay-material": return "BepInEx/plugins/ModMaterials/" + name;
            case "texture-replacer": return "BepInEx/plugins/ModImages/" + (contentPath ?? "");
            case "more-actions": return "";
            case "anim-replacer": return "BepInEx/plugins/AnimReplacer/" + (contentPath ?? "");
            default: return "";
        }
    }

    /// <summary>启动器只允许写这三个根（M4）。</summary>
    public static readonly string[] WritableRoots =
    {
        "BepInEx/plugins",
        "CustomMissions",
        "CustomMissions2",
    };

    public static string NormalizeRelative(string rel)
    {
        rel = rel.Replace('\\', '/');
        while (rel.StartsWith("./", StringComparison.Ordinal)) rel = rel.Substring(2);
        while (rel.StartsWith('/')) rel = rel.Substring(1);
        while (rel.EndsWith('/')) rel = rel.Substring(0, rel.Length - 1);
        return rel;
    }

    public static string ToWindows(string rel) => rel.Replace('/', Path.DirectorySeparatorChar);

    /// <summary>相对游戏根的落点是否落在三个可写根之内。</summary>
    public static bool IsInWritableRoots(string rel)
    {
        rel = NormalizeRelative(rel);
        foreach (var root in WritableRoots)
        {
            if (rel.Equals(root, StringComparison.OrdinalIgnoreCase)) return true;
            if (rel.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
