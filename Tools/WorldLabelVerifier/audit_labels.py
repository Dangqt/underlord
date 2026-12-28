#!/usr/bin/env python3
"""World-label audit + conformance check (T-061 / Lux).

Reads the WorldTitleTag components out of the two real scene files, rebuilds the expected label list from
`Editor/SceneWiringBuilder.cs` (BuildWorldLabels + AttachHandsInteractables) + `Scripts/Gameplay/WorldUI/
WorldLabelPresets.cs`, and compares every wired label (Gate G: 62 = Ashford 35 + City_B 27, incl. the Hands
Trash Collector and Stash Locker in both scenes): exact title/subtitle pairs, WorldLabelFit caps, empties,
duplicates, the 16-char copy-rule deltas, and the deterministic interactable prompts against the 36-char pill cap
(Leap 2 with the copy-table overrides actually wired in BuildAshfordLeap2 / BuildCityBLeap2, plus the Hands
Wave A defaults from HandsPromptFormat.cs).

  City_Ashford.unity is binary-serialised (Unity 6): WorldTitleTag blocks are found by the class-identifier
  string "Underlord.Gameplay.WorldUI.WorldTitleTag" and decoded as align4 length-prefixed UTF-8 strings
  (title, subtitle) + float heightOffset + bool showPrompt + float promptRange. (GameObject names are not
  stored next to the tag block in the binary format, so Ashford is compared as an exact title/subtitle multiset
  against the builder's expected list; City_B is compared per object name.)
  City_B.unity is text YAML: blocks are matched by the WorldTitleTag script GUID and the YAML escapes decoded.

Pills are NOT serialised in the tags: WorldLabelWidget builds "[E] " + IInteractable.GetPromptText() at runtime.
Usage: python3 audit_labels.py   (any cwd; paths relative to this file). Exit 0 = conformant, 1 = mismatch.
"""
import collections
import os
import re
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Project"))
SCENES = [
    ("City_Ashford", True, os.path.join(ROOT, "Scenes", "City_Ashford.unity")),
    ("City_B", False, os.path.join(ROOT, "Scenes", "City_B.unity")),
]
PRESETS_CS = os.path.join(ROOT, "Scripts", "Gameplay", "WorldUI", "WorldLabelPresets.cs")
BUILDER_CS = os.path.join(ROOT, "Editor", "SceneWiringBuilder.cs")
BALANCE_ASSET = os.path.join(ROOT, "Data", "Core", "BalanceConfig.asset")

FIT_TITLE_MAX = 30
FIT_SUBTITLE_MAX = 44
FIT_PILL_MAX = 36
COPY_RULE_TITLE = 16
ELL = "\u2026"
SEPS = ["\u00b7", "\u2014", "\u2013", "-", "&", "/", "|", "\u2022"]


# ----------------------------------------------------------------------------------------------- WorldLabelFit replica

def _norm(t):
    return " ".join((t or "").split())


def _trim_seps(t, cut):
    changed = True
    while changed and cut > 0:
        changed = False
        end = cut
        while end > 0 and t[end - 1] == " ":
            end -= 1
        for sep in SEPS:
            st = end - len(sep)
            if st < 0 or t[st:st + len(sep)] != sep:
                continue
            if st > 0 and t[st - 1] != " ":
                continue
            nc = st
            while nc > 0 and t[nc - 1] == " ":
                nc -= 1
            cut = nc
            changed = True
            break
    return cut


def fit(text, max_chars):
    """WorldLabelFit.Fit: normalise + word-boundary ellipsis (hard cut only for a single word longer than the cap)."""
    t = _norm(text)
    if max_chars <= 0:
        return ""
    if len(t) <= max_chars:
        return t
    if max_chars == 1:
        return ELL
    budget = max_chars - 1
    if t[budget] == " ":
        cut = budget
    else:
        sp = t.rfind(" ", 0, budget)
        if sp <= 0:
            return t[:budget] + ELL
        cut = sp
    while cut > 0 and t[cut - 1] == " ":
        cut -= 1
    cut = _trim_seps(t, cut)
    return ELL if cut <= 0 else t[:cut] + ELL


def pill(key, label, max_chars=FIT_PILL_MAX):
    """WorldLabelFit.Pill: "[E] label" fitted into max_chars, prefix always preserved."""
    body = _norm(label)
    if not body:
        return ""
    k = _norm(key) or "E"
    prefix = "[" + k + "] "
    if len(prefix) + len(body) <= max_chars:
        return prefix + body
    budget = max_chars - len(prefix)
    if budget <= 0:
        return prefix.rstrip(" ")
    return prefix + fit(body, budget)


# ----------------------------------------------------------------------------------------------- scene parsing

def guid_of(name):
    g = open(os.path.join(ROOT, "Scripts/Gameplay/WorldUI", name + ".cs.meta")).read()
    return re.search(r"guid:\s*([0-9a-f]+)", g).group(1)


GUID_TAG = guid_of("WorldTitleTag")
GUID_DIR = guid_of("WorldLabelDirector")
GUID_WIDGET = guid_of("WorldLabelWidget")
CLASS_TAG = b"Underlord.Gameplay.WorldUI.WorldTitleTag\x00"


def align4(o):
    return (o + 3) & ~3


def read_str(b, o):
    o = align4(o)
    n = struct.unpack_from("<i", b, o)[0]
    s = b[o + 4:o + 4 + n].decode("utf-8")
    return s, o + 4 + n


def yaml_dq(s):
    out = []
    i = 0
    while i < len(s):
        c = s[i]
        if c == "\\" and i + 1 < len(s):
            n = s[i + 1]
            if n == "x":
                out.append(chr(int(s[i + 2:i + 4], 16))); i += 4; continue
            if n == "u":
                out.append(chr(int(s[i + 2:i + 6], 16))); i += 6; continue
            if n == "U":
                out.append(chr(int(s[i + 2:i + 10], 16))); i += 10; continue
            if n == "n":
                out.append("\n"); i += 2; continue
            if n == "t":
                out.append("\t"); i += 2; continue
            out.append(n); i += 2; continue
        out.append(c); i += 1
    return "".join(out)


def parse_text_yaml(path, tag_guid, dir_guid, widget_guid):
    text = open(path, encoding="utf-8").read()
    docs = re.split(r"^--- !u!(\d+) &(-?\d+)(?: stripped)?\s*$", text, flags=re.M)
    blocks = [(docs[i], docs[i + 1], docs[i + 2]) for i in range(1, len(docs), 3)]
    go_names = {}
    for cls, fid, body in blocks:
        if cls == "1":
            m = re.search(r"^\s*m_Name:\s*(.*)$", body, flags=re.M)
            if m:
                v = m.group(1).strip()
                if v.startswith("'") and v.endswith("'"):
                    v = v[1:-1].replace("''", "'")
                elif v.startswith('"') and v.endswith('"'):
                    v = yaml_dq(v[1:-1])
                go_names[fid] = v

    def unq(v):
        v = v.strip()
        if v.startswith("'") and v.endswith("'"):
            return v[1:-1].replace("''", "'")
        if v.startswith('"') and v.endswith('"'):
            return yaml_dq(v[1:-1])
        return v

    tags, dirs, widgets = [], [], []
    for cls, fid, body in blocks:
        if cls != "114":
            continue
        g = re.search(r"m_Script:.*guid:\s*([0-9a-f]+)", body)
        if not g:
            continue
        mgo = re.search(r"m_GameObject:\s*\{fileID:\s*(-?\d+)\}", body)
        name = go_names.get(mgo.group(1), "?") if mgo else "?"
        if g.group(1) == tag_guid:
            f = {}
            for k in ("title", "subtitle", "heightOffset", "showPrompt", "promptRange"):
                m = re.search(r"^\s*%s:\s*(.*)$" % k, body, flags=re.M)
                if m:
                    f[k] = unq(m.group(1))
            tags.append((name, f))
        elif g.group(1) == dir_guid:
            dirs.append(name)
        elif g.group(1) == widget_guid:
            widgets.append(name)
    return tags, dirs, widgets


def parse_binary(path, names_available=False):
    b = open(path, "rb").read()
    tags = []
    start = 0
    while True:
        i = b.find(CLASS_TAG, start)
        if i < 0:
            break
        start = i + 1
        o = i + len(CLASS_TAG)
        try:
            title, o2 = read_str(b, o)
            subtitle, o3 = read_str(b, o2)
            o4 = align4(o3)
            height, = struct.unpack_from("<f", b, o4)
            show = b[o4 + 4] != 0
            prompt_range, = struct.unpack_from("<f", b, o4 + 8)
            tags.append(("?", {"title": title, "subtitle": subtitle, "heightOffset": str(height),
                               "showPrompt": str(show), "promptRange": str(prompt_range)}))
        except Exception as e:  # pragma: no cover
            tags.append(("?", {"title": "<parse error: %s>" % e, "subtitle": ""}))
    dirs = []
    start = 0
    while True:
        j = b.find(b"Underlord.Gameplay.WorldUI.WorldLabelDirector\x00", start)
        if j < 0:
            break
        dirs.append("WorldLabels")
        start = j + 1
    widgets = b.count(b"Underlord.Gameplay.WorldUI.WorldLabelWidget\x00")
    return tags, dirs, widgets


# ----------------------------------------------------------------------------------------------- presets + builder

def cs_literal(tok):
    tok = tok.strip()
    if len(tok) < 2 or not (tok.startswith('"') and tok.endswith('"')):
        return None
    body = tok[1:-1]
    out = []
    i = 0
    while i < len(body):
        c = body[i]
        if c == "\\" and i + 1 < len(body):
            n = body[i + 1]
            if n == "u":
                out.append(chr(int(body[i + 2:i + 6], 16))); i += 6; continue
            if n == "x":
                out.append(chr(int(body[i + 2:i + 4], 16))); i += 4; continue
            if n == "n":
                out.append("\n"); i += 2; continue
            if n == "t":
                out.append("\t"); i += 2; continue
            out.append(n); i += 2; continue
        out.append(c)
        i += 1
    return "".join(out)


def parse_cs_consts(text):
    exprs = {}
    for m in re.finditer(r'public const (?:string|int) (\w+)\s*=\s*([^;]+);', text):
        exprs[m.group(1)] = m.group(2).strip()
    return exprs


def cs_eval_string(expr, exprs, depth=0):
    if depth > 8:
        raise ValueError("const recursion too deep: " + expr)
    parts = [p.strip() for p in expr.split(" + ")]
    out = []
    for p in parts:
        lit = cs_literal(p)
        if lit is not None:
            out.append(lit)
            continue
        if p in exprs:
            sub = exprs[p]
            sl = cs_literal(sub)
            if sl is not None:
                out.append(sl)
            else:
                out.append(cs_eval_string(sub, exprs, depth + 1))
            continue
        raise ValueError("cannot evaluate C# string const expression token: %r" % p)
    return "".join(out)


# Copy property -> (title const, subtitle const) in WorldLabelPresets.cs
COPY_CONSTS = {
    "WarRoom": ("WarRoomTitle", "WarRoomSubtitle"),
    "ChopBench": ("ChopBenchTitle", "ChopBenchSubtitle"),
    "ChopShop": ("ChopShopTitle", "ChopShopSubtitle"),
    "ChopShopOwned": ("ChopShopTitle", "ChopShopOwnedSubtitle"),
    "LabBench": ("LabBenchTitle", "LabBenchSubtitle"),
    "ConvoyBoard": ("ConvoyBoardTitle", "ConvoyBoardSubtitle"),
    "MarketBoard": ("MarketBoardTitle", "MarketBoardSubtitle"),
    "Wiretap": ("WiretapTitle", "WiretapSubtitle"),
    "WeighStation": ("WeighStationTitle", "WeighStationSubtitle"),
    "SitDownBooth": ("SitDownBoothTitle", "SitDownBoothSubtitle"),
    "ShellOffice": ("ShellOfficeTitle", "ShellOfficeSubtitle"),
    "CashDrop": ("CashDropTitle", "CashDropSubtitle"),
    "CaseFileBoard": ("CaseFileBoardTitle", "CaseFileBoardSubtitle"),
    "NoticeBoard": ("NoticeBoardTitle", "NoticeBoardSubtitle"),
    "NewYorkGate": ("NewYorkGateTitle", "NewYorkGateSubtitle"),
    "CommissionPhone": ("CommissionPhoneTitle", "CommissionPhoneSubtitle"),
    "ModTerminal": ("ModTerminalTitle", "ModTerminalSubtitle"),
}
CIVIC_CONSTS = {
    "sheriff": ("CivicSheriffTitle", "CivicSheriffSubtitle"),
    "judge": ("CivicJudgeTitle", "CivicJudgeSubtitle"),
    "mayor": ("CivicMayorTitle", "CivicMayorSubtitle"),
    "union_boss": ("CivicUnionBossTitle", "CivicUnionBossSubtitle"),
}
# WorldLabelPresets.Hands(key) -> (title const, subtitle const) for the Hands loop (Wave A) presets
HANDS_CONSTS = {
    "grow_tent": ("GrowTentTitle", "GrowTentSubtitle"),
    "shroom_chamber": ("ShroomChamberTitle", "ShroomChamberSubtitle"),
    "chem_station": ("ChemStationTitle", "ChemStationSubtitle"),
    "lab_oven": ("LabOvenTitle", "LabOvenSubtitle"),
    "shatter_bench": ("ShatterBenchTitle", "ShatterBenchSubtitle"),
    "soak_vat": ("SoakVatTitle", "SoakVatSubtitle"),
    "brick_press": ("BrickPressTitle", "BrickPressSubtitle"),
    "trash_collector": ("TrashCollectorTitle", "TrashCollectorSubtitle"),
    "trash_bag": ("TrashBagTitle", "TrashBagSubtitle"),
    "stash_locker": ("StashLockerTitle", "StashLockerSubtitle"),
    "storage_locker": ("StorageLockerTitle", "StorageLockerSubtitle"),
    "room_stash": ("RoomStashTitle", "RoomStashSubtitle"),
    "warehouse_stash": ("WarehouseStashTitle", "WarehouseStashSubtitle"),
    "trunk": ("TrunkTitle", "TrunkSubtitle"),
    "checkpoint": ("CheckpointTitle", "CheckpointSubtitle"),
    "your_car": ("YourCarTitle", "YourCarSubtitle"),
    "dealer_post": ("DealerPostTitle", "DealerPostSubtitle"),
}


def load_presets():
    exprs = parse_cs_consts(open(PRESETS_CS, encoding="utf-8").read())
    table = {}

    def const(name):
        return cs_eval_string(exprs[name], exprs)

    for name, (tk, sk) in COPY_CONSTS.items():
        table[name] = (const(tk), const(sk))
    for pid, (tk, sk) in CIVIC_CONSTS.items():
        table["CivicDesk:" + pid] = (const(tk), const(sk))
    for key, (tk, sk) in HANDS_CONSTS.items():
        table["Hands:" + key] = (const(tk), const(sk))
    for pn in ("ConvoyBoardPrompt", "MarketBoardPrompt", "WiretapPromptPlace", "WiretapPromptActive",
               "CivicDeskPromptBribe", "CivicDeskPromptInPocket", "LabBenchPromptUpgrade", "LabBenchPromptMaxed"):
        if pn in exprs:
            table[pn] = const(pn)
    return exprs, table


def preset_copy(exprs, table, name, arg):
    """Evaluate a WorldLabelPresets expression used in the builder -> (title, subtitle)."""
    if name == "ChopShopSign":
        prefix = cs_eval_string(exprs["SignPrefix"], exprs)
        title = cs_eval_string(exprs["ChopShopTitle"], exprs)
        sub = cs_eval_string(exprs["ChopShopSignSubtitle"], exprs)
        city = _norm(arg or "")
        t = title if not city else prefix + city + " " + title
        return (t, sub)
    if name == "CivicDesk":
        key = "CivicDesk:" + _norm(arg or "").lower()
        if key not in table:
            raise ValueError("unknown pillar in builder: %r" % arg)
        return table[key]
    if name == "Hands":
        key = "Hands:" + _norm(arg or "").lower()
        if key not in table:
            raise ValueError("unknown Hands key in builder: %r" % arg)
        return table[key]
    if name in table:
        return table[name]
    raise ValueError("unknown WorldLabelPresets accessor in builder: %r" % name)


def split_args(s):
    parts = []
    cur = []
    inq = False
    depth = 0
    for ch in s:
        if ch == '"':
            inq = not inq
            cur.append(ch)
            continue
        if not inq:
            if ch in "([":
                depth += 1
            elif ch in ")]":
                depth -= 1
            elif ch == "," and depth == 0:
                parts.append("".join(cur).strip())
                cur = []
                continue
        cur.append(ch)
    if "".join(cur).strip():
        parts.append("".join(cur).strip())
    return parts


def strip_comment(line):
    inq = False
    i = 0
    while i < len(line):
        c = line[i]
        if c == '"':
            inq = not inq
        elif not inq and c == "/" and i + 1 < len(line) and line[i + 1] == "/":
            return line[:i]
        i += 1
    return line


def expected_from_builder(exprs, table):
    """Expected labels rebuilt from SceneWiringBuilder.cs: the two BuildWorldLabels branches (dialogue = Ashford,
    else City_B) plus AttachHandsInteractables (called from both scenes' Build*Hands -> Hands labels in both)."""
    text = open(BUILDER_CS, encoding="utf-8").read()
    start = text.index("private static void BuildWorldLabels(Ctx ctx)")
    end = text.index("private static void TagLabel(", start)
    body = text[start:end].split("\n")
    i_branch = next(i for i, l in enumerate(body) if "if (ctx.dialogue)" in l)
    i_else = next(i for i in range(i_branch + 1, len(body)) if body[i].strip() == "else")
    branch_a = body[i_branch + 2:i_else - 1]
    i_close = next(i for i in range(i_else + 1, len(body)) if body[i].rstrip() == "            }")
    branch_b = body[i_else + 2:i_close]

    pillars = ["sheriff", "judge", "mayor", "union_boss"]
    assign_re = re.compile(r"^(?:WorldLabelPresets\.Copy\s+)?(\w+)\s*=\s*WorldLabelPresets\.(\w+)(?:\((.*)\))?$")

    def run(lines, skip_unknown):
        out = []
        variables = {}
        for raw in lines:
            line = strip_comment(raw).strip()
            if not line or line in ("{", "}") or line.startswith("for (") or line.startswith("string[]"):
                continue
            if line.startswith("if (") or line.startswith("else"):
                if skip_unknown:
                    continue
                raise ValueError("unexpected branch line in BuildWorldLabels: " + line)
            m = assign_re.match(line.rstrip(";"))
            if m:
                var, name, arg = m.group(1), m.group(2), m.group(3)
                if arg is None:
                    variables[var] = ("static", name, None)
                elif arg.strip() == "leap2Pillars[i]":
                    variables[var] = ("loop", name, None)
                else:
                    variables[var] = ("static", name, cs_literal(arg.strip()))
                continue
            if line.startswith("TagLabel(ctx,"):
                inner = line[len("TagLabel(ctx,"):].strip()
                if not inner.endswith(");"):
                    raise ValueError("unparsed TagLabel: " + line)
                parts = split_args(inner[:-2])
                if len(parts) != 3:
                    raise ValueError("unparsed TagLabel: " + line)
                path_expr, t_expr, s_expr = parts
                var = t_expr[:-len(".Title")] if t_expr.endswith(".Title") else None
                if var is not None and s_expr == var + ".Subtitle":
                    if var not in variables:
                        raise ValueError("TagLabel uses unassigned preset variable %r: %s" % (var, line))
                    kind, name, arg = variables[var]
                    if kind == "loop":
                        for p in pillars:
                            t, s = preset_copy(exprs, table, name, p)
                            out.append(("Interactables/CivicDesk_" + p, t, s))
                    else:
                        t, s = preset_copy(exprs, table, name, arg)
                        out.append((cs_literal(path_expr), t, s))
                else:
                    out.append((cs_literal(path_expr), cs_literal(t_expr), cs_literal(s_expr)))
                continue
            if skip_unknown:
                continue
            raise ValueError("unparsed BuildWorldLabels line: " + line)
        return out

    exp_a = run(branch_a, False)
    exp_b = run(branch_b, False)

    # Hands loop (Wave A): AttachHandsInteractables is called from BuildAshfordHands and BuildCityBHands -> both scenes
    hands_body = text.index("private static void AttachHandsInteractables(")
    nxt = re.search(r"\n        private static ", text[hands_body + 10:])
    hands_lines = text[hands_body:hands_body + 10 + nxt.start()].split("\n") if nxt else text[hands_body:].split("\n")
    hands = run(hands_lines, True)
    if not hands:
        raise ValueError("no Hands labels parsed from AttachHandsInteractables")
    return exp_a + hands, exp_b + hands


# ----------------------------------------------------------------------------------------------- prompt audit

HANDS_PROMPT_CS = os.path.join(ROOT, "Scripts", "Gameplay", "Economy", "HandsPromptFormat.cs")


def parse_leap2_wired():
    """SetField(..., "field", WorldLabelPresets.<Const>, ctx) bindings in BuildAshfordLeap2 / BuildCityBLeap2."""
    text = open(BUILDER_CS, encoding="utf-8").read()
    out = {}
    for method, scene in (("BuildAshfordLeap2", "City_Ashford"), ("BuildCityBLeap2", "City_B")):
        a = text.index("private static void " + method + "(")
        m = re.search(r"\n        private static ", text[a + 10:])
        body = text[a:a + 10 + m.start()] if m else text[a:]
        binds = set()
        for bm in re.finditer(r'SetField\(\w+,\s*"(\w+)",\s*WorldLabelPresets\.(\w+),\s*ctx\)', body):
            binds.add((bm.group(1), bm.group(2)))
        out[scene] = binds
    return out


def _fill(template, tokens):
    out = template
    for k, v in tokens.items():
        out = out.replace("{" + k + "}", v)
    return out


def leap2_prompt_audit(exprs, table):
    """Deterministic Leap 2 (L5-L7) prompts: effective copy = the WorldLabelPresets copy-table override when
    SceneWiringBuilder actually binds it (BuildAshfordLeap2 / BuildCityBLeap2), else the built-in default.
    Returns (rows, problems); rows = (scene, object, field, kind, prompt, pill_len, pill_line, over, note)."""
    bal = open(BALANCE_ASSET, encoding="utf-8").read()

    def int_field(name, default):
        m = re.search(r"^\s*%s:\s*(-?\d+)\s*$" % name, bal, flags=re.M)
        return int(m.group(1)) if m else default

    tph = int_field("ticksPerHour", 1)
    hpd = int_field("hoursPerDay", 24)
    wiretap_cost = int_field("wiretapCost", 150)
    wiretap_ticks = int_field("wiretapDurationTicks", 72)
    bribe_cost = int_field("pillarBribeCost", 100)
    favor = int_field("pillarFavorThreshold", 50)
    lab_costs = [150, 350, 700]
    m = re.search(r"^\s*labUpgradeCosts:\s*([0-9a-fA-F]+)i?\s*$", bal, flags=re.M)
    if m:
        raw = bytes.fromhex(m.group(1))
        if len(raw) >= 12:
            lab_costs = list(struct.unpack_from("<3i", raw, 0))
    max_level = int_field("labMaxLevel", 3)
    if wiretap_ticks > 0 and wiretap_ticks % (tph * hpd) == 0:
        dur = "%d d" % (wiretap_ticks // (tph * hpd))
    else:
        dur = "%dh" % ((wiretap_ticks + tph - 1) // tph)

    wired = parse_leap2_wired()
    problems = []
    covered = {"City_Ashford": set(), "City_B": set()}

    # (scene(s), object, field, expected override const or None, built-in default, fill tokens for the override template)
    states = []
    for c in lab_costs:
        states.append(("City_Ashford", "Interactables/LabUpgrade", "promptUpgrade", "LabBenchPromptUpgrade",
                       "Upgrade lab \u2014 $%d dirty" % c, {}))
    states.append(("City_Ashford", "Interactables/LabUpgrade", "promptMaxed", "LabBenchPromptMaxed",
                   "Lab \u2014 maxed (Lv %d)" % max_level, {"level": str(max_level)}))
    states.append(("City_Ashford", "Interactables/LabUpgrade", "promptNotOwned", None, "Not your site", {}))
    states.append(("City_Ashford", "Interactables/LabUpgrade", "promptNotLab", None, "Not a lab site", {}))
    for scene in ("City_Ashford", "City_B"):
        for pid, pname in (("sheriff", "Sheriff"), ("judge", "Judge"), ("mayor", "Mayor"), ("union_boss", "Union Boss")):
            states.append((scene, "Interactables/CivicDesk_" + pid, "promptBribe", "CivicDeskPromptBribe",
                           "Bribe the %s \u2014 $%d" % (pname, bribe_cost), {"name": pname}))
            states.append((scene, "Interactables/CivicDesk_" + pid, "promptInPocket", "CivicDeskPromptInPocket",
                           "Bribe the %s \u2014 in your pocket" % pname, {"name": pname, "favor": str(favor)}))
        states.append((scene, "Interactables/ConvoyBoard", "promptDispatch", "ConvoyBoardPrompt",
                       "Dispatch 4 Herb to Red Mesa \u2014 ETA 2h", {}))
        states.append((scene, "Interactables/ConvoyBoard", "promptNoRoute", None, "No route to Red Mesa", {}))
        states.append((scene, "Interactables/MarketBoard", "prompt", "MarketBoardPrompt", "Check market demand", {}))
        states.append((scene, "Interactables/Wiretap", "promptPlace", "WiretapPromptPlace",
                       "Place wiretap \u2014 $%d clean (%s)" % (wiretap_cost, dur), {}))
        states.append((scene, "Interactables/Wiretap", "promptActive", "WiretapPromptActive",
                       "Wiretap active \u2014 %dh left" % ((wiretap_ticks + tph - 1) // tph), {}))

    rows = []
    for scene, obj, field, const, builtin, tokens in states:
        binds = wired[scene]
        is_wired = False
        if const is not None:
            is_wired = (field, const) in binds
            covered[scene].add((field, const))
            if not is_wired:
                problems.append("%s: expected SetField(..., %r, WorldLabelPresets.%s) in the Leap 2 wiring, not found" % (scene, field, const))
        else:
            for bfield, bconst in binds:
                if bfield == field:
                    problems.append("%s: unexpected WorldLabelPresets.%s binding on field %r (table expects the built-in default)" % (scene, bconst, field))
        if is_wired:
            prompt = _fill(table[const], tokens)
            note = "wired WorldLabelPresets." + const
        else:
            prompt = builtin
            note = "built-in"
        line = pill("E", prompt, FIT_PILL_MAX)
        plen = len("[E] " + prompt)
        over = plen > FIT_PILL_MAX
        retired = (" (retired built-in %d %r was OVER)" % (len("[E] " + builtin), builtin)) if (is_wired and len("[E] " + builtin) > FIT_PILL_MAX) else ""
        rows.append((scene, obj, field, const, prompt, plen, line, over, note + retired))

    for scene, binds in wired.items():
        for field, const in sorted(binds):
            if (field, const) not in covered[scene]:
                problems.append("%s: SceneWiringBuilder binds %s = WorldLabelPresets.%s but the prompt audit table does not cover it" % (scene, field, const))
    return rows, problems


def hands_prompt_audit():
    """Deterministic Hands loop (Wave A) prompts from Scripts/Gameplay/Economy/HandsPromptFormat.cs +
    BalanceConfig.asset. Each row carries the source literal it depends on, checked to exist in that file."""
    src = open(HANDS_PROMPT_CS, encoding="utf-8").read()
    bal = open(BALANCE_ASSET, encoding="utf-8").read()

    def int_field(name, default):
        m = re.search(r"^\s*%s:\s*(-?\d+)\s*$" % name, bal, flags=re.M)
        return int(m.group(1)) if m else default

    def in_source(lit):
        esc = lit.replace("\u2014", "\\u2014").replace("\u00b7", "\\u00b7")
        return ('"' + lit + '"') in src or ('"' + esc + '"') in src

    wh_hour = int_field("warehouseOpenHour", 18)
    cap_locker = int_field("stashCapacityLocker", 24)
    cap_room = int_field("stashCapacityRoom", 12)
    cap_trunk = int_field("stashCapacityTrunk", 40)
    cap_wh = int_field("stashCapacityWarehouse", 200)
    clock = "%02d:00" % (wh_hour % 24)

    # (object, kind, prompt, source literal the row depends on)
    rows = [
        ("Interactables/TrashCollector", "default prompt (waste > 0)", "Recycle the trash", "Recycle the trash"),
        ("Interactables/TrashCollector", "default prompt (waste == 0)", "Nothing to collect \u2014 yard clean.", "Nothing to collect \u2014 yard clean."),
        ("Interactables/StashLocker", "open prompt (kind locker)", "Open the stash locker", "Open the stash locker"),
        ("Interactables/RoomStash", "open prompt (kind room)", "Open the room stash", "Open the room stash"),
        ("Interactables/Trunk", "open prompt (kind trunk)", "Open the trunk", "Open the trunk"),
        ("Interactables/WarehouseStash", "open prompt (kind warehouse)", "Open the warehouse stash", "Open the warehouse stash"),
        ("Interactables/WarehouseStash", "closed prompt", "Warehouse closed \u2014 opens " + clock, "Warehouse closed"),
        ("Interactables/StashLocker", "status example (exists)", "Stash Locker \u2014 12/" + str(cap_locker), "Stash Locker"),
        ("Interactables/RoomStash", "status example (exists)", "Room Stash \u2014 6/" + str(cap_room), "Room Stash"),
        ("Interactables/Trunk", "status example (exists)", "Trunk \u2014 20/" + str(cap_trunk), "Trunk"),
        ("Interactables/WarehouseStash", "status example (exists)", "Warehouse Stash \u2014 50/" + str(cap_wh), "Warehouse Stash"),
    ]
    return [(obj, kind, prompt, in_source(lit)) for obj, kind, prompt, lit in rows]


# ----------------------------------------------------------------------------------------------- main

def main():
    exprs, table = load_presets()
    exp_ash, exp_cityb = expected_from_builder(exprs, table)
    expected = {"City_Ashford": exp_ash, "City_B": exp_cityb}

    problems = []
    total_actual = 0
    total_expected = 0
    longest = None  # (len, scene, title)

    for name, is_ashford, path in SCENES:
        raw = open(path, "rb").read(16)
        if raw.startswith(b"%YAML"):
            tags, dirs, widgets = parse_text_yaml(path, GUID_TAG, GUID_DIR, GUID_WIDGET)
            kind = "text YAML"
        else:
            tags, dirs, widgets = parse_binary(path)
            kind = "binary"
        exp = expected[name]
        total_actual += len(tags)
        total_expected += len(exp)
        print("=== %s.unity (%s): WorldTitleTag=%d (expected %d), WorldLabelDirector=%s, WorldLabelWidget=%d, tags showPrompt=%s promptRange=%s heightOffset=%s" % (
            name, kind, len(tags), len(exp), dirs, widgets if isinstance(widgets, int) else len(widgets),
            sorted(set(f.get("showPrompt", "?") for _, f in tags)),
            sorted(set(f.get("promptRange", "?") for _, f in tags)),
            sorted(set(f.get("heightOffset", "?") for _, f in tags))))
        if len(tags) != len(exp):
            problems.append("%s: tag count %d != expected %d" % (name, len(tags), len(exp)))
        if len(dirs) != 1:
            problems.append("%s: WorldLabelDirector count %d != 1" % (name, len(dirs)))
        if (widgets if isinstance(widgets, int) else len(widgets)) != 0:
            problems.append("%s: unexpected serialized WorldLabelWidget objects" % name)
        for _, f in tags:
            for k in ("heightOffset", "showPrompt", "promptRange"):
                v = f.get(k)
                if k == "showPrompt" and v not in ("True", "1"):
                    problems.append("%s: showPrompt=%r on a tag" % (name, v))
                if k == "promptRange" and v not in ("3.4000000953674316", "3.4"):
                    problems.append("%s: promptRange=%r on a tag" % (name, v))
                if k == "heightOffset" and v not in ("0.0", "0"):
                    problems.append("%s: heightOffset=%r on a tag" % (name, v))

        actual_pairs = collections.Counter((f.get("title", ""), f.get("subtitle", "")) for _, f in tags)
        expected_pairs = collections.Counter((t, s) for _, t, s in exp)
        for pair, n in expected_pairs.items():
            got = actual_pairs.get(pair, 0)
            if got != n:
                problems.append("%s: expected pair x%d in scene, found x%d: %r / %r" % (name, n, got, pair[0], pair[1]))
        for pair, n in actual_pairs.items():
            if expected_pairs.get(pair, 0) != n:
                problems.append("%s: unexpected pair in scene: %r / %r" % (name, pair[0], pair[1]))
        dups = [p for p, n in actual_pairs.items() if n > 1]

        # per-object check where the scene carries names (City_B text YAML; Ashford binary has no names next to tags)
        scene_by_name = {}
        for obj, f in tags:
            if obj != "?":
                scene_by_name.setdefault(obj, []).append((f.get("title", ""), f.get("subtitle", "")))
        per_object = not is_ashford
        matched = 0
        print("  labels (title | subtitle) [%s]:" % ("per object" if per_object else "multiset; object = builder path"))
        for obj, t, s in exp:
            ok = actual_pairs.get((t, s), 0) >= 1
            if per_object:
                leaf = obj.split("/")[-1]
                ok = (leaf in scene_by_name) and ((t, s) in scene_by_name[leaf])
            if ok:
                matched += 1
            else:
                problems.append("%s: missing label for %s: %r / %r" % (name, obj, t, s))
            # caps / fit / empties on the expected copy (same as the scene copy when matched)
            if not t:
                problems.append("%s: empty title on %s" % (name, obj))
            if not s:
                problems.append("%s: empty subtitle on %s" % (name, obj))
            if len(t) > FIT_TITLE_MAX:
                problems.append("%s: title over %d on %s (%d): %r" % (name, FIT_TITLE_MAX, obj, len(t), t))
            if len(s) > FIT_SUBTITLE_MAX:
                problems.append("%s: subtitle over %d on %s (%d): %r" % (name, FIT_SUBTITLE_MAX, obj, len(s), s))
            if fit(t, FIT_TITLE_MAX) != t:
                problems.append("%s: title not fit-stable on %s: %r" % (name, obj, t))
            if fit(s, FIT_SUBTITLE_MAX) != s:
                problems.append("%s: subtitle not fit-stable on %s: %r" % (name, obj, s))
            if longest is None or len(t) > longest[0]:
                longest = (len(t), name, obj, t)
            base_sub = s if len(s) <= 36 else None
            print("    [%s] %-46s | T[%2d] %-32s | S[%2d] %s" % ("OK" if ok else "MISS", obj, len(t), t, len(s), s))
        # same cap checks on the actual scene strings (covers anything extra)
        for (t, s), n in actual_pairs.items():
            if len(t) > FIT_TITLE_MAX or len(s) > FIT_SUBTITLE_MAX or not t or not s:
                problems.append("%s: scene pair out of bounds: %r / %r" % (name, t, s))
            if fit(t, FIT_TITLE_MAX) != t or fit(s, FIT_SUBTITLE_MAX) != s:
                problems.append("%s: scene pair would be altered by WorldLabelFit: %r / %r" % (name, t, s))
        over16 = [(obj, len(t), t) for obj, t, s in exp if len(t) > COPY_RULE_TITLE]
        max_t = max(exp, key=lambda r: len(r[1]))
        max_s = max(exp, key=lambda r: len(r[2]))
        print("  -> matched %d/%d expected labels; distinct scene pairs %d; duplicate scene pairs %d" % (matched, len(exp), len(actual_pairs), len(dups)))
        print("  -> longest title  [%d] %s (%s) | longest subtitle [%d] %s (%s)" % (len(max_t[1]), max_t[1], max_t[0], len(max_s[2]), max_s[2], max_s[0]))
        print("  -> title > 16-char copy rule: %d of %d -> %s" % (len(over16), len(exp), "; ".join("%s [%d]" % (o.split("/")[-1], n) for o, n, _ in over16) if over16 else "none"))

    print("=== TOTAL: expected %d, scene WorldTitleTag %d (Ashford 35 + City_B 27, Gate G: + Trash Collector / Stash Locker in both)" % (total_expected, total_actual))
    if total_expected != total_actual:
        problems.append("total count %d != %d" % (total_actual, total_expected))
    print("=== copy-rule caps: title <= %d, subtitle <= %d, fitted unchanged, no empties, no duplicate pairs" % (FIT_TITLE_MAX, FIT_SUBTITLE_MAX))

    # pill audit: Leap 2 prompts with the copy-table overrides actually wired in SceneWiringBuilder
    print("=== Leap 2 interactable prompt audit (pill = WorldLabelFit.Pill(\"E\", prompt, %d); effective = wired WorldLabelPresets copy-table override, else built-in default)" % FIT_PILL_MAX)
    rows, prompt_problems = leap2_prompt_audit(exprs, table)
    problems.extend(prompt_problems)
    over_pills = []
    for scene, obj, field, const, prompt, plen, line, over, note in rows:
        flag = "OVER" if over else "ok  "
        if over:
            over_pills.append((scene, obj, field, prompt, plen, line))
        print("  [%s] pill %2d  %-14s %-24s %-18s %r  %s" % (flag, plen, scene.replace("City_", ""), obj.replace("Interactables/", ""), field, prompt, note))

    # pill audit: Hands loop (Wave A) defaults (HandsPromptFormat.cs + BalanceConfig.asset)
    print("=== Hands loop (Wave A) prompt audit (HandsPromptFormat.cs defaults + BalanceConfig.asset; pill = WorldLabelFit.Pill(\"E\", prompt, %d))" % FIT_PILL_MAX)
    for obj, kind, prompt, present in hands_prompt_audit():
        if not present:
            problems.append("HandsPromptFormat.cs no longer contains the literal for %s / %s: %r" % (obj, kind, prompt))
        line = pill("E", prompt, FIT_PILL_MAX)
        plen = len("[E] " + prompt)
        over = plen > FIT_PILL_MAX
        if over:
            over_pills.append(("both", obj, kind, prompt, plen, line))
        print("  [%s] pill %2d  %-24s %-28s %r%s" % ("OVER" if over else "ok  ", plen, obj.replace("Interactables/", ""), kind, prompt, "" if present else "  [LITERAL NOT FOUND]"))
    print("  -> prompt copy note: WorldLabelPresets.RoomStashPrompt is 'Open your room stash' (24) while HandsPromptFormat.StashOpenPrompt(\"room\") is 'Open the room stash' (25) - both fit; the interactable emits the HandsPromptFormat string (owner: Frankie/main if the preset const should match).")

    print("  -> prompts whose raw '[E] ' line exceeds %d: %d" % (FIT_PILL_MAX, len(over_pills)))
    for scene, obj, field, prompt, plen, line in over_pills:
        print("     [OVER %d] %s / %s / %s: %r -> widget clamps to [%d] %r" % (plen, scene, obj, field, prompt, len(line), line))

    print("=== RESULT: %s" % ("CONFORMANT (%d/%d labels, 0 problems)" % (total_actual, total_expected) if not problems else "%d PROBLEM(S)" % len(problems)))
    for p in problems:
        print("  PROBLEM: " + p)
    return 0 if not problems else 1


if __name__ == "__main__":
    sys.exit(main())
