using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Sfm2.Launcher.Core;

/// <summary>语义化版本（major.minor.patch[-pre][+build]），按 mod-json-v1 §3 的正则解析。</summary>
public sealed class SemanticVersion : IComparable<SemanticVersion>, IEquatable<SemanticVersion>
{
    public static readonly string Pattern =
        @"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)" +
        @"(?:-((?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*))*))?" +
        @"(?:\+([0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*))?$";

    private static readonly Regex Rx = new(Pattern, RegexOptions.CultureInvariant);

    public int Major { get; }
    public int Minor { get; }
    public int Patch { get; }
    public string? Pre { get; }
    public string? Build { get; }

    internal SemanticVersion(int major, int minor, int patch, string? pre, string? build)
    {
        Major = major; Minor = minor; Patch = patch; Pre = pre; Build = build;
    }

    public static bool IsWellFormed(string s) => s.Length <= 64 && Rx.IsMatch(s);

    public static bool TryParse(string s, [NotNullWhen(true)] out SemanticVersion? v)
    {
        v = null;
        if (!IsWellFormed(s)) return false;
        var m = Rx.Match(s);
        v = new SemanticVersion(
            int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
            int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
            int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
            m.Groups[4].Success ? m.Groups[4].Value : null,
            m.Groups[5].Success ? m.Groups[5].Value : null);
        return true;
    }

    public static SemanticVersion Parse(string s)
        => TryParse(s, out var v) ? v : throw new FormatException("不是合法的语义化版本: " + s);

    public int CompareTo(SemanticVersion? other)
    {
        if (other is null) return 1;
        if (Major != other.Major) return Major.CompareTo(other.Major);
        if (Minor != other.Minor) return Minor.CompareTo(other.Minor);
        if (Patch != other.Patch) return Patch.CompareTo(other.Patch);
        // 预发布：无 > 有；有则逐段比较（数字段按数值，文字段按 ASCII）
        if (Pre is null && other.Pre is null) return 0;
        if (Pre is null) return 1;
        if (other.Pre is null) return -1;
        var a = Pre.Split('.');
        var b = other.Pre.Split('.');
        int n = Math.Max(a.Length, b.Length);
        for (int i = 0; i < n; i++)
        {
            if (i >= a.Length) return -1;
            if (i >= b.Length) return 1;
            bool an = char.IsDigit(a[i][0]), bn = char.IsDigit(b[i][0]);
            if (an && bn)
            {
                var c = long.Parse(a[i], CultureInfo.InvariantCulture).CompareTo(long.Parse(b[i], CultureInfo.InvariantCulture));
                if (c != 0) return c;
            }
            else if (an != bn) return an ? -1 : 1;
            else
            {
                var c = string.CompareOrdinal(a[i], b[i]);
                if (c != 0) return c;
            }
        }
        return 0;
    }

    public bool Equals(SemanticVersion? other) => other is not null && CompareTo(other) == 0;
    public override bool Equals(object? obj) => Equals(obj as SemanticVersion);
    public override int GetHashCode() => HashCode.Combine(Major, Minor, Patch, Pre);
    public override string ToString()
    {
        var s = Major + "." + Minor + "." + Patch;
        if (Pre is not null) s += "-" + Pre;
        if (Build is not null) s += "+" + Build;
        return s;
    }

    /// <summary>把 "1.2" / "1" / "1.2.3" / "1.2.*" 这类带通配的部分版本补全；缺省位视为通配。</summary>
    internal static bool TryParsePartial(string s, out SemanticVersion v, out bool majorWild, out bool minorWild, out bool patchWild)
    {
        v = null!;
        majorWild = minorWild = patchWild = false;
        var parts = s.Split('.');
        if (parts.Length > 3) return false;
        int[] nums = new int[3];
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p == "*" || p == "x" || p == "X") { for (int j = i; j < 3; j++) nums[j] = 0; if (i == 0) majorWild = true; else if (i == 1) minorWild = true; else patchWild = true; continue; }
            if (p.Length == 0 || !int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out nums[i])) return false;
        }
        if (parts.Length == 0) return false;
        if (parts.Length == 1) { minorWild = true; patchWild = true; }
        else if (parts.Length == 2) { patchWild = true; }
        v = new SemanticVersion(nums[0], nums[1], nums[2], null, null);
        return true;
    }
}

/// <summary>
/// SemVer 范围（空格分隔 = 全部满足）。裸版本 = 精确匹配；支持 ^ ~ &gt;= &gt; &lt;= &lt; = 与 1.2.* / x 通配。
/// 预发布规则（沿用 node-semver）：带预发布的版本只能被「同一 major.minor.patch 且自身带预发布」的比较子或精确匹配满足。
/// </summary>
public sealed class VersionRange
{
    public static readonly VersionRange Any = new(Array.Empty<Comparator>(), "*");
    public static readonly string Pattern = @"^[0-9A-Za-z.^~<>=*x \t-]+$";

    private readonly Comparator[] _comparators;
    public string Text { get; }

    private VersionRange(Comparator[] comparators, string text) { _comparators = comparators; Text = text; }

    public bool IsAny => _comparators.Length == 0;

    public static bool IsWellFormed(string s) => s.Length <= 100 && Regex.IsMatch(s, Pattern, RegexOptions.CultureInvariant);

    public static bool TryParse(string s, [NotNullWhen(true)] out VersionRange? range, [NotNullWhen(false)] out string? error)
    {
        range = null; error = null;
        if (!IsWellFormed(s)) { error = "版本范围含有不允许的字符: " + s; return false; }
        if (string.IsNullOrWhiteSpace(s)) { range = Any; return true; }
        var list = new List<Comparator>();
        foreach (var tok in s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Comparator.TryParse(tok, out var c, out error)) { error = "无法解析版本范围「" + tok + "」: " + error; return false; }
            list.Add(c);
        }
        range = new VersionRange(list.ToArray(), s);
        return true;
    }

    public bool IsSatisfiedBy(SemanticVersion v)
    {
        foreach (var c in _comparators)
            if (!c.IsSatisfiedBy(v)) return false;
        return true;
    }

    public override string ToString() => Text;

    private abstract class Comparator
    {
        public abstract bool IsSatisfiedBy(SemanticVersion v);

        public static bool TryParse(string tok, [NotNullWhen(true)] out Comparator? c, [NotNullWhen(false)] out string? error)
        {
            c = null; error = null;
            string body = tok; Kind op;
            if (tok.StartsWith(">=", StringComparison.Ordinal)) { op = Kind.Gte; body = tok[2..]; }
            else if (tok.StartsWith("<=", StringComparison.Ordinal)) { op = Kind.Lte; body = tok[2..]; }
            else if (tok.StartsWith('>')) { op = Kind.Gt; body = tok[1..]; }
            else if (tok.StartsWith('<')) { op = Kind.Lt; body = tok[1..]; }
            else if (tok.StartsWith('=')) { op = Kind.Exact; body = tok[1..]; }
            else if (tok.StartsWith('^')) { op = Kind.Caret; body = tok[1..]; }
            else if (tok.StartsWith('~')) { op = Kind.Tilde; body = tok[1..]; }
            else op = Kind.Exact;
            if (body is "*" or "x" or "X") { c = new Wild(); return true; }
            bool hasWild = body.Contains('*') || body.Contains('x') || body.Contains('X');
            if (!SemanticVersion.TryParsePartial(body, out var v, out var mw, out var nw, out var pw))
            { error = "版本号不合法"; return false; }
            if (hasWild)
            {
                if (op != Kind.Exact) { error = "通配不能与比较符混用"; return false; }
                SemanticVersion upper = mw ? new(v.Major + 1, 0, 0, null, null) : nw ? new(v.Major, v.Minor + 1, 0, null, null) : new(v.Major, v.Minor, v.Patch + 1, null, null);
                c = new And(new Cmp(Kind.Gte, v), new Cmp(Kind.Lt, upper));
                return true;
            }
            c = new Cmp(op, v) { MinorWild = nw || pw, PatchWild = pw };
            return true;
        }

        public enum Kind { Exact, Caret, Tilde, Gte, Gt, Lte, Lt }

        private sealed class Wild : Comparator
        {
            public override bool IsSatisfiedBy(SemanticVersion v) => true;
        }

        private sealed class And : Comparator
        {
            private readonly Comparator _lo, _hi;
            public And(Comparator lo, Comparator hi) { _lo = lo; _hi = hi; }
            public override bool IsSatisfiedBy(SemanticVersion v) => _lo.IsSatisfiedBy(v) && _hi.IsSatisfiedBy(v);
        }

        private sealed class Cmp : Comparator
        {
            private readonly Kind _op; private readonly SemanticVersion _ver;
            public bool MinorWild, PatchWild;
            public Cmp(Kind op, SemanticVersion ver) { _op = op; _ver = ver; }

            public override bool IsSatisfiedBy(SemanticVersion v)
            {
                switch (_op)
                {
                    case Kind.Exact:
                        // 裸版本 = 精确匹配；"1.2" 这种部分版本按 "1.2.x" 理解
                        if (MinorWild || PatchWild)
                            return v.Major == _ver.Major && (MinorWild || v.Minor == _ver.Minor) && (PatchWild || v.Patch == _ver.Patch) && v.Pre is null;
                        return v.Major == _ver.Major && v.Minor == _ver.Minor && v.Patch == _ver.Patch && string.Equals(v.Pre ?? "", _ver.Pre ?? "", StringComparison.Ordinal);
                    case Kind.Gte: return v.CompareTo(_ver) >= 0 && PreOk(v);
                    case Kind.Gt: return v.CompareTo(_ver) > 0 && PreOk(v);
                    case Kind.Lte: return v.CompareTo(_ver) <= 0 && PreOk(v);
                    case Kind.Lt: return v.CompareTo(_ver) < 0 && PreOk(v);
                    case Kind.Caret:
                        {
                            SemanticVersion upper = MinorWild ? new(_ver.Major + 1, 0, 0, null, null)
                                : _ver.Major != 0 ? new(_ver.Major + 1, 0, 0, null, null)
                                : _ver.Minor != 0 ? new(0, _ver.Minor + 1, 0, null, null)
                                : new(0, 0, _ver.Patch + 1, null, null);
                            return v.CompareTo(_ver) >= 0 && v.CompareTo(upper) < 0 && PreOk(v);
                        }
                    case Kind.Tilde:
                        {
                            SemanticVersion upper = MinorWild ? new(_ver.Major + 1, 0, 0, null, null) : new(_ver.Major, _ver.Minor + 1, 0, null, null);
                            return v.CompareTo(_ver) >= 0 && v.CompareTo(upper) < 0 && PreOk(v);
                        }
                    default: return false;
                }
            }

            private bool PreOk(SemanticVersion v)
            {
                if (v.Pre is null) return true;
                return _ver.Pre is not null && v.Major == _ver.Major && v.Minor == _ver.Minor && v.Patch == _ver.Patch;
            }
        }
    }
}
