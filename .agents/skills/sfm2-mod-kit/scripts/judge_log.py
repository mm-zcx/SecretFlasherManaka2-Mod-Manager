# -*- coding: utf-8 -*-
"""judge_log.py —— 第 5 步：按 references/log-lines.json 判读 BepInEx/LogOutput.log。

用法：
    python <skill目录>/scripts/judge_log.py <LogOutput.log> [--format <格式代码>]... [--name <content[].name>]
                                        [--table <log-lines.json>] [--markdown]

不给 --format 时判读表里所有格式（没有任何特征行的格式记为"无证据"）。--name 用来只认本包文件的行。
stdout 输出 JSON：{ok, verdict(pass|fail|undetermined), log{}, formats[], needsInGame[]}；--markdown 输出可贴进报告的一节。
退出码：0 = 通过；1 = 有失败特征；2 = 判读不了（无证据 / 日志不完整）。
本脚本只读日志，不下结论说"游戏里效果正确"——那需要用户口头确认（skill-toolchain-v1 §7 第 5 步）。
"""
from __future__ import annotations

import argparse
import json
import os
import re
import sys
from datetime import datetime

sys.dont_write_bytecode = True  # 导入同目录模块时不写 __pycache__
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from packutil import SKILL_VERSION, skill_dir  # noqa: E402

TOOL_NAME = "sfm2-mod-kit/judge_log.py"


def read_lines(path: str) -> list[str]:
    with open(path, "rb") as fh:
        raw = fh.read()
    return raw.decode("utf-8-sig", errors="replace").splitlines()


def judge(lines: list[str], table: dict, formats: list[str], name: str | None) -> dict:
    needs: list[dict[str, str]] = []
    log = {"lines": len(lines)}

    def need(code: str, message: str) -> None:
        if not any(n["code"] == code and n["message"] == message for n in needs):
            needs.append({"code": code, "path": "<LogOutput.log>", "message": message})

    # 全局行：日志是否覆盖一次完整的插件加载
    complete = False
    for pat in table.get("global", {}).get("patterns", []):
        rx = re.compile(pat["pattern"])
        if pat["id"] == "chainloader-complete" and any(rx.search(ln) for ln in lines):
            complete = True
    log["chainloaderComplete"] = complete
    if not complete:
        need("N_LOG_INCOMPLETE", "日志里没有 \"Chainloader startup complete\"：可能启动中途失败、日志被截断或不是本次启动的日志；请确认游戏正常进入主菜单后再取一次")

    known = table.get("formats", {})
    targets = formats or list(known)
    results = []
    for code in targets:
        spec = known.get(code)
        if spec is None:
            results.append({"format": code, "name": "", "status": "no-evidence", "matches": [], "problems": [f"log-lines.json 里没有格式 {code}"],
                            "unverified": []})
            continue
        matches = []
        problems = []
        unverified = []
        captures_by_id: dict[str, list[dict[str, str]]] = {}
        for pat in spec["patterns"]:
            try:
                rx = re.compile(pat["pattern"])
            except re.error as exc:
                problems.append(f"表里 {code}/{pat['id']} 的正则无效：{exc}")
                continue
            hit_lines = []
            for i, ln in enumerate(lines, 1):
                m = rx.search(ln)
                if not m:
                    continue
                gd = m.groupdict()
                if name and pat.get("capture"):
                    cap = gd.get(pat["capture"])
                    if cap is None or cap.lower() != name.lower():
                        continue
                hit_lines.append((i, ln.strip(), gd))
            if hit_lines:
                captures_by_id[pat["id"]] = [gd for _, _, gd in hit_lines]
                for i, ln, _ in hit_lines[:20]:
                    matches.append({"id": pat["id"], "verdict": pat["verdict"], "verified": pat.get("status") == "verified",
                                    "line": i, "text": ln})
                if pat["verdict"] == "failure":
                    for _, _, gd in hit_lines[:5]:
                        if pat["id"] == "pack-rejected":
                            problems.append(f"命中失败特征行 {pat['id']}：file={gd.get('file', '')} reason={gd.get('reason', '')}")
                        elif pat["id"] == "bundle-import-failed":
                            problems.append(f"命中失败特征行 {pat['id']}：file={gd.get('file', '')} asset={gd.get('asset', '')} {gd.get('detail', '')}".strip())
                        else:
                            problems.append(f"命中失败特征行 {pat['id']}：{pat.get('note', '')}")
                            break
                    if pat.get("status") != "verified":
                        unverified.append(pat["id"])
            elif pat["verdict"] == "success" and pat.get("required"):
                loose = any(rx.search(ln) for ln in lines)
                if loose and name and pat.get("capture"):
                    problems.append(f"日志里有 {pat['id']} 的行，但没有名字为 {name!r} 的（其它包的行不算）；确认本包文件已部署到落点并被扫描到")
                else:
                    problems.append(f"缺少应有的成功特征行 {pat['id']}：{pat.get('note', '')}")
        if code == "more-actions":
            has_failure = any(m["verdict"] == "failure" for m in matches)
            packs_vals = [int(g["packs"]) for g in captures_by_id.get("ready", []) if g.get("packs") is not None]
            has_clip_ready = bool(captures_by_id.get("bundle-clip-ready"))
            has_bicycle = bool(captures_by_id.get("bicycle-ready"))
            has_ma_signal = any(k in captures_by_id for k in ("ready", "bundles-discovered", "bundles-ready", "bundle-clip-ready"))
            if has_ma_signal:
                problems = [p for p in problems if not p.startswith("缺少应有的成功特征行 host-loaded")]
            if not matches:
                status = "no-evidence"
                need("N_LOG_NO_EVIDENCE", f"日志里没有 {code}（{spec['name']}）的任何特征行：用 --format 指定要判读的格式，或该宿主插件未安装 / 未加载")
            elif has_failure or problems:
                status = "fail"
            elif any(p > 0 for p in packs_vals) or has_clip_ready:
                status = "pass"
            else:
                status = "undetermined"
                if 0 in packs_vals:
                    msg = "more-actions：MORE_ACTIONS_READY packs=0 且无失败行（也无 ACTION_BUNDLE_CLIP_READY）；请检查动作包是否放在 MoreActions 插件目录下的 Actions/ 子目录（含有效的 bundle / clipAsset）"
                    if has_bicycle:
                        msg += "（日志中检测到 BICYCLE_READY：若是自带插件 DLL 的 Bicycle 型动作包，packs=0 属正常，请核对包自身插件的就绪行）"
                elif has_bicycle and not has_ma_signal:
                    msg = "more-actions：仅检测到 BICYCLE_READY，未见到 MoreActions 发现/就绪行；若是 Bicycle 型自带插件包请结合游戏内效果确认，若是独立动作包请检查是否放在 MoreActions/Actions/"
                else:
                    msg = "more-actions：未见 packs>0 或 ACTION_BUNDLE_CLIP_READY；请检查动作包是否放在 MoreActions 插件目录下的 Actions/ 子目录"
                need("N_LOG_NO_EVIDENCE", msg)
        elif not matches and not any(p.startswith("缺少") for p in problems):
            status = "no-evidence"
            need("N_LOG_NO_EVIDENCE", f"日志里没有 {code}（{spec['name']}）的任何特征行：用 --format 指定要判读的格式，或该宿主插件未安装 / 未加载")
        elif problems:
            status = "fail"
        else:
            status = "pass"
        if unverified or any(not m["verified"] for m in matches if m["verdict"] != "info"):
            need("N_LOG_LINES_UNVERIFIED", f"{code}：判读用到的特征行 status=unverified（来自抽样或 DLL 字符串，未在 #19 实测），结论需用户口头确认")
        results.append({"format": code, "name": spec["name"], "status": status, "matches": matches, "problems": problems, "unverified": sorted(set(unverified))})
    judged = [r for r in results if r["status"] not in ("no-evidence", "undetermined")]
    failed = [r for r in results if r["status"] == "fail"]
    undetermined = [r for r in results if r["status"] == "undetermined"]
    if failed:
        verdict = "fail"
    elif undetermined or not judged:
        verdict = "undetermined"
    else:
        verdict = "pass"
    if complete and verdict == "pass":
        needs = [n for n in needs if n["code"] != "N_LOG_INCOMPLETE"]
    return {"ok": verdict == "pass", "verdict": verdict, "log": log, "formats": results, "needsInGame": needs}


def render_markdown(result: dict, log_path: str) -> str:
    out = ["## 进游戏验证结论", "",
           f"- 日志：`{log_path}`（{result['log']['lines']} 行；{'含' if result['log'].get('chainloaderComplete') else '不含'} Chainloader startup complete）",
           f"- 判读：**{result['verdict']}**（{TOOL_NAME} v{SKILL_VERSION}，{datetime.now().astimezone().isoformat(timespec='seconds')}）", ""]
    for r in result["formats"]:
        out.append(f"### {r['format']} —— {r['name']}：{r['status']}")
        out.append("")
        if r["matches"]:
            out.append("| 特征行 | 判定 | 实测状态 | 行号 | 日志行 |")
            out.append("|---|---|---|---|---|")
            for m in r["matches"]:
                out.append(f"| {m['id']} | {m['verdict']} | {'已实测' if m['verified'] else '未实测'} | {m['line']} | `{m['text'].replace('|', '\\|')}` |")
        else:
            out.append("（无匹配行）")
        for p in r["problems"]:
            out.append(f"- 问题：{p}")
        out.append("")
    if result["needsInGame"]:
        out.append("仍需用户确认：")
        for n in result["needsInGame"]:
            out.append(f"- `{n['code']}` {n['message']}")
        out.append("")
    out.append("- 用户口头确认的实际效果：（待填）")
    out.append("- 存档是否受影响（saveRisk）：（待填）")
    return "\n".join(out)


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(prog="judge_log.py", description="按 log-lines.json 判读 BepInEx/LogOutput.log")
    parser.add_argument("log", help="BepInEx/LogOutput.log 路径")
    parser.add_argument("--format", action="append", default=[], help="格式代码（可重复）；不给则判读表里所有格式")
    parser.add_argument("--name", help="content[].name：只认本包文件 / 目录的行")
    parser.add_argument("--table", help="改用指定的 log-lines.json")
    parser.add_argument("--markdown", action="store_true", help="输出可直接贴进报告的 Markdown 一节")
    args = parser.parse_args(argv)
    table_path = args.table or os.path.join(skill_dir(), "references", "log-lines.json")

    def fail(message: str) -> int:
        out = {"ok": False, "verdict": "undetermined", "error": message, "formats": [], "needsInGame": [], "validator": {"name": TOOL_NAME, "version": SKILL_VERSION}}
        if args.markdown:
            print(f"## 进游戏验证结论\n\n判读失败：{message}")
        else:
            print(json.dumps(out, ensure_ascii=False, indent=2))
        print(message, file=sys.stderr)
        return 2

    if not os.path.isfile(args.log):
        return fail(f"日志文件不存在：{args.log}")
    try:
        table = json.load(open(table_path, encoding="utf-8"))
    except (OSError, ValueError) as exc:
        return fail(f"log-lines.json 无法读取：{table_path}（{exc}）")
    try:
        lines = read_lines(args.log)
    except OSError as exc:
        return fail(f"日志无法读取：{exc}")
    result = judge(lines, table, args.format, args.name)
    st = os.stat(args.log)
    result["log"].update({"path": os.path.abspath(args.log), "bytes": st.st_size,
                          "mtime": datetime.fromtimestamp(st.st_mtime).astimezone().isoformat(timespec="seconds")})
    result["validator"] = {"name": TOOL_NAME, "version": SKILL_VERSION, "table": os.path.abspath(table_path), "tableUpdated": table.get("updated")}
    if args.markdown:
        print(render_markdown(result, args.log))
    else:
        print(json.dumps(result, ensure_ascii=False, indent=2))
    return {"pass": 0, "fail": 1}.get(result["verdict"], 2)


if __name__ == "__main__":
    sys.exit(main())
