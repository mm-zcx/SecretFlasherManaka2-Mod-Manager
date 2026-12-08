using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Sfm2.Launcher.Core;

namespace Sfm2.Launcher.Cli;

/// <summary>命令行入口：sfm2-launcher [--home <目录>] [--game <副本目录>] [--game-version <版本>] [--rules <rules.json>] &lt;命令&gt; [参数]</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        string? home = null, game = null, gameVersion = null, rules = null, schema = null;
        var rest = new List<string>();
        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--home": home = args[++i]; break;
                    case "--game": game = args[++i]; break;
                    case "--game-version": gameVersion = args[++i]; break;
                    case "--rules": rules = args[++i]; break;
                    case "--schema": schema = args[++i]; break;
                    default: rest.Add(args[i]); break;
                }
            }
        }
        catch (IndexOutOfRangeException) { Console.WriteLine("[错误] TOOL E_TOOL_ARGS 全局选项缺少值"); Console.WriteLine("RESULT: TOOL_FAIL"); return 2; }

        if (rest.Count == 0) { PrintHelp(); Console.WriteLine("[错误] TOOL E_TOOL_ARGS 没有给命令"); Console.WriteLine("RESULT: TOOL_FAIL"); return 2; }
        if (rest[0] is "help" or "--help" or "-h") { PrintHelp(); return 0; }
        if (rest[0] is "dllinfo") { return DllInfo(rest.Skip(1)); }
        if (rest[0] is "schemadump") { return SchemaDump(rest.Skip(1), schema); }
        if (home is null) { Console.WriteLine("[错误] TOOL E_TOOL_ARGS 必须用 --home <目录> 指定启动器安装位置（mod 库与 state/ 所在目录）"); Console.WriteLine("RESULT: TOOL_FAIL"); return 2; }

        try
        {
            var h = LauncherHome.Open(home, rules);
            if (game is not null) h.GameRoot = Path.GetFullPath(game);
            var svc = new LauncherService(h) { Confirm = q => { Console.Write(q + " "); return Console.ReadLine(); }, SchemaPath = schema };
            if (gameVersion is not null) svc.GameVersion = gameVersion; // 没给就沿用环境变量 SFM2_GAME_VERSION，再没有就是空
            var cmd = rest[0];
            var a = rest.Skip(1).ToList();
            bool Flag(string f) => a.Remove(f);
            string? Opt(string name) { var i = a.IndexOf(name); if (i < 0 || i + 1 >= a.Count) return null; var v = a[i + 1]; a.RemoveRange(i, 2); return v; }
            void Need(int n, string usage) { if (a.Count(x => !x.StartsWith("--")) < n) throw new LauncherException("E_TOOL_ARGS", "用法：sfm2-launcher " + usage); }

            Outcome o;
            switch (cmd)
            {
                case "doctor": o = svc.Doctor(); break;
                case "import": Need(1, "import <包路径> [--yes]"); o = svc.Import(a[0], Flag("--yes")); break;
                case "enable": Need(1, "enable <id> [--with-deps]"); o = svc.Enable(a[0], Flag("--with-deps")); break;
                case "disable": Need(1, "disable <id>"); o = svc.Disable(a[0]); break;
                case "uninstall": Need(1, "uninstall <id> [--yes]"); o = svc.Uninstall(a[0], Flag("--yes")); break;
                case "list": o = svc.List(); break;
                case "unmanaged": o = svc.Unmanaged(); break;
                case "check": o = svc.Check(); break;
                case "remove-all": o = svc.RemoveAll(Flag("--yes")); break;
                case "restore-pristine":
                {
                    var baseline = Opt("--baseline");
                    if (baseline is null) throw new LauncherException("E_TOOL_ARGS", "用法：sfm2-launcher restore-pristine --baseline <原版基线目录> [--yes] [--verify-hashes]");
                    o = svc.RestorePristine(baseline, Flag("--yes"), Flag("--verify-hashes"));
                    break;
                }
                default: throw new LauncherException("E_TOOL_ARGS", "未知命令：" + cmd + "（help 看用法）");
            }
            foreach (var l in o.Lines) Console.WriteLine(l);
            foreach (var w in o.Warnings) Console.WriteLine("[警告] " + w);
            if (o.ToolFailure is not null) { Console.WriteLine("[错误] TOOL " + o.ToolFailure.Code + " " + o.ToolFailure.Message); Console.WriteLine("RESULT: TOOL_FAIL"); return 2; }
            if (!o.Ok) { if (o.Error is not null) Console.WriteLine("[错误] " + o.Error); Console.WriteLine("RESULT: FAIL"); return 1; }
            // 退出码（crosscheck-v1 L7 定案）：0 成功 / 1 有错误 / 2 工具自身失败 / 3 阻断（依赖不满足、未部署）
            Console.WriteLine(o.Blocked ? "RESULT: BLOCKED" : "RESULT: OK");
            return o.Blocked ? 3 : 0;
        }
        catch (LauncherException ex) { Console.WriteLine("[错误] TOOL " + (ex.Code is null ? "" : ex.Code + " ") + ex.Message); Console.WriteLine("RESULT: TOOL_FAIL"); return 2; }
        catch (Exception ex) { Console.WriteLine("[错误] INTERNAL " + ex); Console.WriteLine("RESULT: TOOL_FAIL"); return 2; }
    }

    /// <summary>诊断：打印 JSON Schema 库对某个 mod.json 的原始判定（实例位置 | schema 内位置 | 关键字 | 原话），用来核对 SchemaValidator 的过滤规则。只读。</summary>
    private static int SchemaDump(IEnumerable<string> paths, string? schema)
    {
        var list = paths.ToList();
        if (list.Count == 0) { Console.WriteLine("[错误] TOOL E_TOOL_ARGS 用法：sfm2-launcher [--schema <v1.schema.json>] schemadump <mod.json>..."); Console.WriteLine("RESULT: TOOL_FAIL"); return 2; }
        try
        {
            var schemaPath = ManifestLoader.ResolveSchemaPath(schema);
            Console.WriteLine("[信息] SCHEMA path=" + schemaPath);
            foreach (var p in list)
            {
                var sj = StrictJsonReader.ReadFile(p, null);
                Console.WriteLine("[信息] FILE " + p + " read=" + (sj.Document is not null) + (sj.Problems.Count > 0 ? " problems=" + string.Join("；", sj.Problems) : ""));
                if (sj.Document is null) continue;
                foreach (var (loc, evalPath, kw, msg) in SchemaValidator.RawDetails(schemaPath, sj.Document.RootElement))
                    Console.WriteLine("DETAIL inst=" + (loc.Length == 0 ? "#" : loc) + " eval=" + (evalPath.Length == 0 ? "#" : evalPath) + " kw=" + kw + " :: " + msg);
                foreach (var x in SchemaValidator.Evaluate(schemaPath, sj.Document.RootElement)) Console.WriteLine("FINDING " + x);
            }
        }
        catch (LauncherException ex) { Console.WriteLine("[错误] TOOL " + (ex.Code is null ? "" : ex.Code + " ") + ex.Message); Console.WriteLine("RESULT: TOOL_FAIL"); return 2; }
        Console.WriteLine("RESULT: OK");
        return 0;
    }

    /// <summary>诊断：只读打印 DLL 里读到的插件元数据（不加载、不执行）。</summary>
    private static int DllInfo(IEnumerable<string> paths)
    {
        bool anyFail = false;
        foreach (var p in paths)
        {
            if (!File.Exists(p)) { Console.WriteLine("[错误] DLLINFO_NOT_FOUND path=" + p); anyFail = true; continue; }
            var d = SrmMetadataReader.Describe(p);
            foreach (var l in d.Lines) Console.WriteLine(l);
            if (!d.Ok) anyFail = true;
        }
        Console.WriteLine(anyFail ? "RESULT: FAIL" : "RESULT: OK");
        return anyFail ? 1 : 0;
    }

    private static void PrintHelp()
    {
        Console.WriteLine(@"SFM2 启动器原型（命令行）
用法：sfm2-launcher [--home <目录>] [--game <游戏副本目录>] [--game-version <版本>] [--rules <rules.json>] [--schema <v1.schema.json>] <命令> [参数]
  --home   启动器安装位置：mod 库 mods/ 与状态 state/ 都放在这里（必需）
  --game   一次性游戏副本目录；给一次后会记在 settings.json
  --game-version 本机游戏版本，只用于 gameVersions 提示（也可用环境变量 SFM2_GAME_VERSION）；都不给 = 不比对
  --schema mod.json 的 JSON Schema（仓库 schemas/mod-json/v1.schema.json）；不写则用程序目录下拷贝的那份
命令：
  doctor                                           体检：权限、三个根、BepInEx、非受管数量、本机游戏版本
  import <包路径> [--yes]                          导入标准包（校验 mod.json 与 DLL 元数据，入库）
  enable <id> [--with-deps]                        启用；--with-deps = 一键启用库里已导入的依赖
  disable <id>                                     禁用（撤下链接）
  uninstall <id> [--yes]                           卸载（撤下 + 删库 + 删状态）
  list                                             受管 mod 与状态
  unmanaged                                        未接管清单：GUID / DLL 文件名 / 版本
  dllinfo <dll路径>...                             诊断：只读打印 DLL 里的 BepInPlugin / BepInDependency
  schemadump <mod.json>...                         诊断：打印 Schema 库的原始判定与过滤后的错误码（不需要 --home）
  check                                            全量依赖与冲突检查
  remove-all [--yes]                               撤下全部 mod（只删自建链接与自建目录）
  restore-pristine --baseline <原版基线目录> [--yes] [--verify-hashes]
                                                   还原纯原版：对照基线列出多余条目，逐项确认后删除
输出标签：[OK] [信息] [提示] [警告] [错误] [无法生效] [待确认]；末行 RESULT: OK|BLOCKED|FAIL|TOOL_FAIL
退出码：0 成功 / 1 有错误（校验不过、被拒绝） / 2 工具自身失败（E_TOOL_ARGS 用法错、E_TOOL_ENV 游戏目录不存在、E_TOOL_SCHEMA Schema 找不到或读不出、E_TOOL_IO 读 mod.json 时系统 I/O 失败、内部异常） / 3 阻断（依赖不满足，未部署）");
    }
}
