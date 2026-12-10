# -*- coding: utf-8 -*-
"""sfm2-mod-kit 共享常量与小工具。

被 validate_mod.py / deploy_commands.py / judge_log.py / test_cases.py / doctor.py 共用：
- FORMATS：mod-json-v1 §4 格式表（校验、部署命令、日志判读共用同一份）。
- read_json_strict：严格读 JSON（拒绝 BOM、非 UTF-8、NaN/Infinity、重复键）。
- Finding：校验结果项（code / severity / path / message）。
"""
from __future__ import annotations

import json
import os
from typing import Any

SKILL_VERSION = "0.2.7"
MAX_MANIFEST_BYTES = 64 * 1024  # mod-json-v1 §6：mod.json 超过 64KB 为错误
NAME_MAX_CHARS = 64             # mod-json-v1 §3：name 每个语言 1–64 字符
KNOWN_GAME_VERSION = "1.1.3"    # 本规范适用的游戏版本（仅用于提示，不是硬规则）

# ---------------------------------------------------------------------------
# 格式表（来源：docs/specs/mod-json-v1.md §4）
# pathKind: "file" = content[].path 指向单个文件；"dir" = 指向目录
# link:      部署时建的链接种类（mod-json-v1 §5）
# exts:      该格式内容目录里允许的文件后缀（红线机检：文件类型白名单）
# contentCheck: "full" = 按事实卡逐字段校验；"name-only" = 只做可机检的交叉核对；
#               "none" = 本原型期未实现（只做文件类型与路径检查，结论进 needsInGame）
# ---------------------------------------------------------------------------
FORMATS: dict[str, dict[str, Any]] = {
    "custom-missions-v1": {
        "type": "mission", "hostGuid": "SFM_custom_mission", "hostName": "Custom Missions",
        "pathKind": "file", "link": "file-symlink", "exts": [".json"],
        "drop": "<游戏目录>/CustomMissions/<name>.json",
        "factCard": "references/custom-missions-v1.md", "contentCheck": "full",
    },
    "custom-missions-v2": {
        "type": "mission", "hostGuid": "SFM_custom_mission_v2", "hostName": "Custom Missions v2",
        "pathKind": "dir", "link": "junction",
        "exts": [".code", ".json", ".png", ".jpg", ".jpeg", ".txt", ".ttf", ".otf", ".wav", ".ogg", ".mp3"],
        "drop": "<游戏目录>/CustomMissions2/<name>/",
        "factCard": "references/custom-missions-v2.md", "contentCheck": "none",
    },
    "sfmpoc-map": {
        "type": "map", "hostGuid": "com.sfm.poc", "hostName": "SfmPoC",
        "pathKind": "dir", "link": "junction",
        "exts": [".json", ".bundle", ".png", ".jpg", ".jpeg"],
        "drop": "<游戏目录>/BepInEx/plugins/SfmPoC/Maps/<name>/",
        "factCard": "references/other-formats.md", "contentCheck": "name-only",
    },
    "customstage": {
        "type": "map", "hostGuid": "local.sfm.customstage", "hostName": "SFM CustomStage",
        "pathKind": "dir", "link": "junction",
        "exts": [".json", ".bundle", ".png", ".jpg", ".jpeg", ".txt"],
        "drop": "<游戏目录>/BepInEx/plugins/SFM_CustomStage/stages/<name>/",
        "factCard": "references/other-formats.md", "contentCheck": "none",
    },
    "cosplay-part": {
        "type": "costume", "hostGuid": "com.TetoraFetora.SFMCosplayLoaderMod", "hostName": "Cosplay Loader Mod",
        "pathKind": "dir", "link": "junction", "exts": [".json", ".glb"],
        "drop": "<游戏目录>/BepInEx/plugins/ModCosplays/<name>/",
        "factCard": "references/other-formats.md", "contentCheck": "none",
    },
    "cosplay-material": {
        "type": "costume", "hostGuid": "com.TetoraFetora.SFMCosplayLoaderMod", "hostName": "Cosplay Loader Mod",
        "pathKind": "dir", "link": "junction", "exts": [".json", ".png"],
        "drop": "<游戏目录>/BepInEx/plugins/ModMaterials/<name>/",
        "factCard": "references/other-formats.md", "contentCheck": "none",
    },
    "texture-replacer": {
        "type": "texture", "hostGuid": "com.kumarin.Texture_Replacer", "hostName": "Texture Replacer",
        "pathKind": "dir", "link": "junction", "exts": [".png"],
        "drop": "<游戏目录>/BepInEx/plugins/ModImages/<包内相对路径>",
        "factCard": "references/texture-replacer.md", "contentCheck": "none",
    },
    "more-actions": {
        "type": "animation", "hostGuid": "local.sfm.moreactions", "hostName": "SFM More Actions",
        "pathKind": "dir", "link": "none",
        "exts": [".json", ".bundle", ".wav", ".ogg", ".mp3", ".png"],
        "drop": "<游戏目录>/BepInEx/plugins/<MoreActions 插件目录>/Actions/<name>/（独立动作包需手动安装；带 plugins[] 时随 plugins/ 联接）",
        "factCard": "references/more-actions-config.md", "contentCheck": "name-only",
    },
    "anim-replacer": {
        "type": "animation", "hostGuid": None, "hostName": "AnimReplacer",
        "pathKind": "dir", "link": "junction", "exts": None,  # 无后缀 animbundle 文件，见 file_allowed()
        "drop": "<游戏目录>/BepInEx/plugins/AnimReplacer/<包内相对路径>",
        "factCard": "references/other-formats.md", "contentCheck": "none",
    },
}

TYPE_TO_FORMATS: dict[str, list[str]] = {}
for _code, _f in FORMATS.items():
    TYPE_TO_FORMATS.setdefault(_f["type"], []).append(_code)

TAGS = ["mission", "map", "costume", "texture", "animation", "translation", "character",
        "item", "vehicle", "ui", "tweak", "fix"]

MANIFEST_KNOWN_KEYS = [
    "schemaVersion", "id", "version", "name", "description", "authors", "license", "homepage",
    "tags", "primaryTag", "explicitContent", "languages", "saveRisk", "gameVersions",
    "depends", "conflicts", "plugins", "content",
]
ROOT_FILES = {"mod.json", "README.md", "icon.png"}
PLUGIN_DIR_EXTS = [
    ".dll", ".json", ".bundle", ".md", ".txt", ".ttf", ".otf", ".png", ".jpg", ".jpeg",
    ".xml", ".cfg", ".config", ".toml", ".csv", ".wav", ".ogg", ".mp3", ".pdb",
]
BUNDLE_REVISIONS = {"2022.3.62f2", "2022.3.62f2c1"}  # mod-json-v1 §4 静态检查
SYSTEM_JUNK = {"thumbs.db", ".ds_store", "desktop.ini"}


class Finding(dict):
    """一条校验结果：code / severity("error"|"warning"|"needsInGame") / path / message。"""

    def __init__(self, code: str, severity: str, path: str, message: str) -> None:
        super().__init__(code=code, severity=severity, path=path, message=message)


def err(code: str, path: str, message: str) -> Finding:
    return Finding(code, "error", path, message)


def warn(code: str, path: str, message: str) -> Finding:
    return Finding(code, "warning", path, message)


def skill_dir() -> str:
    """本文件所在目录的上级 = skill 根目录（SKILL.md 所在处）。"""
    return os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def rel_posix(root: str, path: str) -> str:
    return os.path.relpath(path, root).replace(os.sep, "/")


def read_json_strict(path: str, max_bytes: int | None = None) -> tuple[Any | None, list[tuple[str, str]]]:
    """严格读取 JSON 文件。

    返回 (值, 问题列表)；问题为 (code, message)，code ∈ ENCODING / SIZE / SYNTAX / DUP_KEY / NOT_OBJECT。
    有问题时值为 None。
    """
    try:
        with open(path, "rb") as fh:
            raw = fh.read()
    except OSError as exc:
        return None, [("IO", f"无法读取文件：{exc}")]
    if raw.startswith(b"\xef\xbb\xbf"):
        return None, [("ENCODING", "文件带 UTF-8 BOM；必须是 UTF-8 无 BOM")]
    try:
        text = raw.decode("utf-8")
    except UnicodeDecodeError as exc:
        return None, [("ENCODING", f"文件不是合法 UTF-8（{exc}）")]
    if max_bytes is not None and len(raw) > max_bytes:
        return None, [("SIZE", f"文件 {len(raw)} 字节，超过上限 {max_bytes} 字节（64KB）")]

    problems: list[tuple[str, str]] = []

    def _no_const(name: str) -> Any:  # NaN / Infinity 不是合法 JSON
        raise ValueError(f"非法字面量 {name}")

    def _pairs(pairs: list[tuple[str, Any]]) -> dict[str, Any]:
        obj: dict[str, Any] = {}
        for key, value in pairs:
            if key in obj:
                problems.append(("DUP_KEY", f"对象里出现重复键 \"{key}\"，后者会覆盖前者"))
            obj[key] = value
        return obj

    try:
        value = json.loads(text, parse_constant=_no_const, object_pairs_hook=_pairs)
    except ValueError as exc:
        return None, [("SYNTAX", f"JSON 语法错误：{exc}")]
    if problems:
        return value, problems
    return value, []


def check_bundle_header(path: str) -> tuple[str, str]:
    """按 mod-json-v1 §4 检查 UnityFS bundle 头，分两档（#3 负责人定案 L13）。返回 (档位, 说明)，档位三种：

    - "ok"：签名是 UnityFS、格式版本 8、引擎修订在 BUNDLE_REVISIONS、size 字段 = 文件大小
    - "mismatch"：签名是 UnityFS、size 字段正确，但格式版本 ≠ 8 或修订不在已知列表（调用方发 W_BUNDLE_HEADER_MISMATCH）
    - "bad"：签名不是 UnityFS、头解析不了、或 size 字段 ≠ 文件大小（调用方发 E_BUNDLE_HEADER；错误优先，不再报 mismatch）

    实现：按 UnityFS 公开格式解析（签名 NUL 结尾 / uint32 BE 版本 / 两个 NUL 结尾字符串 / int64 BE size）。
    未用真实 bundle 实测过，结论以注释为准。
    """
    size = os.path.getsize(path)
    with open(path, "rb") as fh:
        head = fh.read(512)
    if not head.startswith(b"UnityFS\x00"):
        return "bad", "不是 UnityFS bundle（文件头签名不是 UnityFS）"
    pos = 8
    try:
        version = int.from_bytes(head[pos:pos + 4], "big")
        pos += 4
        strings = []
        for _ in range(2):
            end = head.index(b"\x00", pos)
            strings.append(head[pos:end].decode("ascii"))
            pos = end + 1
        size_field = int.from_bytes(head[pos:pos + 8], "big", signed=True)
    except (ValueError, UnicodeDecodeError):
        return "bad", "bundle 头无法解析"
    if size_field != size:
        return "bad", f"size 字段 {size_field} ≠ 文件大小 {size}"
    problems = []
    if version != 8:
        problems.append(f"格式版本 {version} ≠ 8")
    if strings[1] not in BUNDLE_REVISIONS:
        problems.append(f"引擎修订 {strings[1]!r} 不在 {'/'.join(sorted(BUNDLE_REVISIONS))}")
    if problems:
        return "mismatch", "；".join(problems)
    return "ok", f"UnityFS v{version} {strings[1]}"


def file_allowed(rel_path: str, content_exts: list[str] | None, fmt_code: str | None) -> bool:
    """包内一个文件（相对路径，正斜杠）是否在白名单内。

    content_exts / fmt_code 给出时按所属内容格式的后缀表判断；否则按 plugins/ 目录后缀表判断。
    """
    lower = rel_path.lower()
    name = lower.rsplit("/", 1)[-1]
    if fmt_code == "anim-replacer":
        return name == "animbundle" or name.endswith(".animbundle")
    ext = os.path.splitext(name)[1]
    allowed = content_exts if content_exts is not None else PLUGIN_DIR_EXTS
    return ext in allowed


def walk_files(root: str) -> list[str]:
    """递归列出 root 下所有普通文件的绝对路径（排序稳定；不跟随目录符号链接）。"""
    out: list[str] = []
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames.sort()
        for fn in sorted(filenames):
            out.append(os.path.join(dirpath, fn))
    return out


def deploy_targets(fmt_code: str, name: str, content_path: str, pack_dir: str | None = None) -> list[str]:
    """按 mod-json-v1 §4/§5 算一条 content 在游戏目录里的落点（相对游戏根、正斜杠）。

    name = content[].name；content_path = 包内内容文件/目录的绝对路径。
    texture-replacer / anim-replacer 按包内相对路径逐文件映射，所以返回列表；
    more-actions 不单独建链接，返回它在包内的相对路径（随 plugins/ 联接一起落到位）。
    """
    if fmt_code == "custom-missions-v1":
        return [f"CustomMissions/{name}.json"]
    if fmt_code == "custom-missions-v2":
        return [f"CustomMissions2/{name}"]
    if fmt_code == "sfmpoc-map":
        return [f"BepInEx/plugins/SfmPoC/Maps/{name}"]
    if fmt_code == "customstage":
        return [f"BepInEx/plugins/SFM_CustomStage/stages/{name}"]
    if fmt_code == "cosplay-part":
        return [f"BepInEx/plugins/ModCosplays/{name}"]
    if fmt_code == "cosplay-material":
        return [f"BepInEx/plugins/ModMaterials/{name}"]
    if fmt_code in ("texture-replacer", "anim-replacer"):
        folder = "ModImages" if fmt_code == "texture-replacer" else "AnimReplacer"
        return [f"BepInEx/plugins/{folder}/{rel_posix(content_path, f)}" for f in walk_files(content_path)]
    if fmt_code == "more-actions":
        if pack_dir is None:
            return []
        return [rel_posix(pack_dir, content_path)]
    return []
