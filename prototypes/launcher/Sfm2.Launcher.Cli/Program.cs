using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Sfm2.Launcher.Core;

namespace Sfm2.Launcher.Cli;

/// <summary>命令行入口：sfm2-launcher [--home <目录>] [--game <副本目录>] [--rules <rules.json>] &lt;命令&gt; [参数]</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        string? home = null, game = null, rules = null;
        var rest = new List<string>();
        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--home": home = args[++i]; break;
                    case "--game": game = args[++i]; break;
                    case "--rules": rules = args[++i]; break;
                    default: rest.Add(args[i]); break;
                }
            }
        }
        catch (IndexOutOfRangeException) { Console.WriteLine("[错误] 全局选项缺少值"); Console.WriteLine("RESULT: FAIL"); return 1; }

        if (rest.Count == 0) { PrintHelp(); Console.WriteLine("RESULT: FAIL"); return 1; }
        if (rest[0] is "help" or "--help" or "-h") { PrintHelp(); return 0; }
        if (rest[0] is "dllinfo") { return DllInfo(rest.Skip(1)); }
        if (home is null) { Console.WriteLine("[错误] 必须用 --home <目录> 指定启动器安装位置（mod 库与 state/ 所在目录）"); Console.WriteLine("RESULT: FAIL"); return 1; }

        try
        {
            var h = LauncherHome.Open(home, rules);
            if (game is not null) h.GameRoot = Path.GetFullPath(game);
            var svc = new LauncherService(h) { Confirm = q => { Console.Write(q + " "); return Console.ReadLine(); } };
            var cmd = rest[0];
            var a = rest.Skip(1).ToList();
            bool Flag(string f) => a.Remove(f);
            string? Opt(string name) { var i = a.IndexOf(name); if (i < 0) return null; var v = a[i + 1]; a.RemoveRange(i, 2); return v; }
            void Need(int n, string usage) { if (a.Count(x => !x.StartsWith("--")) < n) throw new LauncherException("用法：sfm2-launcher " + usage); }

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
                    if (baseline is null) throw new LauncherException("用法：sfm2-launcher restore-pristine --baseline <原版基线目录> [--yes] [--verify-hashes]");
                    o = svc.RestorePristine(baseline, Flag("--yes"), Flag("--verify-hashes"));
                    break;
                }
                default: throw new LauncherException("未知命令：" + cmd + "（help 看用法）");
            }
            foreach (var l in o.Lines) Console.WriteLine(l);
            foreach (var w in o.Warnings) Console.WriteLine("[警告] " + w);
            if (!o.Ok) { if (o.Error is not null) Console.WriteLine("[错误] " + o.Error); Console.WriteLine("RESULT: FAIL"); return 1; }
            Console.WriteLine(o.Blocked ? "RESULT: BLOCKED" : "RESULT: OK");
            return 0;
        }
        catch (LauncherException ex) { Console.WriteLine("[错误] " + ex.Message); Console.WriteLine("RESULT: FAIL"); return 1; }
        catch (Exception ex) { Console.WriteLine("[错误] INTERNAL " + ex); Console.WriteLine("RESULT: FAIL"); return 1; }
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
用法：sfm2-launcher [--home <目录>] [--game <游戏副本目录>] [--rules <rules.json>] <命令> [参数]
  --home   启动器安装位置：mod 库 mods/ 与状态 state/ 都放在这里（必需）
  --game   一次性游戏副本目录；给一次后会记在 settings.json
命令：
  doctor                                           体检：权限、三个根、BepInEx、非受管数量
  import <包路径> [--yes]                          导入标准包（校验 mod.json 与 DLL 元数据，入库）
  enable <id> [--with-deps]                        启用；--with-deps = 一键启用库里已导入的依赖
  disable <id>                                     禁用（撤下链接）
  uninstall <id> [--yes]                           卸载（撤下 + 删库 + 删状态）
  list                                             受管 mod 与状态
  unmanaged                                        未接管清单：GUID / DLL 文件名 / 版本
  dllinfo <dll路径>...                             诊断：只读打印 DLL 里的 BepInPlugin / BepInDependency
  check                                            全量依赖与冲突检查
  remove-all [--yes]                               撤下全部 mod（只删自建链接与自建目录）
  restore-pristine --baseline <原版基线目录> [--yes] [--verify-hashes]
                                                   还原纯原版：对照基线列出多余条目，逐项确认后删除
输出标签：[OK] [信息] [提示] [警告] [错误] [无法生效] [待确认]；末行 RESULT: OK|BLOCKED|FAIL；退出码 0/1");
    }
}
