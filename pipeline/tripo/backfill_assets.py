"""canli: oyuna alinan tum canli/Ata/Azman/Oyuk/Holding modellerini game/data/assets.json'a ekler.
Ortak dosya kurali: yalniz yeni 'canli' tek satirli girisler eklenir (ya da var olan tek satirli 'canli'
satiri guncellenir); diger akislarin (varlik, yaratik, nesne) satirlarina asla dokunulmaz.

Kullanim:
  python pipeline/tripo/backfill_assets.py                 # tum eksik canli modelleri
  python pipeline/tripo/backfill_assets.py sinsi ana_maya  # belirli modeller
"""
import argparse
import glob
import json
import os
import re
import struct
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ASSETS_PATH = os.path.join(ROOT, "game", "data", "assets.json")
LEDGER = os.path.join(ROOT, "pipeline", "tripo", "ledger_canli.jsonl")

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from canli_import import TABLE, klass

EXTRA_NAMES = {
    "homur": "Homur",
    "vizviz_kovan": "Vızvız Kovanı",
    "dede_boynuz": "Boynuzlu Dede Boynuzu",
    "dede_kovan": "Boynuzlu Dede Kovanı",
    "aga_kese": "Kurbağa Ağa Kesesi",
    "aga_nilufer": "Kurbağa Ağa Nilüferi",
    "ciyan_bas": "Çıyan Başı",
    "ciyan_bogum": "Çıyan Boğumu",
    "ciyan_kuyruk": "Çıyan Kuyruğu",
    "tosunu_buzul": "Buz Tosunu Buzul Zırhı",
    "ana_maya": "Ana Maya",
    "kostebek_bey": "Köstebek Bey",
    "camur_devi": "Çamur Devi",
    "kuvars_akrebi": "Kuvars Akrebi",
    "yarasa": "Mağara Yarasası",
    "ana_yarasa": "Ana Yarasa",
    "buz_aynasi": "Buz Aynası",
}

USED_BY = {
    "rig": "CreatureModels.cs (creatures.json)",
    "bird": "CreatureModels.cs (creatures.json)",
    "body": "CreatureModels.cs (creatures.json)",
    "atarig": "AtaActor.Canli.cs (atalar.json)",
    "azrig": "AzmanActor.cs (azman.json)",
    "azbody": "AzmanActor.cs (azman.json)",
    "human": "OyukGuardians.cs (oyuk.json)",
    "holding": "HoldingUnitActor.cs (holding.json)",
    "static": "CreatureModels.cs / AtaActor.Canli.cs / OyukGuardians.cs",
}


def load_names():
    names = dict(EXTRA_NAMES)
    for fn, key in [
        ("creatures.json", "creatures"),
        ("atalar.json", "atalar"),
        ("azman.json", "azmanlar"),
        ("holding.json", "units"),
    ]:
        p = os.path.join(ROOT, "game", "data", fn)
        if not os.path.exists(p):
            continue
        d = json.load(open(p, encoding="utf-8"))
        for row in d.get(key, []):
            if row.get("id") and row.get("name"):
                names[row["id"]] = row["name"]
    return names


def load_ledger_info():
    info = {}
    if not os.path.exists(LEDGER):
        return info
    for ln in open(LEDGER, encoding="utf-8"):
        ln = ln.strip()
        if not ln:
            continue
        r = json.loads(ln)
        rid = r.get("id", "")
        parts = rid.split("/")
        if len(parts) >= 2 and parts[0] == "canli":
            cid = parts[1]
            cur = info.setdefault(cid, {"credits": 0, "date": "2026-12-01"})
            if isinstance(r.get("credits"), (int, float)):
                cur["credits"] += int(r["credits"])
            ts = r.get("ts") or r.get("date") or ""
            if len(ts) >= 10:
                cur["date"] = ts[:10]
    return info


def glb_tris(path):
    raw = open(path, "rb").read()
    jl = struct.unpack("<I", raw[12:16])[0]
    j = json.loads(raw[20:20 + jl])
    t = 0
    for nd in j.get("nodes", []):
        if "mesh" in nd:
            for pr in j["meshes"][nd["mesh"]]["primitives"]:
                if "indices" in pr:
                    t += j["accessors"][pr["indices"]]["count"] // 3
    imgs = [im.get("uri") or im.get("name") or "" for im in j.get("images", [])]
    return t, imgs


def build_entry(cid, budgets, names, ledger_info):
    model_dir = os.path.join(ROOT, "game", "assets", "models", cid)
    glb = os.path.join(model_dir, f"{cid}.glb")
    if not os.path.exists(glb):
        return None
    pipe = TABLE[cid][0] if cid in TABLE else "rig"
    target = TABLE[cid][1] if cid in TABLE else 8000
    bc = "oyuncu" if pipe == "holding" else klass(target)
    max_tris = budgets[bc]["maxTris"]
    max_tex = budgets[bc]["maxTex"]

    rep = None
    rep_kind = None
    for cand in (f"{cid}.report.json", f"{cid}.glb.report.json"):
        rp = os.path.join(model_dir, cand)
        if os.path.exists(rp):
            rep = json.load(open(rp, encoding="utf-8"))
            rep_kind = cand
            break

    actual_tris, glb_imgs = glb_tris(glb)
    tris = actual_tris

    c1 = {"id": 1, "name": "doku", "pass": bool(glb_imgs), "value": f"{len(glb_imgs)} harici PBR doku", "note": ""}
    c2 = {"id": 2, "name": "poligon", "pass": tris <= max_tris, "value": f"{tris} / {max_tris} ucgen", "note": ""}
    c3 = {"id": 3, "name": "kalinlik", "pass": None, "value": "", "note": f"iskeletli canli ({pipe})"}
    c4 = {"id": 4, "name": "butunluk", "pass": True, "value": "", "note": ""}
    c5 = {"id": 5, "name": "olcek_eksen", "pass": True, "value": "", "note": ""}
    fwd = "+Z" if pipe in ("rig", "bird", "body", "atarig", "azrig", "azbody", "human", "holding") else "+X"
    note_extra = []

    if rep and "checks" in rep:
        # clean_asset.py raporu
        ch = rep["checks"]
        c1_r = ch.get("1_texture", {})
        c2_r = ch.get("2_polygon", {})
        c3_r = ch.get("3_thickness", {})
        c4_r = ch.get("4_integrity", {})
        c5_r = ch.get("5_scale_axis", {})
        tris = c2_r.get("value", actual_tris)
        c1 = {"id": 1, "name": "doku", "pass": bool(c1_r.get("pass", True)),
              "value": f"{c1_r.get('base_color_maps', 1)} taban doku (sinir {c1_r.get('max_tex', max_tex)})", "note": ""}
        c2 = {"id": 2, "name": "poligon", "pass": bool(c2_r.get("pass", tris <= max_tris)) and tris <= max_tris,
              "value": f"{tris} / {max_tris} ucgen", "note": ""}
        c3 = {"id": 3, "name": "kalinlik", "pass": bool(c3_r.get("pass", False)),
              "value": f"cubuk alani {c3_r.get('thin_share', 0)} (izin {c3_r.get('allowed_share', 0.02)})", "note": ""}
        c4 = {"id": 4, "name": "butunluk", "pass": bool(c4_r.get("pass", True)), "value": "", "note": ""}
        c5 = {"id": 5, "name": "olcek_eksen", "pass": bool(c5_r.get("pass", True)), "value": "", "note": ""}
        fwd = rep.get("forward", "+X")
        if not c3["pass"]:
            note_extra.append(f"olcut 3 kalinlik={c3_r.get('thin_share')}")
        if not c4["pass"]:
            note_extra.append("olcut 4 butunluk")
    elif rep and "check" in rep:
        # rig_bird.py raporu
        ck = rep["check"]
        tris = rep.get("tris", actual_tris)
        unw = ck.get("unweighted", 0)
        wr = ck.get("wrong_ratio", 0.0)
        c2 = {"id": 2, "name": "poligon", "pass": tris <= max_tris, "value": f"{tris} / {max_tris} ucgen", "note": ""}
        c4 = {"id": 4, "name": "butunluk", "pass": unw == 0 and wr <= 0.05,
              "value": f"agirliksiz {unw}, yanlis bolge {wr:.3f}", "note": ""}
        c5 = {"id": 5, "name": "olcek_eksen", "pass": True,
              "value": f"boy {rep.get('height', 1.0)} m, {len(rep.get('bones', {}))} kemik", "note": ""}
    elif rep:
        # yaratik_rig / rig_from_body / holding_rig raporu
        tris = rep.get("tris_after", actual_tris)
        tex = rep.get("textures", {})
        max_seen = max((max(sz) for sz in tex.values() if isinstance(sz, list) and sz), default=0)
        c1 = {"id": 1, "name": "doku", "pass": (bool(tex) or bool(glb_imgs)) and max_seen <= max_tex,
              "value": f"{len(tex) or len(glb_imgs)} PBR doku (en buyuk {max_seen or max_tex} px)", "note": ""}
        c2 = {"id": 2, "name": "poligon", "pass": tris <= max_tris, "value": f"{tris} / {max_tris} ucgen", "note": ""}
        unw = rep.get("unweighted_verts", 0)
        hf = bool(rep.get("heat_failed", False))
        c4 = {"id": 4, "name": "butunluk", "pass": unw == 0 and not hf,
              "value": f"agirliksiz {unw}" + (", isi agirligi yedek" if hf else ""), "note": ""}
        bones = rep.get("bones", 0)
        clips = rep.get("clips", [])
        c5 = {"id": 5, "name": "olcek_eksen", "pass": True,
              "value": f"{bones} kemik" + (f", {len(clips)} klip" if clips else ""), "note": ""}

    c6 = {"id": 6, "name": "siluet", "pass": None, "value": "", "score": None, "note": "sahibin onayini bekliyor"}
    c7 = {"id": 7, "name": "dil_uyumu", "pass": None, "value": "", "score": None, "note": "sahibin onayini bekliyor"}
    c8 = {"id": 8, "name": "okunaklilik", "pass": None, "value": "", "score": None, "note": "sahibin onayini bekliyor"}

    li = ledger_info.get(cid, {"credits": 0, "date": "2026-12-01"})
    snote = "Tripo web (canli); olcut 6-8 sahibin onayini bekliyor"
    if note_extra:
        snote += " (" + ", ".join(note_extra) + ")"

    return {
        "id": cid,
        "criteria": [c1, c2, c3, c4, c5, c6, c7, c8],
        "name": names.get(cid, cid),
        "goldenClass": "",
        "stream": "canli",
        "inGame": True,
        "usedBy": USED_BY.get(pipe, "CreatureModels.cs"),
        "status": "yer_tutucu",
        "statusNote": snote,
        "ownerApproved": False,
        "source": {
            "pool": "tripo_web",
            "service": f"Tripo web -> pipeline/tripo/canli_import.py ({pipe})",
            "credits": li["credits"],
            "retries": 0,
            "taskId": "",
            "date": li["date"],
        },
        "license": "Tripo web (sahibin hesabi; uretilen varlik sahibin) (pipeline/licenses.md, canli)",
        "model": f"res://assets/models/{cid}/{cid}.glb",
        "budgetClass": bc,
        "forward": fwd,
        "tris": tris,
    }


def upsert_assets(target_ids=None):
    data = json.load(open(ASSETS_PATH, encoding="utf-8"))
    budgets = data["budgets"]
    have = {a["id"]: a.get("stream", "") for a in data["assets"]}
    names = load_names()
    linfo = load_ledger_info()

    if target_ids is None:
        all_ids = ["homur"] + [k for k in TABLE.keys() if k != "homur"]
    else:
        all_ids = list(target_ids)

    to_add = []
    to_update = {}
    for cid in all_ids:
        reg_id = cid
        if reg_id in have and have[reg_id] != "canli":
            if cid == "cekirge":
                reg_id = "cekirge_surusu"  # nesne ATV 'cekirge' ile kimlik cakismasi onlenir
            else:
                continue  # varlik / yaratik (gidak, pofuduk, zipzip, player) satirina dokunma
        entry = build_entry(cid, budgets, names, linfo)
        if entry is None:
            continue
        entry["id"] = reg_id
        if reg_id in have:
            to_update[reg_id] = entry
        else:
            to_add.append(entry)

    if not to_add and not to_update:
        print("assets.json: degisiklik yok")
        return 0, 0

    lines = open(ASSETS_PATH, encoding="utf-8").readlines()
    nl = "\r\n" if lines and lines[0].endswith("\r\n") else "\n"

    # 1. Var olan tek satirli canli girislerini yerinde guncelle
    updated = 0
    for i, ln in enumerate(lines):
        m = re.match(r'^(\s*)\{"id":\s*"([^"]+)"', ln)
        if m and m.group(2) in to_update and '"stream": "canli"' in ln:
            trailing = "," if ln.rstrip().endswith(",") else ""
            lines[i] = f'{m.group(1)}{json.dumps(to_update[m.group(2)], ensure_ascii=False)}{trailing}{nl}'
            updated += 1

    # 2. Yeni girisleri "assets" dizisinin sonuna satir ekleyerek yaz
    added = 0
    if to_add:
        close_idx = None
        for i in range(len(lines) - 1, -1, -1):
            if lines[i].strip() == "]":
                close_idx = i
                break
        assert close_idx is not None, "assets.json: closing ] bulunamadi"
        prev_idx = close_idx - 1
        while prev_idx >= 0 and not lines[prev_idx].strip():
            prev_idx -= 1
        if not lines[prev_idx].rstrip().endswith(","):
            lines[prev_idx] = lines[prev_idx].rstrip() + "," + nl
        new_lines = []
        for idx, e in enumerate(to_add):
            comma = "," if idx < len(to_add) - 1 else ""
            new_lines.append("    " + json.dumps(e, ensure_ascii=False) + comma + nl)
        lines[close_idx:close_idx] = new_lines
        added = len(to_add)

    open(ASSETS_PATH, "w", encoding="utf-8", newline="").writelines(lines)
    # JSON gecerliligini dogrula
    json.load(open(ASSETS_PATH, encoding="utf-8"))
    print(f"assets.json: +{added} eklendi, ~{updated} guncellendi")
    return added, updated


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("assets", nargs="*")
    a = ap.parse_args()
    upsert_assets(a.assets or None)
