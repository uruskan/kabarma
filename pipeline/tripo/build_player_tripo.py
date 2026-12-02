"""canli Grup 5: Tripo web'den gelen oyuncu animasyon ve jest paketlerini (canli__oyuncu__export_*.glb)
var olan game/assets/models/player/player.glb iskeletine aktarir, T-poz kapisiyla eler,
dokulari disari cikarir (glb_external) ve player_anims.json'daki placeholder isaretini kaldirir. Kredisiz.

Mimari (hizli ve guvenli):
  1. Blender (30 fps): yalniz hedef iskelet + yeni paket(ler) yuklenir; yeni klipler otomatik yon
     hizalama + dunya-uzayi kuaterniyon yeniden hedefleme (G_tgt = R_yaw @ G_src @ L) + T-poz/donuk
     klip kapisi + kalca olcekleme / yerinde (inPlace) kayma silme ile pisirilir ve yalniz yeni
     klipleri iceren kucuk bir animasyon GLB'sine aktarilir.
  2. Saf Python glTF ekleme: yeni animasyon kanallari dugum adina gore dogrudan player.glb'ye
     eklenir — govde mesh'i, Backpack_Mesh derisi, harici doku URI'leri ve var olan 15 klip tek
     bayt bozulmadan korunur!

Kullanim:
  python pipeline/tripo/build_player_tripo.py                          # F:\\KabarmaUretim\\tripo\\canli\\oyuncu\\*.glb
  python pipeline/tripo/build_player_tripo.py --packs a.glb b.glb      # belirli paketler
  python pipeline/tripo/build_player_tripo.py --externalize-only       # yalniz gomulu cift dokulari disari al + dogrula
  python pipeline/tripo/build_player_tripo.py --packs test.glb --out tmp.glb --no-update-json --overwrite
"""
import argparse
import glob
import json
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
TRIPO_DIR = r"F:\KabarmaUretim\tripo\canli\oyuncu"
PLAYER_GLB = os.path.join(ROOT, "game", "assets", "models", "player", "player.glb")
PLAYER_ANIMS = os.path.join(ROOT, "game", "data", "player_anims.json")
QUEUE = r"F:\KabarmaUretim\kuyruk\canli.jsonl"
DEFTER = r"F:\KabarmaUretim\defter.jsonl"
LEDGER = os.path.join(ROOT, "pipeline", "tripo", "ledger_canli.jsonl")

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "pipeline"))

COMP_SIZE = {5120: 1, 5121: 1, 5122: 2, 5123: 2, 5125: 4, 5126: 4}
TYPE_N = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def read_glb(path):
    raw = open(path, "rb").read()
    assert raw[:4] == b"glTF", path
    jl = struct.unpack("<I", raw[12:16])[0]
    j = json.loads(raw[20:20 + jl])
    o = 20 + jl
    binc = b""
    if o < len(raw):
        bl = struct.unpack("<I", raw[o:o + 4])[0]
        binc = raw[o + 8:o + 8 + bl]
    return j, bytearray(binc)


def write_glb(path, j, binc):
    js = json.dumps(j, separators=(",", ":")).encode("utf-8")
    js += b" " * ((4 - len(js) % 4) % 4)
    binc = bytes(binc) + b"\0" * ((4 - len(binc) % 4) % 4)
    chunks = struct.pack("<I", len(js)) + b"JSON" + js
    if binc:
        chunks += struct.pack("<I", len(binc)) + b"BIN\0" + binc
    open(path, "wb").write(b"glTF" + struct.pack("<II", 2, 12 + len(chunks)) + chunks)


def copy_accessor(src_js, src_bin, ai, dst_js, dst_bin):
    a = dict(src_js["accessors"][ai])
    bv = src_js["bufferViews"][a["bufferView"]]
    elem = COMP_SIZE[a["componentType"]] * TYPE_N[a["type"]]
    stride = bv.get("byteStride", elem)
    start = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    raw = bytearray()
    for k in range(a["count"]):
        raw += src_bin[start + k * stride: start + k * stride + elem]
    while len(dst_bin) % 4:
        dst_bin.append(0)
    dst_js["bufferViews"].append({"buffer": 0, "byteOffset": len(dst_bin), "byteLength": len(raw)})
    dst_bin += raw
    a["bufferView"] = len(dst_js["bufferViews"]) - 1
    a.pop("byteOffset", None)
    dst_js["accessors"].append(a)
    return len(dst_js["accessors"]) - 1


def compact_glb(j, binc):
    """Kullanilmayan bufferView ve accessor'lari temizler (uzerine yazilan eski klipler yer kaplamasin)."""
    used_acc = set()
    for m in j.get("meshes", []):
        for p in m.get("primitives", []):
            for v in p.get("attributes", {}).values():
                used_acc.add(v)
            if "indices" in p:
                used_acc.add(p["indices"])
            for t in p.get("targets", []):
                used_acc.update(t.values())
    for sk in j.get("skins", []):
        if "inverseBindMatrices" in sk:
            used_acc.add(sk["inverseBindMatrices"])
    for an in j.get("animations", []):
        for s in an.get("samplers", []):
            used_acc.add(s["input"])
            used_acc.add(s["output"])
    used_bv = set()
    for ai in used_acc:
        a = j["accessors"][ai]
        if "bufferView" in a:
            used_bv.add(a["bufferView"])
        sp = a.get("sparse")
        if sp:
            used_bv.add(sp["indices"]["bufferView"])
            used_bv.add(sp["values"]["bufferView"])
    for im in j.get("images", []):
        if "bufferView" in im:
            used_bv.add(im["bufferView"])

    bv_map, new_bvs, new_bin = {}, [], bytearray()
    for bi, bv in enumerate(j.get("bufferViews", [])):
        if bi not in used_bv:
            continue
        while len(new_bin) % 4:
            new_bin.append(0)
        o = bv.get("byteOffset", 0)
        nb = dict(bv, byteOffset=len(new_bin))
        new_bin += binc[o:o + bv["byteLength"]]
        bv_map[bi] = len(new_bvs)
        new_bvs.append(nb)

    acc_map, new_accs = {}, []
    for ai, a in enumerate(j.get("accessors", [])):
        if ai not in used_acc:
            continue
        na = dict(a)
        if "bufferView" in na:
            na["bufferView"] = bv_map[na["bufferView"]]
        if na.get("sparse"):
            sp = json.loads(json.dumps(na["sparse"]))
            sp["indices"]["bufferView"] = bv_map[sp["indices"]["bufferView"]]
            sp["values"]["bufferView"] = bv_map[sp["values"]["bufferView"]]
            na["sparse"] = sp
        acc_map[ai] = len(new_accs)
        new_accs.append(na)

    for m in j.get("meshes", []):
        for p in m.get("primitives", []):
            p["attributes"] = {k: acc_map[v] for k, v in p.get("attributes", {}).items()}
            if "indices" in p:
                p["indices"] = acc_map[p["indices"]]
            for t in p.get("targets", []):
                for k in list(t.keys()):
                    t[k] = acc_map[t[k]]
    for sk in j.get("skins", []):
        if "inverseBindMatrices" in sk:
            sk["inverseBindMatrices"] = acc_map[sk["inverseBindMatrices"]]
    for an in j.get("animations", []):
        for s in an.get("samplers", []):
            s["input"] = acc_map[s["input"]]
            s["output"] = acc_map[s["output"]]
    for im in j.get("images", []):
        if "bufferView" in im:
            im["bufferView"] = bv_map[im["bufferView"]]

    j["bufferViews"] = new_bvs
    j["accessors"] = new_accs
    j["buffers"] = [{"byteLength": len(new_bin)}] if new_bin else []
    return j, new_bin


def _active_bone_nodes(bjs):
    """Aktif mesh'in (char1) bagli oldugu iskelet eklemlerini ad->indeks doner.
    player.glb icindeki eski 'OLD' armaturunun (skin[1]) eklemleriyle cakismayi onler."""
    skins = bjs.get("skins", [])
    if not skins:
        return {nd.get("name"): i for i, nd in enumerate(bjs["nodes"]) if nd.get("name")}
    si = 0
    for nd in bjs["nodes"]:
        if nd.get("name") == "char1" and "skin" in nd:
            si = nd["skin"]
            break
    else:
        for nd in bjs["nodes"]:
            if "skin" in nd:
                si = nd["skin"]
                break
    allowed = set()
    def walk(idx):
        if idx in allowed:
            return
        allowed.add(idx)
        for ch in bjs["nodes"][idx].get("children", []):
            walk(ch)
    for jidx in skins[si].get("joints", []):
        walk(jidx)
    return {bjs["nodes"][i].get("name"): i for i in sorted(allowed) if bjs["nodes"][i].get("name")}


def splice_animations(base_path, clips_path, out_path, overwrite=False):
    """clips_path icindeki retarget edilmis animasyonlari dugum adina gore base_path'e ekler."""
    bjs, bbin = read_glb(base_path)
    cjs, cbin = read_glb(clips_path)
    node_by_name = _active_bone_nodes(bjs)
    existing = {an["name"]: i for i, an in enumerate(bjs.get("animations", []))}
    bjs.setdefault("animations", [])
    spliced = []
    for an in cjs.get("animations", []):
        name = an["name"]
        if name in existing and not overwrite:
            continue
        new_an = {"name": name, "samplers": [], "channels": []}
        samp_map = {}
        for ch in an.get("channels", []):
            nm = cjs["nodes"][ch["target"]["node"]].get("name")
            if nm not in node_by_name:
                continue
            si = ch["sampler"]
            if si not in samp_map:
                s = an["samplers"][si]
                samp_map[si] = len(new_an["samplers"])
                new_an["samplers"].append({
                    "input": copy_accessor(cjs, cbin, s["input"], bjs, bbin),
                    "output": copy_accessor(cjs, cbin, s["output"], bjs, bbin),
                    "interpolation": s.get("interpolation", "LINEAR"),
                })
            new_an["channels"].append({
                "sampler": samp_map[si],
                "target": {"node": node_by_name[nm], "path": ch["target"]["path"]},
            })
        if len(new_an["channels"]) < 20:
            continue
        if name in existing:
            bjs["animations"][existing[name]] = new_an
        else:
            existing[name] = len(bjs["animations"])
            bjs["animations"].append(new_an)
        spliced.append(name)

    bjs, bbin = compact_glb(bjs, bbin)
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    write_glb(out_path, bjs, bbin)
    return spliced


def prompt_map():
    from canli_queue import PLAYER_CLIPS
    out = {}
    for cid, pr in PLAYER_CLIPS:
        out[pr] = cid
    if os.path.exists(QUEUE):
        with open(QUEUE, encoding="utf-8") as f:
            for ln in f:
                ln = ln.strip()
                if not ln:
                    continue
                q = json.loads(ln)
                if q.get("id", "").startswith("canli/oyuncu/anim_") and q.get("kind") == "anim":
                    cid = q["settings"]["name"]
                    if q.get("prompt"):
                        out[q["prompt"]] = cid
    return out


def export_batches():
    out = {}
    if os.path.exists(QUEUE):
        with open(QUEUE, encoding="utf-8") as f:
            for ln in f:
                ln = ln.strip()
                if not ln:
                    continue
                q = json.loads(ln)
                qid = q.get("id", "")
                if qid.startswith("canli/oyuncu/export_") and q.get("kind") == "export":
                    out[qid.split("/")[-1]] = list(q.get("settings", {}).get("clips", []))
    return out


def _word_overlap(name, prompt):
    stop = {"the", "character", "and", "with", "into", "onto", "from", "then", "its", "both", "one", "two", "for", "off", "out", "down", "high", "fast", "slow", "loop", "place", "seamless", "steady", "pace", "facing", "whole", "time"}
    def stems(s):
        ws = [w for w in re.findall(r"[a-z]+", s.lower()) if len(w) >= 3 and w not in stop]
        return {w[:4] for w in ws} | set(ws)
    return len(stems(name) & stems(prompt))


PRESET_MAP = {
    "greet_01": "jest_el_salla",
    "look_around": "idle_2",
    "fall": "fall",
    "climb": "climb_ladder",
    "sit": "sit",
    "bow": "jest_reveranz",
    "clap": "jest_alkis",
    "cheer": "jest_zafer",
}


def match_clip_id(anim_name, pmap, valid_ids, used=None):
    used = used or set()
    pool = set(valid_ids) - used
    n = (anim_name or "").strip()
    if not n:
        return None
    # 1. Bilinen Tripo hazir (preset) klip eslemesi (or. greet_01 -> jest_el_salla, cheer -> jest_zafer)
    if n.lower() in PRESET_MAP and PRESET_MAP[n.lower()] in pool:
        return PRESET_MAP[n.lower()]
    # 2. Tam veya 63 karakterlik Tripo AI istem oneki eslemesi (tum 40 klip uzerinde, paket sirasina bagli degil!)
    for pr, cid in pmap.items():
        if cid in pool and (pr.startswith(n) or n.startswith(pr[:55])):
            return cid
    # 3. Tam kimlik adi
    if n in pool:
        return n
    for part in n.split("|"):
        p = part.strip()
        if p in pool:
            return p
    # 4. Kucuk harf kimlik ya da kelime ortusmesi yedegi
    nl = n.lower().replace(" ", "_")
    for cid in sorted(pool, key=len, reverse=True):
        if cid in nl:
            return cid
    scored = sorted(((_word_overlap(n, pr), cid) for pr, cid in pmap.items() if cid in pool), reverse=True)
    if scored and scored[0][0] >= 2:
        return scored[0][1]
    return None


def verify_player_glb(path, anims_data):
    j, _ = read_glb(path)
    problems = []
    active_nodes = _active_bone_nodes(j)
    hips_idx = active_nodes.get("Hips")
    durs = {}
    has_hips = set()
    for an in j.get("animations", []):
        dur = 0.0
        for sm in an.get("samplers", []):
            acc = j["accessors"][sm["input"]]
            if "max" in acc:
                dur = max(dur, acc["max"][0])
        for ch in an.get("channels", []):
            if ch["target"]["node"] == hips_idx and ch["target"]["path"] == "rotation":
                has_hips.add(an["name"])
        durs[an["name"]] = (dur, len(an.get("channels", [])))
    real_clips = [c["id"] for c in anims_data["clips"]
                  if c.get("source") in ("library", "locomotion") and not c.get("placeholder")]
    for cid in real_clips:
        d = durs.get(cid)
        if d is None:
            problems.append(f"{cid}: GLB'de yok")
        elif d[0] < 0.2 or d[1] < 20:
            problems.append(f"{cid}: bos/kisa klip {d}")
        elif hips_idx is not None and cid not in has_hips:
            problems.append(f"{cid}: aktif Armature Hips (dugum {hips_idx}) kanali yok")
    joints = {j["nodes"][idx].get("name") for sk in j.get("skins", []) for idx in sk["joints"]}
    if "Backpack" not in joints:
        problems.append("Backpack eklemi yok")
    bn = [i for i, nd in enumerate(j["nodes"]) if nd.get("name") == "Backpack_Mesh" and "mesh" in nd]
    if not bn:
        problems.append("Backpack_Mesh dugumu yok")
    elif "skin" not in j["nodes"][bn[0]]:
        problems.append("Backpack_Mesh derili degil")
    tris = 0
    for nd in j["nodes"]:
        if "mesh" in nd:
            for pr in j["meshes"][nd["mesh"]]["primitives"]:
                tris += j["accessors"][pr["indices"]]["count"] // 3
    embedded = sum(1 for im in j.get("images", []) if "bufferView" in im)
    return {
        "clips": durs,
        "joints": len(joints),
        "tris": tris,
        "embedded_images": embedded,
        "size_kb": os.path.getsize(path) // 1024,
        "problems": problems,
    }


def externalize_preserve_names(path):
    from glb_external import externalize, _read, _write
    j, binc = _read(path)
    stem = os.path.splitext(os.path.basename(path))[0]
    changed = False
    for im in j.get("images", []):
        nm = im.get("name") or ""
        while nm.startswith(stem + "_"):
            nm = nm[len(stem) + 1:]
            changed = True
        for ext in (".jpg", ".jpeg", ".png", ".webp"):
            if nm.lower().endswith(ext):
                nm = nm[:-len(ext)]
                changed = True
        if nm != (im.get("name") or ""):
            im["name"] = nm
            changed = True
    if changed:
        _write(path, j, binc)
    return externalize(path)


BLENDER_RETARGET = r'''
import bpy, sys, os, json, math
from mathutils import Vector, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
cfg = json.load(open(argv[0], encoding="utf-8"))

BASE = cfg["base"]
OUT = cfg["out"]
PACKS = cfg["packs"]
IN_PLACE = set(cfg["in_place"])
SKIP_IDS = set(cfg["skip_ids"])
MIN_ROT = float(cfg.get("min_rot_rad", 0.05))
MIN_DUR = float(cfg.get("min_dur_sec", 0.25))
REPORT_PATH = cfg["report"]

RENAME = {"Spine": "Spine02", "Spine1": "Spine01", "Spine2": "Spine", "Neck": "neck", "HeadTop_End": "head_end"}


def canon(name):
    n = name.replace("mixamorig:", "")
    return RENAME.get(n, n)


def fcurves(a):
    if hasattr(a, "fcurves"):
        return list(a.fcurves)
    out = []
    for layer in a.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                out.extend(cb.fcurves)
    return out


def rest_q(arm_obj, name):
    return arm_obj.data.bones[name].matrix_local.to_3x3().to_quaternion()


def rest_dir(arm_obj, name):
    return (arm_obj.data.bones[name].matrix_local.to_3x3() @ Vector((0, 1, 0))).normalized()


def forward_yaw(arm_obj):
    bs = arm_obj.data.bones
    if "LeftUpLeg" in bs and "RightUpLeg" in bs:
        l = bs["LeftUpLeg"].head_local
        r = bs["RightUpLeg"].head_local
        right = Vector((r.x - l.x, r.y - l.y, 0.0))
        if right.length > 1e-4:
            fwd = right.cross(Vector((0, 0, 1))).normalized()
            return math.atan2(fwd.y, fwd.x)
    return 0.0


bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30

# 1. Hedef iskeleti player.glb'den al (mesh ve eski aksiyonlar silinir -> 30 fps disa aktarim ~1 sn!)
bpy.ops.import_scene.gltf(filepath=BASE)
arm = bpy.data.objects.get("Armature") or max((o for o in bpy.context.scene.objects if o.type == "ARMATURE"), key=lambda o: len(o.data.bones))
arm.name = "Armature"
arm.animation_data_clear()
for o in list(bpy.context.scene.objects):
    if o is not arm:
        bpy.data.objects.remove(o, do_unlink=True)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a, do_unlink=True)

tgt_order = [b.name for b in arm.data.bones]
tgt_parent = {b.name: (b.parent.name if b.parent else None) for b in arm.data.bones}
tgt_Rrel = {}
for b in arm.data.bones:
    Rb = rest_q(arm, b.name)
    tgt_Rrel[b.name] = (rest_q(arm, b.parent.name).inverted() @ Rb) if b.parent else Rb
tgt_hips_rest = arm.data.bones["Hips"].head_local.copy()
tgt_yaw = forward_yaw(arm)

baked_actions = {}
accepted = []
rejected = []

for pack in PACKS:
    pack_path = pack["path"]
    clip_map = pack["map"]
    if not clip_map:
        continue
    before_objs = set(bpy.context.scene.objects)
    before_acts = set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=pack_path)
    new_objs = [o for o in bpy.context.scene.objects if o not in before_objs]
    new_acts = [a for a in bpy.data.actions if a not in before_acts]
    src_arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
    if src_arm is None:
        rejected.append({"pack": os.path.basename(pack_path), "reason": "Armature yok"})
        for o in new_objs:
            bpy.data.objects.remove(o, do_unlink=True)
        continue

    path_map = {}
    for b in src_arm.data.bones:
        path_map[f'pose.bones["{b.name}"]'] = f'pose.bones["{canon(b.name)}"]'
    for b in src_arm.data.bones:
        b.name = "TMP_" + b.name
    for b in src_arm.data.bones:
        b.name = canon(b.name[4:])
    for a in new_acts:
        for fc in fcurves(a):
            for k, v in path_map.items():
                if fc.data_path.startswith(k + "."):
                    fc.data_path = v + fc.data_path[len(k):]
                    break

    src_yaw = forward_yaw(src_arm)
    dyaw = tgt_yaw - src_yaw
    R_yaw = Quaternion((0, 0, 1), dyaw)

    mapped = [b.name for b in src_arm.data.bones
              if b.name in arm.data.bones and b.name not in ("head_end", "Backpack", "headfront")]
    L = {}
    for n in mapped:
        Ro = R_yaw @ rest_q(src_arm, n)
        Rn = rest_q(arm, n)
        S = (R_yaw @ rest_dir(src_arm, n)).rotation_difference(rest_dir(arm, n))
        L[n] = (S @ Ro).inverted() @ Rn

    src_hips_rest = src_arm.data.bones["Hips"].head_local.copy()
    ratio = tgt_hips_rest.z / max(1e-4, abs(src_hips_rest.z))

    for act_src in new_acts:
        cid = clip_map.get(act_src.name)
        if not cid:
            continue
        if cid in SKIP_IDS or cid in baked_actions:
            rejected.append({"clip": cid, "src": act_src.name, "reason": "var olan klip korundu"})
            continue

        f0, f1 = int(round(act_src.frame_range[0])), int(round(act_src.frame_range[1]))
        dur = (f1 - f0) / scene.render.fps
        if dur < MIN_DUR or f1 <= f0:
            rejected.append({"clip": cid, "src": act_src.name, "reason": f"cok kisa ({dur:.2f}s)"})
            continue

        frames = list(range(f0, f1 + 1))
        ad_s = src_arm.animation_data or src_arm.animation_data_create()
        ad_s.action = act_src
        if hasattr(ad_s, "action_slot") and len(getattr(act_src, "slots", [])):
            ad_s.action_slot = act_src.slots[0]

        samples = []
        for f in frames:
            scene.frame_set(f)
            bpy.context.view_layer.update()
            G_s = {n: R_yaw @ (src_arm.matrix_world.to_quaternion() @ src_arm.pose.bones[n].matrix.to_quaternion()) for n in mapped}
            hips_p = R_yaw @ (src_arm.matrix_world @ src_arm.pose.bones["Hips"].head)
            samples.append((G_s, hips_p))

        max_rot = 0.0
        g0 = samples[0][0]
        for G_s, _ in samples[1:]:
            for n in mapped:
                q_a, q_b = g0[n], G_s[n]
                if q_a.dot(q_b) < 0:
                    q_b = -q_b
                ang = q_a.rotation_difference(q_b).angle
                if ang > max_rot:
                    max_rot = ang
        if max_rot < MIN_ROT:
            rejected.append({"clip": cid, "src": act_src.name, "reason": f"donuk/T-poz (max_rot={max_rot:.4f} rad)"})
            continue

        act = bpy.data.actions.new(cid)
        act.use_fake_user = True
        ad_t = arm.animation_data or arm.animation_data_create()
        ad_t.action = act
        if hasattr(ad_t, "action_slot") and len(getattr(act, "slots", [])):
            ad_t.action_slot = act.slots[0]

        src_hips_world_rest = R_yaw @ (src_arm.matrix_world @ src_hips_rest)
        hips_delta0 = samples[0][1] - src_hips_world_rest
        hips_delta1 = samples[-1][1] - src_hips_world_rest
        in_place = cid in IN_PLACE
        n_samp = max(1, len(samples) - 1)
        prev = {}

        for idx_s, (f, (G_s, hips_w)) in enumerate(zip(frames, samples)):
            kf = f - f0
            G = {}
            for n in tgt_order:
                Gp = G[tgt_parent[n]] if tgt_parent[n] else Quaternion()
                base_q = Gp @ tgt_Rrel[n]
                pb = arm.pose.bones[n]
                pb.rotation_mode = "QUATERNION"
                if n in L:
                    tgt_q = G_s[n] @ L[n]
                    q = base_q.inverted() @ tgt_q
                    if n in prev and prev[n].dot(q) < 0:
                        q.negate()
                    prev[n] = q
                    G[n] = tgt_q
                    pb.rotation_quaternion = q
                    pb.keyframe_insert("rotation_quaternion", frame=kf)
                else:
                    G[n] = base_q
            d = hips_w - src_hips_world_rest
            if in_place:
                u = idx_s / n_samp
                drift_x = hips_delta0.x + u * (hips_delta1.x - hips_delta0.x)
                drift_y = hips_delta0.y + u * (hips_delta1.y - hips_delta0.y)
                drift_z = (hips_delta0.z + u * (hips_delta1.z - hips_delta0.z)) if cid == "climb_ladder" else 0.0
                d = Vector((d.x - drift_x, d.y - drift_y, d.z - drift_z))
            tgt_head = tgt_hips_rest + ratio * d
            loc = rest_q(arm, "Hips").inverted() @ (tgt_head - tgt_hips_rest)
            pbh = arm.pose.bones["Hips"]
            pbh.location = loc
            pbh.keyframe_insert("location", frame=kf)

        baked_actions[cid] = act
        accepted.append({"clip": cid, "src": act_src.name, "dur": round(dur, 2), "max_rot": round(max_rot, 3), "in_place": in_place})

    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)
    for a in new_acts:
        if a not in baked_actions.values():
            bpy.data.actions.remove(a, do_unlink=True)

arm.animation_data_clear()
scene.frame_set(0)
for pb in arm.pose.bones:
    pb.rotation_quaternion = (1, 0, 0, 0)
    pb.location = (0, 0, 0)

if baked_actions:
    arm.animation_data_create()
    for name, a in sorted(baked_actions.items()):
        a.name = name
        tr = arm.animation_data.nla_tracks.new()
        tr.name = name
        st = tr.strips.new(name, int(round(a.frame_range[0])), a)
        if hasattr(st, "action_slot") and st.action_slot is None and len(getattr(a, "slots", [])) > 0:
            st.action_slot = a.slots[0]
    arm.animation_data.action = None
    bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_animations=True,
                              export_animation_mode="NLA_TRACKS", export_skins=False, export_yup=True)

json.dump({"accepted": accepted, "rejected": rejected, "baked": sorted(baked_actions.keys())},
          open(REPORT_PATH, "w", encoding="utf-8"), indent=2, ensure_ascii=False)
print(f"RETARGET DONE accepted={len(accepted)} rejected={len(rejected)}")
'''


def update_player_anims_json(accepted_ids):
    if not accepted_ids:
        return 0
    lines = open(PLAYER_ANIMS, encoding="utf-8").readlines()
    changed = 0
    for i, ln in enumerate(lines):
        m = re.search(r'"id":\s*"([^"]+)"', ln)
        if not m or m.group(1) not in accepted_ids:
            continue
        cid = m.group(1)
        nl = ln
        nl = re.sub(r',\s*"placeholder":\s*true', "", nl)
        nl = re.sub(r'"placeholder":\s*true,\s*', "", nl)
        if '"action":' in nl:
            nl = re.sub(r'"action":\s*"[^"]*"', f'"action": "{cid}"', nl)
        else:
            nl = re.sub(r'("source":\s*"[^"]*")', rf'\1, "action": "{cid}"', nl, count=1)
        if nl != ln:
            lines[i] = nl
            changed += 1
    if changed:
        open(PLAYER_ANIMS, "w", encoding="utf-8", newline="").writelines(lines)
    return changed


def append_ledger(accepted):
    if not accepted:
        return
    have = set()
    if os.path.exists(LEDGER):
        for ln in open(LEDGER, encoding="utf-8"):
            if ln.strip():
                have.add(json.loads(ln).get("id"))
    added = 0
    with open(LEDGER, "a", encoding="utf-8", newline="\n") as out:
        if os.path.exists(DEFTER):
            for ln in open(DEFTER, encoding="utf-8"):
                if not ln.strip():
                    continue
                d = json.loads(ln)
                if d.get("id", "").startswith("canli/oyuncu/") and d.get("status") == "done" and d["id"] not in have:
                    out.write(ln if ln.endswith("\n") else ln + "\n")
                    have.add(d["id"])
                    added += 1
    if added:
        print(f"ledger_canli.jsonl: +{added} oyuncu satiri")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default=PLAYER_GLB)
    ap.add_argument("--out", default=PLAYER_GLB)
    ap.add_argument("--packs", nargs="*", default=None)
    ap.add_argument("--externalize-only", action="store_true")
    ap.add_argument("--overwrite", action="store_true")
    ap.add_argument("--no-update-json", action="store_true")
    ap.add_argument("--dry", action="store_true")
    args = ap.parse_args()

    anims_data = json.load(open(PLAYER_ANIMS, encoding="utf-8"))
    valid_ids = {c["id"] for c in anims_data["clips"] if c.get("source") in ("library", "locomotion")}
    in_place = [c["id"] for c in anims_data["clips"] if c.get("inPlace") or c.get("loop")]

    if args.externalize_only:
        before = os.path.getsize(args.base) // 1024
        n = externalize_preserve_names(args.base)
        after = os.path.getsize(args.base) // 1024
        v = verify_player_glb(args.base, anims_data)
        print(f"EXTERNALIZE {args.base}: {n} goruntu disari, {before} KB -> {after} KB")
        print(f"VERIFY: clips={len(v['clips'])} joints={v['joints']} tris={v['tris']} embedded={v['embedded_images']} problems={v['problems']}")
        if v["problems"]:
            raise SystemExit("VERIFY FAIL: " + "; ".join(v["problems"]))
        return

    base_js, _ = read_glb(args.base)
    existing_ids = set() if args.overwrite else {an["name"] for an in base_js.get("animations", [])}

    packs = args.packs if args.packs is not None else sorted(glob.glob(os.path.join(TRIPO_DIR, "*export*.glb")))
    pmap = prompt_map()
    plan = []
    global_used = set()
    for p in packs:
        j, _ = read_glb(p)
        bname = os.path.basename(p)
        cmap = {}
        for an in j.get("animations", []):
            orig = an.get("name", "")
            cid = match_clip_id(orig, pmap, valid_ids, used=global_used)
            if cid:
                cmap[orig] = cid
                global_used.add(cid)
            print(f"  PACK {bname}: {orig!r:65s} -> {cid or '(unmatched)'}")
        plan.append({"path": os.path.abspath(p), "map": cmap})

    if args.dry:
        print(f"DRY: {len(plan)} paket, {sum(len(x['map']) for x in plan)} eslesen klip")
        return

    if not any(x["map"] for x in plan):
        print("Islenecek yeni klip paketi bulunamadi.")
        return

    tmp = tempfile.mkdtemp(prefix="player_tripo_")
    try:
        cfg_path = os.path.join(tmp, "cfg.json")
        script_path = os.path.join(tmp, "retarget.py")
        rep_path = os.path.join(tmp, "report.json")
        clips_glb = os.path.join(tmp, "new_clips.glb")
        json.dump({
            "base": os.path.abspath(args.base),
            "out": os.path.abspath(clips_glb),
            "packs": plan,
            "in_place": in_place,
            "skip_ids": sorted(existing_ids),
            "report": rep_path,
        }, open(cfg_path, "w", encoding="utf-8"))
        open(script_path, "w", encoding="utf-8").write(BLENDER_RETARGET)
        r = subprocess.run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1",
                            "-P", script_path, "--", cfg_path], cwd=ROOT)
        if r.returncode != 0:
            raise SystemExit(f"Blender retarget hatasi: {r.returncode}")

        rep = json.load(open(rep_path, encoding="utf-8"))
        print("ACCEPTED:", rep["accepted"])
        if rep["rejected"]:
            print("REJECTED:", rep["rejected"])

        if rep["baked"] and os.path.exists(clips_glb):
            spliced = splice_animations(args.base, clips_glb, args.out, overwrite=args.overwrite)
            print(f"SPLICED {len(spliced)} clips into {args.out}: {spliced}")
        else:
            if os.path.abspath(args.out) != os.path.abspath(args.base):
                shutil.copy2(args.base, args.out)
            spliced = []

        if os.path.abspath(args.out) == os.path.abspath(PLAYER_GLB):
            externalize_preserve_names(args.out)

        if spliced and not args.no_update_json and os.path.abspath(args.out) == os.path.abspath(PLAYER_GLB):
            ch = update_player_anims_json(set(spliced))
            print(f"player_anims.json: {ch} klip guncellendi (placeholder kaldirildi)")
            append_ledger(rep["accepted"])
            anims_data = json.load(open(PLAYER_ANIMS, encoding="utf-8"))

        v = verify_player_glb(args.out, anims_data)
        print(f"VERIFY {args.out}: size={v['size_kb']} KB, clips={len(v['clips'])}, joints={v['joints']}, tris={v['tris']}, embedded={v['embedded_images']}")
        if v["problems"]:
            raise SystemExit("VERIFY FAIL: " + "; ".join(v["problems"]))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    main()
