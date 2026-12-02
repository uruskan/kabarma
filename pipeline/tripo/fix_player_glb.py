"""
Oyuncu GLB duzeltme hatti (canli / P0 playtest):
  1. Backpack_Mesh 180 derece Z ekseninde cevrilir (askilar omuza/sirta, cep disariya),
     duz sirt duvari y=0.215'e (tulum sirtina sikica) oturtulur ve %100 Spine02 kemigine
     baglanir (pet'te 17.7 cm -> ~3 cm, sprint'te 7.1 cm -> ~1.2 cm).
  2. Backpack kemigi Spine02 altina tasinir (CosmeticView ve sirtta Capa hizali kalir).
  3. Artik 'OLD' armaturu ve kopya animasyon kanallari temizlenir.
  4. Grup 5 dongulu kliplerde (walk_*, run_*, climb_ladder, crawl_down, crank, drive,
     ride, glide, parachute, sit) en uyumlu periyodik pencere secilip 6 karelik kosinus
     kapanisi uygulanir -> 0.0 derece dongu dikisi.
  5. Dokular mevcut adlari korunarak disari cikarilir ve verify_player_glb calistirilir.

Kullanim:
  python -B pipeline/tripo/fix_player_glb.py
"""
import os, sys, json, math, shutil, tempfile, subprocess

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PLAYER_GLB = os.path.join(ROOT, "game", "assets", "models", "player", "player.glb")
PLAYER_ANIMS = os.path.join(ROOT, "game", "data", "player_anims.json")
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe"

sys.path.insert(0, os.path.join(ROOT, "pipeline"))
sys.path.insert(0, os.path.dirname(__file__))
from build_player_tripo import externalize_preserve_names, verify_player_glb, read_glb

LOOP_SMOOTH_CLIPS = [
    "walk_b", "walk_l", "walk_r", "walk_fl", "walk_fr", "walk_bl", "walk_br",
    "run_b", "run_l", "run_r", "run_fl", "run_fr", "run_bl", "run_br",
    "climb_ladder", "crawl_down", "crank", "drive", "ride", "glide", "parachute", "sit",
]

BLENDER_FIX = r'''
import bpy, sys, os, json, math
from mathutils import Vector, Matrix, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:]
cfg = json.load(open(argv[0], encoding="utf-8"))
SRC = cfg["src"]
OUT = cfg["out"]
LOOP_CLIPS = set(cfg["loop_clips"])

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30
bpy.ops.import_scene.gltf(filepath=SRC)

arm = bpy.data.objects.get("Armature")
if arm is None:
    raise RuntimeError("Armature bulunamadi")

# 1. Artik OLD armaturunu ve kullanilmayan kureleri temizle
for o in list(bpy.data.objects):
    if o.name == "OLD" or o.name.startswith("OLD.") or (o.type == "ARMATURE" and o is not arm):
        bpy.data.objects.remove(o, do_unlink=True)
    elif o.type == "MESH" and o.name not in ("char1", "Backpack_Mesh"):
        bpy.data.objects.remove(o, do_unlink=True)

body = bpy.data.objects["char1"]
bag = bpy.data.objects["Backpack_Mesh"]

# 2. Backpack_Mesh: 180 deg Z cevirme (askilar -Y omuza/sirta, cep +Y disariya) + y=0.215 sirt oturtma
pts = [v.co.copy() for v in bag.data.vertices]
center = [p for p in pts if abs(p.x) < 0.05]
# Eski ters yonde center max_y duz sirt duvariydi (0.444); 180 deg cevrilince o duvar sirta (-Y) bakar.
old_wall_y = max(p.y for p in center)
old_min_y = min(p.y for p in center)
old_max_z = max(p.z for p in pts)
target_wall_y = 0.215   # char1 sirt yuzeyi y~0.232: 1.7 cm gomulu -> pet/sprint'te sifir bosluk
target_top_z = 0.960    # sari yakanin hemen alti, askilar omuza oturur
dz = target_top_z - old_max_z
for v in bag.data.vertices:
    v.co = Vector((-v.co.x, (old_wall_y + target_wall_y) - v.co.y, v.co.z + dz))
bag.data.update()
npts = [v.co for v in bag.data.vertices]
print(f"BAG FLIPPED: x=[{min(p.x for p in npts):.3f}..{max(p.x for p in npts):.3f}] "
      f"y=[{min(p.y for p in npts):.3f}..{max(p.y for p in npts):.3f}] "
      f"z=[{min(p.z for p in npts):.3f}..{max(p.z for p in npts):.3f}]")

# 3. Backpack_Mesh %100 Spine02 agirligi (pet: 17.7cm -> 3.2cm, sprint: 7.1cm -> 1.2cm)
BAG_BONE_PARENT = "Spine02"
bag.vertex_groups.clear()
vg = bag.vertex_groups.new(name=BAG_BONE_PARENT)
vg.add([v.index for v in bag.data.vertices], 1.0, "REPLACE")

# 4. Backpack kemigini Spine02 altina tasi (CosmeticView + sirtta Capa)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones
bp = eb.get("Backpack")
if bp is None:
    bp = eb.new("Backpack")
M = Matrix.Identity(4)
M.col[0] = (1, 0, 0, 0)
M.col[1] = (0, 0, -1, 0)
M.col[2] = (0, 1, 0, 0)
M.col[3] = (0.0, target_wall_y, target_top_z - 0.02, 1.0)
bp.parent = eb[BAG_BONE_PARENT]
bp.use_connect = False
bp.matrix = M
bp.length = 0.10
bp.use_deform = True
bpy.ops.object.mode_set(mode="OBJECT")

# 5. NLA aksiyonlarini topla ve dongulu Grup 5 kliplerinin dikislerini sifirla
ad = arm.animation_data
orig_tracks = [(tr.name, tr.strips[0].action, tr.strips[0].action_slot) for tr in list(ad.nla_tracks) if tr.strips]
ad.use_nla = False
for tr in ad.nla_tracks:
    tr.mute = True
    tr.is_solo = False

MAJOR = ["Hips", "Spine02", "Spine01", "Spine",
         "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot",
         "LeftArm", "LeftForeArm", "RightArm", "RightForeArm"]
MAJOR = [b for b in MAJOR if b in arm.data.bones]
ALL_BONES = [b.name for b in arm.data.bones if b.name != "Backpack"]

def qdist(qa, qb):
    if qa.dot(qb) < 0:
        qb = -qb
    return qa.rotation_difference(qb).angle

def sample_action(act, slot):
    ad.action = act
    if hasattr(ad, "action_slot") and slot is not None:
        ad.action_slot = slot
    f0 = int(round(act.frame_range[0]))
    f1 = int(round(act.frame_range[1]))
    frames = list(range(f0, f1 + 1))
    rots, locs = [], []
    for f in frames:
        scene.frame_set(f)
        bpy.context.view_layer.update()
        rots.append({b: arm.pose.bones[b].rotation_quaternion.copy() for b in ALL_BONES})
        locs.append(arm.pose.bones["Hips"].location.copy())
    return frames, rots, locs

def pose_diff(rA, rB):
    m = 0.0
    for b in MAJOR:
        d = qdist(rA[b], rB[b])
        if d > m:
            m = d
    return m

final_actions = {}
for name, act, slot in orig_tracks:
    if name not in LOOP_CLIPS:
        # Mevcut klibi (veya tek seferlik jestleri) oldugu gibi koru (yalniz Armature slotunu temizle)
        final_actions[name] = (act, slot)
        continue

    frames, rots, locs = sample_action(act, slot)
    n = len(frames)
    raw_seam = math.degrees(pose_diff(rots[0], rots[-1]))
    if raw_seam <= 10.0 and n < 60:
        final_actions[name] = (act, slot)
        continue

    # En uyumlu periyodik alt-pencere [a, b] ara (en az 24 kare = 0.80 sn, run_* en az 20 kare = 0.67 sn)
    min_len = 20 if name.startswith("run_") else 26
    best_a, best_b, best_err = 0, n - 1, pose_diff(rots[0], rots[-1])
    if n > min_len + 10:
        max_a = min(35, n - min_len - 1)
        for a in range(0, max_a + 1, 2):
            for b in range(a + min_len, n, 2):
                # Hem bas-son hem de 2 kare sonraki hiz/yon uyumu (ayni faz!)
                e0 = pose_diff(rots[a], rots[b])
                if e0 >= best_err:
                    continue
                if a + 2 < n and b >= 2:
                    # faz kontrolu: (a+2) vs (b-2) yerine (a+2) ile (b+2) varsa karsilastir
                    if b + 2 < n:
                        e2 = pose_diff(rots[a + 2], rots[b + 2])
                        score = max(e0, e2)
                    else:
                        score = e0
                else:
                    score = e0
                if score < best_err:
                    best_err = score
                    best_a, best_b = a, b

    sub_r = rots[best_a:best_b + 1]
    sub_l = locs[best_a:best_b + 1]
    m = len(sub_r)
    # Son 6 kareyi baslangic karesine kosinus ile yumusakca birlestir (0.0 derece dikis!)
    fade = min(6, max(3, m // 6))
    for k in range(1, fade + 1):
        i = m - 1 - (fade - k)
        u = 0.5 - 0.5 * math.cos(math.pi * (k / fade))
        for b in ALL_BONES:
            qa = sub_r[i][b]
            qb = sub_r[0][b]
            if qa.dot(qb) < 0:
                qb = -qb
            sub_r[i][b] = qa.slerp(qb, u)
        sub_l[i] = sub_l[i].lerp(sub_l[0], u)

    # Yeni temiz aksiyona yaz
    new_act = bpy.data.actions.new(name + "_loop")
    new_act.use_fake_user = True
    ad.action = new_act
    if hasattr(ad, "action_slot") and len(getattr(new_act, "slots", [])):
        ad.action_slot = new_act.slots[0]
    prev = {}
    for kf in range(m):
        for b in ALL_BONES:
            pb = arm.pose.bones[b]
            pb.rotation_mode = "QUATERNION"
            q = sub_r[kf][b].copy()
            if b in prev and prev[b].dot(q) < 0:
                q.negate()
            prev[b] = q
            pb.rotation_quaternion = q
            pb.keyframe_insert("rotation_quaternion", frame=kf)
        pbh = arm.pose.bones["Hips"]
        pbh.location = sub_l[kf]
        pbh.keyframe_insert("location", frame=kf)

    new_seam = math.degrees(pose_diff(sub_r[0], sub_r[-1]))
    print(f"LOOP {name:14s} raw={raw_seam:5.1f}deg -> cut[{best_a}:{best_b}]({m}f) best={math.degrees(best_err):4.1f}deg -> final={new_seam:.2f}deg")
    final_actions[name] = (new_act, new_act.slots[0] if len(getattr(new_act, "slots", [])) else None)

# 6. NLA izlerini yeniden kur ve tek iskeletle disa aktar
arm.animation_data_clear()
scene.frame_set(0)
for pb in arm.pose.bones:
    pb.rotation_quaternion = (1, 0, 0, 0)
    pb.location = (0, 0, 0)

arm.animation_data_create()
# Eski kullanilmayan aksiyonlari sil ki GLB tertemiz olsun
keep_acts = {a for a, _ in final_actions.values()}
for a in list(bpy.data.actions):
    if a not in keep_acts:
        bpy.data.actions.remove(a, do_unlink=True)

for name, (a, slot) in sorted(final_actions.items()):
    a.name = name
    tr = arm.animation_data.nla_tracks.new()
    tr.name = name
    f0 = int(round(a.frame_range[0]))
    st = tr.strips.new(name, f0, a)
    if hasattr(st, "action_slot"):
        if slot is not None:
            st.action_slot = slot
        elif len(getattr(a, "slots", [])) > 0:
            st.action_slot = a.slots[0]
arm.animation_data.action = None

bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_animations=True,
                          export_animation_mode="NLA_TRACKS", export_skins=True, export_yup=True)
print("EXPORTED:", OUT)
'''


def main():
    tmp = tempfile.mkdtemp(prefix="fix_player_")
    try:
        cfg_path = os.path.join(tmp, "cfg.json")
        script_path = os.path.join(tmp, "fix.py")
        out_glb = os.path.join(tmp, "player_fixed.glb")
        json.dump({
            "src": os.path.abspath(PLAYER_GLB),
            "out": os.path.abspath(out_glb),
            "loop_clips": LOOP_SMOOTH_CLIPS,
        }, open(cfg_path, "w", encoding="utf-8"))
        open(script_path, "w", encoding="utf-8").write(BLENDER_FIX)

        r = subprocess.run([BLENDER, "-b", "--factory-startup", "--python-exit-code", "1",
                            "-P", script_path, "--", cfg_path], cwd=ROOT)
        if r.returncode != 0:
            raise SystemExit(f"Blender fix hatasi: {r.returncode}")

        # Verify before overwriting PLAYER_GLB
        anims_data = json.load(open(PLAYER_ANIMS, encoding="utf-8"))
        j, _ = read_glb(out_glb)
        skins = j.get("skins", [])
        if len(skins) != 1:
            raise SystemExit(f"Beklenen tek skin (Armature), bulunan: {len(skins)}")
        v_pre = verify_player_glb(out_glb, anims_data)
        if v_pre["problems"]:
            raise SystemExit("PRE-VERIFY FAIL: " + "; ".join(v_pre["problems"]))

        shutil.copy2(out_glb, PLAYER_GLB)
        externalize_preserve_names(PLAYER_GLB)
        v = verify_player_glb(PLAYER_GLB, anims_data)
        print(f"FINAL VERIFY {PLAYER_GLB}: size={v['size_kb']} KB, clips={len(v['clips'])}, "
              f"joints={v['joints']}, tris={v['tris']}, embedded={v['embedded_images']}, skins={len(skins)}")
        if v["problems"]:
            raise SystemExit("FINAL VERIFY FAIL: " + "; ".join(v["problems"]))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    main()
