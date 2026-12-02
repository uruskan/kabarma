"""
Kabarma Cam (sera) yapi kiti (GDD §7, ICERIK §10.1, PROGRESS.md).

4 sera sekli (game/data/build.json sets.cam):
  cam_duvar   Cam Duvar   (duvar yuvalari/carpismasi): celik eteklik + 3x2 bolmeli sera cercevesi + saydam cam
  cam_kapi    Cam Kapi    (kapi_kasasi): yan ve ust cam panelli sera kapi kasasi (1.5x2.3 m aciklik ayni)
  cam_zemin   Cam Zemin   (kare_zemin): celik izgarali yuruyus cami / ara kat
  cam_cati    Cam Cati    (egimli_cati): 45° sera catisi, celik mertek ve asiklar + isiklik cami

Geometri ahsap/celik kitlerinin sinir, yuva ve carpisma kutularini milimetrik korur (sockets.json denetimi).
Malzeme: cerceve (kabarma_cam_frame -> cam_frame.tres, celik_sac atlasini paylasir, sifir ek doku) +
         cam (kabarma_cam_glass -> cam_glass.tres, cift yuzlu saydam sera cami).

Calistir:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup --python-exit-code 1 \
      -P pipeline/build_kit_cam.py
"""
import bpy
import json
import math
import os
import random
import sys
import zlib

from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import build_kit as bk  # noqa: E402

ROOT = bk.ROOT
BUILD_DIR = os.path.join(ROOT, "game", "assets", "models", "build")
OUT_DIR = os.path.join(BUILD_DIR, "cam")
WOOD_JSON = os.path.join(BUILD_DIR, "wood", "sockets.json")
RES_DIR = "res://assets/models/build/cam"
STEEL_RES = "res://assets/models/build/celik_sac"

G, S, TOP = bk.G, bk.S, bk.TOP
X, Y, Z = bk.X, bk.Y, bk.Z
RAFTER_V, UNDER_B, TAIL = bk.RAFTER_V, bk.UNDER_B, bk.TAIL

FRAME_TINT = (0.86, 0.90, 0.89)
TRIM_TINT = (0.76, 0.80, 0.79)
GLASS_TINT = (1.0, 1.0, 1.0)


def glass_box(k, mn, mx, axis=None):
    return k.box(mn, mx, cls="glass", axis=axis, bevel=0.0, tint=GLASS_TINT)


def frame_box(k, mn, mx, axis=None, bevel=0.015, tint=FRAME_TINT):
    return k.box(mn, mx, cls="beam", axis=axis, bevel=bevel, tint=tint)


def bolts_both(k, x, y, z=0.14):
    k.bolt((x, y, z), (0, 0, 1), r=0.038, h=0.025, rust=False)
    k.bolt((x, y, -z), (0, 0, -1), r=0.038, h=0.025, rust=False)


# ---------------------------------------------------------------------------
# 4 Sera Parcasi
# ---------------------------------------------------------------------------
def p_cam_duvar():
    k = bk.Kit("cam_duvar")
    h = G / 2
    sill_h = 0.30
    top_b = TOP - 0.16
    post_w = 0.16
    # Alt celik eteklik (topraga/temele oturan saglam kasa) + ust kiris + kose dikmeleri
    frame_box(k, (-h, -0.02, -0.15), (h, sill_h, 0.15), axis=0, bevel=0.02, tint=TRIM_TINT)
    frame_box(k, (-h, top_b, -0.15), (h, TOP, 0.15), axis=0, bevel=0.02, tint=TRIM_TINT)
    for s in (-1, 1):
        x0, x1 = min(s * h, s * (h - post_w)), max(s * h, s * (h - post_w))
        frame_box(k, (x0, sill_h, -0.14), (x1, top_b, 0.14), axis=1, bevel=0.018)
        bolts_both(k, s * (h - post_w / 2), sill_h + 0.08, 0.14)
        bolts_both(k, s * (h - post_w / 2), top_b - 0.08, 0.14)
    # 2 dusey kayit (3 cam bolmesi) + 1 yatay kusak (ust havalandirma sirasi)
    for mx in (-0.46, 0.46):
        frame_box(k, (mx - 0.045, sill_h, -0.065), (mx + 0.045, top_b, 0.065), axis=1, bevel=0.01)
        bolts_both(k, mx, 1.80, 0.065)
    frame_box(k, (-h + post_w, 1.76, -0.065), (h - post_w, 1.85, 0.065), axis=0, bevel=0.01)
    # Alt kose bayraklari (sera kosebenti: alt eteklikten yan dikmeye 45°)
    for s in (-1, 1):
        k.beam_between((s * (h - post_w - 0.32), sill_h - 0.02, 0), (s * (h - post_w + 0.02), sill_h + 0.32, 0),
                       0.07, 0.09, up=Z, cls="beam", bevel=0.01, tint=TRIM_TINT)
    # Saydam sera cami
    glass_box(k, (-h + post_w - 0.01, sill_h - 0.01, -0.018), (h - post_w + 0.01, top_b + 0.01, 0.018), axis=0)
    k.wall_sockets(S)
    k.col_box((-h, 0, -0.16), (h, S, 0.16))
    return k, dict(kind="wall", name="Cam Duvar", origin="bottom_center")


def p_cam_kapi():
    k = bk.Kit("cam_kapi")
    h = G / 2
    ow, oh = 0.75, 2.30
    jw = 0.15
    sill_h = 0.30
    top_b = TOP - 0.16
    post_w = 0.16
    # Alt yan eteklikler + esik
    for s in (-1, 1):
        x0, x1 = min(s * h, s * (ow + jw)), max(s * h, s * (ow + jw))
        frame_box(k, (x0, -0.02, -0.15), (x1, sill_h, 0.15), axis=0, bevel=0.02, tint=TRIM_TINT)
        px0, px1 = min(s * h, s * (h - post_w)), max(s * h, s * (h - post_w))
        frame_box(k, (px0, sill_h, -0.14), (px1, top_b, 0.14), axis=1, bevel=0.018)
        jx0, jx1 = min(s * ow, s * (ow + jw)), max(s * ow, s * (ow + jw))
        frame_box(k, (jx0, -0.02, -0.15), (jx1, oh, 0.15), axis=1, bevel=0.018)
        bolts_both(k, s * (ow + jw / 2), oh - 0.10, 0.15)
        bolts_both(k, s * (ow + jw / 2), 0.24, 0.15)
        # Yan pencere kusagi ve cami (kapi dikmesinin disinda, ust lentoya kadar ve ustte kesintisiz)
        sx0, sx1 = min(s * (h - post_w), s * (ow + jw)), max(s * (h - post_w), s * (ow + jw))
        frame_box(k, (sx0, 1.76, -0.065), (sx1, 1.85, 0.065), axis=0, bevel=0.01)
        glass_box(k, (sx0 + 0.005, sill_h - 0.01, -0.018), (sx1 - 0.005, top_b + 0.01, 0.018), axis=1)
    # Ust kiris, kapi lentosu, esik, tepe vasistas kayidi ve cami
    frame_box(k, (-h, top_b, -0.15), (h, TOP, 0.15), axis=0, bevel=0.02, tint=TRIM_TINT)
    frame_box(k, (-ow - jw - 0.06, oh, -0.15), (ow + jw + 0.06, oh + 0.16, 0.15), axis=0, bevel=0.018)
    frame_box(k, (-ow, -0.02, -0.16), (ow, 0.04, 0.16), axis=0, bevel=0.015, tint=TRIM_TINT)
    frame_box(k, (-0.045, oh + 0.16, -0.065), (0.045, top_b, 0.065), axis=1, bevel=0.01)
    glass_box(k, (-ow - jw + 0.005, oh + 0.15, -0.018), (ow + jw - 0.005, top_b + 0.01, 0.018), axis=0)
    k.wall_sockets(S)
    k.col_box((-h, 0, -0.16), (-ow, S, 0.16))
    k.col_box((ow, 0, -0.16), (h, S, 0.16))
    k.col_box((-ow, oh, -0.16), (ow, S, 0.16))
    return k, dict(kind="wall", name="Cam Kapı", origin="bottom_center", opening=dict(width=2 * ow, height=oh))


def p_cam_zemin():
    k = bk.Kit("cam_zemin")
    h = G / 2
    fw = 0.20
    # Cevre celik kirisleri (y: -0.36..0.00 -> ahsap kare_zemin'in ust yuzuyle birebir ayni)
    frame_box(k, (-h, -0.36, h - fw), (h, 0.0, h), axis=0, bevel=0.02, tint=TRIM_TINT)
    frame_box(k, (-h, -0.36, -h), (h, 0.0, -h + fw), axis=0, bevel=0.02, tint=TRIM_TINT)
    frame_box(k, (-h, -0.36, -h + fw), (-h + fw, 0.0, h - fw), axis=2, bevel=0.02, tint=TRIM_TINT)
    frame_box(k, (h - fw, -0.36, -h + fw), (h, 0.0, h - fw), axis=2, bevel=0.02, tint=TRIM_TINT)
    # Ana orta capraz celik kirisler + ara kayitlar (2x2 + 4x4 yuruyus izgarasi)
    frame_box(k, (-0.075, -0.32, -h + fw), (0.075, -0.01, h - fw), axis=2, bevel=0.012)
    frame_box(k, (-h + fw, -0.32, -0.075), (h - fw, -0.01, 0.075), axis=0, bevel=0.012)
    for o in (-0.70, 0.70):
        frame_box(k, (o - 0.04, -0.20, -h + fw), (o + 0.04, -0.015, h - fw), axis=2, bevel=0.008)
        frame_box(k, (-h + fw, -0.20, o - 0.04), (h - fw, -0.015, o + 0.04), axis=0, bevel=0.008)
    for x in (-1.0, 0.0, 1.0):
        k.bolt((x, -0.20, h), (0, 0, 1), r=0.04, h=0.025, rust=False)
        k.bolt((x, -0.20, -h), (0, 0, -1), r=0.04, h=0.025, rust=False)
    # Kalin yuruyus cami
    glass_box(k, (-h + fw - 0.01, -0.065, -h + fw - 0.01), (h - fw + 0.01, -0.005, h - fw + 0.01), axis=0)
    k.square_sockets()
    k.col_box((-h, -0.38, -h), (h, 0, h))
    return k, dict(kind="floor", name="Cam Zemin", origin="top_center")


def p_cam_cati():
    k = bk.Kit("cam_cati")
    h = G / 2
    D = Vector((0, 1, -1)).normalized()
    N = Vector((0, 1, 1)).normalized()
    z_tail, z_ridge = TAIL, -G
    L = (z_tail - z_ridge) * math.sqrt(2)
    # Alt mertek profili ahsap egimli_cati ile ayni: y_lo(z) = UNDER_B - z, kalinlik RAFTER_V
    lo = lambda z: UNDER_B - z
    # Dis yan celik mertekler (kalin) + 2 ara cam kayidi
    for rx, hw, rh in ((-h + 0.08, 0.08, RAFTER_V), (h - 0.08, 0.08, RAFTER_V),
                       (-0.46, 0.048, RAFTER_V * 0.78), (0.46, 0.048, RAFTER_V * 0.78)):
        top_off = RAFTER_V - rh
        prof = [
            (z_tail, lo(z_tail) + top_off),
            (z_ridge, lo(z_ridge) + top_off),
            (z_ridge, lo(z_ridge) + RAFTER_V + 0.06),
            (z_tail, lo(z_tail) + RAFTER_V + 0.06),
        ]
        k.prism_x(prof, rx - hw, rx + hw, cls="beam", grain=D, bevel=0.015, tint=FRAME_TINT)
    # Sacak alin rayi (uc noktada mertekleri kapatir), mahya rayi ve 2 ara yatay asik
    surf0 = Vector((0, lo(z_tail) + RAFTER_V, z_tail))
    k.box((-h, lo(z_tail) - 0.02, z_tail - 0.06), (h, lo(z_tail) + RAFTER_V + 0.06, z_tail + 0.04),
          cls="beam", axis=0, bevel=0.015, tint=TRIM_TINT)
    for x in (-0.9, 0.9):
        k.bolt((x, lo(z_tail) + 0.14, z_tail + 0.04), (0, 0, 1), r=0.038, h=0.022, rust=False)
    for s_frac, w_bar, h_bar, tint in ((0.34, 0.10, 0.12, FRAME_TINT),
                                       (0.67, 0.10, 0.12, FRAME_TINT), (0.985, 0.16, 0.22, TRIM_TINT)):
        c = surf0 + D * (s_frac * L) - N * (h_bar * 0.22)
        k.obox(c, X, N, G - 0.01, w_bar, h_bar, cls="beam", bevel=0.012, tint=tint)
    # 45° sera isiklik cami (merteklerin ust yuzune gomulu)
    glass_c = surf0 + D * (L * 0.5) + N * 0.015
    k.obox(glass_c, X, N, G - 0.14, L - 0.06, 0.036, cls="glass", bevel=0.0, tint=GLASS_TINT)
    k.socket("roof_eave", (0, 0, 0), (0, 0, 1), "eave")
    k.socket("roof_top", (0, S, -G), (0, 0, -1), "ridge")
    k.socket("roof_side", (-h, 0, 0), (-1, 0, 0), "side_l")
    k.socket("roof_side", (h, 0, 0), (1, 0, 0), "side_r")
    mid = surf0 + D * (L / 2) - N * 0.10
    k.col_obox(mid, D, N, L, G, 0.42)
    return k, dict(kind="roof", name="Cam Çatı", origin="eave_center")


PIECES = [
    ("cam_duvar", "duvar", p_cam_duvar),
    ("cam_kapi", "kapi_kasasi", p_cam_kapi),
    ("cam_zemin", "kare_zemin", p_cam_zemin),
    ("cam_cati", "egimli_cati", p_cam_cati),
]


# ---------------------------------------------------------------------------
# Blender ag kurumu (2 malzeme: kabarma_cam_frame + kabarma_cam_glass)
# ---------------------------------------------------------------------------
def make_materials():
    m_frame = bpy.data.materials.new("kabarma_cam_frame")
    m_frame.use_nodes = True
    bsdf = m_frame.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.28, 0.34, 0.33, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.72
    bsdf.inputs["Roughness"].default_value = 0.48

    m_glass = bpy.data.materials.new("kabarma_cam_glass")
    m_glass.use_nodes = True
    gbsdf = m_glass.node_tree.nodes["Principled BSDF"]
    gbsdf.inputs["Base Color"].default_value = (0.84, 0.94, 0.96, 1.0)
    gbsdf.inputs["Alpha"].default_value = 0.28
    gbsdf.inputs["Roughness"].default_value = 0.08
    gbsdf.inputs["Metallic"].default_value = 0.08
    m_glass.blend_method = "BLEND"
    return m_frame, m_glass


def build_cam_piece(pid, fn, m_frame, m_glass):
    k, meta = fn()
    allp = [p for part in k.parts for pts, _ in part.polys for p in pts]
    mn = Vector((min(p.x for p in allp), min(p.y for p in allp), min(p.z for p in allp)))
    mx = Vector((max(p.x for p in allp), max(p.y for p in allp), max(p.z for p in allp)))
    ao = bk.piece_ao(meta, (mn, mx))
    rng = random.Random(zlib.crc32(pid.encode()) ^ 0xCA11)

    frame_parts = [p for p in k.parts if p.cls != "glass"]
    glass_parts = [p for p in k.parts if p.cls == "glass"]
    for p in glass_parts:
        p.cls = "metal"  # build_mesh UV duzeni icin temiz karo

    m_fr = bk.build_mesh(f"{pid}_frame", frame_parts, ao, rng)
    o_fr = bpy.data.objects.new(f"{pid}_frame", m_fr)
    o_fr.data.materials.append(m_frame)
    bpy.context.scene.collection.objects.link(o_fr)

    m_gl = bk.build_mesh(f"{pid}_glass", glass_parts, ao, rng)
    o_gl = bpy.data.objects.new(f"{pid}_glass", m_gl)
    o_gl.data.materials.append(m_glass)
    bpy.context.scene.collection.objects.link(o_gl)

    objs = [o_fr, o_gl]
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)
    meta = dict(meta)
    meta.update(
        id=pid,
        glb=f"{pid}.glb",
        tris=tris,
        bounds={"min": [round(v, 4) for v in mn], "max": [round(v, 4) for v in mx]},
        center=[round(v, 4) for v in (mn + mx) / 2],
        sockets=k.sockets,
        colliders=k.colliders,
        size=[round(mx.x - mn.x, 3), round(mx.y - mn.y, 3), round(mx.z - mn.z, 3)],
    )
    if meta["kind"] == "floor":
        meta["footprint"] = [G, G]
    return objs, meta


# ---------------------------------------------------------------------------
# Godot paylasimli malzeme (.tres) ve .glb.import ayarlari
# ---------------------------------------------------------------------------
CAM_FRAME_TRES = """[gd_resource type="StandardMaterial3D" load_steps=4 format=3]

[ext_resource type="Texture2D" path="{steel}/celik_sac_atlas_albedo.png" id="1_alb"]
[ext_resource type="Texture2D" path="{steel}/celik_sac_atlas_rm.png" id="2_rm"]
[ext_resource type="Texture2D" path="{steel}/celik_sac_atlas_normal.png" id="3_nrm"]

[resource]
resource_name = "kabarma_cam_frame"
vertex_color_use_as_albedo = true
albedo_color = Color(0.54, 0.63, 0.62, 1)
albedo_texture = ExtResource("1_alb")
metallic = 0.85
metallic_texture = ExtResource("2_rm")
metallic_texture_channel = 2
roughness_texture = ExtResource("2_rm")
roughness_texture_channel = 1
normal_enabled = true
normal_scale = 0.65
normal_texture = ExtResource("3_nrm")
texture_filter = 5
"""

CAM_GLASS_TRES = """[gd_resource type="StandardMaterial3D" format=3]

[resource]
resource_name = "kabarma_cam_glass"
transparency = 1
cull_mode = 2
albedo_color = Color(0.84, 0.94, 0.96, 0.28)
metallic = 0.08
roughness = 0.08
rim_enabled = true
rim = 0.35
rim_tint = 0.45
"""


def write_godot_imports(pids):
    with open(os.path.join(OUT_DIR, "cam_frame.tres"), "w", encoding="utf-8", newline="\n") as f:
        f.write(CAM_FRAME_TRES.format(steel=STEEL_RES))
    with open(os.path.join(OUT_DIR, "cam_glass.tres"), "w", encoding="utf-8", newline="\n") as f:
        f.write(CAM_GLASS_TRES)
    for pid in pids:
        p = os.path.join(OUT_DIR, pid + ".glb.import")
        with open(p, "w", encoding="utf-8", newline="\n") as f:
            f.write(
                '[remap]\n\nimporter="scene"\nimporter_version=1\ntype="PackedScene"\n\n[params]\n\n'
                'meshes/ensure_tangents=true\nmeshes/generate_lods=true\nmeshes/create_shadow_meshes=true\n'
                'gltf/embedded_image_handling=0\n'
                '_subresources={\n"materials": {\n'
                '"kabarma_cam_frame": {\n"use_external/enabled": true,\n'
                f'"use_external/path": "{RES_DIR}/cam_frame.tres",\n"use_external/fallback_path": "{RES_DIR}/cam_frame.tres"\n'
                '},\n'
                '"kabarma_cam_glass": {\n"use_external/enabled": true,\n'
                f'"use_external/path": "{RES_DIR}/cam_glass.tres",\n"use_external/fallback_path": "{RES_DIR}/cam_glass.tres"\n'
                '}\n}\n}\n'
            )


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    m_frame, m_glass = make_materials()
    with open(WOOD_JSON, encoding="utf-8") as f:
        wood = json.load(f)

    pieces = {}
    diffs = []
    for pid, base_id, fn in PIECES:
        objs, meta = build_cam_piece(pid, fn, m_frame, m_glass)
        ref = wood["pieces"][base_id]
        for key in ("kind", "origin", "sockets", "colliders"):
            if json.loads(json.dumps(meta.get(key))) != json.loads(json.dumps(ref.get(key))):
                diffs.append(f"{pid}.{key} != {base_id}.{key}")
        bk.export_glb(objs, os.path.join(OUT_DIR, f"{pid}.glb"))
        pieces[pid] = meta
        print(f"KIT cam {pid:14s} tris={meta['tris']:4d} size={meta['size']}")
    if diffs:
        raise SystemExit("CAM KIT SOCKET/COLLIDER UYUSMAZLIGI:\n  " + "\n  ".join(diffs))

    doc = {k: v for k, v in wood.items() if k != "pieces"}
    doc["material"] = "cam"
    doc["pieces"] = pieces
    with open(os.path.join(OUT_DIR, "sockets.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(doc, f, ensure_ascii=False, indent=1)
    write_godot_imports([pid for pid, _, _ in PIECES])
    print("KIT DONE cam", len(pieces))


if __name__ == "__main__":
    main()
