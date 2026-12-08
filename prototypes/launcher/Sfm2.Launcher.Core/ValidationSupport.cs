using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sfm2.Launcher.Core;

/// <summary>严格读取一个 JSON 文件的结果。Document 为 null 表示读不出；Kind = 第一个问题（DUP_KEY 时 Document 仍可用）。</summary>
public sealed class StrictJson
{
    public JsonDocument? Document;
    public string Kind = "";              // IO | ENCODING | SIZE | SYNTAX | DUP_KEY
    public List<string> Problems { get; } = new();
    public bool ReadFailed => Document is null;
}

/// <summary>调 JSON Schema 库之前的三项预检（拒绝 BOM、严格 UTF-8 解码、拒绝重复键）+ 语法检查；mod.json 与内容 JSON 共用。</summary>
public static class StrictJsonReader
{
    public static StrictJson ReadFile(string path, int? maxBytes)
    {
        var r = new StrictJson();
        byte[] bytes;
        try { bytes = File.ReadAllBytes(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { r.Kind = "IO"; r.Problems.Add("无法读取文件：" + ex.Message); return r; }
        return ReadBytes(bytes, maxBytes);
    }

    public static StrictJson ReadBytes(byte[] bytes, int? maxBytes)
    {
        var r = new StrictJson();
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        { r.Kind = "ENCODING"; r.Problems.Add("文件带 UTF-8 BOM；必须是 UTF-8 无 BOM"); return r; }
        string text;
        try { text = new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { r.Kind = "ENCODING"; r.Problems.Add("文件不是合法 UTF-8"); return r; }
        if (maxBytes is not null && bytes.Length > maxBytes)
        { r.Kind = "SIZE"; r.Problems.Add("文件 " + bytes.Length + " 字节，超过上限 " + maxBytes + " 字节"); return r; }
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow, MaxDepth = 128 });
        }
        catch (JsonException ex) { r.Kind = "SYNTAX"; r.Problems.Add("JSON 语法错误：" + ex.Message); return r; }
        r.Document = doc;
        var dups = new List<string>();
        FindDuplicateKeys(doc.RootElement, "", dups);
        if (dups.Count > 0)
        {
            r.Kind = "DUP_KEY";
            foreach (var d in dups) r.Problems.Add("对象里出现重复键 \"" + d + "\"，后者会覆盖前者");
        }
        return r;
    }

    /// <summary>JsonDocument 会原样枚举重复属性（只有 TryGetProperty 才取最后一个），所以直接数。</summary>
    private static void FindDuplicateKeys(JsonElement el, string loc, List<string> dups)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var p in el.EnumerateObject())
                    if (!seen.Add(p.Name)) dups.Add(loc + "/" + p.Name);
                foreach (var p in el.EnumerateObject()) FindDuplicateKeys(p.Value, loc + "/" + p.Name, dups);
                break;
            }
            case JsonValueKind.Array:
            {
                int i = 0;
                foreach (var it in el.EnumerateArray()) FindDuplicateKeys(it, loc + "/" + i++, dups);
                break;
            }
        }
    }
}

/// <summary>规范里的各种表（mod-json-v1 §3/§4；取值与 skill 校验器 packutil.py 保持一致）。</summary>
public static class PackTables
{
    public const string Manifest = "mod.json";
    public const int MaxManifestBytes = 64 * 1024;
    public const int NameMaxChars = 64;
    /// <summary>本机游戏版本的环境变量名（与 skill 校验器同名）；启动器不内置任何默认版本（#3 定案 L4）。</summary>
    public const string GameVersionEnvVar = "SFM2_GAME_VERSION";

    public static readonly HashSet<string> SystemJunk = new(StringComparer.Ordinal) { "thumbs.db", ".ds_store", "desktop.ini" };

    /// <summary>plugins/ 下允许的后缀（§4 文件类型白名单）。</summary>
    public static readonly string[] PluginDirExts =
        { ".dll", ".pdb", ".json", ".bundle", ".md", ".txt", ".ttf", ".otf", ".png", ".jpg", ".jpeg", ".xml", ".cfg", ".config", ".toml", ".csv", ".wav", ".ogg", ".mp3" };

    /// <summary>每种内容格式允许的后缀；null = anim-replacer 按文件名判（animbundle 或 *.animbundle）。</summary>
    public static readonly Dictionary<string, string[]?> ContentExts = new(StringComparer.Ordinal)
    {
        ["custom-missions-v1"] = new[] { ".json" },
        ["custom-missions-v2"] = new[] { ".code", ".json", ".png", ".jpg", ".jpeg", ".txt", ".ttf", ".otf", ".wav", ".ogg", ".mp3" },
        ["sfmpoc-map"] = new[] { ".json", ".bundle", ".png", ".jpg", ".jpeg" },
        ["customstage"] = new[] { ".json", ".bundle", ".png", ".jpg", ".jpeg", ".txt" },
        ["cosplay-part"] = new[] { ".json", ".glb" },
        ["cosplay-material"] = new[] { ".json", ".png" },
        ["texture-replacer"] = new[] { ".png" },
        ["more-actions"] = new[] { ".json", ".bundle", ".wav", ".ogg", ".mp3", ".png" },
        ["anim-replacer"] = null,
    };

    public static readonly string[] AssetExts = { ".png", ".jpg", ".jpeg", ".glb", ".bundle", ".wav", ".ogg", ".mp3", ".ttf", ".otf" };
    public static readonly string[] RootFiles = { "mod.json", "README.md", "icon.png" };
    public static readonly string[] BundleRevisions = { "2022.3.62f2", "2022.3.62f2c1" };
    public static readonly string[] UiLangs = { "zh-cn", "en" };
    public static readonly string[] AdultBareStates = { "Naked", "Orgasm", "Ecstasy", "Peeing", "Futanari" };
    public static readonly string[] AdultPrefixes = { "Exposed_", "AdultToy_", "OwnsAdultToy_", "Action_Use" };

    public static string[] AllContentExts => ContentExts.Values.Where(v => v is not null).SelectMany(v => v!).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>包内一个文件（相对路径，已转小写）是否在白名单内：给了内容格式按该格式的表，否则按 plugins/ 的表。</summary>
    public static bool FileAllowed(string relLower, string[]? contentExts, string? fmt)
    {
        var name = relLower.Substring(relLower.LastIndexOf('/') + 1);
        if (fmt == "anim-replacer") return name == "animbundle" || name.EndsWith(".animbundle", StringComparison.Ordinal);
        var allowed = contentExts ?? PluginDirExts;
        return allowed.Contains(Path.GetExtension(name), StringComparer.Ordinal);
    }
}

public sealed class BundleCheck
{
    public bool HeaderOk;      // 签名与头部结构能解析
    public bool SizeOk;        // size 字段 = 文件大小（L13：不符算错误）
    public bool VersionOk;     // 格式版本 8 且引擎修订在册（L13：不符只算警告）
    public string Message = "";        // HeaderOk=false 时的原因
    public string SizeProblem = "";    // SizeOk=false 时的说明
    public string VersionProblem = ""; // VersionOk=false 时的说明
    public bool FullyOk => HeaderOk && SizeOk && VersionOk;
}

/// <summary>UnityFS bundle 头（签名 NUL 结尾 / uint32 BE 版本 / 两个 NUL 结尾字串 / int64 BE size）。</summary>
public static class BundleHeader
{
    private static readonly byte[] Signature = Encoding.ASCII.GetBytes("UnityFS\0");

    public static BundleCheck Check(string path)
    {
        var r = new BundleCheck();
        long size = new FileInfo(path).Length;
        byte[] head;
        using (var fs = File.OpenRead(path))
        {
            head = new byte[(int)Math.Min(512, size)];
            int n = 0;
            while (n < head.Length) { int k = fs.Read(head, n, head.Length - n); if (k <= 0) break; n += k; }
            if (n < head.Length) head = head[..n];
        }
        if (head.Length < 8 || !head.AsSpan(0, 8).SequenceEqual(Signature))
        { r.Message = "不是 UnityFS bundle（文件头签名不是 UnityFS）"; return r; }
        r.HeaderOk = true;
        int pos = 8;
        try
        {
            if (head.Length < pos + 4) throw new InvalidOperationException();
            uint version = BinaryPrimitives.ReadUInt32BigEndian(head.AsSpan(pos, 4)); pos += 4;
            var strs = new string[2];
            for (int i = 0; i < 2; i++)
            {
                int end = Array.IndexOf(head, (byte)0, pos);
                if (end < 0) throw new InvalidOperationException();
                strs[i] = Encoding.ASCII.GetString(head, pos, end - pos); pos = end + 1;
            }
            if (head.Length < pos + 8) throw new InvalidOperationException();
            long sizeField = BinaryPrimitives.ReadInt64BigEndian(head.AsSpan(pos, 8));
            // 负责人定案 L13：size 字段 ≠ 文件大小 = 错误（文件不完整或不是这个 bundle）；格式版本 / 引擎修订不符 = 警告（可能是别的 Unity 版本打的）
            r.SizeOk = sizeField == size;
            if (!r.SizeOk) r.SizeProblem = "size 字段 " + sizeField + " ≠ 文件大小 " + size;
            var ver = new List<string>();
            if (version != 8) ver.Add("格式版本 " + version + " ≠ 8");
            if (!PackTables.BundleRevisions.Contains(strs[1], StringComparer.Ordinal)) ver.Add("引擎修订 '" + strs[1] + "' 不在 " + string.Join("/", PackTables.BundleRevisions));
            r.VersionOk = ver.Count == 0;
            r.VersionProblem = string.Join("；", ver);
            var all = new List<string>();
            if (!r.SizeOk) all.Add(r.SizeProblem);
            all.AddRange(ver);
            r.Message = all.Count == 0 ? "UnityFS v" + version + " " + strs[1] : string.Join("；", all);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException or DecoderFallbackException)
        { r.HeaderOk = false; r.Message = "bundle 头无法解析"; }
        return r;
    }
}

public sealed class PngCheck { public bool Ok; public int Width; public int Height; public string Message = ""; }

/// <summary>icon.png 的结构级解码检查：签名、IHDR 在首、逐块 CRC、以 IEND 收尾。像素级解码不做（无 NuGet 依赖）。</summary>
public static class PngStructure
{
    private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[i] = c;
        }
        return t;
    }

    private static uint Crc32(byte[] data, int off, int len)
    {
        uint c = 0xFFFFFFFFu;
        for (int i = off; i < off + len; i++) c = CrcTable[(c ^ data[i]) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }

    public static PngCheck Check(string path)
    {
        var r = new PngCheck();
        byte[] raw;
        try { raw = File.ReadAllBytes(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { r.Message = "无法读取：" + ex.Message; return r; }
        if (raw.Length < 33 || !raw.AsSpan(0, 8).SequenceEqual(Signature)) { r.Message = "文件头不是 PNG 签名"; return r; }
        int pos = 8;
        bool first = true, iend = false;
        while (pos + 12 <= raw.Length)
        {
            uint len = BinaryPrimitives.ReadUInt32BigEndian(raw.AsSpan(pos, 4));
            string type = Encoding.ASCII.GetString(raw, pos + 4, 4);
            if (len > 0x7FFFFFFF || (long)pos + 12 + len > raw.Length) { r.Message = "块 " + type + " 被截断"; return r; }
            uint crc = BinaryPrimitives.ReadUInt32BigEndian(raw.AsSpan(pos + 8 + (int)len, 4));
            if (Crc32(raw, pos + 4, 4 + (int)len) != crc) { r.Message = "块 " + type + " 的 CRC 不符（文件损坏）"; return r; }
            if (first)
            {
                if (type != "IHDR" || len != 13) { r.Message = "首块不是 IHDR"; return r; }
                r.Width = (int)BinaryPrimitives.ReadUInt32BigEndian(raw.AsSpan(pos + 8, 4));
                r.Height = (int)BinaryPrimitives.ReadUInt32BigEndian(raw.AsSpan(pos + 12, 4));
                if (r.Width == 0 || r.Height == 0) { r.Message = "IHDR 的宽高为 0"; return r; }
                first = false;
            }
            pos += 12 + (int)len;
            if (type == "IEND") { iend = true; break; }
        }
        if (!iend) { r.Message = "没有以 IEND 块收尾（文件被截断）"; return r; }
        r.Ok = true;
        return r;
    }
}

/// <summary>BepInEx 6 SemVer 范围写法的轻量检查（mod-json-v1 §7），与 skill 校验器 check_version_range 同规则；返回问题描述或 null。</summary>
public static class VersionRangeSyntax
{
    private static readonly Regex RxToken = new(@"^(>=|<=|>|<|=|\^|~)?(\d+|x|X|\*)(?:\.(\d+|x|X|\*)){0,3}(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant);

    public static string? Check(string text)
    {
        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return "版本范围为空";
        foreach (var tok in tokens)
        {
            if (tok == "*" || tok == "x" || tok == "X") continue;
            var m = RxToken.Match(tok);
            if (!m.Success) return "条件 \"" + tok + "\" 无法解析（只支持 >= <= > < = ^ ~ 与 x/* 通配，多个条件用空格分隔）";
            var op = m.Groups[1].Value; var major = m.Groups[2].Value;
            if (op.Length > 0 && (major == "x" || major == "X" || major == "*")) return "条件 \"" + tok + "\"：运算符后面不能跟通配符";
        }
        return null;
    }
}
