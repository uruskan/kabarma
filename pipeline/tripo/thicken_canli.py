"""canli: olcut 3 (kalinlik) sinirinda kalan statik canli parcalarini (ciyan_bas, ciyan_bogum, tosunu_buzul)
ham Tripo GLB'sinden baslayarak kaynakli (watertight) bicimde yalniz ince cubuk/diken koselerinden yumusakca
sisirir ve clean_asset.py ile yeniden dogrular. Butunluk bozulursa ham temiz ciktiyi korur. Kredisiz.

  python pipeline/tripo/thicken_canli.py ciyan_bas ciyan_bogum tosunu_buzul
"""
import argparse
import json
import os
import shutil
import subprocess
import sys
import tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"
TRIPO_ROOT = r"F:\KabarmaUretim\tripo\canli"

BLENDER_CODE = r'''
import bpy, bmesh, sys, os, math, random
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
inp, outp = argv[0], argv[1]
max_iter = int(argv[2]) if len(argv) > 2 else 6

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath(inp))
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
obj = max(meshes, key=lambda o: len(o.data.polygons))
bpy.context.view_layer.objects.active = obj
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

def extent_of(bm):
    xs = [v.co.x for v in bm.verts]
    ys = [v.co.y for v in bm.verts]
    zs = [v.co.z for v in bm.verts]
    return max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))

def measure_sticks(bm):
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    bm.normal_update()
    longest = extent_of(bm)
    thin_lim = 0.06 * longest
    eps = longest * 1e-4
    tree = BVHTree.FromBMesh(bm)
    areas = [f.calc_area() for f in bm.faces]
    total_area = sum(areas) or 1.0
    random.seed(7)
    per_face = max(1, 2000 // max(1, len(bm.faces)))
    face_t = {}
    for f in bm.faces:
        n = f.normal
        if n.length < 0.5:
            continue
        vs = [v.co for v in f.verts]
        ts = []
        for k in range(per_face):
            if k == 0:
                p = f.calc_center_median()
            else:
                a, b = random.random(), random.random()
                if a + b > 1:
                    a, b = 1 - a, 1 - b
                p = vs[0] + (vs[1] - vs[0]) * a + (vs[2] - vs[0]) * b
            hit = tree.ray_cast(p - n * eps, -n, longest * 2)
            if hit[0] is not None:
                ts.append(hit[3] + eps)
        if ts:
            face_t[f.index] = sorted(ts)[len(ts) // 2]
    thin_faces = {i for i, t in face_t.items() if t < thin_lim}
    near_thin = {i for i, t in face_t.items() if t < 2 * thin_lim}
    centers = {f.index: f.calc_center_median() for f in bm.faces}
    stick = set()
    R = 2 * thin_lim
    for i in thin_faces:
        c0 = centers[i]
        seen = {i}; stack = [i]; pts = []
        while stack:
            j = stack.pop(); pts.append(centers[j])
            for e in bm.faces[j].edges:
                for g in e.link_faces:
                    if g.index in near_thin and g.index not in seen and (centers[g.index] - c0).length <= R:
                        seen.add(g.index); stack.append(g.index)
        if len(pts) < 4:
            continue
        P = np.array([[p.x, p.y, p.z] for p in pts]); P -= P.mean(axis=0)
        _, V = np.linalg.eigh(P.T @ P)
        proj = P @ V
        ext3 = sorted((proj.max(axis=0) - proj.min(axis=0)).tolist(), reverse=True)
        if ext3[1] < thin_lim:
            stick.add(i)
    share = sum(areas[i] for i in stick) / total_area
    return stick, face_t, thin_lim, longest, share

me = obj.data
bm = bmesh.new()
bm.from_mesh(me)
ext = extent_of(bm)
before_v = len(bm.verts)
# CRITICAL: Weld glTF UV-seam duplicate verts BEFORE computing normals/displacement so seams stay watertight!
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=ext * 1e-5)
bm.normal_update()
bnd = sum(1 for e in bm.edges if len(e.link_faces) == 1)
nonman = sum(1 for e in bm.edges if not e.is_manifold)
print(f"THICKEN welded={before_v - len(bm.verts)} verts={len(bm.verts)} bnd={bnd} nonman={nonman}")

best_share = 1.0
best_cos = None

for it in range(max_iter):
    stick, face_t, thin_lim, longest, share = measure_sticks(bm)
    print(f"THICKEN iter={it} stick_faces={len(stick)} share={share:.4f} lim={thin_lim:.4f}")
    if share < best_share:
        best_share = share
        best_cos = [v.co.copy() for v in bm.verts]
    if share <= 0.015:
        break
    disp = {v.index: 0.0 for v in bm.verts}
    for fi in stick:
        f = bm.faces[fi]
        t = face_t.get(fi, 0.0)
        need = min(0.014 * longest, max(0.0025 * longest, 0.42 * (1.18 * thin_lim - t)))
        for v in f.verts:
            if need > disp[v.index]:
                disp[v.index] = need
    # Smooth displacement field over 3 passes so surrounding surface transitions cleanly
    for _ in range(3):
        nd = {}
        for v in bm.verts:
            nbrs = [e.other_vert(v).index for e in v.link_edges]
            if nbrs:
                avg = sum(disp[j] for j in nbrs) / len(nbrs)
                nd[v.index] = max(disp[v.index] * 0.65 + avg * 0.35, avg * 0.7) if disp[v.index] > 0 else avg * 0.55
            else:
                nd[v.index] = disp[v.index]
        disp = nd
    moved = []
    for v in bm.verts:
        d = disp[v.index]
        if d > 1e-5:
            v.co += v.normal * d
            moved.append(v)
    bm.normal_update()
    new_co = {}
    for v in moved:
        nbrs = [e.other_vert(v).co for e in v.link_edges]
        if nbrs:
            avg = sum(nbrs, Vector()) / len(nbrs)
            new_co[v.index] = v.co.lerp(avg, 0.12)
    for v in moved:
        if v.index in new_co:
            v.co = new_co[v.index]

stick, _, thin_lim, _, share = measure_sticks(bm)
if best_cos is not None and best_share < share:
    for v, co in zip(bm.verts, best_cos):
        v.co = co
    bm.normal_update()
    stick, _, thin_lim, _, share = measure_sticks(bm)
bnd = sum(1 for e in bm.edges if len(e.link_faces) == 1)
nonman = sum(1 for e in bm.edges if not e.is_manifold)
print(f"THICKEN final stick_faces={len(stick)} share={share:.4f} (best={best_share:.4f}) bnd={bnd} nonman={nonman}")
bm.to_mesh(me)
bm.free()
me.update()

bpy.ops.export_scene.gltf(filepath=os.path.abspath(outp), export_format="GLB", export_yup=True,
                          export_texcoords=True, export_normals=True)
'''


def run_clean(inp, outp, asset, tris, klass, tex_size=1024):
    r = subprocess.run([
        BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "-P", "pipeline/clean_asset.py", "--",
        "--in", inp, "--out", outp, "--name", asset, "--height", "1.0", "--tris", str(tris),
        "--class", klass, "--keep_texture", "--lods=", "--tex_size", str(tex_size), "--repair_passes", "12",
    ], cwd=ROOT)
    if r.returncode != 0:
        raise SystemExit(f"clean fail: {asset}")
    rep_path = os.path.splitext(outp)[0] + ".report.json"
    return json.load(open(rep_path, encoding="utf-8")), rep_path


def process(asset, tris, klass, tex_size=1024):
    import glob
    d_raw = os.path.join(TRIPO_ROOT, asset)
    cands = sorted(glob.glob(os.path.join(d_raw, "*export*.glb")), key=os.path.getmtime)
    raw = cands[-1] if cands else os.path.join(d_raw, f"canli__{asset}__export.glb")
    if not os.path.exists(raw):
        raise SystemExit(f"ham GLB yok: {raw}")
    model_dir = os.path.join(ROOT, "game", "assets", "models", asset)
    os.makedirs(model_dir, exist_ok=True)
    dst_glb = os.path.join(model_dir, f"{asset}.glb")
    dst_rep = os.path.join(model_dir, f"{asset}.report.json")
    tmp = tempfile.mkdtemp(prefix=f"thicken_{asset}_")
    try:
        base_glb = os.path.join(tmp, f"{asset}_base.glb")
        base_rep, base_rep_path = run_clean(raw, base_glb, asset, tris, klass, tex_size)
        b_thin = base_rep["checks"]["3_thickness"]["thin_share"]
        b_int = base_rep["checks"]["4_integrity"]["pass"]
        print(f"=== {asset} BASELINE: thin={b_thin} integrity={b_int} pass_scripted={base_rep['pass_scripted']} ===")

        if base_rep["pass_scripted"]:
            chosen_glb, chosen_rep = base_glb, base_rep_path
            print(f"==> {asset}: BASELINE ALREADY PASSES ALL 5 CHECKS (thin={b_thin})")
        else:
            script = os.path.join(tmp, "thicken.py")
            thick_glb = os.path.join(tmp, f"{asset}_thick.glb")
            final_glb = os.path.join(tmp, f"{asset}_final.glb")
            open(script, "w", encoding="utf-8").write(BLENDER_CODE)
            r = subprocess.run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1", "-P", script, "--", base_glb, thick_glb, "8"], cwd=ROOT)
            if r.returncode != 0:
                raise SystemExit(f"thicken fail: {asset}")
            fin_rep, fin_rep_path = run_clean(thick_glb, final_glb, asset, tris, klass, tex_size)
            c = fin_rep["checks"]
            ok_core = c["1_texture"]["pass"] and c["2_polygon"]["pass"] and c["4_integrity"]["pass"] and c["5_scale_axis"]["pass"]
            f_thin = c["3_thickness"]["thin_share"]
            print(f"=== {asset} THICKENED: thin={f_thin} (was {b_thin}) ok_core={ok_core} pass_scripted={fin_rep['pass_scripted']} ===")

            if ok_core and (f_thin < b_thin or not b_int):
                chosen_glb, chosen_rep = final_glb, fin_rep_path
                print(f"==> {asset}: ACCEPTED thickened mesh (thin {b_thin} -> {f_thin})")
            else:
                chosen_glb, chosen_rep = base_glb, base_rep_path
                print(f"==> {asset}: KEPT clean baseline (ok_core={ok_core}, thin {b_thin} -> {f_thin})")

        shutil.copy2(chosen_glb, dst_glb)
        rep = json.load(open(chosen_rep, encoding="utf-8"))
        rep["input"] = raw
        json.dump(rep, open(dst_rep, "w", encoding="utf-8"), indent=2, ensure_ascii=False)
        sys.path.insert(0, os.path.join(ROOT, "pipeline"))
        from glb_external import externalize
        externalize(dst_glb)
        print(f"==> {asset} final GLB size: {os.path.getsize(dst_glb) // 1024} KB")
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


SPECS = {
    "ciyan_bas": (8000, "orta_yaratik", 1024),
    "ciyan_bogum": (4000, "kucuk_yaratik", 1024),
    "tosunu_buzul": (6000, "orta_yaratik", 1024),
    "aga_kese": (2000, "kucuk_yaratik", 512),
    "cekirge": (600, "kucuk_yaratik", 512),
    "suluk_surusu": (600, "kucuk_yaratik", 512),
    "vizviz_kovan": (4000, "kucuk_yaratik", 1024),
    "kuvars_akrebi": (12000, "buyuk_yaratik", 1024),
}

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("assets", nargs="+")
    a = ap.parse_args()
    for x in a.assets:
        tris, klass, tex_size = SPECS[x]
        process(x, tris, klass, tex_size)
