#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""test_cases.py —— 跑 schemas/mod-json/cases/ 用例集，逐个断言校验器输出符合 cases.json 的预期。

用法（在本文件所在目录下执行；工作目录可以是任何地方）：
    py -3.12 <skill目录>/scripts/test_cases.py [--cases <用例目录>] [--json] [--no-cli]

断言内容：
  1. cases.json 与 valid/ invalid/ 目录一一对应（目录都在清单里、清单里的目录都存在且含 mod.json）。
  2. kind=valid 的用例：ok=true，且 warnings / needsInGame 里必须出现 expect.warnings / expect.needsInGame 列出的码（允许别的项）；
     expect.notWarnings / expect.notNeedsInGame（可选）列出的码则一个都不许出现（「不发」方向，钉住修过的误报）。
  3. kind=invalid 的用例：ok=false，且 errors 的码集合恰等于 expect.errors（不多不少）。
  4. 打包进 skill 的 schema 副本与仓库 schemas/mod-json/v1.schema.json 一致（仓库存在时）。
  5. 命令行方式跑 3 个代表用例，外加六条工具自损自测（--no-cli 都跳过）：用例退出码 0/1、stdout 是 JSON、报告写在包目录之外；
     工具自损 = E_TOOL_ 前缀 = 退出码 2，输出里只有那一条工具码、不带任何校验结论：mod.json 读不了 → E_TOOL_IO（阶段 1h，L7 / C1），
     包目录不存在 → E_TOOL_PACK_DIR，环境变量 SFM2_MOD_JSON_SCHEMA 指的 schema 文件不存在 → E_TOOL_ENV，
     运行校验器的 Python 里没有 jsonschema → E_TOOL_JSONSCHEMA（后三条是阶段 1i）。
  6. 错误码登记表 references/error-codes.md（#3 定案 L15；阶段 1g 起是 skill 校验器与启动器共用的登记表）：
     skill 校验器会发出的每个码（validate_mod.py / mission_v1.py / judge_log.py 里的码字面量与动态前缀）都在表里，
     且发出方写的是 skill 或 两边；发出方写 skill / 两边 的码 skill 校验器都必须会发；发出方写「启动器」的码不比对
     （启动器那边的码以启动器源码为准，这项机检只比对 skill 脚本）。

退出码：0 全部通过；1 有失败；2 工具自身错误（找不到用例、清单损坏）。
"""
from __future__ import annotations

import argparse
import ast
import ctypes
import json
import os
import re
import shutil
import subprocess
import sys
sys.dont_write_bytecode = True  # 导入同目录模块时不写 __pycache__
import tempfile
from pathlib import Path
from typing import Any

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from packutil import Finding, SKILL_VERSION, skill_dir  # noqa: E402
from validate_mod import load_schema, validate_pack  # noqa: E402
from judge_log import judge as judge_log_lines  # noqa: E402


def default_cases_dir() -> Path:
    env = os.environ.get("SFM2_CASES_DIR")
    if env:
        return Path(env)
    return Path(skill_dir(), "..", "..", "..", "schemas", "mod-json", "cases").resolve()


def load_manifest(cases_dir: Path) -> tuple[dict[str, Any], list[str]]:
    problems: list[str] = []
    mpath = cases_dir / "cases.json"
    if not mpath.is_file():
        return {}, [f"缺少 {mpath}"]
    try:
        manifest = json.loads(mpath.read_text("utf-8"))
    except (OSError, ValueError) as exc:
        return {}, [f"cases.json 解析失败：{exc}"]
    if not isinstance(manifest.get("cases"), list) or not manifest["cases"]:
        return {}, ["cases.json 没有 cases 数组"]
    return manifest, problems


def check_dirs(cases_dir: Path, cases: list[dict[str, Any]]) -> list[str]:
    problems: list[str] = []
    listed = {c["dir"].replace(os.sep, "/") for c in cases}
    for sub in ("valid", "invalid"):
        root = cases_dir / sub
        if not root.is_dir():
            problems.append(f"缺少目录 {root}")
            continue
        for d in sorted(p for p in root.iterdir() if p.is_dir()):
            rel = f"{sub}/{d.name}"
            if rel not in listed:
                problems.append(f"目录 {rel} 不在 cases.json 里（每个用例目录都必须登记预期）")
    for c in cases:
        d = cases_dir / c["dir"]
        if not (d / "mod.json").is_file():
            problems.append(f"{c['dir']} 缺 mod.json")
        if c["dir"].split("/")[0] != c["kind"]:
            problems.append(f"{c['dir']} 的 kind={c['kind']} 与所在子目录不符")
        exp = c.get("expect")
        if not isinstance(exp, dict) or not isinstance(exp.get("ok"), bool):
            problems.append(f"{c['dir']} 的 expect 缺 ok")
        if not exp.get("ok") and not exp.get("errors"):
            problems.append(f"{c['dir']} 预期失败却没有列 errors")
        # 「不发」字段：只能是码列表、级别前缀要对、不能和同方向的「必须出现」列表自相矛盾
        for key, prefix, positive in (("notWarnings", "W_", "warnings"), ("notNeedsInGame", "N_", "needsInGame")):
            val = exp.get(key, [])
            if not isinstance(val, list) or not all(isinstance(w, str) for w in val):
                problems.append(f"{c['dir']} 的 expect.{key} 必须是码的数组")
                continue
            wrong = [w for w in val if not w.startswith(prefix)]
            if wrong:
                problems.append(f"{c['dir']} 的 expect.{key} 只能列 {prefix} 开头的码，实际 {wrong}")
            clash = [w for w in val if w in exp.get(positive, [])]
            if clash:
                problems.append(f"{c['dir']} 的 expect.{key} 与 expect.{positive} 同时列了 {clash}")
    return problems


def judge_case(result: dict, case: dict[str, Any]) -> list[str]:
    exp = case["expect"]
    problems: list[str] = []
    got_errors = sorted({f["code"] for f in result["errors"]})
    got_warnings = {f["code"] for f in result["warnings"]}
    if result["ok"] != exp["ok"]:
        problems.append(f"ok 应为 {exp['ok']}，实际 {result['ok']}")
    want_errors = sorted(exp.get("errors", []))
    if got_errors != want_errors:
        problems.append(f"errors 应为 {want_errors}，实际 {got_errors}")
    missing = [w for w in exp.get("warnings", []) if w not in got_warnings]
    if missing:
        problems.append(f"缺少应有的警告 {missing}")
    got_needs = {n["code"] for n in result.get("needsInGame", [])}
    missing_n = [n for n in exp.get("needsInGame", []) if n not in got_needs]
    if missing_n:
        problems.append(f"缺少应有的 needsInGame 条目 {missing_n}")
    # 「不发」方向（可选）：列出的码出现任何一个都算失败——must-include 发现不了「多发」，这里补上
    for key, got, label in (("notWarnings", got_warnings, "警告"), ("notNeedsInGame", got_needs, "needsInGame 条目")):
        unwanted = [w for w in exp.get(key, []) if w in got]
        if unwanted:
            problems.append(f"出现了不该出现的{label} {unwanted}")
    return problems


def run_cli(cases_dir: Path, picks: list[dict[str, Any]]) -> list[dict[str, Any]]:
    """用子进程按真实命令行跑 3 个用例：验证退出码、stdout JSON、报告落在包目录之外。"""
    out = []
    with tempfile.TemporaryDirectory(prefix="sfm2-cases-") as tmp:
        report_dir = Path(tmp) / "reports"
        for case in picks:
            proc = subprocess.run(
                [sys.executable, str(HERE / "validate_mod.py"), str(cases_dir / case["dir"]),
                 "--report-dir", str(report_dir)],
                capture_output=True, text=True, encoding="utf-8", env={**os.environ, "PYTHONIOENCODING": "utf-8"})
            row: dict[str, Any] = {"id": case["id"], "exitCode": proc.returncode, "problems": []}
            want_exit = 0 if case["expect"]["ok"] else 1
            if proc.returncode != want_exit:
                row["problems"].append(f"退出码应为 {want_exit}，实际 {proc.returncode}；stderr={proc.stderr.strip()[:300]}")
            try:
                data = json.loads(proc.stdout)
                row["ok"] = data["ok"]
                if data["ok"] != case["expect"]["ok"]:
                    row["problems"].append("stdout JSON 的 ok 与预期不符")
                for key in ("errors", "warnings", "needsInGame", "checksRun"):
                    if key not in data:
                        row["problems"].append(f"stdout JSON 缺字段 {key}")
                rep = data.get("report") or {}
                for key in ("json", "markdown"):
                    p = rep.get(key)
                    if not p or not Path(p).is_file():
                        row["problems"].append(f"报告文件 {key} 未写出：{p}")
                    elif Path(cases_dir / case["dir"]).resolve() in Path(p).resolve().parents:
                        row["problems"].append(f"报告写进了包目录：{p}")
            except ValueError as exc:
                row["problems"].append(f"stdout 不是 JSON：{exc}；stdout={proc.stdout[:200]!r}")
            out.append(row)
    return out


def make_unreadable(path: Path) -> Any:
    """把文件弄成「别的进程读不了」，返回用完要调用的放掉函数（Windows：独占句柄；POSIX：chmod 0）。弄不成时抛 OSError。"""
    if os.name == "nt":
        from ctypes import wintypes

        k32 = ctypes.WinDLL("kernel32", use_last_error=True)
        k32.CreateFileW.argtypes = (wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD, wintypes.LPVOID,
                                    wintypes.DWORD, wintypes.DWORD, wintypes.HANDLE)
        k32.CreateFileW.restype = wintypes.HANDLE
        k32.CloseHandle.argtypes = (wintypes.HANDLE,)
        handle = k32.CreateFileW(str(path), 0x80000000, 0, None, 3, 0, None)  # GENERIC_READ，不共享，OPEN_EXISTING
        if handle in (None, 0xFFFFFFFFFFFFFFFF, 0xFFFFFFFF):
            raise OSError(ctypes.get_last_error(), "CreateFileW 拿不到独占句柄")
        return lambda: k32.CloseHandle(handle)
    os.chmod(path, 0)
    try:
        with open(path, "rb"):
            pass
    except OSError:
        return lambda: os.chmod(path, 0o644)
    os.chmod(path, 0o644)
    raise OSError("chmod 0 之后文件仍然读得了（root？）")


def check_tool_failure(proc: subprocess.CompletedProcess, code: str, row: dict[str, Any]) -> None:
    """工具自损的输出形状（阶段 1i：E_TOOL_ 前缀 = 工具自损 = 退出码 2）：退出码 2；stdout 是 ok=false 的 JSON，
    errors 里只有这一条工具码、不带任何校验结论；不写报告；validator.version 与 SKILL_VERSION 一致。"""
    if proc.returncode != 2:
        row["problems"].append("退出码应为 2（工具自损），实际 " + str(proc.returncode))
    try:
        data = json.loads(proc.stdout)
    except ValueError as exc:
        row["problems"].append("stdout 不是 JSON：" + str(exc) + "；stdout=" + repr(proc.stdout[:200]))
        return
    if data.get("ok") is not False:
        row["problems"].append("stdout JSON 的 ok 应为 false")
    found = [(e.get("code"), e.get("severity")) for e in data.get("errors") or []]
    if found != [(code, "error")]:
        row["problems"].append("errors 应只有 " + code + " 一条工具错误，实际 " + repr(found))
    for key in ("warnings", "needsInGame", "checksRun"):
        if data.get(key) != []:
            row["problems"].append("工具自损时 " + key + " 应为空，实际 " + repr(data.get(key)))
    if "report" in data:
        row["problems"].append("工具自损时不应写报告")
    if (data.get("validator") or {}).get("version") != SKILL_VERSION:
        row["problems"].append("工具自损输出的 validator.version 与 SKILL_VERSION 不一致")


def tool_env() -> dict[str, str]:
    """子进程的环境：统一 UTF-8；去掉 SFM2_MOD_JSON_SCHEMA，免得宿主环境里恰好设了它时自测互相干扰。"""
    return {k: v for k, v in os.environ.items() if k != "SFM2_MOD_JSON_SCHEMA"} | {"PYTHONIOENCODING": "utf-8"}


def run_tool_pack_dir() -> dict[str, Any]:
    """命令行自测（工具自损，阶段 1i）：包目录不存在时，validate_mod.py 必须以 E_TOOL_PACK_DIR、退出码 2 收场，
    且不带任何校验结论（阶段 1i 之前是校验错误、退出码 1）。"""
    row: dict[str, Any] = {"id": "tool-pack-dir-missing", "exitCode": None, "problems": []}
    with tempfile.TemporaryDirectory(prefix="sfm2-tool-packdir-") as tmp:
        proc = subprocess.run([sys.executable, str(HERE / "validate_mod.py"), str(Path(tmp) / "no-such-pack"), "--no-report"],
                              capture_output=True, text=True, encoding="utf-8", env=tool_env())
    row["exitCode"] = proc.returncode
    check_tool_failure(proc, "E_TOOL_PACK_DIR", row)
    return row


def run_tool_schema_input(cases_dir: Path, case: dict[str, Any], what: str) -> dict[str, Any]:
    """自测：schema 的来源由调用方给错（阶段 1i）。这些是工具自损：退出码 2，stdout 是 ok=false 加一条工具码，不带校验结论。
    what = "arg" → --schema 指的文件不存在，应发 E_TOOL_SCHEMA；
    what = "env" → 环境变量 SFM2_MOD_JSON_SCHEMA 指的文件不存在；"env-invalid" → 它指的文件不是合法的 schema；都应发 E_TOOL_ENV。"""
    row: dict[str, Any] = {"id": "tool-schema-" + what, "exitCode": None, "problems": []}
    code = "E_TOOL_SCHEMA" if what == "arg" else "E_TOOL_ENV"
    with tempfile.TemporaryDirectory(prefix="sfm2-tool-schema-") as tmp:
        env = tool_env()
        path = Path(tmp) / "schema.json"
        if what == "env-invalid":
            path.write_text('{"required": 5}\n', encoding="utf-8")
        extra: list[str] = []
        if what == "arg":
            extra = ["--schema", str(Path(tmp) / "no-such-schema.json")]
        else:
            env["SFM2_MOD_JSON_SCHEMA"] = str(path)
        proc = subprocess.run([sys.executable, str(HERE / "validate_mod.py"), str(cases_dir / case["dir"]), "--no-report", *extra],
                              capture_output=True, text=True, encoding="utf-8", env=env)
    row["exitCode"] = proc.returncode
    check_tool_failure(proc, code, row)
    return row


def run_tool_jsonschema(cases_dir: Path, case: dict[str, Any]) -> dict[str, Any]:
    """命令行自测（工具自损，阶段 1i）：运行校验器的 Python 里没有 jsonschema 时（这里用一个一 import 就抛 ImportError 的
    假 jsonschema.py 挡在 PYTHONPATH 最前面），validate_mod.py 必须以 E_TOOL_JSONSCHEMA、退出码 2 收场，
    且不带任何校验结论（阶段 1i 之前报成 E_TOOL_SCHEMA）。"""
    row: dict[str, Any] = {"id": "tool-jsonschema-missing", "exitCode": None, "problems": []}
    with tempfile.TemporaryDirectory(prefix="sfm2-tool-jsonschema-") as tmp:
        root = Path(tmp)
        shutil.copytree(cases_dir / case["dir"], root / "pack")
        block = root / "block"
        block.mkdir()
        (block / "jsonschema.py").write_text("raise ImportError('self-test: jsonschema blocked')\n", encoding="utf-8")
        env = tool_env()
        env["PYTHONPATH"] = str(block) + os.pathsep + env.get("PYTHONPATH", "")
        proc = subprocess.run([sys.executable, str(HERE / "validate_mod.py"), str(root / "pack"), "--no-report"],
                              capture_output=True, text=True, encoding="utf-8", env=env)
    row["exitCode"] = proc.returncode
    check_tool_failure(proc, "E_TOOL_JSONSCHEMA", row)
    return row


def run_tool_io(cases_dir: Path, case: dict[str, Any]) -> dict[str, Any]:
    """命令行自测（工具自损，L7 / C1）：mod.json 被独占（Windows）或不可读（POSIX）时，validate_mod.py 必须按工具自损收场：
    stdout 是 ok=false 的 JSON，errors 里只有 E_TOOL_IO 这一条工具码、不带任何校验结论，退出码 2（不是 1）。
    所处环境弄不成「读不了」时（如 POSIX 下以 root 运行）记 skipped，不算失败。"""
    row: dict[str, Any] = {"id": "tool-io-locked", "exitCode": None, "problems": [], "skipped": None}
    with tempfile.TemporaryDirectory(prefix="sfm2-tool-io-") as tmp:
        pack = Path(tmp) / "pack"
        shutil.copytree(cases_dir / case["dir"], pack)
        try:
            release = make_unreadable(pack / "mod.json")
        except OSError as exc:
            row["skipped"] = "无法把 mod.json 弄成读不了：" + str(exc)
            return row
        try:
            proc = subprocess.run([sys.executable, str(HERE / "validate_mod.py"), str(pack), "--no-report"],
                                  capture_output=True, text=True, encoding="utf-8",
                                  env={**os.environ, "PYTHONIOENCODING": "utf-8"})
        finally:
            release()
        row["exitCode"] = proc.returncode
        check_tool_failure(proc, "E_TOOL_IO", row)
    return row


CODE_RE = re.compile(r"^[EWN]_[A-Z0-9]+(?:_[A-Z0-9]+)*$")  # 整串是码；以 _ 结尾的只是前缀
FAMILY_PREFIX_RE = re.compile(r"^[EWN]_[A-Z0-9]+_$")
EMITTERS = ("validate_mod.py", "mission_v1.py", "judge_log.py")


def scan_emitted_codes() -> tuple[set[str], set[str]]:
    """收集三个脚本里的码：整串就是码的字符串字面量，以及运行时拼出来的码的固定前缀（如 "E_SCHEMA_" + 名字）。"""
    codes: set[str] = set()
    families: set[str] = set()
    for name in EMITTERS:
        for node in ast.walk(ast.parse((HERE / name).read_text("utf-8"))):
            if isinstance(node, ast.Constant) and isinstance(node.value, str) and CODE_RE.match(node.value):
                codes.add(node.value)
            elif isinstance(node, ast.JoinedStr) and node.values:
                first = node.values[0]
                if isinstance(first, ast.Constant) and isinstance(first.value, str) and FAMILY_PREFIX_RE.match(first.value):
                    families.add(first.value)
            elif isinstance(node, ast.BinOp) and isinstance(node.op, ast.Add):
                left = node.left
                if isinstance(left, ast.Constant) and isinstance(left.value, str) and FAMILY_PREFIX_RE.match(left.value):
                    families.add(left.value)
    return codes, families


def documented_codes(doc: Path) -> set[str]:
    """error-codes.md 各表第一列里的码；一格写了多个时用 / 分隔。"""
    codes: set[str] = set()
    for line in doc.read_text("utf-8").splitlines():
        if line.startswith("|"):
            for token in re.split(r"[/、\s]+", line.split("|")[1].replace(chr(96), " ")):
                if CODE_RE.match(token):
                    codes.add(token)
    return codes


EMITTER_VALUES = ("skill", "启动器", "两边")


def documented_emitters(doc: Path) -> dict[str, str]:
    """error-codes.md 各表里每个码的发出方（「发出方」一列：skill / 启动器 / 两边）。
    缺这一列、列值不在三个里面、或同一个码登记两次而发出方不一致时抛 ValueError。"""
    result: dict[str, str] = {}
    col: int | None = None
    for line in doc.read_text("utf-8").splitlines():
        if not line.startswith("|"):
            col = None  # 离开了一张表；下一张表要重新读表头
            continue
        cells = line.split("|")[1:-1]
        if col is None:
            head = [c.strip() for c in cells]
            if "发出方" not in head:
                raise ValueError("表头缺「发出方」列：" + " | ".join(head))
            col = head.index("发出方")
            continue
        if all(set(c.strip()) == {"-"} for c in cells):
            continue  # 表头下面的分隔行
        if col >= len(cells):
            raise ValueError("这一行的格子数比表头少，没有「发出方」格：" + line[:60])
        who = cells[col].strip()
        tokens = [t for t in re.split(r"[/、\s]+", cells[0].replace(chr(96), " ")) if CODE_RE.match(t)]
        if not tokens:
            continue
        if who not in EMITTER_VALUES:
            raise ValueError(f"{'、'.join(tokens)} 的发出方写的是「{who}」，只能是 skill / 启动器 / 两边")
        for token in tokens:
            if token in result and result[token] != who:
                raise ValueError(f"{token} 登记了两次、发出方不一致（{result[token]} / {who}）")
            result[token] = who
    return result


def check_error_codes_doc(doc: Path | None = None) -> dict[str, Any]:
    """#3 定案 L15（阶段 1g 起登记表由 skill 校验器与启动器共用）：skill 校验器会发的每个码都必须在 error-codes.md 里，
    且发出方写的是 skill / 两边；发出方写 skill / 两边 的码 skill 校验器必须会发；写「启动器」的码不比对。"""
    doc = doc or Path(skill_dir(), "references", "error-codes.md")
    if not doc.is_file():
        return {"ok": True, "note": "references/error-codes.md 不存在，跳过"}
    codes, families = scan_emitted_codes()
    table = documented_codes(doc)
    problems = []
    try:
        by_emitter = documented_emitters(doc)
    except ValueError as exc:
        by_emitter = {}
        problems.append(f"发出方列有问题：{exc}")
    launcher_only = {c for c, who in by_emitter.items() if who == "启动器"}
    undocumented = sorted(c for c in codes if c not in table)
    emitted = set(codes)
    for prefix in families:
        emitted |= {c for c in table if re.fullmatch(re.escape(prefix) + r"[A-Z0-9]+", c)}
    dead = sorted(c for c in table if c not in emitted and c not in launcher_only)
    misfiled = sorted(c for c in emitted if by_emitter.get(c) == "启动器")
    if undocumented:
        problems.append("校验器会发、表里没登记：" + "、".join(undocumented))
    if dead:
        problems.append("表里有、skill 校验器不发、发出方也没写「启动器」：" + "、".join(dead)
                        + f"（动态前缀只认 {'、'.join(sorted(families)) or '无'}）")
    if misfiled:
        problems.append("skill 校验器会发、却登记成只由启动器发：" + "、".join(misfiled))
    return {"ok": not problems, "problems": problems, "emittedLiterals": len(codes), "families": sorted(families),
            "documented": len(table),
            "byEmitter": {who: sum(1 for w in by_emitter.values() if w == who) for who in EMITTER_VALUES},
            "launcherOnly": sorted(launcher_only)}


def run_judge_log_tests(no_cli: bool = False) -> list[dict[str, Any]]:
    """离线合成日志自测：覆盖 MoreActions Q6 关键行与 pass / fail / undetermined 判读。"""
    table = json.loads(Path(skill_dir(), "references", "log-lines.json").read_text("utf-8"))
    scenarios = [
        ("log-more-actions-pass-packs", [
            "[Info   :   BepInEx] Loading [SFM More Actions 1.7.1]",
            "[Info   :SFM More Actions] MORE_ACTIONS_READY version=1.7.1 packs=1",
            "[Info   :SFM More Actions] ACTION_BUNDLES_DISCOVERED bundles=0",
            "[Info   :SFM More Actions] ACTION_BUNDLES_READY actions=1 ring=1 replacements=0 playback=avatar-playable",
            "[Info   :SFM More Actions] ACTION_BUNDLE_CLIP_READY id=dance1 clip=dance1 seconds=2.5 humanoid=True",
            "[Message:   BepInEx] Chainloader startup complete",
        ], "pass", "pass", 0, None),
        ("log-more-actions-pass-clip-only", [
            "[Info   :SFM More Actions] ACTION_BUNDLE_CLIP_READY id=dance1 clip=dance1 seconds=1.0 humanoid=True",
            "[Message:   BepInEx] Chainloader startup complete",
        ], "pass", "pass", 0, None),
        ("log-more-actions-fail-rejected", [
            "[Info   :   BepInEx] Loading [SFM More Actions 1.7.1]",
            "[Warning:SFM More Actions] ACTION_PACK_REJECTED file=dance1/action.json reason=Duplicate action id",
            "[Info   :SFM More Actions] MORE_ACTIONS_READY version=1.7.1 packs=0",
            "[Message:   BepInEx] Chainloader startup complete",
        ], "fail", "fail", 1, None),
        ("log-more-actions-fail-import", [
            "[Info   :   BepInEx] Loading [SFM More Actions 1.7.1]",
            "[Info   :SFM More Actions] MORE_ACTIONS_READY version=1.7.1 packs=1",
            "[Warning:SFM More Actions] ACTION_BUNDLE_IMPORT_FAILED file=dance1.bundle asset=dance1 Missing clip",
            "[Message:   BepInEx] Chainloader startup complete",
        ], "fail", "fail", 1, None),
        ("log-more-actions-unknown-packs0", [
            "[Info   :   BepInEx] Loading [SFM More Actions 1.7.1]",
            "[Info   :SFM More Actions] MORE_ACTIONS_READY version=1.7.1 packs=0",
            "[Info   :SFM More Actions] ACTION_BUNDLES_DISCOVERED bundles=0",
            "[Info   :SFM More Actions] ACTION_BUNDLES_READY actions=0 ring=0 replacements=0 playback=avatar-playable",
            "[Message:   BepInEx] Chainloader startup complete",
        ], "undetermined", "undetermined", 2, "Actions/"),
        ("log-more-actions-bicycle-packs0", [
            "[Info   :   BepInEx] Loading [SFM More Actions 1.7.1]",
            "[Info   :SFM More Actions] MORE_ACTIONS_READY version=1.7.1 packs=0",
            "[Info   :SFM Bicycle] BICYCLE_READY version=1.1.0",
            "[Message:   BepInEx] Chainloader startup complete",
        ], "undetermined", "undetermined", 2, "BICYCLE_READY"),
    ]
    rows: list[dict[str, Any]] = []
    for sid, lines, want_verdict, want_status, want_exit, need_substr in scenarios:
        res = judge_log_lines(lines, table, ["more-actions"], None)
        probs: list[str] = []
        if res["verdict"] != want_verdict:
            probs.append(f"verdict 应为 {want_verdict}，实际 {res['verdict']}")
        fmt_row = res["formats"][0]
        if fmt_row["status"] != want_status:
            probs.append(f"status 应为 {want_status}，实际 {fmt_row['status']}")
        if need_substr and not any(need_substr in n["message"] for n in res["needsInGame"]):
            probs.append(f"needsInGame 应包含 {need_substr!r}")
        if sid == "log-more-actions-bicycle-packs0" and not any(m["id"] == "bicycle-ready" for m in fmt_row["matches"]):
            probs.append("未匹配 bicycle-ready")
        if not no_cli and sid in ("log-more-actions-pass-packs", "log-more-actions-fail-rejected", "log-more-actions-unknown-packs0"):
            with tempfile.TemporaryDirectory(prefix="sfm2-log-") as tmp:
                lp = Path(tmp) / "LogOutput.log"
                lp.write_text("\n".join(lines) + "\n", encoding="utf-8")
                proc = subprocess.run(
                    [sys.executable, str(HERE / "judge_log.py"), str(lp), "--format", "more-actions"],
                    capture_output=True, text=True, encoding="utf-8", env=tool_env())
                if proc.returncode != want_exit:
                    probs.append(f"CLI 退出码应为 {want_exit}，实际 {proc.returncode}")
                try:
                    cli_data = json.loads(proc.stdout)
                    if cli_data.get("verdict") != want_verdict:
                        probs.append(f"CLI verdict 应为 {want_verdict}，实际 {cli_data.get('verdict')}")
                except ValueError as exc:
                    probs.append(f"CLI stdout 不是 JSON：{exc}")
        rows.append({"id": sid, "verdict": res["verdict"], "status": fmt_row["status"], "problems": probs})
    return rows


def main() -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description="跑 mod.json 校验用例集")
    ap.add_argument("--cases", help="用例目录（默认：仓库 schemas/mod-json/cases，或环境变量 SFM2_CASES_DIR）")
    ap.add_argument("--json", action="store_true", help="只输出 JSON")
    ap.add_argument("--no-cli", action="store_true", help="跳过子进程命令行检查")
    args = ap.parse_args()

    cases_dir = Path(args.cases).resolve() if args.cases else default_cases_dir()
    manifest, problems = load_manifest(cases_dir)
    if problems:
        print(json.dumps({"ok": False, "tool": "test_cases", "problems": problems}, ensure_ascii=False, indent=2))
        return 2
    cases = manifest["cases"]
    problems += check_dirs(cases_dir, cases)
    if problems:
        print(json.dumps({"ok": False, "tool": "test_cases", "problems": problems}, ensure_ascii=False, indent=2))
        return 2

    rows: list[dict[str, Any]] = []
    failures = 0
    for case in cases:
        try:
            result = validate_pack(str(cases_dir / case["dir"]))
        except Exception as exc:  # noqa: BLE001 —— 校验器崩溃也算失败
            result = {"ok": False, "errors": [], "warnings": [], "needsInGame": [], "crash": repr(exc)}
        case_problems = judge_case(result, case)
        if "crash" in result:
            case_problems.append("校验器崩溃：" + result["crash"])
        failures += bool(case_problems)
        rows.append({"id": case["id"], "kind": case["kind"], "dir": case["dir"], "passed": not case_problems, "problems": case_problems})
        if not args.json:
            print(("PASS " if not case_problems else "FAIL ") + f"{case['kind']:7} {case['id']:36}"
                  + (("   " + "; ".join(case_problems)) if case_problems else ""))

    pinned = [c for c in cases if c["expect"].get("notWarnings") or c["expect"].get("notNeedsInGame")]

    # schema 副本同步
    schema_sync: dict[str, Any] = {"ok": True}
    try:
        _schema, info = load_schema(None)
        repo_schema = Path(skill_dir(), "..", "..", "..", "schemas", "mod-json", "v1.schema.json").resolve()
        if info.get("source") == "repo":
            same = repo_schema.read_bytes() == (HERE / "schema" / "mod-json-v1.schema.json").read_bytes()
            schema_sync = {"ok": same, "repo": str(repo_schema), "bundled": str(HERE / "schema" / "mod-json-v1.schema.json")}
        else:
            schema_sync = {"ok": True, "note": "仓库里没有 schemas/mod-json/v1.schema.json，跳过比对"}
    except Exception as exc:  # noqa: BLE001
        schema_sync = {"ok": False, "error": repr(exc)}
    if not schema_sync["ok"]:
        failures += 1

    # 错误码表登记（#3 定案 L15）
    codes_doc = check_error_codes_doc()
    if not codes_doc["ok"]:
        failures += 1

    # judge_log 离线合成日志自测（MoreActions Q6）
    log_rows = run_judge_log_tests(no_cli=args.no_cli)
    failures += sum(1 for r in log_rows if r["problems"])

    cli_rows: list[dict[str, Any]] = []
    cli_skipped: list[str] = []
    if not args.no_cli:
        picks = [cases[0]]
        picks += [next(c for c in cases if not c["expect"]["ok"])]
        picks += [next(c for c in cases if "warnings" in c["expect"])]
        cli_rows = run_cli(cases_dir, picks)
        failures += sum(1 for r in cli_rows if r["problems"])
        tool_io = run_tool_io(cases_dir, cases[0])
        if tool_io["skipped"]:
            cli_skipped.append(tool_io["id"] + "：" + tool_io["skipped"])
        else:
            cli_rows.append(tool_io)
            failures += 1 if tool_io["problems"] else 0
        # 阶段 1i：E_TOOL_ 前缀 = 工具自损 = 退出码 2，再钉三条（包目录不存在、环境变量指的 schema 不存在、没有 jsonschema）
        for extra in (run_tool_pack_dir(), run_tool_schema_input(cases_dir, cases[0], "arg"), run_tool_schema_input(cases_dir, cases[0], "env"), run_tool_schema_input(cases_dir, cases[0], "env-invalid"), run_tool_jsonschema(cases_dir, cases[0])):
            cli_rows.append(extra)
            failures += 1 if extra["problems"] else 0

    summary = {
        "ok": failures == 0,
        "tool": "test_cases",
        "casesDir": str(cases_dir),
        "total": len(cases),
        "valid": sum(1 for c in cases if c["kind"] == "valid"),
        "invalid": sum(1 for c in cases if c["kind"] == "invalid"),
        "failed": failures,
        "pinnedCases": len(pinned),
        "schemaSync": schema_sync,
        "errorCodesDoc": codes_doc,
        "judgeLog": log_rows,
        "cli": cli_rows,
        "cliSkipped": cli_skipped,
        "cases": rows,
    }
    if args.json:
        print(json.dumps(summary, ensure_ascii=False, indent=2))
    else:
        for r in cli_rows:
            print(("PASS " if not r["problems"] else "FAIL ") + f"cli     {r['id']:36} exit={r['exitCode']}"
                  + (("   " + "; ".join(r["problems"])) if r["problems"] else ""))
        for text in cli_skipped:
            print("SKIP cli     " + text)
        print(("PASS " if schema_sync["ok"] else "FAIL ") + "schema  打包副本 == 仓库 schemas/mod-json/v1.schema.json"
              + ("" if schema_sync["ok"] else "   " + str(schema_sync)))
        by = codes_doc.get("byEmitter") or {}
        tally = (f"（字面量 {codes_doc.get('emittedLiterals')} 个，表内 {codes_doc.get('documented')} 个："
                 f"skill {by.get('skill')}、两边 {by.get('两边')}、启动器 {by.get('启动器')}）")
        print(("PASS " if codes_doc["ok"] else "FAIL ")
              + "codes    校验器会发的码都登记在 references/error-codes.md，发出方没写「启动器」的码它都得会发"
              + (tally if codes_doc["ok"] else "   " + "; ".join(codes_doc["problems"])))
        for r in log_rows:
            print(("PASS " if not r["problems"] else "FAIL ") + f"log     {r['id']:36} verdict={r['verdict']}"
                  + (("   " + "; ".join(r["problems"])) if r["problems"] else ""))
        print(f"pins     {len(pinned)} 条用例带「不发」断言（expect.notWarnings / expect.notNeedsInGame）")
        print(f"\n{summary['total']} cases（valid {summary['valid']} / invalid {summary['invalid']}），失败 {failures}")
    return 0 if failures == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
