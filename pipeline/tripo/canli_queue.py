"""canli akisi: Tripo web uretim kuyrugu (F:\\KabarmaUretim\\kuyruk\\canli.jsonl).

Kullanim:  python pipeline/tripo/canli_queue.py [--group 1,2] [--dry]
- Yalniz dosyada henuz olmayan id'leri sona ekler (append-only, UTF-8 BOM'suz, LF). Var olan satiri degistirmez.
- Bicim F:\\KabarmaUretim\\BENIOKU.md. Zincir: model -> (retopo -> rig) -> export. Her zincir export ile biter.
- Ayarlar ayrica note'ta duz yaziyla (uretim oturumu okur). Istemler ASCII; "teal" yok (camgobegi cikar).
Kurallar: CLAUDE.md "1 Aralik 2026 kararlari"; Homur pilotu .tools/tripo_web/yaratik/istemler.md.
"""
import json, os, re, sys, argparse

QUEUE = r"F:\KabarmaUretim\kuyruk\canli.jsonl"

STYLE = ("Stylised hand-painted game creature, chunky readable silhouette, soft bevelled forms, "
         "warm natural colours, grounded believable materials, no thin spikes. "
         "Single creature, full body, one piece, mouth closed, on flat ground, no base, plain background.")

POSE = {
    "quad": "Standing ON ALL FOUR FEET touching the ground like a real animal, never upright, never on hind legs. Neutral standing pose on all four legs, legs straight and clearly apart from each other, head forward, tail straight out behind.",
    "reptile": "Low body, four short legs sprawled out and clearly apart, tail straight out behind, head forward.",
    "biped": "Standing upright on two legs in a T-pose, arms straight out to the sides, legs straight and slightly apart.",
    "bird": "Standing on two legs, wings folded against the body, both legs visible and apart, head forward.",
    "arthropod": "Legs spread wide, every leg clearly separated from the body and from each other, symmetric.",
    "legless": "Body lying straight on the ground, tail straight out behind, symmetric.",
    "swarm": "Single small creature, readable at a tiny size, symmetric.",
    "blob": "Soft round shape sitting on the ground, symmetric.",
    "prop": "Single separate object, centred, nothing attached to it.",
}
# Stil foyu cumlesi (docs/stil/README.md; sahip 2 Aralik "B" yolunu secti). "toy-like", "cartoon", "cute chibi", "big head" YASAK.
STYLE_SHEET = ("Stylised hand-painted game asset, grounded believable materials with subtle wear, chunky readable silhouette, "
               "soft bevelled forms, no thin spikes, warm sunny sci-fi farm on a golden meadow moon.")
IMG_POSE = {
    "quad": "Full-body strict SIDE VIEW (profile, facing right) of a single four-legged animal standing ON ALL FOUR FEET on flat ground, "
            "horizontal body, all four legs visible and clearly apart, head forward, tail straight out behind.",
    "reptile": "Full-body strict SIDE VIEW (profile, facing right) of a single low four-legged creature standing ON ALL FOUR FEET on flat ground, "
               "low horizontal body, four short legs visible and apart, tail straight out behind.",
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
HOLDING_BASE = (
    "Full-body game character of a corporate Bereket Holding worker, same proportions as a chunky stylised space colonist, 1.6 m tall, "
    "big rounded head about one third of body height, no visible neck. Rounded off-white space helmet whose whole front is one smooth "
    "dark glass visor screen, no face visible. Bright red one-piece work overalls with dark grey trims and a small white company logo "
    "on the chest, dark grey gloves, chunky dark grey boots. No backpack, nothing in the hands.")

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
    dict(g=1, id="bozuk", plan="quad", chain="rig", rev=2,
         p="Massive grizzled forest bear walking on ALL FOUR PAWS like a real bear, horizontal body, never standing upright, dark brown shaggy fur with a frosted grey hump on the shoulders, tan muzzle, small round ears, "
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
    dict(g=1, id="vrak", plan="quad", chain="rig", rev=2,
         p="Chubby round swamp frog crouching low ON ALL FOUR FEET touching the ground like a real frog, never upright, never standing on hind legs, front legs under the chest. Chubby round swamp frog, dark green skin, soft light green glowing spots on its back, pale cream belly, big yellow bulging eyes, "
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
    dict(g=2, id="kizgin", plan="quad", chain="rig", rev=2,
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
    dict(g=3, id="boynuzlu_dede", plan="quad", chain="rig", faces=30000, rev=2,
         p="Old hornless elk-like deer animal walking on FOUR HOOVES with a horizontal body like a horse, never upright, "
           "bare smooth head with NO antlers and NO horns, moss-covered dark brown fur, long white lichen beard hanging from the chin, "
           "tall thick legs, wise glowing amber eyes."),
    dict(g=3, id="dede_boynuz", plan="prop", chain="mesh",
         p="Pair of enormous branching stag antlers joined at the base, thick and rounded like tree branches, light grey-brown, "
           "a tiny forest of small green trees and moss growing on them."),
    dict(g=3, id="dede_kovan", plan="prop", chain="mesh",
         p="Small round glowing amber beehive cocoon, soft honey-orange glow from inside, wax texture, a few hexagon patterns."),
    dict(g=3, id="kurbaga_aga", plan="quad", chain="rig", faces=30000, rev=2,
         p="Enormous baron toad boss crouching low like a real toad, front legs under the chest, never upright, warty olive green skin, golden crown-like ridges on the head, huge wide mouth closed, "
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
    dict(g=3, id="kostebek_bey", plan="biped", chain="humanoid", m="H3.5", rev=2,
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
    dict(g=3, id="camur_devi", plan="biped", chain="humanoid", m="H3.5", rev=2,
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
    # ---- H3.5 dort ayak denemesi (ana oturum, 1 Aralik): dort ayakli cikarsa dort ayaklilar H3.5'e gecer ----
    dict(g=3, id="sinsi", plan="quad", chain="rig", m="H3.5", rev="_v35b", pri=5,
         p="Sly long-bodied night thief, fox and marten hybrid, dusky violet-grey fur, dark grey bandit mask over amber eyes, "
           "tall pointed ears, huge bushy tail with a cream tip, pale cream belly, small dark paws in the same dark grey as the mask."),
    # ---- IPTAL (ana oturum, 2 Aralik): "toy-like" stil denemesi; kuyrukta 'skipped'. Yerine B yolu (B_IDS) ----
    dict(g=9, id="azman_bozuk", plan="quad", chain="rig", rev="_img", pri=5,
         p="", img=("Full-body strict SIDE VIEW (profile, facing right) of a single huge stylised cartoon forest bear monster standing ON ALL FOUR FEET "
                    "on flat ground, horizontal body, all four legs visible and apart. Chunky toy-like game creature, oversized head, big round "
                    "glowing violet eyes with an angry frown, short thick stubby legs, big round paws with pale claws, soft rounded shapes, "
                    "dark brown shaggy fur with a frosted grey hump on the shoulders, tan muzzle, small round ears, green moss and a few broken "
                    "branches on its back, bold readable markings. Hand-painted stylised look, not realistic. Plain pure white background, no shadow, no text.")),
    # ---- Grup 4: Bereket Holding birimleri ve Mudur (insan bicimli Mixamo iskelet: oyuncu klipleri Blender'da aynen tasinir) ----
    *[dict(g=4, id=f"holding_{k}", plan="biped", chain="humanoid", anims={}, faces=15000, m="H3.5", rev=2, p=HOLDING_BASE + extra) for k, extra in [
        ("isci", " A small yellow hard hat on the helmet, a pickaxe-shaped tool holster on the belt, sturdy work belt with pouches."),
        ("bekci", " A dark red riot vest with shoulder pads, a security badge on the chest, a short visor rim."),
        ("ustabasi", " Heavy dark red armour plates on chest and shoulders, gold trims, a commander antenna on the helmet, broad stance."),
        ("mekanik", " A tool belt with wrenches, welding goggles on the helmet, grey work apron, one big mechanical arm brace."),
        ("mudur", " Taller and broader, a dark red business suit jacket worn over the overalls, gold tie, gold company badge, "
                  "a gold visor, polished black boots, arrogant stance."),
    ]],
]


# ---- B yolu (sahip 2 Aralik): Tripo Image yandan dort ayak gorseli -> H3.5 gorselden 3B -> retopo -> rig. Yeni kimlik ".b" ----
# Grup 6: kalan uc Azman once, sonra ilk alti H3.1 yaratigi (eskiler oyunda kalir, yenileri kapidan gecene dek).
# Sahip (2 Aralik, diziden sonra): var olan H3.1 yaratiklar kalir, B yalniz yeni yaratiklar icin. Kuyruga yazilmis oteki .b
# zincirleri (azman_kizgin, surubasi, dalli, bozuk, vicik, tosun, vrak) defterde 'skipped'. Sinsi: B zaten var (export_v35img).
B_IDS = ["azman_bozuk"]


def _b_entry(cid, k):
    src = next(c for c in CREATURES if c["id"] == cid and c["g"] < 9)
    desc = re.sub(r",?\s*toy-like", "", src["p"]).strip()
    img = f"{IMG_POSE[src['plan']]} {desc} {STYLE_SHEET} Plain pure white background, no shadow, no text."
    return dict(g=6, id=cid, plan=src["plan"], chain="rig", faces=src.get("faces", 20000), rev="b", pri=6 + (0 if k < 3 else 1),
                p="", img=img)


CREATURES += [_b_entry(cid, k) for k, cid in enumerate(B_IDS)]

# ---- Oyuk koruyuculari yeniden (sahip 2 Aralik: "calisacakmis gibi gorunmuyorlar"): okunur yuz, bagli uzuvlar, A durusu ----
HUMAN_IMG = ("Full-body front three-quarter view of a single bipedal character standing upright in a relaxed A-pose "
             "(arms angled down and slightly away from the body, legs slightly apart, both feet flat on the ground), "
             "whole body visible, symmetric, clearly readable face with two visible eyes, arms clearly attached at the shoulders, "
             "legs clearly attached at the hips with visible feet.")
HUMAN_GATE = ("KAPI: ayakta A durusu, tek karakter, iki goz ve agizla okunur yuz, omuzdan bagli kollar, kalcadan bagli bacak ve ayaklar; "
              "degilse 'kapi KALDI' ve zinciri birak.")
CREATURES += [
    dict(g=3, id="kostebek_bey", plan="biped", chain="humanoid", rev=3, pri=6, gate=HUMAN_GATE,
         anims=next(c["anims"] for c in CREATURES if c["id"] == "kostebek_bey"), p="",
         img=(f"{HUMAN_IMG} A plump lord mole gentleman: dark grey velvet fur, a clear mole face with small black eyes behind small round "
              "spectacles and a pink star-shaped nose above a small mouth, a tiny brown waistcoat with brass buttons, two arms ending in "
              "large pink digging claws with five thick fingers, short sturdy legs with pink feet. " + STYLE_SHEET +
              " Plain pure white background, no shadow, no text.")),
    dict(g=3, id="camur_devi", plan="biped", chain="humanoid", rev=3, pri=6, gate=HUMAN_GATE,
         anims=next(c["anims"] for c in CREATURES if c["id"] == "camur_devi"), p="",
         img=(f"{HUMAN_IMG} A hulking swamp mud golem: a big humanoid body of wet dark brown mud with cracked dry light brown patches, "
              "a few reeds and small stones stuck in it, a clear face on the head with two glowing yellow eyes under a heavy mud brow and "
              "a wide dark mouth, broad shoulders with huge arms and big three-fingered mud hands, short thick legs with wide feet. "
              + STYLE_SHEET + " Plain pure white background, no shadow, no text.")),
]

# ---- Grup 7: M1 baslangic yaratiklari B yolu yeniden yapimi (dizi_8.png: Gidak, Pofuduk, Zipzip plastik/oyuncaksi) ----
BIRD_IMG = ("Full-body front three-quarter view of a single bird standing upright on two sturdy feet flat on the ground, "
            "both legs clearly visible and apart, wings neatly folded against the sides of the body, whole body visible, symmetric.")
BIRD_GATE = ("KAPI: onden uc ceyrek tam boy, iki ayak yerde ve ayrik, kanatlar govdeye yapisik, tek kus, oyuncak gibi degil; "
             "degilse 'kapi KALDI' ve zinciri birak.")
CREATURES += [
    dict(g=7, id="gidak", plan="bird", chain="mesh", rev="b", pri=7, gate=BIRD_GATE, p="",
         img=(f"{BIRD_IMG} A plump pear-shaped golden meadow farm hen creature: layered textured cream-white and warm buff feathers "
              "with subtle earthy speckles and farm dust wear, a small fleshy red-orange comb on top of the head, sturdy warm ochre beak, "
              "grounded expressive dark eyes, short raised feathered tail, sturdy scaly ochre legs with three toes. "
              + STYLE_SHEET + " Plain pure white background, no shadow, no text.")),
    dict(g=7, id="pofuduk", plan="quad", chain="rig", rev="b", pri=7, p="",
         img=(f"{IMG_POSE['quad']} Plump woolly meadow sheep creature, round horizontal body covered in thick layered cream-white wool "
              "clumps with subtle warm golden-dust wear, calm dark grey-brown muzzle and face, small rounded dark ears, gentle dark "
              "expressive eyes, four sturdy dark grey-brown legs clearly apart with small dark hooves, short fluffy cream tail. "
              + STYLE_SHEET + " Plain pure white background, no shadow, no text.")),
    dict(g=7, id="zipzip", plan="biped", chain="humanoid", rev="b", pri=7, gate=HUMAN_GATE, p="",
         anims={"idle": "The bipedal hare creature stands alert on two legs, breathes, ears twitching and looking around nervously, idle, seamless loop",
                "walk": "The bipedal hare creature walks forward with a quick light bouncy step on two legs, arms tucked, in place, seamless loop",
                "run": "The bipedal hare creature bounds forward quickly on two legs, leaning forward, in place, seamless loop",
                "jump": "The bipedal hare creature crouches low and springs high into the air in a strong upward hop, then lands on both feet"},
         img=(f"{HUMAN_IMG} A nimble bipedal meadow hare-jerboa pest creature: warm rust-orange and sandy-tawny textured fur with cream "
              "belly and subtle soil wear on the paws, tall alert upright rabbit ears with dark brown tips, expressive amber eyes, small "
              "dark nose and closed mouth, compact forepaws at the ends of short arms, sturdy hind legs with big flat jumping feet, "
              "fluffy tail with a cream tip behind. " + STYLE_SHEET + " Plain pure white background, no shadow, no text.")),
]

# ---- Grup 8: Grup 3 kalan 5 parca icin temiz H3.5 B-yolu yenileri (eski H3.1 satirlari skipped olur) ----
CREATURES += [
    dict(g=8, id="azman_kiskac", plan="arthropod", chain="retopo", rev="b", pri=8, p="",
         gate="KAPI: alcak alti bacakli bocek, butun bacaklar ayrik, iki iri kiskac, tek yaratik; degilse 'kapi KALDI' ve zinciri birak.",
         img=("Full-body elevated three-quarter view of a single monstrous giant six-legged armoured crab-beetle standing low on flat ground, "
              "all six thick segmented legs spread wide and clearly separated from each other and from the body, symmetric, two huge rounded "
              "dark slate-blue pincers held forward, heavy weathered slate-blue chitin shell plates with faint glowing violet cracks, small "
              "stalked eyes, a soft pale pink vulnerable patch on the rear back plate. " + STYLE_SHEET +
              " Plain pure white background, no shadow, no text.")),
    dict(g=8, id="kuvars_akrebi", plan="arthropod", chain="mesh", rev="b", pri=8, p="",
         gate="KAPI: alcak sekiz bacakli kuvars akrebi, kuyruk kivrili, iki iri kiskac, ince diken yok, tek yaratik; degilse 'kapi KALDI' ve zinciri birak.",
         img=("Full-body elevated three-quarter view of a single giant desert quartz crystal scorpion standing low on flat ground, all eight "
              "thick legs spread wide and clearly separated, symmetric, heavy faceted pale rose-pink and pale clear quartz crystal armour "
              "plates with subtle desert dust wear, two large chunky crystal pincers held forward, thick curled segmented tail arching overhead "
              "ending in a blunt dark violet stinger. " + STYLE_SHEET + " Plain pure white background, no shadow, no text.")),
    dict(g=8, id="yarasa", plan="swarm", chain="mesh", rev="b", pri=8, p="",
         gate="KAPI: kanatlari simetrik acik tek magara yarasasi, kalin okunur kanatlar, tek yaratik; degilse 'kapi KALDI' ve zinciri birak.",
         img=("Full-body elevated front three-quarter view of a single small cave bat mid-flight with wide leathery dark brown-grey wings "
              "spread symmetrically open to the sides, textured dusky brown-grey fur on a compact torso, large pointed ears, tiny fangs, "
              "no base, readable silhouette at small scale. " + STYLE_SHEET + " Plain pure white background, no shadow, no text.")),
    dict(g=8, id="ana_yarasa", plan="swarm", chain="mesh", rev="b", pri=8, p="",
         gate="KAPI: iri ana yarasa, kanatlar govde cevresinde yari katli, buyuk sivri kulaklar, tek yaratik; degilse 'kapi KALDI' ve zinciri birak.",
         img=("Full-body front three-quarter view of a single large heavy queen cave bat hovering with thick dark violet-grey leathery wings "
              "semi-folded around a stout furred body, textured weathered dusky violet-grey fur, large pointed ears, glowing pale amber eyes, "
              "small dark claws tucked below. " + STYLE_SHEET + " Plain pure white background, no shadow, no text.")),
    dict(g=8, id="buz_aynasi", plan="prop", chain="mesh", rev="b", pri=8, p="",
         gate="KAPI: dikey oval kalin buz cerceveli ayna, ortasi duz yansitici yuzey, ince kirilgan diken yok, tek parca; degilse 'kapi KALDI' ve zinciri birak.",
         img=("Front three-quarter view of a single tall oval frost-framed standing magical ice mirror, thick bevelled chunks of translucent "
              "pale ice forming a carved oval stone-and-ice frame with chunky frost crystals along the outer rim, smooth reflective pale "
              "silver-blue mirror surface in the center, sturdy frosted stone base, no thin fragile spikes. " + STYLE_SHEET +
              " Plain pure white background, no shadow, no text.")),
]


def lines_for(c):
    cid, plan, chain, g = c["id"], c["plan"], c["chain"], c["g"]
    pri = 10 * g
    base = f"canli/{cid}"
    rev = c.get("rev")  # yeniden deneme: yeni id (ayni id asla iki kez uretilmez); "_x" bicimi aynen eklenir
    rv = rev if isinstance(rev, str) and rev.startswith("_") else (f".{rev}" if rev else "")
    pri = c.get("pri", pri)
    gen_model = c.get("m", "H3.1")
    if plan == "quad":  # dort ayak cumlesi istemin basinda (H3.1/H3.5 dik uretiyordu)
        prompt = f"{POSE[plan]} {c['p']} {STYLE}"
    else:
        prompt = f"{c['p']} {POSE[plan]} {STYLE_PROP if plan == 'prop' else STYLE}"
    out = []
    model = f"{base}/model{rv}"
    if c.get("img"):  # gorsel yolu: Tripo Image (ucretsiz) yandan gorsel -> H3.5 gorselden 3B (ana oturum, 2 Aralik)
        img = f"{base}/image{rv}"
        out.append(dict(id=img, tool="tripo", kind="text_to_image", prompt=c["img"], settings={"model": "latest"},
                        after=None, priority=pri,
                        note="Tripo Image sekmesi (Nano Banana, ucretsiz hak). " + c.get("gate", "KAPI: yandan, dort ayak ustunde, tek yaratik; degilse 'kapi KALDI' ve zinciri birak.")))
        out.append(dict(id=model, tool="tripo", kind="image_to_3d", prompt="",
                        settings={"model": "H3.5", "image": img, "ultra_mesh": True, "texture": "4K PBR", "remove_lighting": True,
                                  "mesh": "triangle", "polycount": "default"},
                        after=img, priority=pri, note=f"{cid}: H3.5 gorselden 3B (60). DUR " + c.get("gate", "KAPISI: dort ayak ustunde degilse 'kapi KALDI'.")))
        prev = model
    else:
        out.append(dict(id=model, tool="tripo", kind="text_to_3d", prompt=prompt,
                    settings={"model": gen_model, "ultra_mesh": True, "texture": "4K PBR", "remove_lighting": True,
                              "mesh": "triangle", "polycount": "default"},
                    after=None, priority=pri, note=f"{cid} ({plan}). {GEN.replace('H3.1 metinden 3B (55)', gen_model + ' metinden 3B (' + ('60' if gen_model == 'H3.5' else '55') + ')')}"))
    prev = model
    if chain in ("rig", "retopo", "probe", "humanoid"):
        rid = f"{base}/retopo{rv}"
        faces = c.get("faces", 20000)
        out.append(dict(id=rid, tool="tripo", kind="retopo", prompt="", settings={"mesh": "triangle", "mode": "smart", "faces": faces},
                        after=prev, priority=pri, note=f"{RETOPO.replace('20000', str(faces))} {GATE}"))
        prev = rid
    clips = []
    if chain in ("rig", "probe"):
        rg = f"{base}/rig{rv}"
        note = RIGQ
        if chain == "probe":
            note += (" DENEME: alti/sekiz bacakli govde, pilotta denenmedi. Rig hata verir ya da bacaklari yanlis bulursa"
                     " defterde failed yaz, yalniz retopolu agi disa aktar (iskeleti Blender'da kurariz).")
        out.append(dict(id=rg, tool="tripo", kind="rig_quadruped", prompt="", settings={"type": "other", "preset": "walk"},
                        after=prev, priority=pri, note=note))
        prev = rg
        clips = ["preset:quadruped:walk"]
    if chain == "humanoid":
        rg = f"{base}/rig{rv}"
        out.append(dict(id=rg, tool="tripo", kind="rig_humanoid", prompt="", settings={"type": "humanoid"},
                        after=prev, priority=pri, note="Rig: insan bicimli (20, Mixamo 65 kemik). Klipler sonraki anim satirlarinda."))
        prev = rg
        anims = c["anims"] if "anims" in c else {
            "walk": "The small creature walks forward on two legs with a quick bouncy step, tail bobbing, in place, seamless loop",
            "run": "The small creature scurries forward fast on two legs, leaning forward, arms tucked, in place, seamless loop",
            "idle": "The small creature stands on two legs, breathes, looks around nervously, cheeks twitch, idle, seamless loop",
            "steal": "The small creature quickly bends down, grabs something from the ground with both hands and stuffs it into its cheeks",
        }
        for k, a in anims.items():
            aid = f"{base}/anim_{k}{rv}"
            out.append(dict(id=aid, tool="tripo", kind="anim", prompt=a, settings={"anim": a, "name": k},
                            after=rg, priority=pri, note=f"AI klip (20): adi '{k}'."))
            clips.append(k)
            prev = aid
    ex = f"{base}/export{rv}"
    if clips:
        note = EXPQ if chain != "humanoid" else EXPQ.replace(
            "Animasyon Sayisi = 1", f"Animasyon Sayisi = {len(clips)} ({', '.join(clips)}; tek seferde en cok 4)")
    elif chain == "humanoid":
        note = ("Disa aktar: GLB, doku 4K, 'Iskeleti Disa Aktar' acik, Animasyon Sayisi = 0 (klipler oyuncudan tasinir). "
                "Dosyayi id'den adlandir.")
    else:
        note = EXPS
    if chain == "probe":
        note += " Rig basarisizsa retopolu agi iskeletsiz disa aktar."
    out.append(dict(id=ex, tool="tripo", kind="export", prompt="", settings={"format": "glb", "texture": "4K", "clips": clips,
                                                                             "skeleton": bool(clips) or chain == "humanoid"},
                    after=prev, priority=pri, note=note))
    return out


# ---- Grup 5: oyuncunun eksik klipleri (player_anims.json placeholder + SANAT-SES Â§3.1'in listede olmayan 10'u) ve 12 jest ----
# Var olan kolonist iskeletine uygulanir (19 Kasim, 13613 ucgen, Mixamo 65 kemik). Asla yeniden uretilmez.
PLAYER_CLIPS = [
    ("idle_2", "The character stands relaxed, breathes and slowly looks around left and right, idle, seamless loop"),
    *[(f"{g}_{d}", f"The character {'walks' if g == 'walk' else 'runs'} {txt} at a steady {'walking' if g == 'walk' else 'running'} pace, "
                   "facing forward the whole time, in place, seamless loop")
      for g in ("walk", "run") for d, txt in [("b", "backward"), ("l", "sideways to the left (strafe)"), ("r", "sideways to the right (strafe)"),
                                               ("fl", "diagonally forward-left"), ("fr", "diagonally forward-right"),
                                               ("bl", "diagonally backward-left"), ("br", "diagonally backward-right")]],
    ("fall", "The character falls through the air, arms and legs flailing, seamless loop"),
    ("getup_front", "The character lies face down on the ground, pushes up with both hands and stands up"),
    ("getup_back", "The character lies on its back, sits up and stands up"),
    ("climb_ladder", "The character climbs up a vertical ladder hand over hand, in place, seamless loop"),
    ("glide", "The character glides through the air holding a glider bar above the head, legs together, gentle sway, seamless loop"),
    ("parachute", "The character hangs from parachute straps holding both straps above the shoulders, legs dangling, seamless loop"),
    ("sit", "The character sits down on the ground with legs crossed and rests, idle, seamless loop"),
    ("drive", "The character sits in a driver seat holding a steering wheel with both hands, small steering movements, seamless loop"),
    ("ride", "The character sits astride an animal, holding reins, bouncing gently with the gait, seamless loop"),
    ("pet", "The character crouches and gently pets an animal in front of it with one hand"),
    ("crank", "The character turns a hand crank in front of the chest in circles with both hands, seamless loop"),
    ("shock_slap", "The character swings one open hand forward in a quick sharp slap"),
    ("crawl_down", "The character is knocked out and weakly crawls forward on the belly with the arms, seamless loop"),
    ("jest_el_salla", "The character waves one hand high above the head in a friendly greeting"),
    ("jest_alkis", "The character claps both hands in front of the chest happily"),
    ("jest_halay", "The character dances a Turkish halay folk dance step, shoulders shaking, one arm holding a handkerchief up, side steps"),
    ("jest_zafer", "The character raises both fists high in victory and jumps once"),
    ("jest_omuz_silk", "The character shrugs both shoulders with open palms up"),
    ("jest_otur", "The character sits down on the ground and stays sitting"),
    ("jest_uzan", "The character lies down on its back with hands behind the head, relaxed"),
    ("jest_parmak_salla", "The character wags one index finger side to side, saying no"),
    ("jest_cay_ic", "The character holds a small tea glass by the rim and sips from it, then sighs happily"),
    ("jest_islik", "The character puts two fingers in its mouth area and whistles loudly"),
    ("jest_reveranz", "The character makes a deep theatrical bow with one arm across the waist"),
    ("jest_gobek_at", "The character does a playful belly dance, hips swaying, arms up"),
]
PLAYER_NOTE = ("OYUNCU KLIBI: Tripo gecmisindeki var olan kolonist rigine uygula (19 Kasim, retopo 13613 ucgen, insan bicimli Mixamo 65 kemik). "
               "Modeli ASLA yeniden uretme. Once ucretsiz hazir (preset) klip listesine bak: ayni hareketi yapan hazir klip varsa onu uygula "
               "(0 kredi) ve defterde notla; yoksa bu istemle AI Animasyon (20). Rig bulunamazsa defterde failed yaz ve canli'ya bildir.")


def player_lines():
    out = []
    for i, (cid, prompt) in enumerate(PLAYER_CLIPS):
        out.append(dict(id=f"canli/oyuncu/anim_{cid}", tool="tripo", kind="anim", prompt=prompt,
                        settings={"anim": prompt, "name": cid, "rig": "existing colonist humanoid rig"},
                        after=None, priority=50, note=f"{PLAYER_NOTE} Klip adi '{cid}'."))
    ids = [c for c, _ in PLAYER_CLIPS]
    for b in range(0, len(ids), 4):
        part = ids[b:b + 4]
        out.append(dict(id=f"canli/oyuncu/export_{b // 4 + 1:02d}", tool="tripo", kind="export", prompt="",
                        settings={"format": "glb", "texture": "4K", "clips": part, "skeleton": True},
                        after=f"canli/oyuncu/anim_{part[-1]}", priority=50,
                        note=("Disa aktar: kolonist rigi, GLB, 'Iskeleti Disa Aktar' acik, 'Animasyonu Yerinde Tut' acik, "
                              f"Animasyon Sayisi = {len(part)}: {', '.join(part)}. Dosyayi id'den adlandir.")))
    return out


COST = {"text_to_image": 0, "image_to_3d": 60, "text_to_3d": 55, "retopo": 35, "rig_quadruped": 20, "rig_humanoid": 20, "anim": 20, "export": 0, "segment": 0}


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
    if 5 in groups:
        new += [l for l in player_lines() if l["id"] not in have]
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
