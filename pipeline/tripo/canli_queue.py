"""canli akisi: Tripo web uretim kuyrugu (F:\\KabarmaUretim\\kuyruk\\canli.jsonl).

Kullanim:  python pipeline/tripo/canli_queue.py [--group 1,2] [--dry]
- Yalniz dosyada henuz olmayan id'leri sona ekler (append-only, UTF-8 BOM'suz, LF). Var olan satiri degistirmez.
- Bicim F:\\KabarmaUretim\\BENIOKU.md. Zincir: model -> (retopo -> rig) -> export. Her zincir export ile biter.
- Ayarlar ayrica note'ta duz yaziyla (uretim oturumu okur). Istemler ASCII; "teal" yok (camgobegi cikar).
Kurallar: CLAUDE.md "1 Aralik 2026 kararlari"; Homur pilotu .tools/tripo_web/yaratik/istemler.md.
"""
import json, os, sys, argparse

QUEUE = r"F:\KabarmaUretim\kuyruk\canli.jsonl"

STYLE = ("Stylised hand-painted game creature, chunky toy-like readable silhouette, soft rounded forms, "
         "warm natural colours, grounded believable materials, no thin spikes. "
         "Single creature, full body, one piece, mouth closed, on flat ground, no base, plain background.")

POSE = {
    "quad": "Neutral standing pose on all four legs, legs straight and clearly apart from each other, head forward, tail straight out behind.",
    "reptile": "Low body, four short legs sprawled out and clearly apart, tail straight out behind, head forward.",
    "biped": "Standing upright on two legs in a T-pose, arms straight out to the sides, legs straight and slightly apart.",
    "bird": "Standing on two legs, wings folded against the body, both legs visible and apart, head forward.",
    "arthropod": "Legs spread wide, every leg clearly separated from the body and from each other, symmetric.",
    "legless": "Body lying straight on the ground, tail straight out behind, symmetric.",
    "swarm": "Single small creature, readable at a tiny size, symmetric.",
    "blob": "Soft round shape sitting on the ground, symmetric.",
    "prop": "Single separate object, centred, nothing attached to it.",
}
STYLE_PROP = ("Stylised hand-painted game asset, grounded believable materials with subtle wear, chunky readable silhouette, "
              "soft bevelled forms, no thin spikes. One piece, plain background.")

GATE = ("DUR KAPISI: retopodan once modele bak. Renk yanlis (ornegin pembe), bacaklar kaynasmis, fazla uzuv ya da "
        "eksik parca varsa zinciri defterde 'skipped' yap ve ana akisa (canli) yaz; yeniden deneme icin canli yeni id ile istek yazar.")
GEN = "Tripo web H3.1 metinden 3B (55), Ultra Mesh acik, 4K PBR, 'Aydinlatmayi kaldir' acik, ucgen, poligon sayisi varsayilan (2.000.000; dusurme)."
RETOPO = "Retopo: Ucgen, Akilli Ag, 20000 (35 kredi). Dokudan sonra, rigden once."
RIGQ = ("Rig: tur 'Diger' (dort ayakli, 20). Hazir ayar 'Yurume' uygula (0 kredi). AI animasyon ISTEME: dort ayaklida calismaz, kredi yanar.")
EXPQ = ("Disa aktar: GLB, doku 4K, 'Iskeleti Disa Aktar' acik, Animasyon Sayisi = 1 (elle sec, varsayilan 0), "
        "'Animasyonu Yerinde Tut' acik. Dosyayi id'den adlandir.")
EXPS = "Disa aktar: GLB, doku 4K, iskeletsiz, animasyonsuz. Dosyayi id'den adlandir."

# plan: quad | reptile | bird | biped | arthropod | legless | swarm | blob
# chain: rig (model+retopo+rig+export), mesh (model+export; iskelet Blender'da), retopo (model+retopo+export; iskelet Blender'da),
#        probe (model+retopo+rig denemesi+export), humanoid (model+retopo+rig_humanoid+AI klipler+export)
CREATURES = [
    # ---- Grup 1: en cok gorulen 8 tur ----
    dict(g=1, id="sinsi", plan="quad", chain="rig",
         p="Sly long-bodied night thief, fox and marten hybrid, dusky violet-grey fur, dark grey bandit mask over amber eyes, "
           "tall pointed ears, huge bushy tail with a cream tip, pale cream belly, small dark paws in the same dark grey as the mask."),
    dict(g=1, id="dalli", plan="quad", chain="rig",
         p="Gentle forest deer, warm tawny brown coat with cream spots, long legs, large branching antlers that are thick and rounded "
           "like wrists, light brown antlers with small green moss tufts, soft cream muzzle, alert ears, dark brown hooves, shy eyes."),
    dict(g=1, id="hu", plan="bird", chain="mesh",
         p="Round fluffy forest owl, slate grey-brown feathers, cream barred belly, pale facial discs around huge amber eyes, "
           "small dark beak, short feather ear tufts, short tail, short feathered legs with dark talons."),
    dict(g=1, id="bozuk", plan="quad", chain="rig",
         p="Massive grizzled forest bear, dark brown shaggy fur with a frosted grey hump on the shoulders, tan muzzle, small round ears, "
           "small angry dark eyes, thick legs with big paws, pale claws, heavy imposing stance."),
    dict(g=1, id="findikci", plan="biped", chain="humanoid",
         p="Small upright chipmunk-hamster seed thief, rust-brown fur with a cream stripe down the back, cream belly, huge puffy cheek pouches, "
           "tiny hands, big bushy tail with a dark brown stripe, tufted ears, cheeky face."),
    dict(g=1, id="vicik", plan="reptile", chain="rig",
         p="Glossy slimy salamander-slug creature, low wide flat body, wet olive green skin with yellow spots, pale green belly, "
           "goofy bulging eyes on top of the head, four stubby legs, long tapering tail, slime shine."),
    dict(g=1, id="tosun", plan="quad", chain="rig",
         p="Giant woolly mountain ox, thick cream-white wool, dark brown face, two huge curved ivory tusks that are thick and rounded, "
           "massive dark brown hooves, gentle dark eyes, broad heavy body."),
    dict(g=1, id="vrak", plan="quad", chain="rig",
         p="Chubby round swamp frog, dark green skin, soft light green glowing spots on its back, pale cream belly, big yellow bulging eyes, "
           "wide pink mouth closed, short thick legs, toy-like."),
    # ---- Grup 2: kalan yaratiklar ve evcil turler ----
    dict(g=2, id="cekirge", plan="swarm", chain="mesh",
         p="Single chunky locust, olive green body, pale yellow folded wings, strong bent hind legs, big dark eyes."),
    dict(g=2, id="vizviz", plan="swarm", chain="mesh",
         p="Single round chubby bee, golden yellow body with two dark brown stripes, small rounded translucent wings, dark brown head, big eyes."),
    dict(g=2, id="vizviz_kovan", plan="blob", chain="mesh",
         p="Woven straw beehive skep sitting on a short tree stump, stacked golden straw coils, small dark entrance with dripping amber honey."),
    dict(g=2, id="suluk_surusu", plan="swarm", chain="mesh",
         p="Single fat swamp leech, glossy dark brown-red segmented body, round sucker mouth ring, pale belly, small eyes."),
    dict(g=2, id="kiskac", plan="arthropod", chain="probe",
         p="Armoured six-legged crab beetle, heavy dark slate-blue shell plates, two big rounded pincers, thick stubby legs, "
           "small eyes on short stalks, rocky texture on the back, slow and sturdy."),
    dict(g=2, id="tukurgen", plan="bird", chain="mesh",
         p="Tall long-legged swamp heron spitter, grey-green feathers, pale cream neck, long thick rounded beak, "
           "bright yellow acid sac under the throat, long thick legs, folded wings."),
    dict(g=2, id="cizbiz", plan="legless", chain="retopo",
         p="Electric swamp eel, thick rounded body, dark blue skin with bright yellow glowing stripes, small fin crest along the back, "
           "round head with big eyes, flat paddle tail."),
    dict(g=2, id="kosar", plan="bird", chain="mesh",
         p="Fast flightless desert running bird, sandy orange feathers, cream chest, long powerful thick legs, small folded wings, "
           "proud head with a short crest, short thick beak, dark brown feet."),
    dict(g=2, id="kivrik", plan="arthropod", chain="retopo",
         p="Eight-legged desert scorpion, rust-red chitin plates, curled segmented tail with a rounded dark stinger, two pincers, "
           "thick legs, small dark eyes."),
    dict(g=2, id="kizgin", plan="quad", chain="rig",
         p="Stocky fire lizard-dog, dark red scaly skin with glowing orange cracks, ember-orange belly, short horns that are thick and rounded, "
           "wide mouth closed, sturdy legs, thick tail with a glowing tip."),
    dict(g=2, id="lesci", plan="bird", chain="mesh",
         p="Scruffy canyon vulture, dusty brown-black feathers, bald pink head and neck, cream feather ruff collar, hooked thick yellow beak, "
           "strong talons, wings folded."),
    dict(g=2, id="dehliz", plan="reptile", chain="rig",
         p="Burrowing mole-lizard, sandy brown armoured scales, wide digging front claws, pointed snout, small eyes, low wide body, short thick tail."),
    dict(g=2, id="ayaz_kurdu", plan="quad", chain="rig",
         p="Frost wolf, thick pale grey-white fur, light icy blue tips on the fur, dark grey nose, pale blue eyes, strong legs, bushy tail."),
    dict(g=2, id="paytak", plan="bird", chain="mesh",
         p="Round chubby penguin, dark navy-black back, white belly, bright orange beak and feet, small flippers held at the sides, cheerful face."),
    dict(g=2, id="billur", plan="arthropod", chain="retopo",
         p="Six-legged crystal beetle, pale grey-violet shell, cluster of light blue crystals growing on the back, thick short legs, small dark eyes."),
    dict(g=2, id="hamurcuk", plan="blob", chain="mesh",
         p="Small living sourdough blob, soft lavender-cream dough body, a few violet yeast bubbles, two small dark eyes, tiny mouth."),
    # ---- Grup 3: Atalar (zayif noktalar ayri model: kod ayri dugum olarak takar), Azmanlar, Oyuk koruyuculari ----
    dict(g=3, id="koca_pofuduk", plan="quad", chain="rig", faces=30000,
         p="Colossal fluffy woolly ram-sheep boss, huge round body covered in thick cream wool clumps, small angry dark grey face, "
           "two big curled horns that are thick and rounded, in light brown, stubby dark grey legs."),
    dict(g=3, id="boynuzlu_dede", plan="quad", chain="rig", faces=30000,
         p="Ancient tall stag elder WITHOUT antlers, moss-covered dark brown fur, long white lichen beard hanging from the chin, "
           "tall thick legs, wise glowing amber eyes, small flat bumps on the head where the antlers attach."),
    dict(g=3, id="dede_boynuz", plan="prop", chain="mesh",
         p="Pair of enormous branching stag antlers joined at the base, thick and rounded like tree branches, light grey-brown, "
           "a tiny forest of small green trees and moss growing on them."),
    dict(g=3, id="dede_kovan", plan="prop", chain="mesh",
         p="Small round glowing amber beehive cocoon, soft honey-orange glow from inside, wax texture, a few hexagon patterns."),
    dict(g=3, id="kurbaga_aga", plan="quad", chain="rig", faces=30000,
         p="Enormous baron toad boss, warty olive green skin, golden crown-like ridges on the head, huge wide mouth closed, "
           "big bulging yellow eyes, pale yellow belly, thick front legs, big webbed back feet."),
    dict(g=3, id="aga_kese", plan="prop", chain="mesh",
         p="Round glowing yeast sac, translucent soft violet skin, bubbling lavender dough inside, small veins."),
    dict(g=3, id="aga_nilufer", plan="prop", chain="mesh",
         p="Large round water lily pad, flat thick green leaf with a notch, a single pink lotus flower at the edge."),
    dict(g=3, id="ciyan_bas", plan="prop", chain="mesh",
         p="Head segment of a giant armoured centipede, red-brown chitin plate, pale yellow thick mandibles, small golden helmet on top, "
           "two thick black legs at the sides, open flat back end where the next segment joins."),
    dict(g=3, id="ciyan_bogum", plan="prop", chain="mesh",
         p="Single body segment of a giant armoured centipede, round red-brown chitin ring plate, two thick black legs at the sides, "
           "open flat front and back ends where the other segments join."),
    dict(g=3, id="ciyan_kuyruk", plan="prop", chain="mesh",
         p="Tail end segment of a giant armoured centipede, red-brown chitin plate tapering to two short thick rounded black tail prongs, "
           "open flat front end where the previous segment joins."),
    dict(g=3, id="buz_tosunu", plan="quad", chain="rig", faces=30000,
         p="Huge frost tusk beast, shaggy grey-blue fur with a few small ice shards, two enormous curved icicle tusks that are thick and rounded, "
           "glowing pale blue eyes, massive legs, flat broad back."),
    dict(g=3, id="tosunu_buzul", plan="prop", chain="mesh",
         p="Chunk of glacier ice shaped like a saddle, light blue translucent ice blocks, snow on top, flat underside."),
    dict(g=3, id="ana_maya", plan="blob", chain="mesh",
         p="Giant living sourdough mass, lavender-cream dough with violet yeast bubbles, many small bubbling mouths and eyes, "
           "glowing violet core in the middle of the chest, rounded massive shape."),
    dict(g=3, id="azman_homur", plan="quad", chain="rig",
         p="Monstrous giant armoured wild boar, dark brown-grey bristly fur, scarred, huge cream tusks that are thick and rounded, "
           "red leather saddle with iron rings on its back, glowing violet eyes, dark hooves."),
    dict(g=3, id="azman_bozuk", plan="quad", chain="rig",
         p="Monstrous giant forest bear, dark brown shaggy fur with moss and broken branches on its back, glowing violet eyes, "
           "huge paws with pale claws, hunched powerful shoulders."),
    dict(g=3, id="azman_kiskac", plan="arthropod", chain="retopo",
         p="Monstrous giant six-legged crab beetle, very thick dark slate-blue armour plates, glowing violet cracks, "
           "two huge rounded pincers, thick legs, soft pale pink spot on its back plate."),
    dict(g=3, id="azman_kizgin", plan="quad", chain="rig",
         p="Monstrous giant fire lizard-dog, dark red scaly skin with bright orange glowing cracks, thick rounded horns, "
           "smoke vents on the back, glowing violet eyes, thick tail with a flaming tip."),
    dict(g=3, id="surubasi", plan="quad", chain="rig",
         p="Huge alpha frost wolf pack leader, thick pale grey-white fur with a dark grey mane, light icy blue tips, "
           "scarred face, glowing violet eyes, strong legs, bushy tail."),
    dict(g=3, id="azman_hamur", plan="blob", chain="mesh",
         p="Huge angry sourdough blob, lavender-cream dough, big violet yeast bubbles, glowing violet core visible inside, "
           "angry eyes and wide mouth."),
    dict(g=3, id="kostebek_bey", plan="biped", chain="humanoid",
         p="Lord mole, plump dark grey velvet fur, pink star-shaped nose, huge pink digging claws, small round spectacles, "
           "tiny brown waistcoat, short legs.",
         anims={"idle": "The plump mole stands, sniffs the air with its nose, shifts its weight, idle, seamless loop",
                "walk": "The plump mole waddles forward on two short legs, claws swinging, in place, seamless loop",
                "dig": "The mole dives forward and digs down into the ground with both claws fast",
                "stun": "The mole is dazed, sways and wobbles with its head spinning, then shakes it off"}),
    dict(g=3, id="yarasa", plan="swarm", chain="mesh",
         p="Single small round cave bat, dark brown-grey fur, wide leathery wings spread open, big ears, tiny fangs."),
    dict(g=3, id="ana_yarasa", plan="swarm", chain="mesh",
         p="Large plump queen cave bat, dark violet-grey fur, wings folded around the body, big pointed ears, glowing pale eyes."),
    dict(g=3, id="camur_devi", plan="biped", chain="humanoid",
         p="Hulking swamp mud golem, wet dark brown mud body, cracked dry light brown patches, reeds and small stones stuck in it, "
           "huge arms, short thick legs, two glowing yellow eyes.",
         anims={"idle": "The heavy mud golem stands and breathes slowly, mud dripping, idle, seamless loop",
                "walk": "The heavy mud golem stomps forward slowly with heavy steps, arms swinging, in place, seamless loop",
                "slam": "The mud golem raises both fists high and slams them down onto the ground hard",
                "hit": "The mud golem staggers back from a heavy hit and recovers"}),
    dict(g=3, id="kuvars_akrebi", plan="arthropod", chain="retopo",
         p="Giant quartz scorpion, armour made of pale pink and clear quartz crystal plates, curled segmented tail with a thick rounded stinger, "
           "two big pincers, eight thick legs."),
    dict(g=3, id="buz_aynasi", plan="prop", chain="mesh",
         p="Tall magical ice mirror set in a frozen wall, oval frame of thick light blue ice, shiny silver-blue reflective centre, "
           "frost crystals around the frame."),
]


def lines_for(c):
    cid, plan, chain, g = c["id"], c["plan"], c["chain"], c["g"]
    pri = 10 * g
    base = f"canli/{cid}"
    prompt = f"{c['p']} {POSE[plan]} {STYLE_PROP if plan == 'prop' else STYLE}"
    out = []
    model = f"{base}/model"
    out.append(dict(id=model, tool="tripo", kind="text_to_3d", prompt=prompt,
                    settings={"model": "H3.1", "ultra_mesh": True, "texture": "4K PBR", "remove_lighting": True,
                              "mesh": "triangle", "polycount": "default"},
                    after=None, priority=pri, note=f"{cid} ({plan}). {GEN}"))
    prev = model
    if chain in ("rig", "retopo", "probe", "humanoid"):
        rid = f"{base}/retopo"
        faces = c.get("faces", 20000)
        out.append(dict(id=rid, tool="tripo", kind="retopo", prompt="", settings={"mesh": "triangle", "mode": "smart", "faces": faces},
                        after=prev, priority=pri, note=f"{RETOPO.replace('20000', str(faces))} {GATE}"))
        prev = rid
    clips = []
    if chain in ("rig", "probe"):
        rg = f"{base}/rig"
        note = RIGQ
        if chain == "probe":
            note += (" DENEME: alti/sekiz bacakli govde, pilotta denenmedi. Rig hata verir ya da bacaklari yanlis bulursa"
                     " defterde failed yaz, yalniz retopolu agi disa aktar (iskeleti Blender'da kurariz).")
        out.append(dict(id=rg, tool="tripo", kind="rig_quadruped", prompt="", settings={"type": "other", "preset": "walk"},
                        after=prev, priority=pri, note=note))
        prev = rg
        clips = ["preset:quadruped:walk"]
    if chain == "humanoid":
        rg = f"{base}/rig"
        out.append(dict(id=rg, tool="tripo", kind="rig_humanoid", prompt="", settings={"type": "humanoid"},
                        after=prev, priority=pri, note="Rig: insan bicimli (20, Mixamo 65 kemik). Klipler sonraki anim satirlarinda."))
        prev = rg
        anims = c.get("anims") or {
            "walk": "The small creature walks forward on two legs with a quick bouncy step, tail bobbing, in place, seamless loop",
            "run": "The small creature scurries forward fast on two legs, leaning forward, arms tucked, in place, seamless loop",
            "idle": "The small creature stands on two legs, breathes, looks around nervously, cheeks twitch, idle, seamless loop",
            "steal": "The small creature quickly bends down, grabs something from the ground with both hands and stuffs it into its cheeks",
        }
        for k, a in anims.items():
            aid = f"{base}/anim_{k}"
            out.append(dict(id=aid, tool="tripo", kind="anim", prompt=a, settings={"anim": a, "name": k},
                            after=rg, priority=pri, note=f"AI klip (20): adi '{k}'."))
            clips.append(k)
            prev = aid
    ex = f"{base}/export"
    if clips:
        note = EXPQ if chain != "humanoid" else EXPQ.replace(
            "Animasyon Sayisi = 1", f"Animasyon Sayisi = {len(clips)} ({', '.join(clips)}; tek seferde en cok 4)")
    else:
        note = EXPS
    if chain == "probe":
        note += " Rig basarisizsa retopolu agi iskeletsiz disa aktar."
    out.append(dict(id=ex, tool="tripo", kind="export", prompt="", settings={"format": "glb", "texture": "4K", "clips": clips,
                                                                             "skeleton": bool(clips)},
                    after=prev, priority=pri, note=note))
    return out


COST = {"text_to_3d": 55, "retopo": 35, "rig_quadruped": 20, "rig_humanoid": 20, "anim": 20, "export": 0, "segment": 0}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--group", default="1,2")
    ap.add_argument("--dry", action="store_true")
    a = ap.parse_args()
    groups = {int(x) for x in a.group.split(",")}
    have = set()
    if os.path.exists(QUEUE):
        with open(QUEUE, encoding="utf-8") as f:
            for ln in f:
                ln = ln.strip()
                if ln:
                    have.add(json.loads(ln)["id"])
    new = [l for c in CREATURES if c["g"] in groups for l in lines_for(c) if l["id"] not in have]
    cost = sum(COST.get(l["kind"], 0) for l in new)
    for l in new:
        assert all(ord(ch) < 128 for ch in l["prompt"] + l["note"]), l["id"]
    print(f"yeni is: {len(new)}  tahmini kredi: {cost}")
    if a.dry:
        for l in new:
            print(l["id"], l["kind"], l["after"])
        return
    os.makedirs(os.path.dirname(QUEUE), exist_ok=True)
    with open(QUEUE, "a", encoding="utf-8", newline="\n") as f:
        for l in new:
            f.write(json.dumps(l, ensure_ascii=True) + "\n")


if __name__ == "__main__":
    main()
