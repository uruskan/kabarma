"""nesne akisi: Tripo web istek kuyrugu (F:\\KabarmaUretim\\kuyruk\\nesne.jsonl).

Manifestler pipeline/tripo/nesne_*.json. Her manifest: {"group", "priority", "assets": [{"id", "parts": [{"part", "prompt", "priority"?}], "target": {...}}]}.
Betik yalniz kuyrukta olmayan id'leri sona ekler (var olan satira dokunmaz), UTF-8 BOM'suz yazar.
Kullanim: python -I pipeline/tripo/nesne_queue.py [--dry] [manifest ...]
"""
import json, sys, pathlib

QUEUE = pathlib.Path(r"F:\KabarmaUretim\kuyruk\nesne.jsonl")
STYLE = ("Stylised hand-painted game asset, grounded believable materials with subtle wear, chunky readable silhouette, "
         "soft bevelled forms, no thin spikes, warm sunny sci-fi farm on a golden meadow moon.")
HERE = pathlib.Path(__file__).resolve().parent
OFFSET = 10  # canli 10-20 kullanir; nesne ondan sonra (30+)
GEN = {"model": "H3.1", "ultra_mesh": True, "texture": "4K PBR", "remove_lighting": True, "mesh": "triangle", "polycount": "default"}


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
                "note": p.get("note") or (f"{m['group']}: {a.get('note', a['id'])}. Tripo web H3.1 metinden 3B (55), Ultra Mesh acik, 4K PBR, "
                        "'Aydinlatmayi kaldir' acik, ucgen, poligon sayisi varsayilan (dusurme). Iskelet yok."),
            }
            yield {
                "id": gid + "/export", "tool": "tripo", "kind": "export", "prompt": "",
                "settings": {"format": "glb", "texture": "4K", "skeleton": False}, "after": gid, "priority": prio,
                "note": f"Disa aktar: GLB, doku 4K, iskelet ve animasyon yok. Dosyayi id'den adlandir ({gid.replace('/', '__')}.glb).",
            }


def main(argv):
    dry = "--dry" in argv
    files = [pathlib.Path(x) for x in argv if not x.startswith("--")] or sorted(HERE.glob("nesne_*.json"))
    have = set()
    if QUEUE.exists():
        for ln in QUEUE.read_text(encoding="utf-8").splitlines():
            if ln.strip():
                have.add(json.loads(ln)["id"])
    new = [l for f in files for l in lines_for(f) if l["id"] not in have]
    seen = set()
    for l in new:
        assert l["id"] not in seen, l["id"]
        seen.add(l["id"])
    if not dry and new:
        with QUEUE.open("a", encoding="utf-8", newline="\n") as fh:
            for l in new:
                fh.write(json.dumps(l, ensure_ascii=True) + "\n")
    print(f"{'(dry) ' if dry else ''}{len(new)} new, {len(have)} already queued, ~{sum(55 for l in new if l['kind'] == 'text_to_3d')} credits")
    for l in new:
        print(f"  {l['priority']:>3} {l['id']}")


if __name__ == "__main__":
    main(sys.argv[1:])
