"""canli: iskeletsiz Tripo agina koddan govdenin (data/bodies.json) iskeletini kurar. Kredisiz, Blender basliksiz.

  blender -b --factory-startup --python-exit-code 1 -P pipeline/rig_from_body.py -- \
      --in <tripo.glb> --out game/assets/models/kivrik/kivrik.glb --body kivrik --height 0.6 --tris 8000 \
      [--tex 2048] [--src_forward -y] [--dump progress/varlik/canli/kivrik/kemikler.json]

Neden: Tripo'nun dort ayakli iskeleti alti/sekiz bacakli, bacaksiz (Cizbiz) ve sekilsiz (Hamurcuk) govdeyi tanimaz. Koddan
govdenin kemikleri zaten poz kutuphanesinin rol adlarini tasir (poses.json plani): ayni adli iskelet kurulunca creatures.json
"bones" eslemesi kimliktir, butun poz klipleri ve Swellable degismeden calisir.

Adimlar:
  1. GLB'yi alir, parcalari birlestirir, ileri yonu glTF +Z'ye cevirir (Blender -Y), boyu --height'a, tabani 0'a, XZ merkezi 0'a.
  2. --tris'e sadelestirir (UV sinirli Decimate).
  3. Govdenin kemik konumlarini (Godot uzayi, +X sol) agin kutusuna eksen eksen olcekler (kemik kutusu -> ag kutusu * 0.9),
     _l kemiklerini saga aynalar, ebeveyn zincirini kurar.
  4. Agirlik: Blender isi yontemi; agirliksiz kose kalirsa en yakin kemik parcasina 1.0.
  5. Dokular --tex'e, JPEG'den ICC atilir (glb_icc.py). Rapor <out>.report.json, istege bagli kemik dokumu.
"""
import bpy, sys, os, json, math, argparse
from mathutils import Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_icc  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ap = argparse.ArgumentParser()
ap.add_argument("--in", dest="inp", required=True)
ap.add_argument("--out", required=True)
ap.add_argument("--body", required=True)
ap.add_argument("--bodies", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "data", "bodies.json"))
ap.add_argument("--height", type=float, default=1.0)
ap.add_argument("--tris", type=int, default=8000)
ap.add_argument("--tex", type=int, default=2048)
ap.add_argument("--src_forward", default="-y", help="kaynak modelin Blender'daki ileri ekseni: -y (glTF +Z), +y, +x, -x")
ap.add_argument("--dump", default="")
a = ap.parse_args(argv)

body = json.load(open(a.bodies, encoding="utf-8"))["bodies"][a.body]
report = {"in": a.inp, "out": a.out, "body": a.body}

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath(a.inp))
for o in list(bpy.data.objects):
    if o.type == "ARMATURE":
        bpy.data.objects.remove(o, do_unlink=True)
# glTF ice aktarmasi kemik gosterimi icin "Icosphere" mesh'i ekler: gercek ag degil.
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.name.startswith("Icosphere"):
        bpy.data.objects.remove(o, do_unlink=True)
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
for o in meshes:
    o.hide_set(False); o.hide_viewport = False
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
mesh = bpy.context.view_layer.objects.active
mesh.modifiers.clear()
mesh.vertex_groups.clear()
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# ---- yon: ileri -> -Y ----
rot = {"-y": 0.0, "+y": math.pi, "+x": -math.pi / 2, "-x": math.pi / 2}[a.src_forward]
if rot:
    mesh.data.transform(Matrix.Rotation(rot, 4, "Z"))

# ---- olcek ve taban ----
def bbox(o):
    xs = [v.co for v in o.data.vertices]
    lo = Vector((min(v.x for v in xs), min(v.y for v in xs), min(v.z for v in xs)))
    hi = Vector((max(v.x for v in xs), max(v.y for v in xs), max(v.z for v in xs)))
    return lo, hi
lo, hi = bbox(mesh)
s = a.height / max(1e-6, hi.z - lo.z)
c = (lo + hi) / 2
mesh.data.transform(Matrix.Translation(Vector((-c.x * s, -c.y * s, -lo.z * s))) @ Matrix.Scale(s, 4))
mesh.data.update()
lo, hi = bbox(mesh)

# ---- sadelestirme ----
tris_before = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
report["tris_before"] = tris_before
if tris_before > a.tris:
    mod = mesh.modifiers.new("dec", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = a.tris / tris_before
    mod.use_collapse_triangulate = True
    mod.delimit = {"UV"}
    bpy.ops.object.modifier_apply(modifier=mod.name)
report["tris_after"] = sum(len(p.vertices) - 2 for p in mesh.data.polygons)

# ---- kemikler: Godot (x, y, z) -> Blender (x, -z, y) ----
bones = []
for b in body["bones"]:
    bones.append((b["name"], b["parent"], Vector((b["pos"][0], -b["pos"][2], b["pos"][1]))))
    if b["name"].endswith("_l"):
        par = b["parent"][:-2] + "_r" if b["parent"].endswith("_l") else b["parent"]
        bones.append((b["name"][:-2] + "_r", par, Vector((-b["pos"][0], -b["pos"][2], b["pos"][1]))))
blo = Vector((min(p.x for _, _, p in bones), min(p.y for _, _, p in bones), min(p.z for _, _, p in bones)))
bhi = Vector((max(p.x for _, _, p in bones), max(p.y for _, _, p in bones), max(p.z for _, _, p in bones)))
mc, bc = (lo + hi) / 2, (blo + bhi) / 2
def axis_scale(i):
    bs = bhi[i] - blo[i]
    return 0.9 * (hi[i] - lo[i]) / bs if bs > 1e-4 else 1.0
k = Vector((axis_scale(0), axis_scale(1), axis_scale(2)))
def fit(p):
    q = Vector(((p.x - bc.x) * k.x + mc.x, (p.y - bc.y) * k.y + mc.y, (p.z - bc.z) * k.z + mc.z))
    q.z = max(q.z, lo.z)
    return q
pos = {n: fit(p) for n, _, p in bones}
parent = {n: par for n, par, _ in bones}
children = {}
for n, par, _ in bones:
    children.setdefault(par, []).append(n)

arm_data = bpy.data.armatures.new("Armature")
arm = bpy.data.objects.new("Armature", arm_data)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
size = max(hi - lo)
eb = {}
for n, par, _ in bones:
    e = arm_data.edit_bones.new(n)
    h = pos[n]
    kids = children.get(n, [])
    if kids:
        t = sum((pos[x] for x in kids), Vector()) / len(kids)
    elif par and par in pos:
        d = h - pos[par]
        t = h + (d.normalized() if d.length > 1e-5 else Vector((0, 0, 1))) * size * 0.08
    else:
        t = h + Vector((0, 0, size * 0.1))
    if (t - h).length < size * 0.02:
        t = h + Vector((0, 0, size * 0.05))
    e.head, e.tail = h, t
    eb[n] = e
for n, par, _ in bones:
    if par and par in eb:
        eb[n].parent = eb[par]
bpy.ops.object.mode_set(mode="OBJECT")

# ---- agirlik ----
bpy.ops.object.select_all(action="DESELECT")
mesh.select_set(True)
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
try:
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
except Exception as ex:  # isi yontemi kapali agda patlayabilir
    report["heat_error"] = str(ex)
    bpy.ops.object.parent_set(type="ARMATURE_NAME")
# agirliksiz koseler: en yakin kemik parcasi
segs = [(b.name, arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) for b in arm.data.bones]
def seg_dist(p, a0, a1):
    d = a1 - a0
    t = max(0.0, min(1.0, (p - a0).dot(d) / max(1e-9, d.dot(d))))
    return (p - (a0 + d * t)).length
# Isi yontemi Tripo aginda cogu kez sessizce bos doner: o zaman (ya da agirliksiz kosede) en yakin iki kemik parcasina
# ters kare uzaklikla yumusak agirlik.
groups = {n: (mesh.vertex_groups.get(n) or mesh.vertex_groups.new(name=n)) for n, _, _ in segs}
empty = [v for v in mesh.data.vertices if sum(g.weight for g in v.groups) < 0.01]
redo_all = len(empty) > 0.3 * len(mesh.data.vertices)
targets = list(mesh.data.vertices) if redo_all else empty
for v in targets:
    for g in list(v.groups):
        mesh.vertex_groups[g.group].remove([v.index])
    p = mesh.matrix_world @ v.co
    ds = sorted(((seg_dist(p, a0, a1), n) for n, a0, a1 in segs))[:2]
    w = [1.0 / max(1e-4, d) ** 2 for d, _ in ds]
    if len(ds) > 1 and ds[1][0] > 2.5 * ds[0][0]:
        w = [1.0, 0.0]
    tot = sum(w)
    for (d, n), wi in zip(ds, w):
        if wi > 0:
            groups[n].add([v.index], wi / tot, "REPLACE")
report["heat_failed"] = redo_all
report["unweighted_fixed"] = len(targets)
bpy.context.view_layer.objects.active = mesh
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)

# ---- dokular ----
for img in bpy.data.images:
    if img.size[0] == 0:
        continue
    w, h = img.size
    if max(w, h) > a.tex:
        kk = a.tex / max(w, h)
        img.scale(max(1, int(w * kk)), max(1, int(h * kk)))

if a.dump:
    os.makedirs(os.path.dirname(os.path.abspath(a.dump)), exist_ok=True)
    json.dump({"bones": [{"name": b.name, "parent": b.parent.name if b.parent else "",
                          "head": [round(x, 4) for x in b.head_local], "tail": [round(x, 4) for x in b.tail_local]} for b in arm.data.bones],
               "bbox_min": list(lo), "bbox_max": list(hi)}, open(a.dump, "w"), indent=1)

os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=os.path.abspath(a.out), export_format="GLB", export_image_format="JPEG", export_jpeg_quality=88,
                          export_animations=False, export_skins=True, export_yup=True, use_selection=False)
glb_icc.repack(os.path.abspath(a.out))
report["bones"] = len(arm.data.bones)
report["size_kb"] = os.path.getsize(a.out) // 1024
json.dump(report, open(a.out + ".report.json", "w"), indent=1)
print("RIG_FROM_BODY", json.dumps(report))
