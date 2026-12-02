"""canli: Bereket Holding birimi (Tripo insan bicimli Mixamo iskeleti) -> oyuncu iskeletiyle ayni adli GLB. Kredisiz.

  blender -b --factory-startup --python-exit-code 1 -P pipeline/holding_rig.py -- \
      --in <tripo_rig.glb> --out game/assets/models/holding_bekci/holding_bekci.glb --height 1.6 --tris 15000

ICERIK §3.7: birimler oyuncu iskeletini ve animasyonlarini kullanir. Kemikler build_player_tripo.py'nin adlarina cevrilir
(mixamorig: oneki atilir; Spine/Spine1/Spine2 -> Spine02/Spine01/Spine, Neck -> neck), dugum adlari oyuncununki gibi
(Armature, char1): oyuncunun klip kutuphanesi Godot'ta (HoldingUnitActor) birimin AnimationPlayer'ina aynen takilir.
Klip yazilmaz. Boy --height, ayaklar 0'da. Dokular --tex, JPEG ICC atilir.
"""
import bpy, sys, os, json, argparse
from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_icc  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ap = argparse.ArgumentParser()
ap.add_argument("--in", dest="inp", required=True)
ap.add_argument("--out", required=True)
ap.add_argument("--height", type=float, default=1.6)
ap.add_argument("--tris", type=int, default=15000)
ap.add_argument("--tex", type=int, default=2048)
a = ap.parse_args(argv)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath(a.inp))
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
body = max((o for o in bpy.data.objects if o.type == "MESH" and len(o.vertex_groups) > 0), key=lambda o: len(o.data.polygons))
for o in list(bpy.data.objects):
    if o.type == "MESH" and o is not body:
        bpy.data.objects.remove(o, do_unlink=True)
for act in list(bpy.data.actions):
    bpy.data.actions.remove(act)
arm.animation_data_clear()
arm.name, body.name = "Armature", "char1"
report = {"in": a.inp, "out": a.out}

# olcek ve Node_0/node_0 sarmalayici temizligi (body + arm birlikte world matrisiyle cikarilir -> cift-donme yok!)
bpy.context.view_layer.update()
arm_mw = arm.matrix_world.copy()
body_mw = body.matrix_world.copy()
arm.parent = None; body.parent = None
arm.matrix_parent_inverse = Matrix.Identity(4); body.matrix_parent_inverse = Matrix.Identity(4)
arm.matrix_world = arm_mw; body.matrix_world = body_mw
for o in list(bpy.data.objects):
    if o not in (arm, body):
        bpy.data.objects.remove(o, do_unlink=True)
bpy.context.view_layer.update()
zs = [(body.matrix_world @ v.co).z for v in body.data.vertices]
s = a.height / (max(zs) - min(zs))
zmin = min(zs)
M_fix = Matrix.Translation((0.0, 0.0, -zmin * s)) @ Matrix.Scale(s, 4)
arm.matrix_world = M_fix @ arm.matrix_world
body.matrix_world = M_fix @ body.matrix_world
bpy.ops.object.select_all(action="DESELECT")
for o in (arm, body):
    o.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
body.parent = arm
body.matrix_parent_inverse = Matrix.Identity(4)
mod = body.modifiers.get("Armature") or next((m for m in body.modifiers if m.type == "ARMATURE"), None)
if mod is None:
    mod = body.modifiers.new("Armature", "ARMATURE")
mod.object = arm

# kemik adlari (build_player_tripo.py ile ayni)
RENAME = {"Spine": "Spine02", "Spine1": "Spine01", "Spine2": "Spine", "Neck": "neck", "HeadTop_End": "head_end"}
def newname(n):
    n = n.replace("mixamorig:", "")
    return RENAME.get(n, n)
for b in arm.data.bones:
    b.name = "TMP_" + b.name
for b in arm.data.bones:
    b.name = newname(b.name[4:])
bad = [vg.name for vg in body.vertex_groups if vg.name not in arm.data.bones]
if bad:
    print("HATA: kose grubu kemik adiyla eslesmiyor", bad[:5]); sys.exit(1)

# sadelestirme (Armature modifier'inin onune)
bpy.context.view_layer.objects.active = body
for o in bpy.data.objects:
    o.select_set(o is body)
tb = sum(len(p.vertices) - 2 for p in body.data.polygons)
report["tris_before"] = tb
if tb > a.tris:
    dm = body.modifiers.new("dec", "DECIMATE")
    dm.decimate_type = "COLLAPSE"; dm.ratio = a.tris / tb; dm.use_collapse_triangulate = True; dm.delimit = {"UV"}
    while body.modifiers[0] != dm:
        bpy.ops.object.modifier_move_up(modifier=dm.name)
    bpy.ops.object.modifier_apply(modifier=dm.name)
report["tris_after"] = sum(len(p.vertices) - 2 for p in body.data.polygons)
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)

for img in bpy.data.images:
    if img.size[0] and max(img.size) > a.tex:
        k = a.tex / max(img.size)
        img.scale(max(1, int(img.size[0] * k)), max(1, int(img.size[1] * k)))

os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=os.path.abspath(a.out), export_format="GLB", export_image_format="JPEG", export_jpeg_quality=88,
                          export_animations=False, export_skins=True, export_yup=True, use_selection=False)
glb_icc.repack(os.path.abspath(a.out))
report["bones"] = len(arm.data.bones)
json.dump(report, open(a.out + ".report.json", "w"), indent=1)
print("HOLDING_RIG", json.dumps(report))
