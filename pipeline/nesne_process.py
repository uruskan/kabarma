"""nesne akisi: biten Tripo web islerini oyuna hazirlar (F:\\KabarmaUretim -> game/assets/models/nesne/).

  python -I pipeline/nesne_process.py            # defterde 'done' olup henuz islenmemis her nesne isi
  python -I pipeline/nesne_process.py alev_kulesi cekirge   # yalniz bu varliklar (yeniden isler)
  python -I pipeline/nesne_process.py --list     # durum: kuyruk / defter / islenmis

Her parca icin Blender'da clean_asset.py (--keep_texture): kaynak, sadelestirme (sinif butcesi), onarim, 1K doku, iki LOD,
carpisma kabugu, ikon, 4 aci goruntu ve rapor. Cikti: game/assets/models/nesne/<varlik>/<varlik>.glb (model, body, base)
ya da <varlik>_<parca>.glb (head, plate, leaf, rotor). Oyunda olcek ve yerlesim NesneModels.cs'te (yer tutucunun kutusu).
Kullanilan defter satirlari pipeline/tripo/ledger_nesne.jsonl'e, varlik satiri game/data/assets.json'a (yalniz ekleme).
"""
import json, os, subprocess, sys, glob, datetime, threading
LOCK = threading.Lock()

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
WHEELED_VEHICLES = ("cekirge", "traktor", "kamyon", "bicerdover")
SEGMENT_DROP = {
    "traktor": "tripo_part_1,tripo_part_2,tripo_part_4,tripo_part_8",
    "kamyon": "tripo_part_2,tripo_part_3,tripo_part_4,tripo_part_7,tripo_part_8,tripo_part_9,tripo_part_11",
    "bicerdover": "tripo_part_2,tripo_part_3,tripo_part_5,tripo_part_6",
}
TRIS = {"makine": 12000, "arac": 16000, "agac": 7000, "esya_kaya": 4500}
TEX_1K = ("makine", "arac", "agac")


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
    if asset.startswith("teker_") or (g.startswith("2") and asset not in ("cekirge", "traktor", "kamyon", "bicerdover", "hava_yastikli", "zeplin")):
        return "esya_kaya"
    if g.startswith("2"):
        return "arac"
    if asset.endswith(("_agac", "_koknar")) or asset == "kanyon_mesa":
        return "agac"
    p = pl.get(asset, {})
    if p.get("station") or "kule" in asset or asset == "ark_bobini" or p.get("radius", 0) >= 1.0:
        return "makine"
    return "esya_kaya"


def defter_meta(gen_id, rows):
    """Defterden gercek Tripo model adini, kredi toplamini (submitted+done) ve gorev adresini okur."""
    rel = [r for r in rows if r.get("id") in (gen_id, gen_id + "/export")]
    models = [r.get("model") for r in rel if r.get("model") and r.get("model") != "?"]
    seen_cr = {}
    for r in rel:
        cr = r.get("credits") or 0
        if cr:
            k = (r.get("id"), r.get("status"))
            seen_cr[k] = max(seen_cr.get(k, 0), cr)
    credits = sum(seen_cr.values())
    url = next((r.get("url") for r in rel if r.get("url")), "")
    if gen_id.endswith("/segment"):
        body_id = gen_id[:-len("/segment")] + "/body"
        bm, bc, burl = defter_meta(body_id, rows)
        credits += bc
        if not models and bm:
            models = [bm]
        if not url:
            url = burl
    model = models[-1] if models else ("H3.1" if credits == 55 else "H3.5")
    return model, credits, url


def out_name(asset, part):
    # segment: Tripo'nun parcaladigi govde (tekerlekler ayri parca; oyun tekerlek yerindeki parcalari gizler)
    return asset if part in BODY_PARTS or part == "segment" else f"{asset}_{part}"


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


def append_asset_row(name, asset, man, k, rep, credits, model="H3.5", part="model", task_id="", update=False):
    txt = open(ASSETS, encoding="utf-8").read()
    exists = f'"id": "{name}"' in txt or f'"id":"{name}"' in txt
    if exists and not update:
        return
    checks = rep.get("checks", {}) if isinstance(rep, dict) else {}
    names = {1: ("doku", "1_texture"), 2: ("poligon", "2_polygon"), 3: ("kalinlik", "3_thickness"), 4: ("butunluk", "4_integrity"),
             5: ("olcek_eksen", "5_scale_axis"), 6: ("siluet", None), 7: ("dil_uyumu", None), 8: ("okunaklilik", None)}
    crit = []
    for i, (cn, key) in names.items():
        c = checks.get(key, {}) if key else {}
        val = {2: f"{c.get('value')} / {c.get('budget')} ucgen", 3: f"cubuk alani {c.get('thin_share')} (izin {c.get('allowed_share')})"}.get(i, "")
        crit.append({"id": i, "name": cn, "pass": c.get("pass") if key else None, "value": val,
                     **({"score": None} if i >= 6 else {}), "note": "" if key else "sahibin onayini bekliyor"})
    seg_note = " (segment)" if part == "segment" else ""
    row = {
        "id": name, "criteria": crit, "name": man.get("note", asset), "goldenClass": "", "stream": "nesne", "inGame": True,
        "usedBy": "NesneModels.cs (yer tutucunun kutusuna sigdirilir)", "status": "yer_tutucu",
        "statusNote": "Tripo web (Tripossible); olcut 6-8 sahibin onayini bekliyor", "ownerApproved": False,
        "source": {"pool": "tripo_web", "service": f"Tripo web {model}{seg_note} -> pipeline/nesne_process.py (clean_asset.py)", "credits": credits,
                   "retries": 0, "taskId": task_id, "date": datetime.date.today().isoformat()},
        "license": "Tripo web (sahibin hesabi; uretilen varlik sahibin) (pipeline/licenses.md, nesne)",
        "model": f"res://assets/models/nesne/{asset}/{name}.glb", "budgetClass": k, "forward": "+X",
        "tris": rep.get("tris") if isinstance(rep, dict) else None,
    }
    line = json.dumps(row, ensure_ascii=False)
    if exists:
        lines = txt.splitlines(keepends=True)
        for idx, ln in enumerate(lines):
            if (f'"id": "{name}"' in ln or f'"id":"{name}"' in ln) and '"stream": "nesne"' in ln:
                tail = ",\n" if ln.rstrip().endswith(",") else "\n"
                lines[idx] = "    " + line + tail
                open(ASSETS, "w", encoding="utf-8", newline="\n").write("".join(lines))
                return
        return
    i = txt.rstrip().rfind("]")
    head = txt[:i].rstrip()
    sep = "," if not head.endswith("[") else ""
    txt = head + sep + "\n    " + line + "\n  " + txt[i:]
    open(ASSETS, "w", encoding="utf-8", newline="\n").write(txt)


def slim(out):
    """Ana oturum karari (1 Aralik): varlik basina ~2-3 MB. Elle LOD yok (Godot meshes/generate_lods uretir). Doku repoda
    tek kopya: GLB'nin yaninda harici jpg/png (Godot VRAM sikistirmali, mipmapli alir); GLB gorsel tasimaz."""
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from glb_externalize import externalize, has_embedded
    base = os.path.splitext(out)[0]
    d, stem = os.path.dirname(out), os.path.basename(base)
    embedded = has_embedded(out)
    for f in list(os.listdir(d)):
        p = os.path.join(d, f)
        is_lod = f.startswith(stem + "_lod")
        # Godot'un eski ice aktarmada cikardigi kopyalar ya da eski cok-parcali dokular: disari alinca yeniden yazilir
        is_extracted = embedded and f.startswith(stem + "_") and (".png" in f or ".jpg" in f) and "_icon.png" not in f \
            and not any(f.startswith(stem + "_" + part) for part in ("head", "plate", "leaf", "rotor"))
        if is_lod or is_extracted:
            os.remove(p)
    externalize(out)
    imp = out + ".import"
    if not os.path.exists(imp):
        open(imp, "w", encoding="utf-8", newline="\n").write(
            '[remap]\n\nimporter="scene"\nimporter_version=1\ntype="PackedScene"\n\n[params]\n\nmeshes/generate_lods=true\n')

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
    height = tgt.get("height") or tgt.get("diameter") or 1.0
    os.makedirs(os.path.dirname(out), exist_ok=True)
    rdir = os.path.join(URETIM, "hat", "nesne", "render", name)  # gorseller F:'de (C: dar; repoya girmez)
    log = os.path.join(URETIM, "hat", "nesne", "log", name + ".log")
    os.makedirs(os.path.dirname(log), exist_ok=True)
    seg_flags = (["--strip_wheels", "--atlas"] + (["--drop", SEGMENT_DROP[asset]] if asset in SEGMENT_DROP else [])
                 if asset in WHEELED_VEHICLES else ["--parts", "--atlas"]) if part == "segment" else []
    cmd = [BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "-P", os.path.join(ROOT, "pipeline", "clean_asset.py"), "--",
           "--in", raw, "--out", out, "--name", name, "--label", m.get("note", asset), "--height", str(height),
           "--tris", str(TRIS[k]), "--class", k, "--keep_texture", "--tex_size", "1024" if k in TEX_1K else "512",
           "--lods", "", "--renders", rdir, "--forward", "+X"] + seg_flags
    with open(log, "w", encoding="utf-8") as fh:
        rc = subprocess.call(cmd, stdout=fh, stderr=subprocess.STDOUT, creationflags=getattr(subprocess, "BELOW_NORMAL_PRIORITY_CLASS", 0))  # makine duyarli kalsin
    if rc != 0 or not os.path.exists(out):
        return f"HATA (rc={rc}, {log})"
    with LOCK:  # --jobs: Blender paralel, dosya yazimlari (assets.json, defter kopyasi) sirayla
        return finish(out, gen_id, rows, name, asset, part, m, k, update=force)


def finish(out, gen_id, rows, name, asset, part, m, k, update=False):
    slim(out)
    rep_path = os.path.splitext(out)[0] + ".report.json"
    rep = json.load(open(rep_path, encoding="utf-8")) if os.path.exists(rep_path) else {}
    model, credits, url = defter_meta(gen_id, rows)
    copy_ledger(gen_id, rows)
    append_asset_row(name, asset, m, k, rep, credits, model=model, part=part, task_id=url, update=update)
    checks = rep.get("checks", {})
    bad = [c for c, v in checks.items() if isinstance(v, dict) and v.get("pass") is False]
    sw = rep.get("stripped_wheels") or {}
    extra = f" [liftY={sw['lift_y_ratio']}]" if sw.get("lift_y_ratio") else ""
    return "ok" + extra + (f" (kalan olcut: {', '.join(bad)})" if bad else "")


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
    if "--rows" in argv:  # yalniz assets.json satirlarini islenmis ciktilardan yaz/guncelle (Blender yok)
        upd = "--update" in argv
        for q in queued:
            asset, part = q.split("/")[1:3]
            if part in BODY_PARTS and f"nesne/{asset}/segment" in done:
                continue
            out = os.path.join(OUT, asset, out_name(asset, part) + ".glb")
            rp = os.path.splitext(out)[0] + ".report.json"
            if os.path.exists(out) and os.path.exists(rp):
                m = man.get(asset, {})
                model, credits, url = defter_meta(q, rows)
                append_asset_row(out_name(asset, part), asset, m, klass(asset, m, pl), json.load(open(rp, encoding="utf-8")),
                                 credits, model=model, part=part, task_id=url, update=upd)
        return
    jobs = next((int(a.split("=")[1]) for a in argv if a.startswith("--jobs=")), 1)  # paralel Blender sayisi (makine: en cok 2)
    only = {a for a in argv if not a.startswith("--")}
    todo = []
    for q in queued:
        asset = q.split("/")[1]
        if only and asset not in only:
            continue
        if q not in done:
            continue
        part = q.split("/")[2]
        seg = f"nesne/{asset}/segment"
        if part in BODY_PARTS and seg in queued:
            if seg in done or not only:
                continue  # parcali govde hazir ya da kuyrukta; duz govde yalniz segment henuz yokken ve elle istenirse
        todo.append(q)

    def one(q):
        asset, part = q.split("/")[1:3]
        res = process(q, rows, man, pl, force=bool(only) or part == 'segment' and not os.path.exists(os.path.join(PROG, 'seg', asset)))
        print(f"{q}: {res}", flush=True)
        if part == "segment" and os.path.exists(os.path.join(OUT, asset, asset + ".glb")):
            os.makedirs(os.path.join(PROG, "seg"), exist_ok=True); open(os.path.join(PROG, "seg", asset), "w").close()

    from concurrent.futures import ThreadPoolExecutor
    with ThreadPoolExecutor(max_workers=max(1, jobs)) as ex:
        list(ex.map(one, todo))


if __name__ == "__main__":
    main(sys.argv[1:])
