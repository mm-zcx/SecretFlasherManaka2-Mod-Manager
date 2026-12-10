# -*- coding: utf-8 -*-
r"""deploy_commands.py —— 按 mod-json-v1 §5 打印部署 / 卸载命令（只打印，绝不执行，绝不写游戏目录）。

用法：
    python <skill目录>/scripts/deploy_commands.py <包目录> [--game-dir <游戏目录>] [--uninstall] [--out <文件.cmd>]

--game-dir 可以省略：缺省取环境变量 SFM2_GAME_DIR（此时命令里会提示"若游戏目录不是此路径请带 --game-dir 重跑"）；
两者都没有时退出码 2 —— 这时去问用户，不要猜。

规则（mod-json-v1 §5）：
- 游戏副本里只放链接：plugins[] 非空时 plugins/ → <游戏目录>\BepInEx\plugins\<id>（目录 junction）；
  每条 content → 对应落点（目录 = junction，单文件 = 文件符号链接，需要管理员或开发者模式）；
  more-actions 分两种：自带 plugins[] 的随 plugins/ 的 junction 生效，plugins[] 为空的独立动作包 v1 不自动建链接（提示手动放到 MoreActions/Actions/<name>/）。
- 落点的上级目录不存在就先建（如 SfmPoC\Maps\）。
- 落点已经有东西且不是本脚本之前建的链接 → 勒住不覆盖（脚本只做检查，不删除任何东西）。
- 卸载 = 只删链接：junction 用 rmdir，文件符号链接用 del；永远不用 rmdir /s。
- saveRisk=true 的包：卸载前先和用户确认（mod-json-v1 §5）。
本脚本只读 mod.json，不校验包；校验请先跑 validate_mod.py。
退出码：0 = 已打印；2 = 参数 / 目录 / mod.json 问题。
"""
from __future__ import annotations

import argparse
import json
import os
import sys

sys.dont_write_bytecode = True  # 导入同目录模块时不写 __pycache__
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from packutil import FORMATS, deploy_targets, read_json_strict, skill_dir  # noqa: E402

WRITABLE_ROOTS = ("BepInEx/plugins/", "CustomMissions/", "CustomMissions2/")


def build(pack_dir: str, game_dir: str, uninstall: bool) -> tuple[list[str], list[str]]:
    """返回 (命令行列表, 提示列表)。命令行为 cmd.exe 语法。"""
    manifest, problems = read_json_strict(os.path.join(pack_dir, "mod.json"))
    if problems or not isinstance(manifest, dict):
        raise ValueError("mod.json 无法解析：" + "；".join(m for _, m in problems))
    pack_id = manifest["id"]
    lines: list[str] = []
    notes: list[str] = []
    pack_abs = os.path.abspath(pack_dir)
    game_abs = os.path.abspath(game_dir)
    q = lambda p: '"' + p + '"'  # noqa: E731

    def link(target: str, source: str, is_dir: bool) -> None:
        if uninstall:
            lines.append((f"rmdir {q(target)}" if is_dir else f"del {q(target)}") + f" && echo 已删除链接 {target}")
        else:
            parent = os.path.dirname(target)
            if parent:
                lines.append(f"if not exist {q(parent)} mkdir {q(parent)}")
            kind = "mklink /J" if is_dir else "mklink"
            lines.append(f"if exist {q(target)} (echo [跳过] 落点已存在，不是本脚本建的，不覆盖：{target}) else ({kind} {q(target)} {q(source)} && echo 已建链接 {target})")

    has_plugins = bool(manifest.get("plugins"))
    plugins_dir = os.path.join(pack_abs, "plugins")
    if has_plugins and os.path.isdir(plugins_dir):
        link(os.path.join(game_abs, "BepInEx", "plugins", pack_id), plugins_dir, True)
    for entry in manifest.get("content", []):
        fmt, name, path = entry["format"], entry["name"], entry["path"]
        targets = deploy_targets(fmt, name, path, pack_abs)
        if fmt == "more-actions":
            if has_plugins:
                notes.append(f"content {name}（more-actions）随自带 plugins/ 的 junction 一起部署，由包内插件自行读取")
            elif uninstall:
                notes.append(f"content {name}（more-actions 独立动作包）v1 不自动建链接：如曾手动放置，请自行从 MoreActions 插件目录下的 Actions/{name}/ 移除")
            else:
                notes.append(f"content {name}（more-actions 独立动作包）v1 不自动建链接：请手动把 {path} 复制或联接到 MoreActions 插件目录下的 Actions/{name}/")
            continue
        src_abs = os.path.join(pack_abs, *path.split("/"))
        is_dir = os.path.isdir(src_abs)
        for t in targets:
            t_norm = t.replace("\\", "/")
            if not any(t_norm.startswith(r) for r in WRITABLE_ROOTS):
                raise ValueError(f"落点不在可写根之内：{t}（mod-json-v1 §5）")
            link(os.path.join(game_abs, *t_norm.split("/")), src_abs, is_dir)
    if manifest.get("saveRisk") is True and uninstall:
        notes.append("saveRisk=true：这个包可能影响存档；卸载只会删除链接，但请先和用户确认。")
    if not uninstall and manifest.get("saveRisk") is True:
        notes.append("saveRisk=true：进游戏前请备份存档（由用户自己决定）。")
    return lines, notes


def render(pack_dir: str, game_dir: str, uninstall: bool, game_dir_defaulted: bool = False) -> str:
    lines, notes = build(pack_dir, game_dir, uninstall)
    out = ["@echo off", "chcp 65001 >nul",
           f"REM {'卸载' if uninstall else '部署'}包 {os.path.abspath(pack_dir)} → 游戏目录 {os.path.abspath(game_dir)}",
           "REM 由 sfm2-mod-kit/scripts/deploy_commands.py 生成；只建 / 删链接，不改包、不覆盖任何已有文件。"]
    if game_dir_defaulted:
        out.append("REM 游戏目录取自环境变量 SFM2_GAME_DIR；若游戏目录不是此路径，请带 --game-dir 重跑。")
    out.extend(["echo 确认游戏目录正确后按任意键继续，否则关闭本窗口 & pause >nul", ""])
    out.extend(lines)
    out.append("")
    out.extend("REM " + n for n in notes)
    out.append("echo 完成。")
    return "\r\n".join(out) + "\r\n"


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(prog="deploy_commands.py")
    parser.add_argument("pack")
    parser.add_argument("--game-dir", default=os.environ.get("SFM2_GAME_DIR"),
                        help="已改装的游戏副本目录（缺省取环境变量 SFM2_GAME_DIR）")
    parser.add_argument("--uninstall", action="store_true")
    parser.add_argument("--out", help="把命令写进 .cmd 文件（否则打印到 stdout）")
    args = parser.parse_args(argv)
    try:
        if not os.path.isdir(args.pack):
            raise ValueError(f"包目录不存在：{args.pack}")
        if not args.game_dir:
            raise ValueError("未指定游戏目录：请带 --game-dir <游戏目录>（或先设置环境变量 SFM2_GAME_DIR）。不要猜，先问用户。")
        if not os.path.isdir(os.path.join(args.game_dir, "BepInEx")):
            raise ValueError(f"游戏目录下没有 BepInEx/，不是有效的游戏副本：{args.game_dir}")
        text = render(args.pack, args.game_dir, args.uninstall, game_dir_defaulted=args.game_dir == os.environ.get("SFM2_GAME_DIR") and args.game_dir is not None)
    except (ValueError, KeyError, TypeError) as exc:
        print(f"错误：{exc}", file=sys.stderr)
        print(json.dumps({"ok": False, "error": str(exc)}, ensure_ascii=False))
        return 2
    if args.out:
        with open(args.out, "w", encoding="utf-8", newline="") as fh:
            fh.write(text)
        print(f"已写入 {os.path.abspath(args.out)}")
    else:
        sys.stdout.write(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
