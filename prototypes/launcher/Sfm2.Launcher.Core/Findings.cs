using System;
using System.Collections.Generic;
using System.Linq;

namespace Sfm2.Launcher.Core;

public enum Severity { Error, Warning, Note }

/// <summary>
/// 一条校验结论。Code 尽量与 skill 校验器同名（.agents/skills/sfm2-mod-kit/references/error-codes.md）；
/// 启动器独有的码见 README「错误码对照」。Location 是包内相对路径或 mod.json 指针（#/…），只给人看，不参与判定。
/// </summary>
public sealed class Finding
{
    public Severity Severity { get; }
    public string Code { get; }
    public string Location { get; }
    public string Message { get; }
    public Finding(Severity severity, string code, string location, string message)
    { Severity = severity; Code = code; Location = location; Message = message; }
    public bool IsError => Severity == Severity.Error;
    public override string ToString() => Code + (Location.Length == 0 ? "" : " " + Location) + " " + Message;
}

public static class FindingList
{
    public static bool HasErrors(this IEnumerable<Finding> fs) => fs.Any(f => f.IsError);
    public static IEnumerable<Finding> Errors(this IEnumerable<Finding> fs) => fs.Where(f => f.Severity == Severity.Error);
    public static IEnumerable<Finding> Warnings(this IEnumerable<Finding> fs) => fs.Where(f => f.Severity == Severity.Warning);
    public static IEnumerable<Finding> Notes(this IEnumerable<Finding> fs) => fs.Where(f => f.Severity == Severity.Note);
    public static IEnumerable<string> Codes(this IEnumerable<Finding> fs) => fs.Select(f => f.Code).Distinct(StringComparer.Ordinal);
}
