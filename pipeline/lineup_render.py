"""canli: yaratik dizisi icin tek tek stüdyo cizimi (ayni isik, ayni 3/4 on kamera).

  blender -b --factory-startup -P pipeline/lineup_render.py -- <liste.json>

liste.json: [{"glb": yol, "yaw": derece (oyundaki rig.yaw; Godot Y = Blender Z), "out": png}, ...]
Her model kendi kutusuna sigdirilir (dik kutu, ortografik kamera). Model +Z'ye (Blender -Y) bakar sayilir.
"""
import bpy, sys, json, math
from mathutils import Vector, Matrix

items = json.load(open(sys.argv[sys.argv.index("--") + 1], encoding="utf-8-sig"))
RES = 640

for it in items:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=it["glb"])
    sc = bpy.context.scene
    for o in [o for o in bpy.data.objects if o.parent is None]:
        o.matrix_world = Matrix.Rotation(math.radians(it.get("yaw", 0)), 4, "Z") @ o.matrix_world
    for o in [o for o in bpy.data.objects if o.type == "MESH" and o.name.lower().startswith("icosphere")]:
        bpy.data.objects.remove(o)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in bpy.data.objects:
        if o.type != "MESH" or o.hide_render:
            continue
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        mw = e.matrix_world
        vs = me.vertices
        pts += [mw @ vs[i].co for i in range(0, len(vs), max(1, len(vs) // 4000))]
        e.to_mesh_clear()
    if not pts:
        print("BOS", it["glb"]); continue
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    c = (lo + hi) / 2
    size = max((hi - lo).x, (hi - lo).y, (hi - lo).z)
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = sc.render.resolution_y = RES
    sc.render.film_transparent = False
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.82, 0.82, 0.84, 1); bg.inputs[1].default_value = 0.9
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = size * 1.25
    d = Vector((0.75, -1.0, 0.45)).normalized()  # 3/4 on: model -Y'ye bakar, kamera onunde ve sagindan
    cam.location = c + d * size * 4
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.clip_end = size * 20
    for rot, en in (((50, 0, 35), 3.0), ((60, 0, -140), 1.0)):
        L = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); L.data.energy = en; sc.collection.objects.link(L)
        L.rotation_euler = tuple(math.radians(a) for a in rot)
    sc.render.filepath = it["out"]
    bpy.ops.render.render(write_still=True)
    print("CIZILDI", it["out"])
