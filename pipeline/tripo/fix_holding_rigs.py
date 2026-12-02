"""
Bereket Holding 5 birimini (holding_isci, holding_bekci, holding_ustabasi, holding_mekanik,
holding_mudur) ham Tripo .2.glb dosyalarindan tertemiz yeniden kurar:
  - Eski holding_rig.py hatasini (body'ye node_0 -90 deg'i cift uygulayip meshi iskeletten
    90 deg koparma) tamamen giderir.
  - Armature ve body'nin ikisini birden world uzayinda (+Z Godot / -Y Blender) sabitler,
    Node_0/node_0 sarmalayicilarini siler, tek kok Armature yapar.
  - 14.5k ucgene sadeleştirir, kemikleri oyuncu adlarina cevirir, player.glb'den idle/walk/run
    kliplerini her birimin kendi kemik yuvarlanmasina gore retarget eder.
  - Mevcut dis doku adlarini koruyarak externalize eder + siyah UV gutter'i doldurur.

Kullanim:
  python -B pipeline/tripo/fix_holding_rigs.py
"""
import os, sys, json, glob, shutil, tempfile, subprocess

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PLAYER_GLB = os.path.join(ROOT, "game", "assets", "models", "player", "player.glb")
MODELS = os.path.join(ROOT, "game", "assets", "models")
RAW_BASE = r"F:\KabarmaUretim\tripo\canli"
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"

sys.path.insert(0, os.path.join(ROOT, "pipeline"))
sys.path.insert(0, os.path.dirname(__file__))
from build_player_tripo import externalize_preserve_names, read_glb
from pad_uv_gutters import find_gutter_mask, dilate_fill
from PIL import Image
import numpy as np

UNITS = [
    ("holding_isci",     os.path.join(RAW_BASE, "holding_isci",     "canli__holding_isci__export.2.glb"),     1.60),
    ("holding_bekci",    os.path.join(RAW_BASE, "holding_bekci",    "canli__holding_bekci__export.2.glb"),    1.60),
    ("holding_ustabasi", os.path.join(RAW_BASE, "holding_ustabasi", "canli__holding_ustabasi__export.2.glb"), 1.85),
    ("holding_mekanik",  os.path.join(RAW_BASE, "holding_mekanik",  "canli__holding_mekanik__export.2.glb"),  1.60),
    ("holding_mudur",    os.path.join(RAW_BASE, "holding_mudur",    "canli__holding_mudur__export.2.glb"),    1.65),
]

BLENDER_SCRIPT = r'''
import bpy, sys, os, json, math
from mathutils import Vector, Matrix, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
cfg = json.load(open(argv[0], encoding="utf-8"))
SRC = cfg["src"]
PLAYER = cfg["player"]
OUT = cfg["out"]
HEIGHT = float(cfg["height"])
TRIS = int(cfg["tris"])
CLIPS = cfg["clips"]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30

bpy.ops.import_scene.gltf(filepath=SRC)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
body = max((o for o in bpy.context.scene.objects if o.type == "MESH" and len(o.vertex_groups) > 0),
           key=lambda o: len(o.data.polygons))

# 1. Hem arm hem body'yi world matrislerini KORUYARAK Node_0/node_0 altindan cikar (sifir cift-donme!)
arm_mw = arm.matrix_world.copy()
body_mw = body.matrix_world.copy()
arm.parent = None
body.parent = None
arm.matrix_parent_inverse = Matrix.Identity(4)
body.matrix_parent_inverse = Matrix.Identity(4)
arm.matrix_world = arm_mw
body.matrix_world = body_mw

for o in list(bpy.data.objects):
    if o not in (arm, body):
        bpy.data.objects.remove(o, do_unlink=True)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a, do_unlink=True)
arm.animation_data_clear()
arm.name = "Armature"
body.name = "char1"
bpy.context.view_layer.update()

# 2. Olcek + z=0 taban hizalamasi, sonra location+rotation+scale'i IKISINE BIRDEN uygula
zs = [(body.matrix_world @ v.co).z for v in body.data.vertices]
s = HEIGHT / max(1e-4, (max(zs) - min(zs)))
zmin = min(zs)
M_fix = Matrix.Translation((0.0, 0.0, -zmin * s)) @ Matrix.Scale(s, 4)
arm.matrix_world = M_fix @ arm.matrix_world
body.matrix_world = M_fix @ body.matrix_world
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True); body.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

body.parent = arm
body.matrix_parent_inverse = Matrix.Identity(4)
mod = body.modifiers.get("Armature") or next((m for m in body.modifiers if m.type == "ARMATURE"), None)
if mod is None:
    mod = body.modifiers.new("Armature", "ARMATURE")
mod.object = arm
bpy.context.view_layer.update()

# 3. Kemik adlarini oyuncu adlarina cevir
RENAME = {"Spine": "Spine02", "Spine1": "Spine01", "Spine2": "Spine", "Neck": "neck", "HeadTop_End": "head_end"}
def newname(n):
    n = n.replace("mixamorig:", "")
    return RENAME.get(n, n)
for b in arm.data.bones:
    b.name = "TMP_" + b.name
for b in arm.data.bones:
    b.name = newname(b.name[4:])

# Bind-pose dogrulamasi: mesh X genisligi (>0.8m kollar) ve LeftHand koseleri ile LeftHand kemigi mesafesi < 0.25m!
pts = [v.co for v in body.data.vertices]
lhg = body.vertex_groups["LeftHand"].index
lh_pts = [v.co for v in body.data.vertices if any(g.group == lhg and g.weight > 0.5 for g in v.groups)]
lh_avg = sum(lh_pts, Vector()) / max(1, len(lh_pts))
lh_bone = arm.data.bones["LeftHand"].head_local
bind_gap = (lh_avg - lh_bone).length
print(f"BIND CHECK {os.path.basename(OUT)}: x=[{min(p.x for p in pts):+.2f}..{max(p.x for p in pts):+.2f}] "
      f"y=[{min(p.y for p in pts):+.2f}..{max(p.y for p in pts):+.2f}] z=[{min(p.z for p in pts):+.2f}..{max(p.z for p in pts):+.2f}] "
      f"LHand_gap={bind_gap:.3f}m")
if bind_gap > 0.25:
    raise RuntimeError(f"Bind pose bozuk: LHand_gap={bind_gap:.3f}m")

# 4. Ucgen sadeleştirme + 4-kemik siniri
bpy.ops.object.select_all(action="DESELECT")
body.select_set(True)
bpy.context.view_layer.objects.active = body
tb = sum(len(p.vertices) - 2 for p in body.data.polygons)
if tb > TRIS:
    dm = body.modifiers.new("dec", "DECIMATE")
    dm.decimate_type = "COLLAPSE"; dm.ratio = TRIS / tb; dm.use_collapse_triangulate = True; dm.delimit = {"UV"}
    while body.modifiers[0] != dm:
        bpy.ops.object.modifier_move_up(modifier=dm.name)
    bpy.ops.object.modifier_apply(modifier=dm.name)
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)

# Doku 1024-2048 px
for img in bpy.data.images:
    if img.size[0] and max(img.size) > 2048:
        k = 2048 / max(img.size)
        img.scale(max(1, int(img.size[0] * k)), max(1, int(img.size[1] * k)))

# 5. player.glb'den idle/walk/run retarget
before_objs = set(bpy.context.scene.objects)
before_acts = set(bpy.data.actions)
bpy.ops.import_scene.gltf(filepath=PLAYER)
src_objs = [o for o in bpy.context.scene.objects if o not in before_objs]
src_arm = next(o for o in src_objs if o.type == "ARMATURE")

def rest_q(aobj, name):
    return aobj.data.bones[name].matrix_local.to_3x3().to_quaternion()

def rest_dir(aobj, name):
    return (aobj.data.bones[name].matrix_local.to_3x3() @ Vector((0, 1, 0))).normalized()

mapped = [b.name for b in src_arm.data.bones if b.name in arm.data.bones and b.name not in ("head_end", "Backpack", "headfront")]
L = {}
for n in mapped:
    Ro = rest_q(src_arm, n)
    Rn = rest_q(arm, n)
    S = rest_dir(src_arm, n).rotation_difference(rest_dir(arm, n))
    L[n] = (S @ Ro).inverted() @ Rn

tgt_order = [b.name for b in arm.data.bones]
tgt_parent = {b.name: (b.parent.name if b.parent else None) for b in arm.data.bones}
tgt_Rrel = {}
for b in arm.data.bones:
    Rb = rest_q(arm, b.name)
    tgt_Rrel[b.name] = (rest_q(arm, b.parent.name).inverted() @ Rb) if b.parent else Rb

src_hips_rest = src_arm.data.bones["Hips"].head_local.copy()
tgt_hips_rest = arm.data.bones["Hips"].head_local.copy()
ratio = tgt_hips_rest.z / max(1e-4, abs(src_hips_rest.z))

ad_s = src_arm.animation_data
src_tracks = {tr.name: tr.strips[0] for tr in ad_s.nla_tracks if tr.strips}
ad_s.use_nla = False
for tr in ad_s.nla_tracks:
    tr.mute = True; tr.is_solo = False

baked = {}
for cid in CLIPS:
    if cid not in src_tracks:
        continue
    st = src_tracks[cid]
    ad_s.action = st.action
    if hasattr(ad_s, "action_slot") and st.action_slot is not None:
        ad_s.action_slot = st.action_slot
    f0, f1 = int(round(st.frame_start)), int(round(st.frame_end))
    step = 2 if (f1 - f0) > 80 else 1
    frames = list(range(f0, f1, step)) + [f1]
    samples = []
    for f in frames:
        scene.frame_set(f); bpy.context.view_layer.update()
        G_s = {n: src_arm.pose.bones[n].matrix.to_quaternion() for n in mapped}
        hp = src_arm.pose.bones["Hips"].head.copy()
        samples.append((G_s, hp))
    act = bpy.data.actions.new(cid)
    act.use_fake_user = True
    ad_t = arm.animation_data or arm.animation_data_create()
    ad_t.action = act
    if hasattr(ad_t, "action_slot") and len(getattr(act, "slots", [])):
        ad_t.action_slot = act.slots[0]
    prev = {}
    for f, (G_s, hp) in zip(frames, samples):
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
        d = hp - src_hips_rest
        tgt_head = tgt_hips_rest + ratio * d
        loc = rest_q(arm, "Hips").inverted() @ (tgt_head - tgt_hips_rest)
        pbh = arm.pose.bones["Hips"]
        pbh.location = loc
        pbh.keyframe_insert("location", frame=kf)
    baked[cid] = act

for o in src_objs:
    bpy.data.objects.remove(o, do_unlink=True)
keep = set(baked.values())
for a in list(bpy.data.actions):
    if a not in keep:
        bpy.data.actions.remove(a, do_unlink=True)

arm.animation_data_clear()
scene.frame_set(0)
for pb in arm.pose.bones:
    pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0)
arm.animation_data_create()
for name, a in sorted(baked.items()):
    a.name = name
    tr = arm.animation_data.nla_tracks.new(); tr.name = name
    st = tr.strips.new(name, int(round(a.frame_range[0])), a)
    if hasattr(st, "action_slot") and st.action_slot is None and len(getattr(a, "slots", [])) > 0:
        st.action_slot = a.slots[0]
arm.animation_data.action = None

bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_image_format="JPEG", export_jpeg_quality=88,
                          export_animations=True, export_animation_mode="NLA_TRACKS", export_skins=True, export_yup=True)
print(f"EXPORTED {OUT} tris={sum(len(p.vertices)-2 for p in body.data.polygons)} clips={sorted(baked.keys())}")
'''


def main():
    tmp = tempfile.mkdtemp(prefix="rebuild_hold_")
    try:
        script_path = os.path.join(tmp, "rebuild_h.py")
        open(script_path, "w", encoding="utf-8").write(BLENDER_SCRIPT)
        for uid, raw_glb, height in UNITS:
            if not os.path.exists(raw_glb):
                raise SystemExit(f"Ham dosya yok: {raw_glb}")
            out_dir = os.path.join(MODELS, uid)
            glb = os.path.join(out_dir, f"{uid}.glb")
            # Eski doku dosya adlarini (normal, basecolor, rm) oku ki yeni externalize tam ayni adlari kullansin!
            old_j, _ = read_glb(glb)
            old_uris = [im.get("uri") for im in old_j.get("images", [])]
            out = os.path.join(tmp, f"{uid}.glb")
            cfg = os.path.join(tmp, f"{uid}.json")
            json.dump({
                "src": os.path.abspath(raw_glb),
                "player": os.path.abspath(PLAYER_GLB),
                "out": os.path.abspath(out),
                "height": height,
                "tris": 14000,
                "clips": ["idle", "walk", "run"],
            }, open(cfg, "w", encoding="utf-8"))
            r = subprocess.run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1",
                                "-P", script_path, "--", cfg], cwd=ROOT)
            if r.returncode != 0:
                raise SystemExit(f"{uid} Blender hatasi: {r.returncode}")
            shutil.copy2(out, glb)
            # Mevcut image name'lerini koruyarak externalize et (fazla dosya uretmeden)
            from glb_external import _read, _write, externalize
            nj, nbin = _read(glb)
            # Eski URI'lerle ayni sayida ve sirada ise eski image adini ver
            if len(nj.get("images", [])) == len(old_uris) and all(old_uris):
                for im, ouri in zip(nj["images"], old_uris):
                    stem = os.path.splitext(ouri)[0]
                    if stem.startswith(uid + "_"):
                        stem = stem[len(uid) + 1:]
                    im["name"] = stem
                _write(glb, nj, nbin)
            externalize(glb)
            # Basecolor siyah UV gutter doldur
            for bp in glob.glob(os.path.join(out_dir, "*basecolor*.jpg")):
                im = Image.open(bp).convert("RGB")
                arr = np.array(im)
                mask = find_gutter_mask(arr)
                if 100.0 * mask.mean() >= 0.8:
                    Image.fromarray(dilate_fill(arr, mask, iters=12)).save(bp, quality=92, optimize=True)
            j, _ = read_glb(glb)
            anims = [a["name"] for a in j.get("animations", [])]
            emb = sum(1 for im in j.get("images", []) if "bufferView" in im)
            print(f"OK {uid:18s} size={os.path.getsize(glb)//1024}KB anims={anims} embedded={emb} uris={[im.get('uri') for im in j.get('images',[])]}", flush=True)
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    main()
