# -*- coding: utf-8 -*-
"""doctor.py —— 第 0 步自检：按 skill-toolchain-v1 §4 的表检查工具链，再检查 skill 自身完整性。

用法：
    python <skill目录>/scripts/doctor.py [--tier base|plugin|costume] [--game-dir <游戏目录>] [--workdir <输出目录>] [--human]

stdout 输出 JSON：{ok, tier, checks[{id, name, status(有|缺|跳过), required, detail, hint, fix?}], missing[]}；
--human 改为逐行文字。退出码：0 = 本 tier 必需项齐全；1 = 有缺项。
只检查、只给安装指引，绝不自动安装：缺 jsonschema 时给出 fix.windows / fix.posix 两条可直接执行的命令
（在 --workdir 或当前目录建虚拟环境 .venv 并装 jsonschema；--workdir 缺省取当前目录），由代理或用户自己执行。
"""
from __future__ import annotations

import argparse
import glob
import json
import os
import re
import subprocess
import sys

sys.dont_write_bytecode = True  # 导入同目录模块时不写 __pycache__
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from packutil import SKILL_VERSION, skill_dir  # noqa: E402

TIER_LABEL = {"base": "第一层（任务 / 翻译 / 贴图）", "plugin": "第二层（含插件工程）", "costume": "第三层（含服装建模）"}


def run_cmd(args: list[str], timeout: int = 20) -> str | None:
    try:
        proc = subprocess.run(args, capture_output=True, text=True, timeout=timeout, encoding="utf-8", errors="replace")
    except (OSError, subprocess.SubprocessError):
        return None
    return proc.stdout if proc.returncode == 0 else (proc.stdout or proc.stderr)


def check_python() -> dict:
    v = sys.version_info
    ok = v >= (3, 12)
    return {"id": "python", "name": "Python ≥ 3.12", "status": "有" if ok else "缺", "required": True,
            "detail": f"{sys.version.split()[0]}（{sys.executable}）",
            "hint": "" if ok else "安装 Python 3.12+（python.org 或 Microsoft Store），并用它运行本 skill 的脚本"}


def venv_fix_commands(workdir: str) -> dict:
    """缺 jsonschema 时的两条修复命令：在 workdir（缺省当前目录）建虚拟环境 .venv 并安装。用当前解释器建，保证命令可直接执行。"""
    wd = os.path.abspath(workdir or os.getcwd())
    posix_wd = wd.replace("\\", "/")
    return {
        "windows": f'"{sys.executable}" -m venv "{wd}\\.venv" && "{wd}\\.venv\\Scripts\\python.exe" -m pip install jsonschema',
        "posix": f'"{sys.executable}" -m venv "{posix_wd}/.venv" && "{posix_wd}/.venv/bin/python" -m pip install jsonschema',
    }


def check_jsonschema(workdir: str | None = None) -> dict:
    try:
        import jsonschema  # noqa: F401
        from importlib.metadata import version
        ver = version("jsonschema")
    except Exception:
        fix = venv_fix_commands(workdir or "")
        venv_dir = os.path.join(os.path.abspath(workdir or os.getcwd()), ".venv")
        return {"id": "jsonschema", "name": "jsonschema（校验 mod.json）", "status": "缺", "required": True,
                "detail": "import jsonschema 失败",
                "hint": f"在输出目录建虚拟环境再装（不要装到全局 Python、不要改系统设置）：Windows 执行 fix.windows，"
                        f"macOS / Linux 执行 fix.posix；虚拟环境位置 {venv_dir}；"
                        "装好后用该虚拟环境里的 python 重跑本脚本，直到本项为 有",
                "fix": fix}
    return {"id": "jsonschema", "name": "jsonschema（校验 mod.json）", "status": "有", "required": True,
            "detail": f"jsonschema {ver}", "hint": ""}


def check_dotnet() -> dict:
    out = run_cmd(["dotnet", "--list-sdks"])
    sdks = re.findall(r"^(\d+)\.(\d+)\.\d+", out or "", re.M)
    ok = any(int(a) >= 6 for a, _ in sdks)
    return {"id": "dotnet", "name": ".NET SDK ≥ 6（编译插件）", "status": "有" if ok else "缺", "required": True,
            "detail": ("已装 SDK：" + ", ".join(f"{a}.{b}" for a, b in sdks)) if sdks else "找不到 dotnet 命令或没有 SDK",
            "hint": "" if ok else "安装 .NET 6 SDK 或更新版本（dotnet.microsoft.com/download），插件工程目标 net6.0"}


def check_interop(game_dir: str | None) -> dict:
    if not game_dir:
        return {"id": "interop", "name": "BepInEx/interop 目录（插件编译引用）", "status": "缺", "required": True,
                "detail": "未指定游戏目录", "hint": "先在已改装的游戏副本上运行一次 BepInEx（会生成 BepInEx/interop），再 doctor.py --game-dir <该副本目录>"}
    interop = os.path.join(game_dir, "BepInEx", "interop")
    core = os.path.join(game_dir, "BepInEx", "core")
    dlls = glob.glob(os.path.join(interop, "*.dll"))
    if os.path.isdir(interop) and dlls and os.path.isdir(core):
        return {"id": "interop", "name": "BepInEx/interop 目录（插件编译引用）", "status": "有", "required": True,
                "detail": f"{len(dlls)} 个 interop 程序集：{interop}", "hint": ""}
    return {"id": "interop", "name": "BepInEx/interop 目录（插件编译引用）", "status": "缺", "required": True,
            "detail": f"{game_dir} 下没有 BepInEx/interop/*.dll 或 BepInEx/core",
            "hint": "先在该副本上运行一次 BepInEx 生成 interop；或用 --game-dir 指向正确的已改装副本"}


def check_blender() -> dict:
    exe = None
    for pat in (r"C:/Program Files/Blender Foundation/Blender*/blender.exe",):
        hits = sorted(glob.glob(pat))
        if hits:
            exe = hits[-1]
            break
    out = run_cmd([exe, "--version"]) if exe else run_cmd(["blender", "--version"])
    m = re.search(r"Blender (\d+\.\d+)", out or "")
    ok = m is not None
    return {"id": "blender", "name": "Blender（服装 tier 导出 GLB）", "status": "有" if ok else "缺", "required": True,
            "detail": f"Blender {m.group(1)}" if ok else "PATH 与 Program Files 里都没找到 blender",
            "hint": "" if ok else "安装 Blender 3.x 或更新（blender.org）；只有服装 tier 需要"}


def check_skill_self() -> list[dict]:
    """skill 自身完整性：这些不是工具链，但第 0 步顺手确认，避免带着坏掉的 skill 开工。"""
    checks: list[dict] = []
    root = skill_dir()
    skill_md = os.path.join(root, "SKILL.md")
    try:
        text = open(skill_md, encoding="utf-8").read()
        lines = text.count("\n") + (0 if text.endswith("\n") else 1)
        fm = re.match(r"^---\n(.*?)\n---\n", text, re.S)
        name = re.search(r"^name:\s*(\S+)\s*$", fm.group(1), re.M) if fm else None
        desc = re.search(r"^description:\s*(.+?)\s*$", fm.group(1), re.M) if fm else None
        problems = []
        if lines > 300:
            problems.append(f"SKILL.md 有 {lines} 行，超过 300")
        if not name:
            problems.append("SKILL.md frontmatter 缺少 name")
        elif name.group(1) != os.path.basename(root):
            problems.append(f"frontmatter name={name.group(1)!r} 与目录名 {os.path.basename(root)!r} 不一致")
        if not desc:
            problems.append("SKILL.md frontmatter 缺少 description")
        elif len(desc.group(1)) > 500:
            problems.append(f"description 有 {len(desc.group(1))} 字符，超过 500")
        checks.append({"id": "skill.skill-md", "name": "SKILL.md（≤300 行、name=目录名、description ≤500 字符）",
                       "status": "有" if not problems else "缺", "required": True,
                       "detail": f"{lines} 行；description {len(desc.group(1)) if desc else 0} 字符" if not problems else "；".join(problems),
                       "hint": "" if not problems else "修正 SKILL.md：frontmatter 只写 name 与 description，name 与 skill 目录同名，description 不超过 500 字符，正文不超过 300 行"})
    except OSError as exc:
        checks.append({"id": "skill.skill-md", "name": "SKILL.md", "status": "缺", "required": True, "detail": str(exc), "hint": "skill 目录不完整，重新检出"})
    # 脚本可编译
    bad = []
    scripts = sorted(glob.glob(os.path.join(root, "scripts", "*.py")))
    for f in scripts:
        try:
            _syntax_ok(f)
        except (SyntaxError, ValueError) as exc:  # compile() 只报语法错误，不写 __pycache__
            bad.append(os.path.basename(f))
    checks.append({"id": "skill.scripts", "name": "scripts/*.py 可编译", "status": "有" if scripts and not bad else "缺", "required": True,
                   "detail": f"{len(scripts)} 个脚本" + (f"；语法错误：{', '.join(bad)}" if bad else ""), "hint": "修正语法错误" if bad else ""})
    # log-lines.json 与 schema 副本
    ll = os.path.join(root, "references", "log-lines.json")
    try:
        json.load(open(ll, encoding="utf-8"))
        checks.append({"id": "skill.log-lines", "name": "references/log-lines.json 可解析", "status": "有", "required": True, "detail": ll, "hint": ""})
    except (OSError, ValueError) as exc:
        checks.append({"id": "skill.log-lines", "name": "references/log-lines.json 可解析", "status": "缺", "required": True, "detail": str(exc), "hint": "修正 log-lines.json"})
    bundled = os.path.join(root, "scripts", "schema", "mod-json-v1.schema.json")
    repo = os.path.normpath(os.path.join(root, "..", "..", "..", "schemas", "mod-json", "v1.schema.json"))
    try:
        b = open(bundled, "rb").read()
        json.loads(b.decode("utf-8"))
        same = os.path.isfile(repo) and open(repo, "rb").read() == b
        checks.append({"id": "skill.schema", "name": "scripts/schema 副本可解析且与仓库 schemas/mod-json/v1.schema.json 一致",
                       "status": "有" if same else "缺", "required": True,
                       "detail": "一致" if same else ("仓库里找不到 v1.schema.json（脱离仓库运行时正常）" if not os.path.isfile(repo) else "副本与仓库 schema 不一致"),
                       "hint": "" if same else "scripts/schema/mod-json-v1.schema.json 与仓库 schemas/mod-json/v1.schema.json 不一致：以仓库文件为准覆盖副本；拿不到仓库文件就向维护者报告，不要手改 schema"})
    except (OSError, ValueError) as exc:
        checks.append({"id": "skill.schema", "name": "scripts/schema 副本", "status": "缺", "required": True, "detail": str(exc), "hint": "恢复 scripts/schema/mod-json-v1.schema.json"})
    return checks

def _syntax_ok(path):
    """只做语法编译，不写 __pycache__。"""
    compile(open(path, encoding="utf-8").read(), str(path), "exec")
    return True


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(prog="doctor.py", description="第 0 步自检：工具链 + skill 完整性（只检查，不安装）")
    parser.add_argument("--tier", choices=["base", "plugin", "costume"], default="base", help="本次要做哪一层（默认 base）")
    parser.add_argument("--game-dir", default=os.environ.get("SFM2_GAME_DIR"), help="已改装的游戏副本目录（plugin tier 需要；默认取环境变量 SFM2_GAME_DIR）")
    parser.add_argument("--workdir", default=None, help="输出目录：缺 jsonschema 时修复命令在这里建 .venv（缺省取当前目录）")
    parser.add_argument("--human", action="store_true", help="输出逐行文字而不是 JSON")
    args = parser.parse_args(argv)

    checks = [check_python(), check_jsonschema(args.workdir)]
    if args.tier in ("plugin", "costume"):
        checks.append(check_dotnet())
        checks.append(check_interop(args.game_dir))
    else:
        checks.append({"id": "dotnet", "name": ".NET SDK ≥ 6（编译插件）", "status": "跳过", "required": False, "detail": "plugin tier 才需要", "hint": ""})
        checks.append({"id": "interop", "name": "BepInEx/interop 目录（插件编译引用）", "status": "跳过", "required": False, "detail": "plugin tier 才需要", "hint": ""})
    if args.tier == "costume":
        checks.append(check_blender())
    else:
        checks.append({"id": "blender", "name": "Blender（服装 tier 导出 GLB）", "status": "跳过", "required": False, "detail": "costume tier 才需要", "hint": ""})
    checks.extend(check_skill_self())
    missing = [c for c in checks if c["required"] and c["status"] == "缺"]
    result = {"ok": not missing, "tier": args.tier, "tierLabel": TIER_LABEL[args.tier], "python": sys.executable,
              "workdir": os.path.abspath(args.workdir) if args.workdir else None,
              "validator": SKILL_VERSION, "checks": checks, "missing": [c["id"] for c in missing]}
    if args.human:
        print(f"自检（{TIER_LABEL[args.tier]}）：{'全部就绪' if not missing else f'缺 {len(missing)} 项'}")
        for c in checks:
            line = f"[{c['status']}] {c['name']} —— {c['detail']}"
            if c["status"] == "缺" and c["hint"]:
                line += f"。→ {c['hint']}"
            print(line)
            for os_name, cmd in (c.get("fix") or {}).items():
                print(f"    修复命令（{os_name}）：{cmd}")
    else:
        print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0 if not missing else 1


if __name__ == "__main__":
    sys.exit(main())
