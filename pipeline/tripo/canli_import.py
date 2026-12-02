"""canli akisi: Tripo web ciktisini oyuna alir (kredisiz).

  python pipeline/tripo/canli_import.py <varlik> [<varlik> ...] [--dry]

Her varlik icin (CANLI tablosu):
  1. F:\\KabarmaUretim\\tripo\\canli\\<varlik>\\ altindaki export GLB'yi bulur (defter.jsonl'de 'canli/<varlik>/export' done).
  2. Plana gore Blender hattini kosar:
       rig   (dort ayak, surungen, insansi): pipeline/yaratik_rig.py -> game/assets/models/<varlik>/<varlik>.glb + kemik dokumu
       bird  : clean_asset.py (sadelestirme) + rig_bird.py (rol adli iskelet)
       static: clean_asset.py (suru uyesi, blob, Ata parcasi, pervane)
  3. rig ise kemik dokumunden rol eslemesini cikarir (Tripo dort ayakli / Mixamo) ve creatures.json'daki o turun "rig" blogunu
     metinle degistirir (dosyanin geri kalanina dokunmaz). Koddan govde bodies.json'da yedek olarak kalir (PoseLibrary yedegi).
  4. Kullanilan defter satirlarini pipeline/tripo/ledger_canli.jsonl'e ekler.
Rapor: progress/varlik/canli/<varlik>/ (kemikler.json, rapor).
"""
import json, os, re, sys, glob, math, subprocess, argparse

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = r"F:\KabarmaUretim\tripo\canli"
DEFTER = r"F:\KabarmaUretim\defter.jsonl"
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
CREATURES = os.path.join(ROOT, "game", "data", "creatures.json")
LEDGER = os.path.join(ROOT, "pipeline", "tripo", "ledger_canli.jsonl")

# varlik -> (hat, ucgen[, secenekler]). Hatlar:
#   rig    : yaratik_rig.py + Tripo kemik eslemesi -> creatures.json rig      | bird : clean_asset + rig_bird -> creatures.json
#   body   : rig_from_body.py (koddan govdenin iskeleti) -> creatures.json    | static : clean_asset (kodun kendisi yukler)
#   atarig / azrig : yaratik_rig + esleme -> atalar.json / azman.json "rig"  | azbody : rig_from_body -> azman.json "rig"
#   human  : yaratik_rig (insansi, kendi klipleri; Oyuk koruyucusu kodu yukler) | holding : holding_rig.py (oyuncu kemik adlari)
TABLE = {
    "gidak": ("bird", 5000), "pofuduk": ("rig", 8000), "zipzip": ("rig", 5000),
    "sinsi": ("rig", 8000), "dalli": ("rig", 8000), "bozuk": ("rig", 12000), "vicik": ("rig", 8000), "tosun": ("rig", 12000),
    "vrak": ("rig", 8000), "kizgin": ("rig", 8000), "dehliz": ("rig", 8000), "ayaz_kurdu": ("rig", 8000), "findikci": ("rig", 5000),
    "kiskac": ("body", 8000),  # Tripo dort ayakli iskeleti alti bacakta rol vermiyor (deneme 1 Aralik): koddan govde iskeleti
    "hu": ("bird", 8000), "tukurgen": ("bird", 8000), "kosar": ("bird", 8000), "lesci": ("bird", 8000), "paytak": ("bird", 8000),
    "cekirge": ("static", 600), "vizviz": ("static", 400), "suluk_surusu": ("static", 600), "vizviz_kovan": ("static", 4000),
    "hamurcuk": ("body", 5000), "cizbiz": ("body", 8000), "kivrik": ("body", 8000), "billur": ("body", 8000),
    # Atalar (atalar.json) ve zayif nokta parcalari
    "koca_pofuduk": ("atarig", 30000), "boynuzlu_dede": ("atarig", 30000), "kurbaga_aga": ("atarig", 30000), "buz_tosunu": ("atarig", 30000),
    "dede_boynuz": ("static", 8000), "dede_kovan": ("static", 2000), "aga_kese": ("static", 2000), "aga_nilufer": ("static", 2000),
    "ciyan_bas": ("static", 8000), "ciyan_bogum": ("static", 4000), "ciyan_kuyruk": ("static", 4000), "tosunu_buzul": ("static", 6000),
    "ana_maya": ("static", 30000),
    # Azmanlar (azman.json)
    "azman_homur": ("azrig", 12000), "azman_bozuk": ("azrig", 12000), "azman_kizgin": ("azrig", 12000), "surubasi": ("azrig", 12000),
    "azman_kiskac": ("azbody", 12000, "kiskac", "-x"), "azman_hamur": ("azbody", 12000, "hamurcuk"),
    # Oyuk koruyuculari (kod yukler: OyukGuardians*.cs)
    "kostebek_bey": ("human", 12000), "camur_devi": ("human", 12000), "kuvars_akrebi": ("static", 12000),
    "yarasa": ("static", 1500), "ana_yarasa": ("static", 5000), "buz_aynasi": ("static", 6000),
    # Holding birimleri (HoldingUnitActor yukler)
    "holding_isci": ("holding", 15000), "holding_bekci": ("holding", 15000), "holding_ustabasi": ("holding", 15000),
    "holding_mekanik": ("holding", 15000), "holding_mudur": ("holding", 15000),
}
DATA = {"atarig": ("atalar.json", "atalar"), "azrig": ("azman.json", "azmanlar"), "azbody": ("azman.json", "azmanlar")}

def klass(tris):
    return 'kucuk_yaratik' if tris <= 5000 else 'orta_yaratik' if tris <= 8000 else 'buyuk_yaratik' if tris <= 12000 else 'ata'


def run(cmd):
    print(">", " ".join(cmd))
    r = subprocess.run(cmd, cwd=ROOT)
    if r.returncode != 0:
        raise SystemExit(f"HATA: {cmd[0]} cikis {r.returncode}")


def find_export(asset):
    d = os.path.join(OUT, asset)
    files = sorted(glob.glob(os.path.join(d, "*.glb")), key=os.path.getmtime)
    ex = [f for f in files if "export" in os.path.basename(f)] or files
    return ex[-1] if ex else None


def short_image_names(glb, asset):
    """rig_bird.py goruntu adina onek yigar (yuzlerce karakter); Godot cikarirken Windows yol sinirina takilir
    (_parse_image_save_image). GLB'deki goruntu adlarini kisaltir: <varlik>_<i>."""
    import struct
    raw = open(glb, "rb").read()
    jl = struct.unpack("<I", raw[12:16])[0]
    j = json.loads(raw[20:20 + jl])
    rest = raw[20 + jl:]
    for i, im in enumerate(j.get("images", [])):
        im["name"] = f"{asset}_{i}"
    js = json.dumps(j, separators=(",", ":")).encode()
    js += b" " * ((4 - len(js) % 4) % 4)
    total = 12 + 8 + len(js) + len(rest)
    open(glb, "wb").write(b"glTF" + struct.pack("<II", 2, total) + struct.pack("<I", len(js)) + b"JSON" + js + rest)


def body_roles(body_id):
    """bodies.json govdesinin kemik adlari (_l kemikleri saga aynalanir): rig_from_body iskeletinin rolleri."""
    b = json.load(open(_data_path("bodies.json"), encoding="utf-8"))["bodies"][body_id]
    names = []
    for x in b["bones"]:
        names.append(x["name"])
        if x["name"].endswith("_l"):
            names.append(x["name"][:-2] + "_r")
    return names


def _word_overlap(name, prompt):
    """Tripo AI klip basligi ('Dazed and Wobbling') ile kuyruk istemi arasinda koken/kelime ortusmesi."""
    stop = {"the", "and", "with", "into", "onto", "from", "then", "its", "both", "one", "two", "for", "off", "out", "down", "high", "fast", "slow", "loop", "place", "seamless"}
    def stems(s):
        ws = [w for w in re.findall(r"[a-z]+", s.lower()) if len(w) >= 3 and w not in stop]
        return {w[:4] for w in ws} | set(ws)
    a, b = stems(name), stems(prompt)
    return len(a & b)


def rename_anims(glb, asset):
    """Tripo AI klipleri istemin basiyla ya da kisa baslikla adlanir; kuyruktaki 'name' ile yeniden adlandirir."""
    import struct
    want = {}
    for ln in open(r"F:\KabarmaUretim\kuyruk\canli.jsonl", encoding="utf-8"):
        if not ln.strip():
            continue
        q = json.loads(ln)
        if q["id"].startswith(f"canli/{asset}/anim_") and q["kind"] == "anim":
            want[q["prompt"]] = q["settings"]["name"]
    raw = open(glb, "rb").read()
    jl = struct.unpack("<I", raw[12:16])[0]
    j = json.loads(raw[20:20 + jl])
    rest = raw[20 + jl:]
    out = []
    used = set()
    for a in j.get("animations", []):
        n = a.get("name", "")
        hit = next((v for p, v in want.items() if n and v not in used and (p.startswith(n) or n.startswith(p[:40]))), None)
        if hit is None and n in want.values() and n not in used:
            hit = n
        if hit is None:
            hit = next((v for v in want.values() if v not in used and v in n.lower()), None)
        if hit is None:
            scored = sorted((( _word_overlap(n, p), v) for p, v in want.items() if v not in used), reverse=True)
            if scored and scored[0][0] >= 1:
                hit = scored[0][1]
        if hit:
            a["name"] = hit
            used.add(hit)
        out.append(a.get("name"))
    js = json.dumps(j, separators=(",", ":")).encode()
    js += b" " * ((4 - len(js) % 4) % 4)
    open(glb, "wb").write(b"glTF" + struct.pack("<II", 2, 12 + 8 + len(js) + len(rest)) + struct.pack("<I", len(js)) + b"JSON" + js + rest)
    print(f"{asset}: klipler {out}")


def rig_ok(glb):
    """GLB'de deri (skin) var mi: Tripo rig denemesi basarili mi."""
    import struct
    raw = open(glb, "rb").read(20)
    jl = struct.unpack("<I", raw[12:16])[0]
    with open(glb, "rb") as f:
        f.seek(20)
        j = json.loads(f.read(jl))
    return bool(j.get("skins"))


# ---------- kemik eslemesi ----------

def _short(n):
    return n.split(":")[-1]


def map_mixamo(bones):
    names = {_short(b["name"]): b["name"] for b in bones}
    want = {"hips": "Hips", "spine": "Spine", "chest": "Spine2", "neck": "Neck", "head": "Head",
            "upperarm_l": "LeftArm", "forearm_l": "LeftForeArm", "upperarm_r": "RightArm", "forearm_r": "RightForeArm",
            "thigh_l": "LeftUpLeg", "calf_l": "LeftLeg", "foot_l": "LeftFoot", "thigh_r": "RightUpLeg", "calf_r": "RightLeg", "foot_r": "RightFoot"}
    return {k: names[v] for k, v in want.items() if v in names}


def map_tripo_quad(bones, roles):
    """Tripo 'Diger' iskeleti (tripo::Root, Spine_n, Head_n, <i>_Left/Right_Limb_n, bone_nn) -> rol eslemesi ve Y donusu.
    Model dosyada egik durabilir (Sinsi ~45 derece): butun yonler govde cercevesinde (ileri = arka bacak koklerinden on bacak
    koklerine, sol = yukari x ileri). On bacaklar Tripo'da bas zincirine asilir: 'head' bacak tasimayan ilk Head_k'dir."""
    by = {b["name"]: b for b in bones}
    kids = {}
    for b in bones:
        kids.setdefault(b["parent"], []).append(b["name"])
    def h(n): return by[n]["head"]
    def sub(n):
        out, st = [], [n]
        while st:
            x = st.pop(); out.append(x); st.extend(kids.get(x, []))
        return out
    root = next((n for n in by if n.endswith("Root")), next(b["name"] for b in bones if not b["parent"]))
    groups = {}
    for n in by:
        mm = re.search(r"(\d+)_(Left|Right)_Limb_(\d+)$", n)
        if mm:
            groups.setdefault(mm.group(1), {}).setdefault(mm.group(2), {})[int(mm.group(3))] = n
    limbs = {n for g in groups.values() for ch in g.values() for n in ch.values()}
    heads = sorted([n for n in by if re.search(r"Head_\d+$", n)], key=lambda n: int(n.rsplit("_", 1)[1]))
    spines = sorted([n for n in by if re.search(r"Spine_\d+$", n)], key=lambda n: int(n.rsplit("_", 1)[1]))
    head_sub0 = set(sub(heads[0])) if heads else set()
    # govde cercevesi: on bacak grubu bas zincirinde olandir
    def gc(g): return [h(c[0]) for c in groups[g].values() if 0 in c]
    def centroid(ps): return [sum(p[i] for p in ps) / len(ps) for i in range(3)]
    gl = list(groups)
    front_g = next((g for g in gl if any(c[0] in head_sub0 for c in groups[g].values() if 0 in c)), None)
    if front_g is None and len(gl) >= 2 and heads:
        # on bacaklar govdeye asili (Dalli, Vicik, Tosun): kokten bas zincirine yonde en ondeki grup
        hc = centroid([h(n) for n in heads]); r0 = h(root)
        dx, dy = hc[0] - r0[0], hc[1] - r0[1]
        front_g = max(gl, key=lambda g: sum(p[0] * dx + p[1] * dy for p in gc(g)) / max(1, len(gc(g))))
    back_g = next((g for g in gl if g != front_g), None)
    if front_g is not None and back_g is not None:
        fc, bc = centroid(gc(front_g)), centroid(gc(back_g))
        fx, fy = fc[0] - bc[0], fc[1] - bc[1]
    else:
        hc = centroid([h(n) for n in heads]) if heads else h(root)
        fx, fy = hc[0] - h(root)[0], hc[1] - h(root)[1]
    L = math.hypot(fx, fy) or 1.0
    fx, fy = fx / L, fy / L
    lx, ly = -fy, fx  # sol (Blender, +Z yukari): Homur'da ileri -Y -> sol +X
    def fwd(p): return p[0] * fx + p[1] * fy
    def lat(p, o): return (p[0] - o[0]) * lx + (p[1] - o[1]) * ly
    m = {"root": root}
    sp = spines[0] if spines else root
    m["spine"] = by[heads[0]]["parent"] if heads and by[heads[0]]["parent"] in by else sp
    m["top"] = spines[-1] if len(spines) > 1 else m["spine"]
    head = next((n for n in heads if not (set(sub(n)) & limbs)), heads[-1] if heads else None)
    if head:
        m["head"] = head
    for g, (up, low) in ((front_g, ("front", "frontlow")), (back_g, ("back", "backlow"))):
        if g is None:
            continue
        for side, s in (("Left", "l"), ("Right", "r")):
            ch = groups[g].get(side)
            if ch and 0 in ch:
                m[f"{up}_{s}"] = ch[0]
                if 1 in ch:
                    m[f"{low}_{s}"] = ch[1]
    # Tripo Left/Right ile govde solu uyusmuyorsa (ayna) degistir
    if "front_l" in m and "front_r" in m and lat(h(m["front_l"]), h(m["front_r"])) < 0:
        for a in ("front", "frontlow", "back", "backlow"):
            if f"{a}_l" in m and f"{a}_r" in m:
                m[f"{a}_l"], m[f"{a}_r"] = m[f"{a}_r"], m[f"{a}_l"]
    # kulaklar: bas alt agacinda (bas haric, bacaksiz) en yuksek iki zincir basi, sola ve saga
    if head:
        hp = h(head)
        cand = [n for n in sub(head) if n != head and by[n]["parent"] in sub(head) and n not in limbs]
        starts = [n for n in cand if by[n]["parent"] == head or by[n]["parent"] in [x for x in sub(head) if re.search(r"Head_\d+$", x)]]
        size = max(abs(x) for b in bones for x in b["head"][:2]) or 1.0
        left = sorted([n for n in starts if lat(h(n), hp) > 0.08 * size], key=lambda n: -max(h(n)[2], by[n]["tail"][2]))
        right = sorted([n for n in starts if lat(h(n), hp) < -0.08 * size], key=lambda n: -max(h(n)[2], by[n]["tail"][2]))
        if left: m["ear_l"] = left[0]
        if right: m["ear_r"] = right[0]
    # kuyruk: bas alt agaci ve bacak tasiyan kemikler disinda, zincir basi olan en arkadaki kemik
    used = set(m.values())
    cand = [n for n in by if n not in head_sub0 and n not in limbs and n not in used and n not in spines and n != root
            and not (set(sub(n)) & limbs)]
    starts = [n for n in cand if by[n]["parent"] not in cand]
    if starts:
        t = min(starts, key=lambda n: fwd(h(n)))
        if fwd(h(t)) < fwd(h(m["spine"])):
            m["tail"] = t
            if "tail2" in roles and kids.get(t):
                m["tail2"] = kids[t][0]
    yaw = round(-math.degrees(math.atan2(fx, -fy)))  # Blender ileri (fx,fy) -> Godot (x, z=-y)
    return {k: v for k, v in m.items() if k in roles}, yaw

# ---------- creatures.json: turun rig blogunu metinle degistir ----------

def _data_path(fname):
    return os.path.join(ROOT, "game", "data", fname)


def _obj_span(txt, cid):
    """'"id": "<cid>"' iceren JSON nesnesinin { ... } araligi."""
    i = txt.find(f'"id": "{cid}"')
    if i < 0:
        raise SystemExit(f"'{cid}' bulunamadi")
    depth, s = 0, i
    while True:  # geriye: nesnenin acilis parantezi
        c = txt[s]
        if c == "}": depth += 1
        elif c == "{":
            if depth == 0: break
            depth -= 1
        s -= 1
    depth, e = 0, s
    while True:
        c = txt[e]
        if c == "{": depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0: break
        e += 1
    return s, e


def _fmt_rig(rig, ind):
    parts = [f'"{k}": {json.dumps(v, ensure_ascii=False)}' for k, v in rig.items()]
    return "{ " + ("," + "\n" + " " * ind).join(parts) + " }"


def set_rig(fname, cid, new_rig):
    """Turun "rig" alanini metinle degistirir; yoksa nesnenin sonuna tek satir ekler. Dosyanin geri kalanina dokunmaz."""
    path = _data_path(fname)
    txt = open(path, encoding="utf-8").read()
    s, e = _obj_span(txt, cid)
    j = txt.find('"rig":', s, e)
    if j >= 0 and txt[txt.index(":", j) + 1:].lstrip().startswith("{"):
        k = txt.index("{", j)
        depth, q = 0, k
        while True:
            c = txt[q]
            if c == "{": depth += 1
            elif c == "}":
                depth -= 1
                if depth == 0: break
            q += 1
        txt = txt[:k] + _fmt_rig(new_rig, 10) + txt[q + 1:]
    else:
        line_start = txt.rfind("\n", 0, e) + 1
        close_ws = txt[line_start:e]
        if close_ws.strip() == "":  # kapanis parantezi kendi satirinda
            ind = len(close_ws) + 2
            txt = txt[:line_start].rstrip() + ",\n" + " " * ind + '"rig": ' + _fmt_rig(new_rig, ind + 2) + "\n" + close_ws + txt[e:]
        else:  # tek satirlik nesne
            txt = txt[:e].rstrip() + ', "rig": ' + _fmt_rig(new_rig, 10) + " " + txt[e:]
    json.loads(txt)  # bozulmadi mi
    open(path, "w", encoding="utf-8", newline="\n").write(txt)


def replace_rig(cid, new_rig):
    set_rig("creatures.json", cid, new_rig)


def old_rig(cid):
    d = json.load(open(CREATURES, encoding="utf-8"))
    return next(c for c in d["creatures"] if c["id"] == cid)["rig"]


def item(fname, key, cid):
    d = json.load(open(_data_path(fname), encoding="utf-8"))
    return next(x for x in d[key] if x["id"] == cid)


QUAD_ROLES = ["root", "spine", "head", "top", "ear_l", "ear_r", "tail", "front_l", "frontlow_l", "front_r", "frontlow_r",
              "back_l", "backlow_l", "back_r", "backlow_r"]

def ledger(asset):
    rows = []
    if os.path.exists(DEFTER):
        for ln in open(DEFTER, encoding="utf-8"):
            ln = ln.strip()
            if ln and json.loads(ln)["id"].startswith(f"canli/{asset}/"):
                rows.append(ln)
    have = set(open(LEDGER, encoding="utf-8").read().splitlines()) if os.path.exists(LEDGER) else set()
    with open(LEDGER, "a", encoding="utf-8", newline="\n") as f:
        for r in rows:
            if r not in have:
                f.write(r + "\n")


def blender(script, *args):
    run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "-P", f"pipeline/{script}", "--", *[str(x) for x in args]])


def tripo_rig(asset, src, out, prog, tris, plan, roles, height, dry):
    """yaratik_rig + kemik eslemesi -> rig sozlugu (creatures.json bicimi)."""
    dump = os.path.join(prog, "kemikler.json")
    walk = "walk" if plan == "biped" else "preset:quadruped:walk"
    if not dry:
        blender("yaratik_rig.py", "--in", src, "--out", out, "--tris", tris, "--tex", 2048, "--walk", walk, "--dump", dump)
        if plan == "biped":
            rename_anims(out, asset)
    if not os.path.exists(dump):
        raise SystemExit(f"{asset}: kemik dokumu yok")
    bones = json.load(open(dump, encoding="utf-8"))["bones"]
    if plan == "biped":
        bm, yaw = map_mixamo(bones), 0
        import struct
        raw = open(out, "rb").read()
        jl = struct.unpack("<I", raw[12:16])[0]
        anim_names = {a.get("name", "") for a in json.loads(raw[20:20 + jl]).get("animations", [])}
        atk1 = "glb:jump" if "jump" in anim_names else ("glb:steal" if "steal" in anim_names else "pose")
        eat = "glb:steal" if "steal" in anim_names else "pose"
        clips = {"idle": "glb:idle" if "idle" in anim_names else "pose",
                 "walk": "glb:walk" if "walk" in anim_names else "pose",
                 "run": "glb:run" if "run" in anim_names else "pose",
                 "attack1": atk1, "attack2": "pose", "hit": "pose", "eat": eat, "rest": "pose"}
        speed = {}
    else:
        bm, yaw = map_tripo_quad(bones, roles)
        clips = {"idle": "pose", "walk": "glb:walk", "run": "glb:walk", "attack1": "pose", "attack2": "pose",
                 "hit": "pose", "eat": "pose", "rest": "pose"}
        speed = {"run": 2.2}
    missing = [r for r in roles if r not in bm]
    if missing:
        print(f"{asset}: eslenemeyen roller {missing} (poz kutuphanesi o rolu atlar)")
    rig = {"plan": plan, "model": f"res://assets/models/{asset}/{asset}.glb", "height": height, "yaw": yaw,
           "triBudget": tris, "bones": bm, "clips": clips}
    if speed:
        rig["clipSpeed"] = speed
    rig["placeholder"] = [k for k, v in clips.items() if v == "pose"]
    return rig


def import_asset(asset, dry=False):
    row = TABLE[asset]
    kind, tris = row[0], row[1]
    src = find_export(asset)
    if not src:
        print(f"{asset}: cikti yok ({OUT}\\{asset})"); return False
    prog = os.path.join(ROOT, "progress", "varlik", "canli", asset)
    os.makedirs(prog, exist_ok=True)
    out = os.path.join(ROOT, "game", "assets", "models", asset, f"{asset}.glb")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    if kind == "rig" and asset == "kiskac" and not rig_ok(src):
        kind = "body"  # Tripo dort ayakli iskeleti alti bacagi tanimadi: koddan govdenin iskeleti
    rig = None
    if kind in ("rig", "bird", "body"):
        old = old_rig(asset)
        if kind == "rig":
            poses_roles = json.load(open(_data_path("poses.json"), encoding="utf-8"))["plans"].get(old["plan"], {}).get("roles")
            rig = tripo_rig(asset, src, out, prog, tris, old["plan"], poses_roles or list(old["bones"].keys()), old["height"], dry)
            if "ragdoll" in old:
                rig["ragdoll"] = old["ragdoll"]
        elif kind == "body":
            if not dry:
                blender("rig_from_body.py", "--in", src, "--out", out, "--body", asset, "--height", old["height"], "--tris", tris,
                        "--dump", os.path.join(prog, "kemikler.json"))
            rig = dict(old, model=f"res://assets/models/{asset}/{asset}.glb", yaw=0, bones={k: k for k in body_roles(asset)}, placeholder=["walk"])
            rig.pop("clips", None); rig.pop("clipSpeed", None)
        else:
            tmp = os.path.join(os.environ.get("TEMP", prog), "canli_tmp", asset)  # ara dosyalar repoya girmez
            os.makedirs(tmp, exist_ok=True)
            mesh = os.path.join(tmp, f"{asset}_mesh.glb")
            if not dry:
                blender("clean_asset.py", "--in", src, "--out", mesh, "--name", asset, "--height", old["height"], "--tris", tris,
                        "--class", klass(tris), "--keep_texture", "--lods=", "--tex_size", 1024, "--repair_passes", 12)
                blender("rig_bird.py", "--in", mesh, "--out", out, "--name", f"{asset}_rig", "--height", old["height"],
                        "--src_forward", "+z", "--renders", tmp)
                short_image_names(out, asset)
            rig = dict(old, model=f"res://assets/models/{asset}/{asset}.glb", yaw=0, triBudget=tris)
        print(json.dumps(rig, ensure_ascii=False))
        if not dry:
            replace_rig(asset, rig)
    elif kind in ("atarig", "azrig"):
        fname, key = DATA[kind]
        d = item(fname, key, asset)
        rig = tripo_rig(asset, src, out, prog, tris, "quadruped", QUAD_ROLES, d.get("height", 1.0), dry)
        print(json.dumps(rig, ensure_ascii=False))
        if not dry:
            set_rig(fname, asset, rig)
    elif kind == "azbody":
        fname, key = DATA[kind]
        d = item(fname, key, asset)
        body = row[2]
        src_fwd = row[3] if len(row) > 3 else "-y"
        base = old_rig(body)
        if not dry:
            blender("rig_from_body.py", "--in", src, "--out", out, "--body", body, "--height", d.get("height", 1.0), "--tris", tris,
                    f"--src_forward={src_fwd}", "--dump", os.path.join(prog, "kemikler.json"))
        rig = {"plan": base["plan"], "model": f"res://assets/models/{asset}/{asset}.glb", "height": d.get("height", 1.0), "yaw": 0,
               "triBudget": tris, "bones": {k: k for k in body_roles(body)}, "placeholder": ["walk"]}
        if not dry:
            set_rig(fname, asset, rig)
    elif kind == "human":
        if not dry:
            blender("yaratik_rig.py", "--in", src, "--out", out, "--tris", tris, "--tex", 2048, "--walk", "walk",
                    "--dump", os.path.join(prog, "kemikler.json"))
            rename_anims(out, asset)
    elif kind == "holding":
        if not dry:
            blender("holding_rig.py", "--in", src, "--out", out, "--height", 1.85 if asset in ("holding_ustabasi", "holding_mudur") else 1.6,
                    "--tris", tris)
    else:
        if not dry:
            # Tek GLB (LOD'u Godot uretir), kucuk parcada 512 doku (1 Aralik temizlik kurali)
            blender("clean_asset.py", "--in", src, "--out", out, "--name", asset, "--height", 1.0, "--tris", tris,
                    "--class", klass(tris), "--keep_texture", "--lods=", "--tex_size", 512 if tris <= 2000 else 1024, "--repair_passes", 12)
            for suf in ("_lod1.glb", "_lod2.glb", "_hull.tres", "_icon.png"):
                p = os.path.splitext(out)[0] + suf
                if os.path.exists(p):
                    os.remove(p)
    if not dry:
        sys.path.insert(0, os.path.join(ROOT, "pipeline"))
        from glb_external import externalize
        externalize(out)  # doku repoda bir kez: GLB yanindaki dosyayi anar
        ledger(asset)
        from backfill_assets import upsert_assets
        upsert_assets([asset])
    return True

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("assets", nargs="+")
    ap.add_argument("--dry", action="store_true")
    a = ap.parse_args()
    for x in a.assets:
        import_asset(x, a.dry)
