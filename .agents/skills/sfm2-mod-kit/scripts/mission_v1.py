# -*- coding: utf-8 -*-
"""任务 v1（custom-missions-v1）内容文件校验。

事实来源：插件随附的 readme.txt（公开格式文档，行号见 references/custom-missions-v1.md）与 4 个官方示例。
只打包 readme 公开写出的状态名 / 舞台名 / 脚本名；游戏内部名字（interop 枚举、资源名）不在此列。
"""
from __future__ import annotations

import re
from typing import Any

from packutil import Finding, err, warn, read_json_strict

# readme.txt:35-42 列出的舞台（1.0.9 时的列表；游戏 1.1.3 是否新增未核对）
STAGES = ["Apart", "Convenience", "FashionShop", "Residence", "ShoppingMall", "StationFront", "Park", "Mansion"]

# readme.txt:73-117 可直接使用的状态名（精确大小写）
BARE_STATES = [
    "Naked", "FrontClosed", "FrontOpen1", "FrontOpen2", "BackClosed", "BackOpen", "Blindfolded",
    "NoHandcuffs", "HandcuffsBack", "HandcuffsObject", "NormalHandcuffs", "KeyedHandcuffs",
    "TimedHandcuffs", "Crouching", "Peeing", "InLight", "Sitting", "Dashing", "Orgasm", "Ecstasy",
    "Futanari", "Detection", "Rank", "HeartRate", "Stamina", "StaminaMax", "Moisture", "Invisible",
    "NearNPC", "InOpenToilet", "NPCArea", "Bodypaint", "VibrationOff", "VibrationLow", "VibrationHigh",
    "VibrationRandom", "PistonOff", "PistonLow", "PistonMedium", "PistonHigh", "PistonRandom",
    "Watched", "ShowingOff", "IsDayTime", "FPCamera", "MissionCompleted", "DroneMissionCompleted",
]
# readme.txt:162-172 可与数字比较的状态
NUMERIC_STATES = [
    "Ecstasy", "Detection", "Item", "MissionCompleted", "DroneMissionCompleted", "MissionCurrCompleted",
    "Rank", "HeartRate", "Stamina", "StaminaMax", "Moisture",
]
# readme.txt:79-157 带后缀的状态类别 → 写作 <类别>_<名字>
CATEGORIES = {
    "Action", "Cosplay", "OwnsCosplay", "AdultToy", "OwnsAdultToy", "Item", "SubCondition",
    "MissionCompleted", "DroneMissionCompleted", "MissionCurrCompleted", "Skill", "Exposed",
}
NUMERIC_CATEGORIES = {"Item", "MissionCompleted", "DroneMissionCompleted", "MissionCurrCompleted"}
EXPOSED_TYPES = {"None", "Front", "Upper", "Hip", "HipCrouch", "All"}
SELECTOR_TYPES = {"NextIndex", "SpecificId", "RandomId"}
AREA_TYPES = {"sphere", "cylinder", "cuboid"}
ITEMCOND_TYPES = {"Coat", "HandcuffKey", "VibeRemocon", "DildoFloor", "DildoWall", "DildoAny"}
DROP_ITEM_TYPES = {"VibeRemocon", "HandcuffKey", "Coat", "DildoFloor", "DildoWall"}
HANDCUFF_TYPES = {"Handcuff", "KeyHandcuff", "TimerHandcuff"}

# 脚本表：参数名 → 类型。类型：num / bool / str / stage / enum:<集合名> / parts / selector
SCRIPT_SPECS: dict[str, dict[str, Any]] = {
    "dropitem": {"req": {"itemtype": "enum:DROP_ITEM_TYPES", "stage": "stage", "x": "num", "y": "num", "z": "num"},
                 "opt": {"compasshidden": "bool"}},
    "collectitem": {"req": {"itemtype": "enum:DROP_ITEM_TYPES"},
                    "opt": {"stage": "stage", "x": "num", "y": "num", "z": "num"}},
    "setvibrator": {"req": {"level": "enum:VIBRATOR_LEVELS"}, "opt": {}},
    "setpiston": {"req": {"level": "enum:PISTON_LEVELS"}, "opt": {}},
    "lockhandcuffs": {"req": {"handcuffstype": "enum:HANDCUFF_TYPES"},
                      "opt": {"attachtoobject": "bool", "duration": "num"}},
    "unlockhandcuffs": {"req": {}, "opt": {}},
    "setplayerposition": {"req": {}, "opt": {k: "num" for k in ("x", "y", "z", "rx", "ry", "rz", "rw")}},
    "setstage": {"req": {"stage": "stage"}, "opt": {"daytime": "bool"}},
    "setaction": {"req": {"action": "str"}, "opt": {}},
    "equipcosplay": {"req": {"parts": "parts"}, "opt": {}},
    "unequipcosplay": {"req": {"parts": "parts"}, "opt": {}},
    "unequipallcosplay": {"req": {}, "opt": {}},
    "equipadulttoy": {"req": {"parts": "parts"}, "opt": {}},
    "unequipadulttoy": {"req": {"parts": "parts"}, "opt": {}},
    # setcheckpoint 只允许出现在 onviolatecondition（readme.txt:250-253）
    "setcheckpoint": {"req": {"selectortype": "selector"}, "opt": {"id": "str", "ids": "ids"},
                      "context": "onviolatecondition"},
}
VIBRATOR_LEVELS = {"Off", "Low", "High", "Random"}
PISTON_LEVELS = {"Off", "Low", "Medium", "High", "Random"}
_ENUMS = {"DROP_ITEM_TYPES": DROP_ITEM_TYPES, "HANDCUFF_TYPES": HANDCUFF_TYPES,
          "VIBRATOR_LEVELS": VIBRATOR_LEVELS, "PISTON_LEVELS": PISTON_LEVELS}
SCRIPT_LABELS = {  # 错误信息里显示的名字（readme 拼写）
    "dropitem": "dropitem", "collectitem": "collectItem", "setvibrator": "setVibrator",
    "setpiston": "setPiston", "lockhandcuffs": "lockHandcuffs", "unlockhandcuffs": "unlockHandcuffs",
    "setplayerposition": "setPlayerPosition", "setstage": "setStage", "setaction": "setAction",
    "equipcosplay": "equipCosplay", "unequipcosplay": "unequipCosplay",
    "unequipallcosplay": "unequipAllCosplay", "equipadulttoy": "equipAdultToy",
    "unequipadulttoy": "unequipAdultToy", "setcheckpoint": "setCheckpoint",
}

TOP_KEYS = {"title", "listmission", "addtitleinlist", "addtitleinpanel", "zones", "subconditions", "checkpoints"}
AREA_KEYS = {"type", "stage", "x", "y", "z", "r", "h", "x1", "y1", "z1", "x2", "y2", "z2", "w",
             "outlinehidden", "compasshidden"}
CONDITION_KEYS = {"rp", "rppersec", "duration", "description", "condition", "reset", "hideprogress",
                  "hidepanel", "itemconditions", "oncomplete", "onmetcondition", "onviolatecondition"}
TRAVEL_KEYS = {"rp", "description", "faildescription", "condition", "itemconditions", "oncomplete",
               "onmetcondition", "onviolatecondition"}
SCRIPT_LIST_KEYS = ("oncomplete", "onmetcondition", "onviolatecondition")
AREA_REQUIRED = {
    "sphere": ("x", "y", "z", "r"),
    "cylinder": ("x", "y", "z", "r", "h"),
    "cuboid": ("x1", "y1", "z1", "x2", "y2", "z2", "w", "h"),
}
# 各类区域 / 带坐标的脚本里表示"位置"的字段：全为 0 视为占位坐标（阶段 2）
AREA_COORDS = {"sphere": ("x", "y", "z"), "cylinder": ("x", "y", "z"),
               "cuboid": ("x1", "y1", "z1", "x2", "y2", "z2")}
_SCRIPT_COORDS = {"dropitem": ("x", "y", "z"), "collectitem": ("x", "y", "z"),
                  "setplayerposition": ("x", "y", "z")}
# 同时列在"可直接使用的状态名"和"可与数字比较"两处的状态名：布尔写法是否生效未实测，推荐比较写法（阶段 2）
DUAL_STATES = set(BARE_STATES) & set(NUMERIC_STATES)

_TOKEN_RE = re.compile(r"\s*(==|!=|>=|<=|>|<|[A-Za-z_][A-Za-z0-9_]*|[+-]?[0-9]+(?:\.[0-9]+)?|.)")


# ---------------------------------------------------------------------------
# 条件表达式：readme.txt:173-190 —— [a,b]=AND，(a,b)=OR，! 取反，可嵌套；状态名在左、数字在右
# ---------------------------------------------------------------------------
class _ExprParser:
    def __init__(self, expr: str) -> None:
        self.tokens = [(m.group(1), m.start(1)) for m in _TOKEN_RE.finditer(expr) if not m.group(1).isspace()]
        self.pos = 0

    def peek(self) -> str | None:
        return self.tokens[self.pos][0] if self.pos < len(self.tokens) else None

    def take(self) -> tuple[str, int]:
        tok = self.tokens[self.pos]
        self.pos += 1
        return tok


def check_expression(expr: Any, path: str, subcondition_ids: set[str]) -> list[Finding]:
    """校验一个 condition 表达式字符串，返回问题列表（无问题 = []）。"""
    if not isinstance(expr, str) or not expr.strip():
        return [err("E_MISSION1_FIELD", path, "condition 必须是非空字符串")]
    out: list[Finding] = []
    if re.search(r"\s", expr):
        out.append(warn("W_MISSION1_EXPR_WHITESPACE", path,
                        f"表达式 \"{expr}\" 含空白；readme 与官方示例都不写空格，建议去掉（是否允许未实测）"))
    parser = _ExprParser(expr)
    syntax: str | None = None
    terms: list[tuple[str, str | None, int]] = []

    def parse_expr() -> None:
        nonlocal syntax
        tok = parser.peek()
        if tok == "[" or tok == "(":
            closing = "]" if tok == "[" else ")"
            parser.take()
            if parser.peek() == closing:
                syntax = "空的分组 [] 或 ()"
                return
            while True:
                parse_expr()
                if syntax:
                    return
                tok = parser.peek()
                if tok == ",":
                    parser.take()
                    continue
                if tok == closing:
                    parser.take()
                    return
                syntax = f"位置 {parser.pos}: 期待 \",\" 或 \"{closing}\"，实际是 \"{tok}\""
                return
        if tok == "!":
            parser.take()
            parse_expr()
            return
        if tok is None:
            syntax = "表达式不完整"
            return
        text, col = parser.take()
        if _is_number(text):
            syntax = f"位置 {col}: 表达式不能以数字 {text} 开头；状态名必须写在左侧（插件 readme）"
            return
        if not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", text):
            syntax = f"位置 {col}: 无法识别的记号 \"{text}\""
            return
        op = None
        if parser.peek() in ("==", "!=", ">=", "<=", ">", "<"):
            op = parser.take()[0]
            if parser.peek() is None:
                syntax = f"位置 {col}: 比较运算符 \"{op}\" 后缺少数字"
                return
            right, rcol = parser.take()
            if not _is_number(right):
                syntax = (f"位置 {rcol}: 比较运算符右侧必须是数字（插件 readme：状态名必须在左侧，"
                          f"\"2<Item_Dildo\" 这种写法无效）")
                return
        terms.append((text, op, col))

    parse_expr()
    if syntax is None and parser.peek() is not None:
        syntax = f"位置 {parser.pos}: 多余的记号 \"{parser.peek()}\""
    if syntax is not None:
        out.append(err("E_MISSION1_EXPR_SYNTAX", path, f"表达式 \"{expr}\" 语法错误：{syntax}"))
        return out
    for state, op, col in terms:
        out.extend(_check_term(expr, state, op, col, path, subcondition_ids))
        if op is None and state in DUAL_STATES:
            # 先逐处记下，validate_mission_v1 末尾汇总成文件级条目
            out.append(Finding("N_MISSION1_NUMERIC_BOOL", "needsInGame", path, state))
    return out


def _is_number(text: str) -> bool:
    return re.fullmatch(r"[+-]?[0-9]+(?:\.[0-9]+)?", text) is not None


def _is_zero(value: Any) -> bool:
    return _type_check(value, (int, float)) and not isinstance(value, bool) and value == 0


def _all_zero(obj: dict, names) -> bool:
    return all(_is_zero(obj.get(n)) for n in names)


def _check_term(expr: str, state: str, op: str | None, col: int, path: str,
                subcondition_ids: set[str]) -> list[Finding]:
    where = f"表达式 \"{expr}\" 位置 {col} 的 \"{state}\""
    if state in BARE_STATES or state in NUMERIC_STATES:
        if op and state not in NUMERIC_STATES:
            return [err("E_MISSION1_EXPR_NOT_COMPARABLE", path,
                        f"{where}：该状态不能与数字比较（可比较的只有插件 readme 列出的 11 个）")]
        return []
    if "_" in state:
        prefix, suffix = state.split("_", 1)
        if prefix not in CATEGORIES or not re.fullmatch(r"[A-Za-z0-9_]+", suffix or ""):
            return [err("E_MISSION1_EXPR_UNKNOWN_STATE", path, f"{where}：不在插件 readme 的状态名列表里")]
        if prefix == "Exposed" and suffix not in EXPOSED_TYPES:
            return [err("E_MISSION1_EXPR_EXPOSED_TYPE", path,
                        f"{where}：Exposed_<type> 的 type 只能是 None / Front / Upper / Hip / HipCrouch / All")]
        if prefix == "SubCondition" and suffix not in subcondition_ids:
            return [err("E_MISSION1_EXPR_SUBCOND_UNKNOWN", path,
                        f"{where}：subconditions 数组里没有 id 为 \"{suffix}\" 的子条件")]
        if op and prefix not in NUMERIC_CATEGORIES:
            return [err("E_MISSION1_EXPR_NOT_COMPARABLE", path,
                        f"{where}：{prefix}_<名字> 类状态不能与数字比较")]
        return []
    if state in CATEGORIES:
        return [err("E_MISSION1_EXPR_CATEGORY_NO_SUFFIX", path,
                    f"{where}：这是状态类别名，必须写成 {state}_<名字>（插件 readme）")]
    return [err("E_MISSION1_EXPR_UNKNOWN_STATE", path, f"{where}：不在插件 readme 的状态名列表里")]


# ---------------------------------------------------------------------------
# 文件结构
# ---------------------------------------------------------------------------
def _type_check(value: Any, types: tuple[type, ...]) -> bool:
    return isinstance(value, types) and not (isinstance(value, bool) and bool not in types)


def _check_scripts(scripts: Any, path: str, ctx: str, checkpoint_ids: set[str]) -> list[Finding]:
    out: list[Finding] = []
    if not isinstance(scripts, list):
        return [err("E_MISSION1_FIELD_TYPE", path, f"{ctx} 必须是脚本对象数组")]
    for i, script in enumerate(scripts):
        spath = f"{path}/{i}"
        if not isinstance(script, dict):
            out.append(err("E_MISSION1_FIELD_TYPE", spath, "脚本必须是对象"))
            continue
        stype = script.get("type")
        if not isinstance(stype, str):
            out.append(err("E_MISSION1_SCRIPT_TYPE", spath, "脚本缺少字符串字段 type"))
            continue
        key = stype.lower()
        spec = SCRIPT_SPECS.get(key)
        if spec is None:
            out.append(err("E_MISSION1_SCRIPT_TYPE", spath,
                           f"未知脚本类型 \"{stype}\"；可用：{', '.join(SCRIPT_LABELS.values())}"))
            continue
        label = SCRIPT_LABELS[key]
        if spec.get("context") and spec["context"] != ctx:
            out.append(err("E_MISSION1_SCRIPT_CONTEXT", spath, f"{label} 只能写在 {spec['context']} 里"))
        for name in spec["req"]:
            if name not in script:
                out.append(err("E_MISSION1_SCRIPT_PARAM", spath, f"{label} 缺少必填参数 {name}"))
        if key == "lockhandcuffs" and script.get("handcuffstype") == "TimerHandcuff" and "duration" not in script:
            out.append(err("E_MISSION1_SCRIPT_PARAM", spath, "lockHandcuffs 的 handcuffstype 为 TimerHandcuff 时必须给 duration（秒）"))
        for name, value in script.items():
            if name == "type":
                continue
            kind = spec["req"].get(name, spec["opt"].get(name))
            if kind is None:
                out.append(warn("W_MISSION1_SCRIPT_PARAM_UNKNOWN", f"{spath}/{name}",
                                f"{label} 没有名为 {name} 的参数（readme 未列出，插件可能忽略）"))
                continue
            problem = _check_param(kind, name, value, spath, label, checkpoint_ids)
            if problem:
                out.append(problem)
        if key in _SCRIPT_COORDS and _all_zero(script, _SCRIPT_COORDS[key]):
            out.append(warn("W_COORD_PLACEHOLDER", spath,
                            f"{label} 的坐标全是 0（占位值）：进游戏按 F9 读取真实坐标后替换"))
    return out


def _check_param(kind: str, name: str, value: Any, spath: str, label: str,
                 checkpoint_ids: set[str]) -> Finding | None:
    p = f"{spath}/{name}"
    if kind == "num":
        if not _type_check(value, (int, float)):
            return err("E_MISSION1_SCRIPT_PARAM", p, f"{label}.{name} 必须是数字")
    elif kind == "bool":
        if not isinstance(value, bool):
            return err("E_MISSION1_SCRIPT_PARAM", p, f"{label}.{name} 必须是 true/false")
    elif kind == "str":
        if not (isinstance(value, str) and value.strip()):
            return err("E_MISSION1_SCRIPT_PARAM", p, f"{label}.{name} 必须是非空字符串")
    elif kind == "stage":
        if value not in STAGES:
            return err("E_MISSION1_STAGE_UNKNOWN", p, f"{label}.{name}=\"{value}\" 不在插件 readme 的舞台列表里")
    elif kind == "parts":
        if not (isinstance(value, list) and value and all(isinstance(v, str) and v for v in value)):
            return err("E_MISSION1_SCRIPT_PARAM", p, f"{label}.{name} 必须是非空字符串数组")
    elif kind.startswith("enum"):
        allowed = _ENUMS[kind.split(":", 1)[1]]
        if value not in allowed:
            return err("E_MISSION1_SCRIPT_PARAM", p,
                       f"{label}.{name}=\"{value}\" 无效；只能是 {', '.join(sorted(allowed))}")
    elif kind == "selector":
        if value not in SELECTOR_TYPES:
            return err("E_MISSION1_SELECTOR_TYPE", p, f"{label}.{name} 只能是 NextIndex / SpecificId / RandomId")
    return None


def _check_selector(obj: dict[str, Any], path: str, checkpoint_ids: set[str], label: str) -> list[Finding]:
    """nextcheckpoint / setCheckpoint 的选择器字段（插件 readme）。SpecificId 的 id 允许为空串（官方示例用空串表示到此结束）。"""
    out: list[Finding] = []
    stype = obj.get("selectortype")
    if stype not in SELECTOR_TYPES:
        out.append(err("E_MISSION1_SELECTOR_TYPE", path, f"{label} 的 selectortype 只能是 NextIndex / SpecificId / RandomId"))
        return out
    if stype == "SpecificId":
        cid = obj.get("id")
        if not isinstance(cid, str):
            out.append(err("E_MISSION1_FIELD", path, f"{label} 为 SpecificId 时必须给字符串 id（空串表示结束）"))
        elif cid and cid not in checkpoint_ids:
            out.append(err("E_MISSION1_CP_REF", f"{path}/id", f"{label} 引用的检查点 id \"{cid}\" 不存在"))
    elif stype == "RandomId":
        ids = obj.get("ids")
        if not (isinstance(ids, list) and ids and all(isinstance(v, str) for v in ids)):
            out.append(err("E_MISSION1_FIELD", path, f"{label} 为 RandomId 时必须给非空字符串数组 ids"))
        else:
            for j, cid in enumerate(ids):
                if cid not in checkpoint_ids:
                    out.append(err("E_MISSION1_CP_REF", f"{path}/ids/{j}", f"{label} 引用的检查点 id \"{cid}\" 不存在"))
    else:
        for extra in ("id", "ids"):
            if extra in obj:
                out.append(warn("W_MISSION1_SELECTOR_EXTRA", f"{path}/{extra}", f"{label} 为 NextIndex 时 {extra} 会被忽略"))
    return out


def _check_itemconditions(value: Any, path: str, zone_ids: set[str]) -> list[Finding]:
    if not isinstance(value, list):
        return [err("E_MISSION1_FIELD_TYPE", path, "itemconditions 必须是数组")]
    out: list[Finding] = []
    for i, item in enumerate(value):
        ipath = f"{path}/{i}"
        if not isinstance(item, dict):
            out.append(err("E_MISSION1_FIELD_TYPE", ipath, "itemconditions 的每一项必须是对象"))
            continue
        if item.get("type") not in ITEMCOND_TYPES:
            out.append(err("E_MISSION1_SCRIPT_PARAM", f"{ipath}/type",
                           f"itemconditions type=\"{item.get('type')}\" 无效；只能是 {', '.join(sorted(ITEMCOND_TYPES))}"))
        if item.get("zone") not in zone_ids:
            out.append(err("E_MISSION1_ZONE_REF", f"{ipath}/zone",
                           f"itemconditions 引用的 zone \"{item.get('zone')}\" 不在 zones 里"))
        for key in item:
            if key not in ("type", "zone"):
                out.append(warn("W_MISSION1_UNKNOWN_FIELD", f"{ipath}/{key}", f"itemconditions 没有字段 {key}（插件 readme）"))
    return out


def _check_condition(cond: Any, path: str, ctx: str, zone_ids: set[str], subcondition_ids: set[str],
                     checkpoint_ids: set[str]) -> list[Finding]:
    """checkpoint.condition（ctx=condition）或 travelcondition（ctx=travelcondition）。"""
    if not isinstance(cond, dict):
        return [err("E_MISSION1_FIELD_TYPE", path, f"{ctx} 必须是对象")]
    out: list[Finding] = []
    known = CONDITION_KEYS if ctx == "condition" else TRAVEL_KEYS
    for key in cond:
        if key not in known:
            extra = ""
            if ctx == "travelcondition" and key in ("duration", "reset"):
                out.append(warn("W_MISSION1_TRAVEL_IGNORED", f"{path}/{key}", "travelcondition 不适用 duration / reset（插件 readme），会被忽略"))
                continue
            if ctx == "travelcondition" and key == "rppersec":
                out.append(err("E_MISSION1_TRAVEL_RPPERSEC", f"{path}/key", "rppersec 不能用于 travelcondition（插件 readme）"))
                continue
            out.append(warn("W_MISSION1_UNKNOWN_FIELD", f"{path}/{key}", f"{ctx} 没有字段 {key}{extra}"))
    if "rp" in cond and "rppersec" in cond:
        out.append(err("E_MISSION1_RP_EXCLUSIVE", path, "rp 与 rppersec 不能同时使用（插件 readme）"))
    for key in ("rp", "rppersec", "duration"):
        if key in cond and not _type_check(cond[key], (int, float)):
            out.append(err("E_MISSION1_FIELD_TYPE", f"{path}/{key}", f"{key} 必须是数字"))
    for key in ("reset", "hideprogress"):
        if key in cond and not isinstance(cond[key], bool):
            out.append(err("E_MISSION1_FIELD_TYPE", f"{path}/{key}", f"{key} 必须是 true/false"))
    if "hidepanel" in cond and not (isinstance(cond["hidepanel"], bool) or cond["hidepanel"] == "IfNotCondition"):
        out.append(err("E_MISSION1_FIELD_TYPE", f"{path}/hidepanel", 'hidepanel 只能是 false / true / "IfNotCondition"'))
    for key in ("description", "faildescription"):
        if key in cond and not isinstance(cond[key], str):
            out.append(err("E_MISSION1_FIELD_TYPE", f"{path}/{key}", f"{key} 必须是字符串"))
    if "description" not in cond:
        out.append(warn("W_MISSION1_NO_DESCRIPTION", path, f"{ctx} 没有 description，玩家在游戏里看不到目标说明"))
    if ctx == "condition" and "condition" not in cond:
        out.append(err("E_MISSION1_FIELD", path, "condition 对象缺少 condition 表达式字符串"))
    elif "condition" in cond:
        out.extend(check_expression(cond["condition"], f"{path}/condition", subcondition_ids))
    if "itemconditions" in cond:
        out.extend(_check_itemconditions(cond["itemconditions"], f"{path}/itemconditions", zone_ids))
    for key in SCRIPT_LIST_KEYS:
        if key in cond:
            out.extend(_check_scripts(cond[key], f"{path}/{key}", key, checkpoint_ids))
    return out


def validate_mission_v1(path: str, rel: str) -> list[Finding]:
    """校验一个任务 v1 JSON 文件，返回问题列表（普通函数，返回 list，不是生成器）。"""
    out: list[Finding] = []
    data, problems = read_json_strict(path)
    for code, message in problems:
        if code == "NOT_OBJECT":
            continue
        code_map = {"ENCODING": "E_MISSION1_ENCODING", "SIZE": "E_MISSION1_SIZE", "SYNTAX": "E_MISSION1_JSON",
                    "DUP_KEY": "E_MISSION1_DUP_KEY", "IO": "E_MISSION1_IO"}.get(code, "E_MISSION1_JSON")
        out.append(err(code_map, rel, message))
    if not isinstance(data, dict):
        if data is not None:
            out.append(err("E_MISSION1_ROOT", rel, "文件根必须是 JSON 对象"))
        return out
    for key in data:
        if key not in TOP_KEYS:
            out.append(warn("W_MISSION1_UNKNOWN_FIELD", f"{rel}#/{key}", f"顶层没有字段 {key}（插件 readme 只列出 {', '.join(sorted(TOP_KEYS))}）"))
    title = data.get("title")
    if not (isinstance(title, str) and title.strip()):
        out.append(err("E_MISSION1_FIELD", f"{rel}#/title", "缺少非空字符串 title（任务标题）"))
    for key in ("listmission", "addtitleinlist", "addtitleinpanel"):
        if key in data and not isinstance(data[key], bool):
            out.append(err("E_MISSION1_FIELD_TYPE", f"{rel}#/{key}", f"{key} 必须是 true/false"))

    # zones
    zone_ids: set[str] = set()
    zones = data.get("zones")
    if not isinstance(zones, list) or not zones:
        out.append(err("E_MISSION1_ZONES_EMPTY", f"{rel}#/zones", "zones 必须是非空数组"))
        zones = []
    for i, zone in enumerate(zones):
        zpath = f"{rel}#/zones/{i}"
        if not isinstance(zone, dict):
            out.append(err("E_MISSION1_FIELD_TYPE", zpath, "zone 必须是对象"))
            continue
        zid = zone.get("id")
        if not isinstance(zid, str) or not zid:
            out.append(err("E_MISSION1_ZONE_ID", f"{zpath}/id", "zone 缺少字符串 id"))
        elif zid in zone_ids:
            out.append(err("E_MISSION1_DUP_ID", f"{zpath}/id", f"zone id \"{zid}\" 重复"))
        else:
            zone_ids.add(zid)
        for key in zone:
            if key not in ("id", "areas"):
                out.append(warn("W_MISSION1_UNKNOWN_FIELD", f"{zpath}/{key}", f"zone 没有字段 {key}"))
        areas = zone.get("areas")
        if not isinstance(areas, list) or not areas:
            out.append(err("E_MISSION1_FIELD", f"{zpath}/areas", "zone 必须有非空 areas 数组"))
            continue
        for j, area in enumerate(areas):
            apath = f"{zpath}/areas/{j}"
            if not isinstance(area, dict):
                out.append(err("E_MISSION1_FIELD_TYPE", apath, "area 必须是对象"))
                continue
            atype = area.get("type")
            if atype not in AREA_TYPES:
                out.append(err("E_MISSION1_AREA_TYPE", f"{apath}/type", f"area type=\"{atype}\" 无效；只能是 sphere / cylinder / cuboid"))
            else:
                for name in AREA_REQUIRED[atype]:
                    if name not in area:
                        out.append(err("E_MISSION1_AREA_FIELD", f"{apath}/{name}", f"{atype} 区域缺少 {name}"))
                    elif not _type_check(area[name], (int, float)):
                        out.append(err("E_MISSION1_AREA_FIELD", f"{apath}/{name}", f"{name} 必须是数字"))
                for name in ("r", "h", "w"):
                    if name in area and _type_check(area[name], (int, float)) and area[name] <= 0:
                        out.append(err("E_MISSION1_AREA_FIELD", f"{apath}/{name}", f"{name} 必须 > 0"))
                if _all_zero(area, AREA_COORDS[atype]):
                    out.append(warn("W_COORD_PLACEHOLDER", apath,
                                    f"{atype} 区域的坐标全是 0（占位值）：进游戏按 F9 读取真实坐标后替换"))
            stage = area.get("stage")
            if stage not in STAGES:
                out.append(err("E_MISSION1_STAGE_UNKNOWN", f"{apath}/stage",
                               f"stage=\"{stage}\" 不在插件 readme 的舞台列表里（{', '.join(STAGES)}）"))
            for key in ("outlinehidden", "compasshidden"):
                if key in area and not isinstance(area[key], bool):
                    out.append(err("E_MISSION1_FIELD_TYPE", f"{apath}/{key}", f"{key} 必须是 true/false"))
            for key in area:
                if key not in AREA_KEYS:
                    out.append(warn("W_MISSION1_UNKNOWN_FIELD", f"{apath}/{key}", f"area 没有字段 {key}"))

    # subconditions
    subcondition_ids: set[str] = set()
    subs = data.get("subconditions", [])
    if subs is None:
        subs = []
    if not isinstance(subs, list):
        out.append(err("E_MISSION1_FIELD_TYPE", f"{rel}#/subconditions", "subconditions 必须是数组"))
        subs = []
    for i, sub in enumerate(subs):
        spath = f"{rel}#/subconditions/{i}"
        if not isinstance(sub, dict):
            out.append(err("E_MISSION1_FIELD_TYPE", spath, "subcondition 必须是对象"))
            continue
        sid = sub.get("id")
        if not isinstance(sid, str) or not sid:
            out.append(err("E_MISSION1_SUBCOND_ID", f"{spath}/id", "subcondition 缺少字符串 id"))
        elif re.search(r"\s", sid):
            out.append(err("E_MISSION1_SUBCOND_ID", f"{spath}/id", f"subcondition id \"{sid}\" 不能含空格（插件 readme）"))
        elif sid in subcondition_ids:
            out.append(err("E_MISSION1_DUP_ID", f"{spath}/id", f"subcondition id \"{sid}\" 重复"))
        else:
            subcondition_ids.add(sid)
        for key in sub:
            if key not in ("id", "condition"):
                out.append(warn("W_MISSION1_UNKNOWN_FIELD", f"{spath}/{key}", f"subcondition 没有字段 {key}"))
    # 第二遍：等所有 id 收齐再校验子条件表达式（子条件之间可互相引用）
    for i, sub in enumerate(subs):
        if isinstance(sub, dict):
            if "condition" not in sub:
                out.append(err("E_MISSION1_FIELD", f"{rel}#/subconditions/{i}/condition", "subcondition 缺少 condition 表达式"))
            else:
                out.extend(check_expression(sub["condition"], f"{rel}#/subconditions/{i}/condition", subcondition_ids))

    # checkpoints（第一遍收 id，第二遍校验引用）
    checkpoints = data.get("checkpoints")
    if not isinstance(checkpoints, list) or not checkpoints:
        out.append(err("E_MISSION1_CHECKPOINTS_EMPTY", f"{rel}#/checkpoints", "checkpoints 必须是非空数组"))
        checkpoints = []
    checkpoint_ids: set[str] = set()
    for i, cp in enumerate(checkpoints):
        if isinstance(cp, dict) and isinstance(cp.get("id"), str) and cp["id"]:
            if cp["id"] in checkpoint_ids:
                out.append(err("E_MISSION1_DUP_ID", f"{rel}#/checkpoints/{i}/id", f"检查点 id \"{cp['id']}\" 重复"))
            else:
                checkpoint_ids.add(cp["id"])
    for i, cp in enumerate(checkpoints):
        cpath = f"{rel}#/checkpoints/{i}"
        if not isinstance(cp, dict):
            out.append(err("E_MISSION1_FIELD_TYPE", cpath, "checkpoint 必须是对象"))
            continue
        for key in cp:
            if key not in ("id", "zone", "condition", "travelcondition", "nextcheckpoint"):
                out.append(warn("W_MISSION1_UNKNOWN_FIELD", f"{cpath}/{key}", f"checkpoint 没有字段 {key}"))
        if cp.get("zone") not in zone_ids:
            out.append(err("E_MISSION1_ZONE_REF", f"{cpath}/zone", f"checkpoint 引用的 zone \"{cp.get('zone')}\" 不在 zones 里"))
        if "condition" not in cp:
            out.append(err("E_MISSION1_FIELD", f"{cpath}/condition", "checkpoint 缺少 condition 对象"))
        else:
            out.extend(_check_condition(cp["condition"], f"{cpath}/condition", "condition", zone_ids, subcondition_ids, checkpoint_ids))
        if "travelcondition" in cp:
            if i == 0:
                out.append(warn("W_MISSION1_TRAVEL_ON_FIRST", f"{cpath}/travelcondition", "第一个检查点不适用 travelcondition（插件 readme）"))
            out.extend(_check_condition(cp["travelcondition"], f"{cpath}/travelcondition", "travelcondition", zone_ids, subcondition_ids, checkpoint_ids))
        if "nextcheckpoint" in cp:
            if not isinstance(cp["nextcheckpoint"], dict):
                out.append(err("E_MISSION1_FIELD_TYPE", f"{cpath}/nextcheckpoint", "nextcheckpoint 必须是对象"))
            else:
                out.extend(_check_selector(cp["nextcheckpoint"], f"{cpath}/nextcheckpoint", checkpoint_ids, "nextcheckpoint"))
    # nextcheckpoint / setCheckpoint 的引用需要全部 id 收齐，这里对引用类错误做二次确认：
    # 上面 _check_selector 在第一遍前 checkpoint_ids 已收齐（先收 id 再遍历），无需再查。
    # 阶段 2：把逐处的占位坐标 / 数值状态当布尔汇总成文件级 needsInGame 条目
    spots = [f["path"] for f in out if f["code"] == "W_COORD_PLACEHOLDER"]
    if spots:
        more = "…" if len(spots) > 4 else ""
        out.append(Finding("N_COORD_UNTESTED", "needsInGame", rel,
                           f"有 {len(spots)} 处坐标是占位值（全 0）：{', '.join(spots[:4])}{more}；"
                           "进游戏按 F9 读取真实坐标并替换后再验证，否则区域 / 掉落物会落在舞台原点"))
    dual = sorted({f["message"] for f in out if f["code"] == "N_MISSION1_NUMERIC_BOOL"})
    if dual:
        out = [f for f in out if f["code"] != "N_MISSION1_NUMERIC_BOOL"]
        out.append(Finding("N_MISSION1_NUMERIC_BOOL", "needsInGame", rel,
                           f"数值状态 {', '.join(dual)} 被当成布尔条件用（直接写或加 ! 取反，不带比较运算符）；"
                           f"是否生效未实测，推荐写成 {' / '.join(st + '<阈值' for st in dual)}（如 Detection<0.5）；"
                           "进游戏时确认该检查点能否达成"))
    return out  # 普通返回：validate_mod.py 按严重级别收进 errors / warnings / needsInGame
