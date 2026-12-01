"""nesne akisi: biten Tripo web islerini oyuna hazirlar (F:\\KabarmaUretim -> game/assets/models/nesne/).

  python -I pipeline/nesne_process.py            # defterde 'done' olup henuz islenmemis her nesne isi
  python -I pipeline/nesne_process.py alev_kulesi cekirge   # yalniz bu varliklar (yeniden isler)
  python -I pipeline/nesne_process.py --list     # durum: kuyruk / defter / islenmis

Her parca icin Blender'da clean_asset.py (--keep_texture): kaynak, sadelestirme (sinif butcesi), onarim, 1K doku, iki LOD,
carpisma kabugu, ikon, 4 aci goruntu ve rapor. Cikti: game/assets/models/nesne/<varlik>/<varlik>.glb (model, body, base)
ya da <varlik>_<parca>.glb (head, plate, leaf, rotor). Oyunda olcek ve yerlesim NesneModels.cs'te (yer tutucunun kutusu).
Kullanilan defter satirlari pipeline/tripo/ledger_nesne.jsonl'e, varlik satiri game/data/assets.json'a (yalniz ekleme).
"""
import json, os, subprocess, sys, glob, datetime

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
URETIM = r"F:\KabarmaUretim"
DEFTER = os.path.join(URETIM, "defter.jsonl")
QUEUE = os.path.join(URETIM, "kuyruk", "nesne.jsonl")
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
OUT = os.path.join(ROOT, "game", "assets", "models", "nesne")
LEDGER = os.path.join(ROOT, "pipeline", "tripo", "ledger_nesne.jsonl")
ASSETS = os.path.join(ROOT, "game", "data", "assets.json")
PROG = os.path.join(ROOT, "progress", "varlik", "nesne")
BODY_PARTS = ("model", "body", "base", "frame")
TRIS = {"makine": 12000, "arac": 16000, "esya_kaya": 4500}


def jl(path):
    if not os.path.exists(path):
        return []
    out = []
    with open(path, encoding="utf-8") as fh:
        for ln in fh:
            ln = ln.strip()
            if ln:
                try:
                    out.append(json.loads(ln))
                except json.JSONDecodeError:
                    pass
    return out


def manifests():
    m = {}
    for f in sorted(glob.glob(os.path.join(ROOT, "pipeline", "tripo", "nesne_*.json"))):
        d = json.load(open(f, encoding="utf-8"))
        for a in d["assets"]:
            m[a["id"]] = {**a, "_group": d["group"]}
    return m


def placeables():
    d = json.load(open(os.path.join(ROOT, "game", "data", "placeables.json"), encoding="utf-8"))
    return {p["id"]: p for p in (d["placeables"] if isinstance(d, dict) else d)}


def klass(asset, man, pl):
    if man.get("class"):
        return man["class"]
    g = man.get("_group", "")
    if asset.startswith("teker_") or g.startswith("2") and asset not in ("cekirge", "traktor", "kamyon", "bicerdover", "hava_yastikli", "zeplin"):
        return "esya_kaya"
    if g.startswith("2"):
        return "arac"
    p = pl.get(asset, {})
    if p.get("station") or "kule" in asset or asset == "ark_bobini" or p.get("radius", 0) >= 1.0:
        return "makine"
    return "esya_kaya"


def out_name(asset, part):
    return asset if part in BODY_PARTS else f"{asset}_{part}"


def raw_file(gen_id, rows):
    files = []
    for r in rows:
        if r.get("id") in (gen_id, gen_id + "/export") and r.get("status") == "done":
            files += [f for f in r.get("files", []) if f.lower().endswith(".glb")]
    for f in files:
        p = f if os.path.isabs(f) else os.path.join(URETIM, f)
        if os.path.exists(p):
            return p
    # yedek: cikti klasorunde id'den turetilmis ad
    asset = gen_id.split("/")[1]
    cand = glob.glob(os.path.join(URETIM, "tripo", "nesne", asset, gen_id.replace("/", "__") + "*.glb"))
    return cand[0] if cand else None


def append_asset_row(name, asset, man, k, rep, credits):
    txt = open(ASSETS, encoding="utf-8").read()
    if f'"id": "{name}"' in txt or f'"id":"{name}"' in txt:
        return
    row = {
        "id": name, "name": man.get("note", asset), "goldenClass": "", "stream": "nesne", "inGame": True,
        "usedBy": "NesneModels.cs (yer tutucunun kutusuna sigdirilir)", "status": "yer_tutucu",
        "statusNote": "Tripo web (Tripossible); olcut 6-8 sahibin onayini bekliyor", "ownerApproved": False,
        "source": {"pool": "tripo_web", "service": "Tripo web H3.1 -> pipeline/nesne_process.py (clean_asset.py)", "credits": credits,
                   "retries": 0, "taskId": "", "date": datetime.date.today().isoformat()},
        "license": "Tripo web (sahibin hesabi; uretilen varlik sahibin) (pipeline/licenses.md, nesne)",
        "model": f"res://assets/models/nesne/{asset}/{name}.glb", "budgetClass": k, "forward": "+X",
        "tris": rep.get("tris") if isinstance(rep, dict) else None,
    }
    i = txt.rstrip().rfind("]")
    head = txt[:i].rstrip()
    sep = "," if not head.endswith("[") else ""
    txt = head + sep + "\n    " + json.dumps(row, ensure_ascii=False) + "\n  " + txt[i:]
    open(ASSETS, "w", encoding="utf-8", newline="\n").write(txt)


def copy_ledger(gen_id, rows):
    have = {(r.get("id"), r.get("status")) for r in jl(LEDGER)}
    new = [r for r in rows if r.get("id") in (gen_id, gen_id + "/export") and (r.get("id"), r.get("status")) not in have]
    if new:
        os.makedirs(os.path.dirname(LEDGER), exist_ok=True)
        with open(LEDGER, "a", encoding="utf-8", newline="\n") as fh:
            for r in new:
                fh.write(json.dumps(r, ensure_ascii=False) + "\n")


def process(gen_id, rows, man, pl, force):
    _, asset, part = gen_id.split("/")[:3]
    name = out_name(asset, part)
    out = os.path.join(OUT, asset, name + ".glb")
    if os.path.exists(out) and not force:
        return "var"
    raw = raw_file(gen_id, rows)
    if not raw:
        return "ham dosya yok"
    m = man.get(asset, {})
    k = klass(asset, m, pl)
    tgt = m.get("target", {})
    height = tgt.get("height") or 1.0
    os.makedirs(os.path.dirname(out), exist_ok=True)
    rdir = os.path.join(PROG, "render", name)
    log = os.path.join(PROG, "log", name + ".log")
    os.makedirs(os.path.dirname(log), exist_ok=True)
    cmd = [BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "-P", os.path.join(ROOT, "pipeline", "clean_asset.py"), "--",
           "--in", raw, "--out", out, "--name", name, "--label", m.get("note", asset), "--height", str(height),
           "--tris", str(TRIS[k]), "--class", k, "--keep_texture", "--renders", rdir, "--forward", "+X"]
    with open(log, "w", encoding="utf-8") as fh:
        rc = subprocess.call(cmd, stdout=fh, stderr=subprocess.STDOUT)
    if rc != 0 or not os.path.exists(out):
        return f"HATA (rc={rc}, {os.path.relpath(log, ROOT)})"
    rep_path = os.path.splitext(out)[0] + ".report.json"
    rep = json.load(open(rep_path, encoding="utf-8")) if os.path.exists(rep_path) else {}
    credits = sum(r.get("credits", 0) or 0 for r in rows if r.get("id") == gen_id and r.get("status") == "done")
    copy_ledger(gen_id, rows)
    append_asset_row(name, asset, m, k, rep, credits)
    checks = rep.get("checks", {})
    bad = [c for c, v in checks.items() if isinstance(v, dict) and v.get("pass") is False]
    return "ok" + (f" (kalan olcut: {', '.join(bad)})" if bad else "")


def main(argv):
    rows = jl(DEFTER)
    man, pl = manifests(), placeables()
    queued = [q["id"] for q in jl(QUEUE) if q["kind"] != "export"]
    done = {r["id"] for r in rows if r.get("status") == "done"}
    if "--list" in argv:
        for q in queued:
            asset, part = q.split("/")[1:3]
            st = "islendi" if os.path.exists(os.path.join(OUT, asset, out_name(asset, part) + ".glb")) else ("bitti" if q in done else "kuyrukta")
            print(f"{st:9} {q}")
        return
    only = {a for a in argv if not a.startswith("--")}
    for q in queued:
        asset = q.split("/")[1]
        if only and asset not in only:
            continue
        if q not in done:
            continue
        print(f"{q}: {process(q, rows, man, pl, force=bool(only))}", flush=True)


if __name__ == "__main__":
    main(sys.argv[1:])
