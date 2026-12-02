"""nesne akisi: Tripo web istek kuyrugu (F:\\KabarmaUretim\\kuyruk\\nesne.jsonl).

Manifestler pipeline/tripo/nesne_*.json. Her manifest: {"group", "priority", "assets": [{"id", "parts": [{"part", "prompt", "priority"?}], "target": {...}}]}.
Betik yalniz kuyrukta olmayan id'leri sona ekler (var olan satira dokunmaz), UTF-8 BOM'suz yazar.
Kullanim: python -I pipeline/tripo/nesne_queue.py [--dry] [manifest ...]
"""
import json, sys, pathlib

QUEUE = pathlib.Path(r"F:\KabarmaUretim\kuyruk\nesne.jsonl")
DEFTER = pathlib.Path(r"F:\KabarmaUretim\defter.jsonl")
STYLE = ("Stylised hand-painted game asset, grounded believable materials with subtle wear, chunky readable silhouette, "
         "soft bevelled forms, no thin spikes, warm sunny sci-fi farm on a golden meadow moon.")
HERE = pathlib.Path(__file__).resolve().parent
OFFSET = 10  # canli 10-20 kullanir; nesne ondan sonra (30+)
GEN = {"model": "H3.5", "ultra_mesh": True, "texture": "4K PBR", "remove_lighting": True, "mesh": "triangle", "polycount": 2000000}


def lines_for(manifest):
    m = json.loads(manifest.read_text(encoding="utf-8"))
    for a in m["assets"]:
        for p in a["parts"]:
            prompt = p["prompt"].strip()
            if not p.get("no_style"):
                prompt += " " + STYLE
            if not p.get("no_style"):
                prompt += " Single object, one piece, no base plate under it unless described, plain background."
            assert prompt.isascii(), (a["id"], p["part"])
            gid = f"nesne/{a['id']}/{p['part']}"
            prio = p.get("priority", a.get("priority", m["priority"])) + OFFSET
            yield {
                "id": gid, "tool": "tripo", "kind": p.get("kind", "text_to_3d"), "prompt": prompt,
                "settings": GEN if p.get("kind", "text_to_3d") == "text_to_3d" else p.get("settings", {}), "after": p.get("after"), "priority": prio,
                "note": p.get("note") or (f"{m['group']}: {a.get('note', a['id'])}. Tripo web H3.5 metinden 3B (60), Ultra Mesh acik, 4K PBR, "
                        "'Aydinlatmayi kaldir' acik, ucgen, poligon 2.000.000. Iskelet yok."),
            }
            yield {
                "id": gid + "/export", "tool": "tripo", "kind": "export", "prompt": "",
                "settings": {"format": "glb", "texture": "4K", "skeleton": False}, "after": gid, "priority": prio,
                "note": f"Disa aktar: GLB, doku 4K, iskelet ve animasyon yok. Dosyayi id'den adlandir ({gid.replace('/', '__')}.glb).",
            }


def main(argv):
    dry = "--dry" in argv
    sync = "--sync-pending" in argv
    files = [pathlib.Path(x) for x in argv if not x.startswith("--")] or sorted(HERE.glob("nesne_*.json"))
    fresh = [l for f in files for l in lines_for(f)]
    seen = set()
    for l in fresh:
        assert l["id"] not in seen, l["id"]
        seen.add(l["id"])
    by_id = {l["id"]: l for l in fresh}
    if sync and QUEUE.exists():
        # Yalniz defterde submitted/done/skipped olmayan bekleyen satirlari guncelle (asla bitmis/gonderilmis satira dokunma)
        locked = set()
        if DEFTER.exists():
            for ln in DEFTER.read_text(encoding="utf-8").splitlines():
                if ln.strip():
                    r = json.loads(ln)
                    if r.get("status") in ("submitted", "done", "skipped"):
                        locked.add(r["id"])
                        locked.add(r["id"] + "/export")
        old = [json.loads(ln) for ln in QUEUE.read_text(encoding="utf-8").splitlines() if ln.strip()]
        out, updated = [], 0
        for row in old:
            rid = row["id"]
            if rid not in locked and rid in by_id and row != by_id[rid]:
                out.append(by_id[rid]); updated += 1
            else:
                out.append(row)
        have = {r["id"] for r in out}
        added = [l for l in fresh if l["id"] not in have]
        out.extend(added)
        if not dry:
            with QUEUE.open("w", encoding="utf-8", newline="\n") as fh:
                for row in out:
                    fh.write(json.dumps(row, ensure_ascii=True) + "\n")
        print(f"{'(dry) ' if dry else ''}synced: {updated} updated, {len(added)} added, {len(locked)} locked in defter")
        return
    have = set()
    if QUEUE.exists():
        for ln in QUEUE.read_text(encoding="utf-8").splitlines():
            if ln.strip():
                have.add(json.loads(ln)["id"])
    new = [l for l in fresh if l["id"] not in have]
    if not dry and new:
        with QUEUE.open("a", encoding="utf-8", newline="\n") as fh:
            for l in new:
                fh.write(json.dumps(l, ensure_ascii=True) + "\n")
    print(f"{'(dry) ' if dry else ''}{len(new)} new, {len(have)} already queued, ~{sum(60 for l in new if l['kind'] == 'text_to_3d')} credits")
    for l in new:
        print(f"  {l['priority']:>3} {l['id']}")


if __name__ == "__main__":
    main(sys.argv[1:])
