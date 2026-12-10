# -*- coding: utf-8 -*-
"""validate_mod.py —— 校验一个 mod 包是否符合 mod-json-v1 与 skill-toolchain-v1 §5。

用法：
    python <skill目录>/scripts/validate_mod.py <包目录> [--report-dir <目录>] [--no-report]
                                        [--schema <v1.schema.json>] [--game-version 1.1.3]

stdout 输出一份 JSON：{ok, errors[], warnings[], needsInGame[], checksRun[], validator{}}；
退出码：0 = 0 错误；1 = 有错误；2 = 工具自身失败，stdout 里只有一条 E_TOOL_ 码（E_TOOL_ 前缀 = 工具自损 = 退出码 2：
包目录不存在、mod.json 读不了、--schema 或环境变量 SFM2_MOD_JSON_SCHEMA 指的 schema 用不了（不存在、读不出、自身不合法）、jsonschema 缺失、schema 读不到、报告目录在包内或写不了；
命令行用法错由 argparse 直接报错，没有码）。
报告写到包目录之外的 reports/（默认 <包目录>/../reports/），不改动包目录。
错误码：E_错误 / W_警告 / N_需进游戏或用户确认，后接 区域.名称，全部登记在 references/error-codes.md。
"""
from __future__ import annotations

import argparse
import json
import os
import re
import struct
import sys
from datetime import datetime
from typing import Any

sys.dont_write_bytecode = True  # 导入同目录模块时不写 __pycache__
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from packutil import (  # noqa: E402
    BUNDLE_REVISIONS, FORMATS, KNOWN_GAME_VERSION, MAX_MANIFEST_BYTES, MANIFEST_KNOWN_KEYS, NAME_MAX_CHARS,
    PLUGIN_DIR_EXTS, ROOT_FILES, SKILL_VERSION, SYSTEM_JUNK, TAGS, TYPE_TO_FORMATS, Finding, check_bundle_header,
    err, file_allowed, read_json_strict, rel_posix, skill_dir, warn, walk_files, deploy_targets,
)
from mission_v1 import validate_mission_v1  # noqa: E402

TOOL_NAME = "sfm2-mod-kit/validate_mod.py"
ASSET_EXTS = {".png", ".jpg", ".jpeg", ".glb", ".bundle", ".wav", ".ogg", ".mp3", ".ttf", ".otf"}
ALL_CONTENT_EXTS: set[str] = {e for spec in FORMATS.values() for e in (spec.get("exts") or [])}  # 全部内容格式后缀的并集
# 红线 2 的机检提示：任务文件里出现这些状态名而 explicitContent=false 时给警告（启发式）
ADULT_BARE_STATES = {"Naked", "Orgasm", "Ecstasy", "Peeing", "Futanari"}
ADULT_PREFIXES = ("Exposed_", "AdultToy_", "OwnsAdultToy_", "Action_Use")
UI_LANGS = ("zh-cn", "en")

FIELD_HINTS = {
    "id": "id 必须全小写、形如 \"作者.包名\"：每段以字母或数字开头，只含 a-z 0-9 _ -，用 . 分隔，总长 ≤ 128",
    "path": "包内相对路径：用 / 分隔，不以 / 开头，不含 ..、反斜杠、盘符、冒号、连续 //",
    "name": "name 是落点处使用的名字：字母或数字开头，只含 A-Z a-z 0-9 空格 _ ( ) - .，1–64 字符",
    "languages": "语言码按 BCP-47 写，如 zh-CN / en / ja / th / uk",
    "version": "version 必须是 主.次.修订（可带 -预发布 或 +构建），如 0.1.0",
    "guid": "BepInEx GUID 只含字母、数字和 . _ -",
    "homepage": "homepage 必须以 http:// 或 https:// 开头",
    "schemaVersion": "schemaVersion 必须是数字 1",
    "tags": "tags 只能取：" + " ".join(TAGS),
    "primaryTag": "primaryTag 必须是 tags 之一：" + " ".join(TAGS),
    "format": "format 只能取：" + " ".join(FORMATS),
    "type": "type 必须与 format 对应（mod-json-v1 §4）：" + "；".join(f"{t} ← {'/'.join(fs)}" for t, fs in TYPE_TO_FORMATS.items()),
}
RANGE_TOKEN_RE = re.compile(r"(>=|<=|>|<|=|\^|~)?(\d+|x|X|\*)(?:\.(\d+|x|X|\*)){0,3}")
LANG_RE = re.compile(r"^([A-Za-z]{2,3})(?:-([A-Za-z]{4}))?(?:-([A-Za-z]{2}|\d{3}))?$")


class ToolError(Exception):
    """工具自身失败：不是包的问题，退出码 2（E_TOOL_ 前缀 = 工具自损 = 退出码 2）。code 是它在 stdout 里对应的工具码。"""

    code = "E_TOOL_SCHEMA"


class ToolIoError(ToolError):
    """mod.json 自身读不了（被别的进程独占、拒绝访问等）：不是包的问题（L7 / C1）。"""

    code = "E_TOOL_IO"


class ToolPackDirError(ToolError):
    """包目录不存在或不是目录：命令行给错了路径，不是包的问题。"""

    code = "E_TOOL_PACK_DIR"


class ToolEnvError(ToolError):
    """调用方给的外部输入不存在或无效：环境变量 SFM2_MOD_JSON_SCHEMA 指的 schema 文件不存在或读不出。不是包的问题。"""

    code = "E_TOOL_ENV"


class ToolJsonschemaError(ToolError):
    """运行校验器的 Python 里没有 jsonschema：先跑 scripts/doctor.py。"""

    code = "E_TOOL_JSONSCHEMA"


ENV_SOURCE = "env:SFM2_MOD_JSON_SCHEMA"  # load_schema() 里候选来源的标签


# ---------------------------------------------------------------------------
# 工具函数
# ---------------------------------------------------------------------------
def _json_pointer(parts: list[Any], prefix: str) -> str:
    return prefix + "#/" + "/".join(str(p) for p in parts) if parts else prefix + "#"


def _type_name(value: Any) -> str:
    if value is None:
        return "null"
    if isinstance(value, bool):
        return "boolean"
    if isinstance(value, (int, float)):
        return "number"
    if isinstance(value, str):
        return "string"
    if isinstance(value, list):
        return "array"
    return "object"


def describe_schema_error(e: Any) -> str:
    """把 jsonschema 的错误翻成一句中文说明。"""
    schema = e.schema
    inst = e.instance
    val = e.validator
    field = str(e.absolute_path[-1]) if e.absolute_path and isinstance(e.parent, dict) else ""
    hint = FIELD_HINTS.get(field)
    if val == "required" and isinstance(inst, dict):
        missing = [k for k in schema.get("required", []) if k not in inst]
        msg = f"缺少必填字段：{', '.join(missing)}"
    elif val == "const":
        msg = f"值必须是 {schema['const']!r}，实际是 {inst!r}"
    elif val == "enum":
        msg = f"值 {inst!r} 不在允许的集合里；允许：{' '.join(map(str, schema['enum']))}"
    elif val == "type":
        want = schema.get("type")
        want = "/".join(want) if isinstance(want, list) else str(want)
        msg = f"类型应为 {want}，实际是 {_type_name(inst)}"
        if isinstance(inst, str):
            msg += f"（{inst!r}）"
    elif val == "pattern":
        msg = f"值 {inst!r} 不符合格式要求（正则 {schema['pattern']}）"
    elif val in ("maxLength", "minLength"):
        msg = f"长度 {len(inst)} 超出限制（{val} = {schema[val]}）"
    elif val in ("maxItems", "minItems"):
        msg = f"数组有 {len(inst)} 项，要求 {val} = {schema[val]}"
    elif val in ("maxProperties", "minProperties"):
        msg = f"对象有 {len(inst)} 个键，要求 {val} = {schema[val]}"
    elif val == "uniqueItems":
        msg = f"数组里有重复项：{inst!r}"
    else:
        msg = e.message
    return msg + (f"。{hint}" if hint and val in ("pattern", "enum", "const", "type") else "")


def check_version_range(text: str) -> str | None:
    """轻量检查 BepInEx 6 SemVer 范围写法（mod-json-v1 §7）：空格分隔的多个条件并且。
    每个条件：比较符 + 版本，或 ^/~ 前缀，或裸版本 / 通配符（1.2.x、*）。返回问题描述或 None。"""
    tokens = text.split()
    if not tokens:
        return "版本范围为空"
    for tok in tokens:
        if tok == "*" or tok == "x" or tok == "X":
            continue
        m = re.fullmatch(r"(>=|<=|>|<|=|\^|~)?(\d+|x|X|\*)(?:\.(\d+|x|X|\*)){0,3}(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?", tok)
        if not m:
            return f"条件 \"{tok}\" 无法解析（只支持 >= <= > < = ^ ~ 与 x/* 通配，多个条件用空格分隔）"
        op, major = m.group(1), m.group(2)
        if op in (">=", "<=", ">", "<", "=", "^", "~") and major in ("x", "X", "*"):
            return f"条件 \"{tok}\"：运算符后面不能跟通配符"
    return None


def canonical_lang(code: str) -> str:
    m = LANG_RE.match(code)
    if not m:
        return code
    lang, script, region = m.groups()
    out = lang.lower()
    if script:
        out += "-" + script.capitalize()
    if region:
        out += "-" + (region.upper() if region.isalpha() else region)
    return out


def schema_self_problems(schema: Any) -> list[str]:
    """schema 自身是否合法（Draft 2020-12 的 check_schema）。不合法的 schema 到 iter_errors 才会炸出 traceback，
    提前拦下算工具自损。没有 jsonschema 时这里不报，由调用处报 E_TOOL_JSONSCHEMA。"""
    try:
        import jsonschema
    except ImportError:
        return []
    try:
        jsonschema.Draft202012Validator.check_schema(schema)
    except jsonschema.exceptions.SchemaError as exc:
        return ["schema 自身不合法：" + str(exc.message).split("\n")[0]]
    return []


def _given_schema_error(source: str, message: str) -> ToolError:
    """调用方给的 schema 来源出错：--schema 给错算 E_TOOL_SCHEMA，环境变量给错算 E_TOOL_ENV（与启动器同码）。"""
    return ToolEnvError(message) if source == ENV_SOURCE else ToolError(message)


def load_schema(explicit: str | None) -> tuple[dict[str, Any], dict[str, str]]:
    candidates: list[tuple[str, str]] = []
    if explicit:
        candidates.append((explicit, "--schema"))
    env = os.environ.get("SFM2_MOD_JSON_SCHEMA")
    if env:
        candidates.append((env, ENV_SOURCE))
    candidates.append((os.path.normpath(os.path.join(skill_dir(), "..", "..", "..", "schemas", "mod-json", "v1.schema.json")), "repo"))
    candidates.append((os.path.join(skill_dir(), "scripts", "schema", "mod-json-v1.schema.json"), "bundled"))
    for path, source in candidates:
        given = source in ("--schema", ENV_SOURCE)  # 调用方给的外部输入：给了就必须能用，不悄悄退回仓库 schema 或自带副本
        label = "--schema" if source == "--schema" else "环境变量 SFM2_MOD_JSON_SCHEMA"
        if given and not os.path.isfile(path):
            raise _given_schema_error(source, f"{label} 指的 schema 文件不存在或不是文件：{path}")
        if os.path.isfile(path):
            schema, problems = read_json_strict(path)
            if not problems and isinstance(schema, dict):
                problems = schema_self_problems(schema)
            if problems or not isinstance(schema, dict):
                if given:
                    raise _given_schema_error(source, f"{label} 指的 schema 文件用不了：{path}（{problems or '根不是对象'}）")
                raise ToolError(f"schema 文件无法读取：{path}（{problems}）")
            return schema, {"path": os.path.abspath(path), "source": source}
    raise ToolError("找不到 mod-json v1.schema.json（--schema / 环境变量 SFM2_MOD_JSON_SCHEMA / 仓库 schemas/mod-json / skill 自带副本都没有）")


def has_more_actions_discoverable_key(data: Any) -> bool:
    """定案 L25：action.json 根须为对象且顶层带非空/非纯空白字符串键 bundle 或 clipAsset（键名不分大小写）。"""
    if not isinstance(data, dict):
        return False
    for key, val in data.items():
        if key.lower() in ("bundle", "clipasset") and isinstance(val, str) and val.strip():
            return True
    return False


def read_png_size(raw: bytes) -> tuple[int, int] | None:
    if len(raw) < 24 or not raw.startswith(b"\x89PNG\r\n\x1a\n") or raw[12:16] != b"IHDR":
        return None
    return struct.unpack(">II", raw[16:24])


# ---------------------------------------------------------------------------
# 主校验
# ---------------------------------------------------------------------------
def validate_pack(pack_dir: str, schema_path: str | None = None, game_version: str | None = None) -> dict[str, Any]:
    pack_dir = os.path.abspath(pack_dir)
    game_version = game_version or os.environ.get("SFM2_GAME_VERSION") or KNOWN_GAME_VERSION
    result: dict[str, Any] = {
        "ok": False, "pack": pack_dir, "errors": [], "warnings": [], "needsInGame": [], "checksRun": [],
        "validator": {"name": TOOL_NAME, "version": SKILL_VERSION, "schema": None, "schemaSource": None,
                      "gameVersion": game_version, "time": datetime.now().astimezone().isoformat(timespec="seconds")},
    }
    errors: list[Finding] = result["errors"]
    warnings: list[Finding] = result["warnings"]
    needs: list[dict[str, str]] = result["needsInGame"]
    checks: list[str] = result["checksRun"]
    M = "mod.json"

    def need(code: str, path: str, message: str) -> None:
        if not any(n["code"] == code and n["path"] == path for n in needs):
            needs.append({"code": code, "path": path, "message": message})

    if not os.path.isdir(pack_dir):
        # 工具自损（E_TOOL_ 前缀 = 工具自损 = 退出码 2）：命令行给错了路径，不是包的问题，不进校验 errors，由 main 转成 E_TOOL_PACK_DIR
        raise ToolPackDirError("包目录不存在或不是目录：" + str(pack_dir))

    # ---- 1. mod.json 字节层 ----
    checks.append("manifest.file")
    manifest_path = os.path.join(pack_dir, "mod.json")
    if not os.path.isfile(manifest_path):
        errors.append(err("E_MANIFEST_MISSING", M, "包目录里没有 mod.json"))
        return _finish(result, None)
    data, problems = read_json_strict(manifest_path, MAX_MANIFEST_BYTES)
    for code, message in problems:
        if code == "IO":  # 工具自损（L7 / C1）：不是包的问题，不进校验 errors，由 main 转成 E_TOOL_IO、退出码 2
            raise ToolIoError("读 mod.json 时系统 I/O 失败：" + message + "；不是包的问题")
        errors.append(err({"ENCODING": "E_MANIFEST_ENCODING", "SIZE": "E_MANIFEST_SIZE", "SYNTAX": "E_MANIFEST_JSON",
                           "DUP_KEY": "E_MANIFEST_DUP_KEY"}.get(code, "E_MANIFEST_JSON"), M, message))
    if data is None:
        return _finish(result, None)
    if not isinstance(data, dict):
        errors.append(err("E_MANIFEST_ROOT", M, f"mod.json 的根必须是对象，实际是 {_type_name(data)}"))
        return _finish(result, None)

    # ---- 2. Schema ----
    try:
        import jsonschema
    except ImportError as exc:
        raise ToolJsonschemaError("缺少 jsonschema：pip install jsonschema（见 scripts/doctor.py）") from exc
    schema, schema_info = load_schema(schema_path)
    result["validator"]["schema"] = schema_info["path"]
    result["validator"]["schemaSource"] = schema_info["source"]
    checks.append("manifest.schema")
    validator = jsonschema.Draft202012Validator(schema)
    for e in sorted(validator.iter_errors(data), key=lambda x: (list(map(str, x.absolute_path)), x.validator)):
        if not e.absolute_path and e.validator in ("required", "anyOf"):
            continue  # 根级必填与"二者非空"由下面手工给出更准确的错误码
        if e.validator == "uniqueItems":
            continue  # 重复项由 E_MANIFEST_DUPLICATE 统一报告
        errors.append(err("E_SCHEMA_" + e.validator.upper(), _json_pointer(list(e.absolute_path), M), describe_schema_error(e)))

    # ---- 3. 根级必填 + 红线 2（explicitContent / saveRisk 必填且真实）----
    checks.extend(["manifest.rules", "redline.manifest"])
    missing = [k for k in schema.get("required", []) if k not in data]
    redline_missing = [k for k in ("explicitContent", "saveRisk") if k in missing]
    for k in redline_missing:
        errors.append(err("E_REDLINE_EXPLICIT_MISSING" if k == "explicitContent" else "E_REDLINE_SAVERISK_MISSING",
                          f"{M}#/{k}", f"mod.json 缺少 {k}；红线 2 要求它必须写出（true / false），不能省略"))
    others = [k for k in missing if k not in redline_missing]
    if others:
        errors.append(err("E_SCHEMA_REQUIRED", M, f"缺少必填字段：{', '.join(others)}"))
    for key in data:
        if key not in MANIFEST_KNOWN_KEYS:
            warnings.append(warn("W_MANIFEST_UNKNOWN_FIELD", f"{M}#/{key}", f"mod.json 有规范未定义的字段 {key}；启动器会保留它但不解释"))

    def arr(key: str) -> list[Any]:
        return data.get(key) if isinstance(data.get(key), list) else []

    # 数组重复（§6.3）
    def report_dups(key: str, keyfn: Any) -> None:
        seen: dict[Any, int] = {}
        for i, item in enumerate(arr(key)):
            try:
                k = keyfn(item)
            except Exception:
                continue
            if not isinstance(k, str):
                continue
            if k in seen:
                errors.append(err("E_MANIFEST_DUPLICATE", f"{M}#/{key}/{i}", f"{key}[{i}] 与 {key}[{seen[k]}] 重复：{k!r}"))
            else:
                seen[k] = i
    report_dups("authors", lambda v: v)
    report_dups("tags", lambda v: v)
    report_dups("languages", lambda v: v.lower())
    report_dups("gameVersions", lambda v: v)
    report_dups("depends", lambda v: v.get("guid") if isinstance(v, dict) else None)
    report_dups("conflicts", lambda v: v.get("guid") if isinstance(v, dict) else None)

    # primaryTag ∈ tags（§6.3）
    tags, primary = arr("tags"), data.get("primaryTag")
    if isinstance(primary, str) and (not tags or primary not in tags):
        errors.append(err("E_TAG_PRIMARY_NOT_IN_TAGS", f"{M}#/primaryTag", f"primaryTag={primary!r} 不在 tags {tags!r} 里"))

    # plugins 与 content 同时为空（§6.4）
    plugins_raw, content_raw = data.get("plugins"), data.get("content")
    if isinstance(plugins_raw, list) and isinstance(content_raw, list) and not plugins_raw and not content_raw:
        errors.append(err("E_EMPTY_NO_PLUGIN_NO_CONTENT", M, "plugins 与 content 不能同时为空：包里至少要有一个插件或一条内容"))

    # name 长度（§3：每语言 1–64 字符；schema 只限 500，这里按规范收紧）
    name = data.get("name")
    if isinstance(name, dict) and name:
        for lang, text in name.items():
            if isinstance(text, str) and len(text) > NAME_MAX_CHARS:
                errors.append(err("E_MANIFEST_NAME_LENGTH", f"{M}#/name/{lang}", f"name.{lang} 有 {len(text)} 个字符，超过 64"))
        if not any(k.lower() in UI_LANGS for k in name):
            warnings.append(warn("W_NAME_LANG_MISSING", f"{M}#/name", "name 里没有 zh-CN 或 en；界面语言缺名时显示会退回其它语言"))
    # 语言码大小写规范化（§3：比较不分大小写，规范写法地区码大写）
    for i, code in enumerate(arr("languages")):
        if isinstance(code, str) and canonical_lang(code) != code:
            warnings.append(warn("W_LANG_CASE", f"{M}#/languages/{i}", f"语言码 {code!r} 建议写成规范形式 {canonical_lang(code)!r}"))
    # gameVersions 含本地版本（警告）
    if isinstance(arr("gameVersions"), list) and arr("gameVersions") and game_version not in arr("gameVersions"):
        warnings.append(warn("W_GAMEVERSIONS_LACKS_LOCAL", f"{M}#/gameVersions",
                             f"gameVersions {arr('gameVersions')} 不含本机游戏版本 {game_version}"))

    # ---- 4. depends / conflicts（§6.6 §6.7 §7）----
    checks.append("depends")
    dep_guids: dict[str, int] = {}
    for i, dep in enumerate(arr("depends")):
        if not isinstance(dep, dict):
            continue
        guid = dep.get("guid")
        if isinstance(guid, str):
            dep_guids.setdefault(guid, i)
        if "version" in dep and isinstance(dep["version"], str):
            problem = check_version_range(dep["version"])
            if problem:
                errors.append(err("E_DEP_VERSION_RANGE_INVALID", f"{M}#/depends/{i}/version", f"版本范围 \"{dep['version']}\": {problem}"))
    own_guids: dict[str, int] = {
        p["guid"]: i for i, p in enumerate(arr("plugins")) if isinstance(p, dict) and isinstance(p.get("guid"), str)
    }
    for guid, i in dep_guids.items():
        if guid in own_guids:
            errors.append(err("E_DEP_CYCLE", f"{M}#/depends/{i}", f"depends 指向本包自己的插件 {guid}（plugins[{own_guids[guid]}]）：单包自环，启动器会拒绝导入"))
    for i, c in enumerate(arr("conflicts")):
        if isinstance(c, dict) and isinstance(c.get("guid"), str):
            if c["guid"] in own_guids or c["guid"] in dep_guids:
                warnings.append(warn("W_DEP_CONFLICT_SELF", f"{M}#/conflicts/{i}",
                                     f"conflicts 里的 {c['guid']} 同时出现在本包的 {'plugins' if c['guid'] in own_guids else 'depends'} 里，自相矛盾"))
    host_guids = {f["hostGuid"] for f in FORMATS.values() if f["hostGuid"]}

    # ---- 5. plugins/ ----
    checks.append("plugins")
    plugins_dir = os.path.join(pack_dir, "plugins")
    plugin_records: list[dict[str, Any]] = []
    declared_dlls: set[str] = set()
    for i, entry in enumerate(arr("plugins")):
        if not isinstance(entry, dict) or not isinstance(entry.get("path"), str):
            continue
        ppath = f"{M}#/plugins/{i}"
        apath = os.path.join(pack_dir, entry["path"])
        if not os.path.exists(apath):
            errors.append(err("E_PLUGIN_PATH_MISSING", f"{ppath}/path", f"plugins[{i}].path={entry['path']!r} 在包里不存在"))
            continue
        dlls: list[str] = []
        if os.path.isdir(apath):
            dlls = sorted(f for f in walk_files(apath) if f.lower().endswith(".dll"))
            if not dlls:
                errors.append(err("E_PLUGIN_PATH_NOT_DLL", f"{ppath}/path", f"plugins[{i}].path={entry['path']!r} 是目录，但里面没有 .dll"))
            elif len(dlls) > 1:
                warnings.append(warn("W_PLUGIN_DIR_MULTIPLE_DLL", f"{ppath}/path", f"目录里有 {len(dlls)} 个 .dll，GUID/版本只要有一个匹配即算通过；建议一条声明对应一个 DLL"))
        elif os.path.isfile(apath):
            if not apath.lower().endswith(".dll"):
                errors.append(err("E_PLUGIN_PATH_NOT_DLL", f"{ppath}/path", f"plugins[{i}].path={entry['path']!r} 不是 .dll 文件"))
                continue
            dlls = [apath]
        else:
            continue
        guid, version = entry.get("guid"), entry.get("version")
        raws: list[bytes] = []
        guid_ok = version_ok = False
        for dll in dlls:
            with open(dll, "rb") as fh:
                raw = fh.read()
            if raw[:2] != b"MZ":
                errors.append(err("E_PLUGIN_PATH_NOT_DLL", rel_posix(pack_dir, dll), "文件没有 MZ 头，不是 Windows 可执行文件"))
                continue
            raws.append(raw)
            declared_dlls.add(os.path.normcase(dll))
            if isinstance(guid, str) and guid.encode("utf-8") in raw:
                guid_ok = True
            if isinstance(version, str) and version.encode("utf-8") in raw:
                version_ok = True
        if raws:
            if isinstance(guid, str) and not guid_ok:
                errors.append(err("E_PLUGIN_GUID_MISMATCH", f"{ppath}/guid",
                                  f"声明的 GUID \"{guid}\" 在 DLL 字节里找不到（readme：GUID 以明文存在特性 blob 里）；请按 DLL 实际的 BepInPlugin GUID 填写"))
            if isinstance(version, str) and not version_ok:
                errors.append(err("E_PLUGIN_VERSION_MISMATCH", f"{ppath}/version",
                                  f"声明的版本 \"{version}\" 在 DLL 字节里找不到；请按 DLL 实际的 BepInPlugin 版本填写"))
            plugin_records.append({"index": i, "guid": guid if isinstance(guid, str) else "", "raws": raws,
                                   "path": rel_posix(pack_dir, dlls[0])})
    # plugins/ 里未声明的 DLL（启动器会整目录联接，它们也会被加载）
    if os.path.isdir(plugins_dir):
        for f in walk_files(plugins_dir):
            if f.lower().endswith(".dll") and os.path.normcase(f) not in declared_dlls:
                warnings.append(warn("W_PLUGIN_UNDECLARED_DLL", rel_posix(pack_dir, f),
                                     "plugins/ 里有未在 mod.json plugins[] 声明的 DLL；整个 plugins/ 目录会被联接到游戏，它也会被加载"))
    # 依赖环（启发式：A、B 的字节里互相含对方 GUID）
    for a in range(len(plugin_records)):
        for b in range(a + 1, len(plugin_records)):
            ra, rb = plugin_records[a], plugin_records[b]
            if not ra["guid"] or not rb["guid"]:
                continue
            if any(rb["guid"].encode() in raw for raw in ra["raws"]) and any(ra["guid"].encode() in raw for raw in rb["raws"]):
                errors.append(err("E_DEP_CYCLE", f"{M}#/plugins/{ra['index']}", f"插件 {ra['guid']}（{ra['path']}）与 {rb['guid']}（{rb['path']}）的 DLL 字节里互相含对方 GUID，疑似互相依赖成环"))
    # DLL 依赖未声明（字节扫描）：DLL 字节里出现「别的」已知 GUID（宿主插件或本包其它插件；不含它自己的 GUID）且 depends 没写 → 警告。
    # 字节扫描分不清硬 / 软依赖，所以两种都报；是硬还是软要用启动器的 dllinfo 读 DLL 元数据来定（处置见 references/error-codes.md）。
    for rec in plugin_records:
        for raw in rec["raws"]:
            for g in sorted(host_guids | set(own_guids)):
                if g != rec["guid"] and g.encode() in raw and g not in dep_guids:
                    warnings.append(warn("W_PLUGIN_DLL_DEP_UNDECLARED", f"{M}#/plugins/{rec['index']}",
                                         f"DLL {rec['path']} 的字节里含 GUID \"{g}\" 但 depends 没写它（字节扫描分不清硬 / 软依赖）："
                                         f"用启动器的 dllinfo 看是硬还是软——硬依赖必须写进 depends，否则启动器拒绝导入；软依赖不必写，写了就成了必装项"))
    if plugin_records:
        need("N_PLUGIN_DEPS_UNREAD", M, "§6.7：DLL 的 BepInDependency 硬依赖清单与最低版本未机检（需解析 .NET 元数据 #Blob）；启动器导入时以 DLL 为准核对")

    # depends 指向包外插件（§6.6：是否已存在由启动器在导入时确认）
    for guid, i in dep_guids.items():
        if guid not in host_guids and guid not in own_guids:
            warnings.append(warn("W_DEP_EXTERNAL", f"{M}#/depends/{i}", f"depends 指向包外插件 {guid}：是否已安装需由启动器导入时确认；若不存在导入会被拒绝"))
            need("N_DEP_EXTERNAL", f"{M}#/depends/{i}", f"确认 BepInEx/plugins 里已装 {guid}（启动器导入时也会检查）")

    # ---- 6. content[] ----
    checks.append("content")
    save_risk = data.get("saveRisk")
    explicit = data.get("explicitContent")
    deploy_keys: dict[str, int] = {}
    stage_types: dict[str, int] = {}
    content_types: set[str] = set()
    covered_roots: list[str] = []
    v_formats: set[str] = set()
    asset_count = 0
    for i, entry in enumerate(content_raw if isinstance(content_raw, list) else []):
        if not isinstance(entry, dict):
            continue
        cpath = f"{M}#/content/{i}"
        fmt = entry.get("format")
        if fmt not in FORMATS:
            continue  # schema 已报
        spec = FORMATS[fmt]
        content_types.add(spec["type"])
        rel = entry.get("path")
        name = entry.get("name")
        if not isinstance(rel, str):
            continue
        apath = os.path.join(pack_dir, rel)
        if not os.path.exists(apath):
            errors.append(err("E_CONTENT_PATH_MISSING", f"{cpath}/path", f"content[{i}].path={rel!r} 在包里不存在"))
            continue
        if spec["pathKind"] == "file" and not os.path.isfile(apath):
            errors.append(err("E_CONTENT_PATH_KIND", f"{cpath}/path", f"{fmt} 的 path 必须指向一个文件，{rel!r} 是目录"))
            continue
        if spec["pathKind"] == "dir" and not os.path.isdir(apath):
            errors.append(err("E_CONTENT_PATH_KIND", f"{cpath}/path", f"{fmt} 的 path 必须指向一个目录，{rel!r} 是文件"))
            continue
        covered_roots.append(os.path.normcase(apath))
        label = f"content[{i}]（{fmt} {rel}）"
        # 宿主插件依赖：§7 声明内容格式 = 自动硬依赖宿主；depends 里不必重复，但写出来更易读
        if spec["hostGuid"] is None:
            warnings.append(warn("W_CONTENT_HOST_GUID_UNKNOWN", f"{cpath}/format", f"{label}：{spec['hostName']} 的 GUID 规范未定（mod-json-v1 §10），无法自动补宿主依赖，depends 也不能校验"))
            need("N_CONTENT_HOST", cpath, f"{label}：确认 AnimReplacer 插件已安装（GUID 未知，启动器无法自动检查）")
        else:
            if spec["hostGuid"] not in dep_guids and spec["hostGuid"] not in own_guids:
                warnings.append(warn("W_DEP_HOST_NOT_DECLARED", cpath, f"{label}：depends 里没写宿主插件 {spec['hostGuid']}；启动器会自动把它当硬依赖，但显式写出（含版本范围）便于核对"))
            need("N_CONTENT_HOST", cpath, f"{label}：确认宿主插件 {spec['hostName']}（{spec['hostGuid']}）已安装并启用（启动器导入时检查启用列表）")
        stem = os.path.splitext(os.path.basename(apath))[0] if os.path.isfile(apath) else os.path.basename(apath)
        # 可机检的交叉核对（name-only）
        if fmt == "sfmpoc-map":
            map_json = os.path.join(apath, "map.json")
            if not os.path.isfile(map_json):
                errors.append(err("E_CONTENT_FILE_MISSING", rel, "sfmpoc-map 内容目录缺少 map.json"))
            else:
                mdata, mproblems = read_json_strict(map_json)
                for code, message in mproblems:
                    errors.append(err({"ENCODING": "E_CONTENT_ENCODING"}.get(code, "E_CONTENT_JSON"), f"{rel}/map.json", message))
                if isinstance(mdata, dict):
                    if mdata.get("id") != name:
                        errors.append(err("E_CONTENT_NAME_MISMATCH", f"{cpath}/name", f"map.json 的 id={mdata.get('id')!r} 必须等于 content[].name={name!r}（也等于目录名）"))
                    st = mdata.get("stageType")
                    if isinstance(st, str):
                        if st in stage_types:
                            errors.append(err("E_CONTENT_CONFLICT_KEY", f"{cpath}/name", f"stageType \"{st}\" 与 content[{stage_types[st]}] 重复（mod-json-v1 §4：stageType 跨包唯一）"))
                        else:
                            stage_types[st] = i
        elif fmt == "more-actions":
            act = os.path.join(apath, "action.json")
            if not os.path.isfile(act):
                errors.append(err("E_CONTENT_FILE_MISSING", rel, "more-actions 动作目录缺少 action.json"))
            else:
                adata, aproblems = read_json_strict(act)
                for code, message in aproblems:
                    errors.append(err({"ENCODING": "E_CONTENT_ENCODING"}.get(code, "E_CONTENT_JSON"), f"{rel}/action.json", message))
                # 定案 L25：独立动作包（声明了 more-actions 且 plugins[] 为空）的 action.json 必须带有效 bundle 或 clipAsset，否则宿主静默跳过。
                # 自带 plugins[] 的 Bicycle 型包跳过内部检查。
                if not any(c in ("IO", "ENCODING", "SIZE", "SYNTAX") for c, _ in aproblems) and not arr("plugins") and not has_more_actions_discoverable_key(adata):
                    errors.append(err("E_MORE_ACTIONS_INERT", f"{rel}/action.json",
                                      "独立动作包（plugins[] 为空）的 action.json 根不是对象，或顶层既没有有效的 bundle 也没有 clipAsset 键（键名不分大小写）：MoreActions 宿主会静默跳过，装了也不会生效"))
            if stem != name:
                errors.append(err("E_CONTENT_NAME_MISMATCH", f"{cpath}/name", f"more-actions 不建链接、目录名就是落点名，name 必须等于目录名 {stem!r}，实际 {name!r}"))
        elif fmt == "custom-missions-v1" and isinstance(name, str) and stem != name:
            warnings.append(warn("W_CONTENT_NAME_DIFFERS", f"{cpath}/name", f"文件名 {stem}.json 与 name={name!r} 不同：部署时链接会叫 CustomMissions/{name}.json（允许，但容易混淆）"))
        elif spec["pathKind"] == "dir" and fmt not in ("texture-replacer", "anim-replacer") and isinstance(name, str) and stem != name:
            warnings.append(warn("W_CONTENT_NAME_DIFFERS", f"{cpath}/name", f"目录名 {stem!r} 与 name={name!r} 不同：落点会用 name（允许，但容易混淆）"))
        if fmt in ("custom-missions-v1", "custom-missions-v2"):
            v_formats.add(fmt)
        # 落点冲突（包内）
        for target in deploy_targets(fmt, name if isinstance(name, str) else "", apath, pack_dir):
            key = target.lower()
            if key in deploy_keys:
                errors.append(err("E_CONTENT_CONFLICT_KEY", f"{cpath}/name", f"落点 {target} 与 content[{deploy_keys[key]}] 相同（mod-json-v1 §4 冲突键）"))
            else:
                deploy_keys[key] = i
        # 文件级检查：白名单 / JSON 可解析 / bundle 头 / 素材计数
        files = [apath] if os.path.isfile(apath) else walk_files(apath)
        for f in files:
            frel = rel_posix(pack_dir, f)
            base = os.path.basename(f).lower()
            within = rel_posix(apath, f) if os.path.isdir(apath) else base
            if base in SYSTEM_JUNK:
                warnings.append(warn("W_FILETYPE_SYSTEM_JUNK", frel, "系统垃圾文件，不应进包"))
                continue
            if not file_allowed(within, spec["exts"], fmt):
                errors.append(err("E_FILETYPE_NOT_ALLOWED", frel, f"{fmt} 内容里不允许此后缀（mod-json-v1 §4 红线 2：只打包规范列出的文件类型）"))
            ext = os.path.splitext(base)[1]
            if ext in ASSET_EXTS:
                asset_count += 1
            if ext == ".json" and fmt != "custom-missions-v1":
                jdata, jproblems = read_json_strict(f)
                for code, message in jproblems:
                    errors.append(err({"ENCODING": "E_CONTENT_ENCODING", "SIZE": "E_CONTENT_JSON"}.get(code, "E_CONTENT_JSON"), frel, message))
            if ext == ".bundle":
                check_bundle_file(f, frel, errors, warnings)
        # 任务 v1：按事实卡逐字段校验
        if fmt == "custom-missions-v1":
            checks.append("content.mission-v1")
            for finding in validate_mission_v1(apath, rel):
                if finding["severity"] == "error":
                    errors.append(finding)
                elif finding["severity"] == "needsInGame":
                    need(finding["code"], finding["path"], finding["message"])
                else:
                    warnings.append(finding)
            try:
                text = open(apath, "rb").read().decode("utf-8", "replace")
            except OSError:
                text = ""
            # 直接被 "!" 取反的状态不算（如 "!Naked" 是"穿着整齐"的条件）
            used = {t for t in re.findall(r"(?<![!A-Za-z0-9_])[A-Za-z_][A-Za-z0-9_]*", text)
                    if t in ADULT_BARE_STATES or t.startswith(ADULT_PREFIXES)}
            if used and explicit is False:
                warnings.append(warn("W_REDLINE_EXPLICIT_SUSPECT", rel,
                                     f"任务文件用到成人向状态名 {', '.join(sorted(used)[:6])}，但 mod.json 的 explicitContent=false；红线 2 要求如实声明"))
        elif spec["contentCheck"] == "none":
            need("N_CONTENT_NOT_CHECKED", cpath, f"{label}：{fmt} 的事实卡本原型期未实现，内容目录未按字段校验（只做了路径 / 文件类型检查），需进游戏验证")
        need("N_CONTENT_PLAYTEST", cpath, f"{label}：进游戏触发后按 references/log-lines.json 判读 LogOutput.log，并口头确认实际效果")
    if {"custom-missions-v1", "custom-missions-v2"} <= v_formats:
        warnings.append(warn("W_MISSION_V1_V2_BOTH", M, "同时含任务 v1 与 v2 内容：两个宿主插件同挂任务 UI、互相覆盖（mod-json-v1 §6 / 调研笔记），建议只用一个"))
    if save_risk is False and content_types & {"mission", "costume"}:
        warnings.append(warn("W_REDLINE_SAVERISK_FALSE", f"{M}#/saveRisk", "任务包 / 服装包默认 saveRisk=true；写 false 需在 README 说明为什么不会影响存档（红线 2：如实声明）"))

    # ---- 7. 包级：文件白名单（plugins/）、未引用文件、图标 ----
    checks.extend(["filetype", "icon", "pack.unreferenced"])
    if os.path.isdir(plugins_dir):
        for f in walk_files(plugins_dir):
            frel = rel_posix(pack_dir, f)
            base = os.path.basename(f).lower()
            if base in SYSTEM_JUNK:
                warnings.append(warn("W_FILETYPE_SYSTEM_JUNK", frel, "系统垃圾文件，不应进包"))
                continue
            if not file_allowed(frel, None, None):
                errors.append(err("E_FILETYPE_NOT_ALLOWED", frel, "plugins/ 里不允许此后缀（只允许 .dll 及插件随附的数据 / 文本 / 字体 / 音频 / bundle / 调试符号）"))
            if f.lower().endswith(".bundle"):
                check_bundle_file(f, frel, errors, warnings)
    all_files = walk_files(pack_dir)
    for f in all_files:
        rel = rel_posix(pack_dir, f)
        ncase = os.path.normcase(f)
        if rel in ROOT_FILES or rel.startswith("plugins/") or any(ncase.startswith(r + os.sep) or ncase == r for r in covered_roots):
            continue
        base = os.path.basename(f).lower()
        if base in SYSTEM_JUNK:
            warnings.append(warn("W_FILETYPE_SYSTEM_JUNK", rel, "系统垃圾文件，不应进包"))
            continue
        if not file_allowed(rel, None, None) and not file_allowed(rel, ALL_CONTENT_EXTS, None):
            errors.append(err("E_FILETYPE_NOT_ALLOWED", rel, "包里出现白名单之外的文件类型（mod-json-v1 §4 只列出了这些类型；红线 2 机检）"))
        else:
            warnings.append(warn("W_PACK_UNREFERENCED_FILE", rel, "这个文件不在 mod.json 的 plugins/ 或 content[].path 里，启动器不会部署它"))
    icon = os.path.join(pack_dir, "icon.png")
    if os.path.isfile(icon):
        with open(icon, "rb") as fh:
            raw = fh.read(32)
        size = read_png_size(raw)
        if size is None:
            errors.append(err("E_ICON_INVALID", "icon.png", "不是合法 PNG（文件头 / IHDR 不对）"))
        elif size != (256, 256):
            warnings.append(warn("W_ICON_SIZE", "icon.png", f"图标是 {size[0]}×{size[1]}，规范建议 256×256"))
    if asset_count:
        warnings.append(warn("W_REDLINE_ASSETS_PROVENANCE", M,
                             f"包里有 {asset_count} 个素材文件（图片 / 模型 / 音频 / 字体 / bundle）：红线 3、4 要求不用游戏自带素材、第三方素材须在 README/CREDITS 写明可再分发来源——校验器无法核实来源，由用户确认"))
        if not os.path.isfile(os.path.join(pack_dir, "README.md")):
            warnings.append(warn("W_REDLINE_NO_README", M, "包里有素材文件但没有 README.md；第三方素材来源无处可写（红线 4）"))
    return _finish(result, jsonschema)


def check_bundle_file(path: str, rel: str, errors: list[Finding], warnings: list[Finding]) -> None:
    """bundle 文件头两档判定（#3 负责人定案 L13）的统一出口：内容文件与 plugins/ 下的 bundle 都走这里。

    check_bundle_header 给 "bad" → E_BUNDLE_HEADER；"mismatch" → W_BUNDLE_HEADER_MISMATCH；"ok" → 不出条目。
    """
    level, message = check_bundle_header(path)
    if level == "bad":
        errors.append(err("E_BUNDLE_HEADER", rel, f"bundle 头检查未通过：{message}（要求：签名是 UnityFS，头部 size 字段 = 文件大小）"))
    elif level == "mismatch":
        warnings.append(warn("W_BUNDLE_HEADER_MISMATCH", rel,
                             f"bundle 头与已验证的版本不符：{message}（已验证：格式版本 8，修订 {'/'.join(sorted(BUNDLE_REVISIONS))}）；"
                             "未在该版本上实测，进游戏确认能否加载，不能就用 Unity 2022.3.62f2 重新打包"))


def _finish(result: dict[str, Any], jsonschema_module: Any) -> dict[str, Any]:
    """去重、排序、定 ok；jsonschema 可用时顺带校验报告自身形状。"""
    seen: set[tuple[str, str]] = set()
    for key in ("errors", "warnings"):
        uniq: list[Finding] = []
        for f in sorted(result[key], key=lambda x: (x["path"], x["code"], x["message"])):
            sig = (f["code"], f["path"])
            if sig in seen and key == "errors" and any(u["code"] == f["code"] and u["path"] == f["path"] for u in uniq):
                continue
            uniq.append(f)
            seen.add(sig)
        result[key] = uniq
    result["needsInGame"].sort(key=lambda n: (n["path"], n["code"]))
    result["checksRun"] = sorted(set(result["checksRun"]))
    result["ok"] = not result["errors"]
    return result


# ---------------------------------------------------------------------------
# 报告
# ---------------------------------------------------------------------------
def render_markdown(result: dict[str, Any]) -> str:
    v = result["validator"]
    lines = [
        f"# 校验报告：{os.path.basename(result['pack'])}",
        "",
        f"- 包目录：`{result['pack']}`",
        f"- 校验器：{v['name']} v{v['version']}（schema：{v.get('schema')}，来源 {v.get('schemaSource')}；本机游戏版本 {v.get('gameVersion')}）",
        f"- 时间：{v.get('time')}",
        f"- 结论：{'**通过（0 错误）**' if result['ok'] else '**未通过**'}；错误 {len(result['errors'])} 条，警告 {len(result['warnings'])} 条，需进游戏 / 用户确认 {len(result['needsInGame'])} 条",
        "",
    ]
    for title, key in (("错误（必须修正，0 错误才算生成完成）", "errors"), ("警告（逐条判断，决定不改要在 README 说明）", "warnings"),
                       ("需进游戏验证 / 用户确认", "needsInGame")):
        lines.append(f"## {title}：{len(result[key])} 条")
        lines.append("")
        if not result[key]:
            lines.append("（无）")
        else:
            lines.append("| 错误码 | 位置 | 说明 |" if key != "needsInGame" else "| 编号 | 位置 | 说明 |")
            lines.append("|---|---|---|")
            for f in result[key]:
                lines.append(f"| `{f['code']}` | `{f['path']}` | {f['message'].replace('|', '\\|')} |")
        lines.append("")
    lines.append("## 已执行的检查")
    lines.append("")
    lines.append("、".join(f"`{c}`" for c in result["checksRun"]) or "（无）")
    lines.append("")
    lines.extend([
        "## 下一步",
        "",
        "1. 0 错误后：按 SKILL.md 第 3 步运行 `scripts/deploy_commands.py` 打印部署命令，交给用户手动执行（skill 不写游戏目录、不建链接）。",
        "2. 用户进游戏触发内容并退出后：运行 `scripts/judge_log.py` 判读 `BepInEx/LogOutput.log`，把结论回填到下面。",
        "",
        "## 进游戏验证结论",
        "",
        "（待回填：判读时间、judge_log.py 结论、用户口头确认的实际效果）",
        "",
    ])
    return "\n".join(lines)


def write_reports(result: dict[str, Any], report_dir: str) -> tuple[str, str]:
    os.makedirs(report_dir, exist_ok=True)
    base = os.path.basename(result["pack"]) or "pack"
    json_path = os.path.join(report_dir, f"{base}-validation.json")
    md_path = os.path.join(report_dir, f"{base}-validation.md")
    with open(json_path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(json.dumps(result, ensure_ascii=False, indent=2) + "\n")
    with open(md_path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(render_markdown(result))
    return json_path, md_path


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):  # Windows 控制台默认不是 UTF-8，统一成 UTF-8
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(prog="validate_mod.py", description="校验 mod 包（mod-json-v1）。stdout 输出 JSON。")
    parser.add_argument("pack_dir", help="包目录（含 mod.json）")
    parser.add_argument("--report-dir", help="报告目录（必须在包目录之外；默认 <包目录>/../reports/）")
    parser.add_argument("--no-report", action="store_true", help="只输出 JSON，不写报告文件")
    parser.add_argument("--schema", help="改用指定的 mod-json v1.schema.json")
    parser.add_argument("--game-version", help="本机游戏版本（默认 1.1.3；只影响 gameVersions 提示）")
    args = parser.parse_args(argv)

    def fail(code: str, message: str) -> int:
        print(json.dumps({"ok": False, "errors": [{"code": code, "severity": "error", "path": args.pack_dir, "message": message}],
                          "warnings": [], "needsInGame": [], "checksRun": [],
                          "validator": {"name": TOOL_NAME, "version": SKILL_VERSION}}, ensure_ascii=False))
        print(f"{code}: {message}", file=sys.stderr)
        return 2

    try:
        result = validate_pack(args.pack_dir, args.schema, args.game_version)
    except ToolError as exc:  # 每个工具自损异常自带 code（E_TOOL_ 前缀 = 工具自损 = 退出码 2）；码名都是字面量，不在这里拼
        return fail(exc.code, str(exc))
    except ImportError as exc:  # 兜底：别处冒出来、没来得及包成 ToolError 的 ImportError 也算工具自损
        return fail("E_TOOL_JSONSCHEMA", str(exc))
    if not args.no_report:
        pack_real = os.path.realpath(result["pack"])
        report_dir = os.path.realpath(args.report_dir or os.path.join(result["pack"], "..", "reports"))
        if report_dir == pack_real or report_dir.startswith(pack_real + os.sep):
            return fail("E_TOOL_REPORT_DIR", f"报告目录 {report_dir} 在包目录 {pack_real} 之内；报告必须写到包外（--report-dir）")
        try:
            jp, mp = write_reports(result, report_dir)
        except OSError as exc:
            return fail("E_TOOL_REPORT_WRITE", f"无法写报告：{exc}")
        result["report"] = {"json": jp, "markdown": mp}
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0 if result["ok"] else 1


if __name__ == "__main__":
    sys.exit(main())
