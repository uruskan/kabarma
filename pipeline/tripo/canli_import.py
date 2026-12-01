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

# varlik -> (hat, ucgen, boy m). creatures.json'daki turler icin rig/bird; digerleri static (kodun kendisi baglar).
TABLE = {
    "sinsi": ("rig", 8000), "dalli": ("rig", 8000), "bozuk": ("rig", 12000), "vicik": ("rig", 8000), "tosun": ("rig", 12000),
    "vrak": ("rig", 8000), "kizgin": ("rig", 8000), "dehliz": ("rig", 8000), "ayaz_kurdu": ("rig", 8000), "findikci": ("rig", 5000),
    "kiskac": ("rig", 8000),
    "hu": ("bird", 8000), "tukurgen": ("bird", 8000), "kosar": ("bird", 8000), "lesci": ("bird", 8000), "paytak": ("bird", 8000),
    "cekirge": ("static", 600), "vizviz": ("static", 400), "suluk_surusu": ("static", 600), "vizviz_kovan": ("static", 4000),
    "hamurcuk": ("static", 5000), "cizbiz": ("static", 8000), "kivrik": ("static", 8000), "billur": ("static", 8000),
}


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
    """Tripo 'Diger' iskeleti (tripo::Root, Spine_n, Head_n, <i>_Left/Right_Limb_n, bone_nn). Homur'da elle yapilan esleme."""
    by = {b["name"]: b for b in bones}
    kids = {}
    for b in bones:
        kids.setdefault(b["parent"], []).append(b["name"])
    def h(n): return by[n]["head"]
    heads = sorted([n for n in by if re.search(r"Head_\d+$", n)], key=lambda n: int(n.rsplit("_", 1)[1]))
    spines = sorted([n for n in by if re.search(r"Spine_\d+$", n)], key=lambda n: int(n.rsplit("_", 1)[1]))
    root = next((n for n in by if n.endswith("Root")), next(b["name"] for b in bones if not b["parent"]))
    # ileri yon (Blender XY): koktan bas zincirine
    hx = sum(h(n)[0] for n in heads) / max(1, len(heads)); hy = sum(h(n)[1] for n in heads) / max(1, len(heads))
    sp = spines[0] if spines else root
    fx, fy = hx - h(sp)[0], hy - h(sp)[1]
    L = math.hypot(fx, fy) or 1.0
    fx, fy = fx / L, fy / L
    def fwd(n): return h(n)[0] * fx + h(n)[1] * fy
    m = {"root": root}
    head0_parent = by[heads[0]]["parent"] if heads else sp
    m["spine"] = head0_parent if head0_parent in by else sp
    m["top"] = spines[-1] if len(spines) > 1 else m["spine"]
    if heads:
        m["head"] = max(heads, key=lambda n: (len(kids.get(n, [])), -heads.index(n)))
    # bacaklar: <i>_Left_Limb_0 gruplari; one yakin grup on
    groups = {}
    for n in by:
        mm = re.search(r"(\d+)_(Left|Right)_Limb_(\d+)$", n)
        if mm:
            groups.setdefault(mm.group(1), {}).setdefault(mm.group(2), {})[int(mm.group(3))] = n
    order = sorted(groups, key=lambda g: -fwd(groups[g].get("Left", groups[g].get("Right"))[0]))
    plan = [("front", "frontlow"), ("back", "backlow")]
    for gi, g in enumerate(order[:2]):
        up, low = plan[gi]
        for side, s in (("Left", "l"), ("Right", "r")):
            chain = groups[g].get(side)
            if chain and 0 in chain:
                m[f"{up}_{s}"] = chain[0]
                if 1 in chain:
                    m[f"{low}_{s}"] = chain[1]
    # kulaklar: bas kemiginin tripo olmayan cocuklari, en yuksek iki yanal
    if "head" in m:
        ch = [n for n in kids.get(m["head"], []) if not n.startswith("tripo::")]
        size = max(abs(x) for b in bones for x in b["head"][:2]) or 1.0
        lat = [n for n in ch if abs(h(n)[0]) > 0.15 * size]
        left = sorted([n for n in lat if h(n)[0] > 0], key=lambda n: -h(n)[2])
        right = sorted([n for n in lat if h(n)[0] < 0], key=lambda n: -h(n)[2])
        if left: m["ear_l"] = left[0]
        if right: m["ear_r"] = right[0]
    # kuyruk: govde/kok zincirinden cikan, en arkadaki tripo olmayan kemik zincirinin ilki
    cand = [n for n in by if not n.startswith("tripo::") and by[n]["parent"] in set(spines + [root])]
    if cand:
        t = min(cand, key=fwd)
        if fwd(t) < fwd(m["spine"]):
            m["tail"] = t
            k2 = [c for c in kids.get(t, [])]
            if "tail2" in roles and k2:
                m["tail2"] = k2[0]
    yaw = -math.degrees(math.atan2(fx, -fy))  # Blender ileri (fx,fy) -> glTF (x, -y) = Godot (x, z)
    yaw = round(yaw / 90.0) * 90 % 360
    if yaw > 180: yaw -= 360
    return {k: v for k, v in m.items() if k in roles}, yaw


# ---------- creatures.json: turun rig blogunu metinle degistir ----------

def replace_rig(cid, new_rig):
    txt = open(CREATURES, encoding="utf-8").read()
    i = txt.find(f'"id": "{cid}"')
    if i < 0:
        raise SystemExit(f"creatures.json'da {cid} yok")
    j = txt.find('"rig":', i)
    k = txt.index("{", j)
    depth, e = 0, k
    while True:
        c = txt[e]
        if c == "{": depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0: break
        e += 1
    ind = "\n" + " " * 10
    parts = [f'"{k}": {json.dumps(v, ensure_ascii=False)}' for k, v in new_rig.items()]
    body = "{ " + ("," + ind).join(parts) + " }"
    txt = txt[:k] + body + txt[e + 1:]
    open(CREATURES, "w", encoding="utf-8", newline="\n").write(txt)


def old_rig(cid):
    d = json.load(open(CREATURES, encoding="utf-8"))
    return next(c for c in d["creatures"] if c["id"] == cid)["rig"]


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


def import_asset(asset, dry=False):
    kind, tris = TABLE[asset]
    src = find_export(asset)
    if not src:
        print(f"{asset}: cikti yok ({OUT}\\{asset})"); return False
    prog = os.path.join(ROOT, "progress", "varlik", "canli", asset)
    os.makedirs(prog, exist_ok=True)
    outdir = os.path.join(ROOT, "game", "assets", "models", asset)
    os.makedirs(outdir, exist_ok=True)
    out = os.path.join(outdir, f"{asset}.glb")
    old = old_rig(asset) if kind in ("rig", "bird") else None
    height = (old or {}).get("height", 1.0)
    if kind == "rig":
        dump = os.path.join(prog, "kemikler.json")
        walk = "preset:quadruped:walk" if old["plan"] != "biped" else "walk"
        if not dry:
            run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "-P", "pipeline/yaratik_rig.py", "--",
                 "--in", src, "--out", out, "--tris", str(tris), "--tex", "2048", "--walk", walk, "--dump", dump])
        if not os.path.exists(dump):
            print(f"{asset}: kemik dokumu yok"); return False
        bones = json.load(open(dump, encoding="utf-8"))["bones"]
        roles = list(old["bones"].keys())
        if old["plan"] == "biped":
            bm, yaw = map_mixamo(bones), 0
            clips = {"idle": "glb:idle", "walk": "glb:walk", "run": "glb:run", "attack1": "glb:steal", "attack2": "pose",
                     "hit": "pose", "eat": "glb:steal", "rest": "pose"}
            speed = {}
        else:
            bm, yaw = map_tripo_quad(bones, roles)
            clips = {"idle": "pose", "walk": "glb:walk", "run": "glb:walk", "attack1": "pose", "attack2": "pose",
                     "hit": "pose", "eat": "pose", "rest": "pose"}
            speed = {"run": 2.2}
        missing = [r for r in roles if r not in bm]
        if missing:
            print(f"{asset}: eslenemeyen roller {missing} (poz kutuphanesi o rolu atlar)")
        rig = {"plan": old["plan"], "model": f"res://assets/models/{asset}/{asset}.glb", "height": height, "yaw": yaw,
               "triBudget": tris, "bones": bm, "clips": clips}
        if speed: rig["clipSpeed"] = speed
        rig["placeholder"] = [k for k, v in clips.items() if v == "pose"]
        print(json.dumps(rig, ensure_ascii=False))
        if not dry:
            replace_rig(asset, rig)
    elif kind == "bird":
        mesh = os.path.join(prog, f"{asset}_mesh.glb")
        if not dry:
            run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "-P", "pipeline/clean_asset.py", "--",
                 "--in", src, "--out", mesh, "--name", asset, "--height", str(height), "--tris", str(tris), "--class", klass(tris),
                 "--keep_texture"])
            run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "-P", "pipeline/rig_bird.py", "--",
                 "--in", mesh, "--out", out, "--name", f"{asset}_rig", "--height", str(height), "--src_forward", "-y",
                 "--renders", prog])
        rig = dict(old)
        rig["model"] = f"res://assets/models/{asset}/{asset}.glb"
        rig["yaw"] = 0
        rig["triBudget"] = tris
        if not dry:
            replace_rig(asset, rig)
    else:
        if not dry:
            run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "-P", "pipeline/clean_asset.py", "--",
                 "--in", src, "--out", out, "--name", asset, "--height", "1.0", "--tris", str(tris), "--class", klass(tris),
                 "--keep_texture"])
    if not dry:
        ledger(asset)
    return True


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("assets", nargs="+")
    ap.add_argument("--dry", action="store_true")
    a = ap.parse_args()
    for x in a.assets:
        import_asset(x, a.dry)
