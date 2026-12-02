"""Kabarma tam ses katalogu (ses akisi, 1 Aralik 2026). SANAT-SES §10.1-10.3.

Tek kaynak: her ses efektinin kimligi, Ingilizce istemi, suresi, dongu mu, kanal, grup ve kuyruk grubu (batch).
M1'in 60 sesi audio.json'da kalir (dokunulmaz); bu katalog ustune gelenleri tanimlar. Varliklarin listesi oyun
verisinden turetilir (creatures, atalar, azman, oyuk, defense, vehicles, abilities, biomes, placeables), elle 900
satir yazilmaz.

Kullanim (depo kokunden):
  python pipeline/ses_katalog.py list                 # grup ve batch sayilari
  python pipeline/ses_katalog.py json                 # game/data/ses.json "full" ve "music2" listelerini yazar
  python pipeline/ses_katalog.py queue --batch 1      # F:/KabarmaUretim/kuyruk/ses.jsonl sonuna ekler (var olan id atlanir)

Kuyruk bicimi F:/KabarmaUretim/BENIOKU.md. Uretimi yalniz `uretim` oturumu yapar (ElevenLabs web).
"""
import argparse
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "game" / "data"
QUEUE = Path(r"F:\KabarmaUretim\kuyruk\ses.jsonl")
FLOW = "ses"

STYLE = ("Stylized cozy sci-fi farming game on the moon, warm and slightly comedic, clean close recording, "
         "no music, no speech.")
LOOP_TAIL = " Seamless loop, steady, no start or end."
VARIATIONS = 4

# Suna: sahibin karari (18 Kasim 2026, commit 7da508b): kutuphaneden hazir dogal kadin sesi, tasarim degil.
SUNA = {"voice": "Filiz", "voiceId": "PHNT5rJxxIZ4i7JkGLjC", "model": "eleven_v4",
        "stability": 0.5, "similarity_boost": 0.75, "style": 0.3, "speed": 0.95}


def load(name):
    return json.loads((DATA / name).read_text(encoding="utf-8"))


class Cat:
    def __init__(self):
        self.sfx, self.music, self.tts = [], [], []
        self._ids = set()

    def s(self, id, group, name, prompt, seconds=1.5, loop=False, bus="Sfx", batch=3, db=0.0, play="", maxv=0, prio=None):
        if id in self._ids:
            raise SystemExit(f"cift kimlik: {id}")
        self._ids.add(id)
        self.sfx.append({"id": id, "group": group, "name": name, "prompt": prompt, "seconds": seconds, "loop": loop,
                         "bus": bus, "batch": batch, "volumeDb": db, "play": play, "maxVoices": maxv,
                         "priority": prio if prio is not None else batch * 10})


def build():
    c = Cat()
    S = c.s

    # ---------------- Batch 1: en sik duyulan 40 (cagri noktalarindaki yedek "place/hit/pickup/levelup" yerine) ----
    B = 1
    # Arayuz
    S("ui_tik", "arayuz", "menü tıkı", "Tiny soft UI tick for moving between menu slots: muted wooden click with a faint synth blip, very short.", 0.5, bus="Ui", batch=B, db=-6)
    S("ui_panel_ac", "arayuz", "panel açılışı", "UI panel opening: quick soft whoosh with a gentle mechanical latch and warm synth chirp, short.", 0.6, bus="Ui", batch=B, db=-6)
    S("ui_sec", "arayuz", "seçim onayı", "UI selection confirm: friendly rounded click with a tiny upward synth pluck, short.", 0.5, bus="Ui", batch=B, db=-6)
    S("ui_red", "arayuz", "olmaz (ret)", "UI denial: soft low double bonk, rubbery and polite, not harsh, short.", 0.5, bus="Ui", batch=B, db=-6)
    S("ui_kredi", "arayuz", "kredi harcandı", "Buying something with space credits: small coin clink cascade and a cheerful register ding, short.", 0.9, bus="Ui", batch=B, db=-4)
    S("ui_cark", "arayuz", "çark dönüşü", "Prize wheel spin: fast plastic ratchet ticking that slows down, ends with a small bell, comedic game show feel.", 2.5, bus="Ui", batch=B, db=-4)
    S("ui_basari", "arayuz", "başarı ezgisi", "Achievement unlocked jingle sting without melody instruments: bright synth sparkle swell with a soft chime hit, short.", 1.2, bus="Ui", batch=B, db=-6)
    # Esya
    S("esya_al", "esya", "çantaya alma", "Picking up an item into a cloth backpack: soft fabric rustle and a small satisfying pop, short.", 0.5, batch=B, db=-4)
    S("esya_koy", "esya", "sandığa koyma", "Putting items into a wooden storage chest: muffled thunk of goods landing inside a crate, short.", 0.6, batch=B, db=-4)
    S("uretim_basla", "esya", "üretim başladı", "Workbench crafting starts: quick clank of tools, ratchet turn and a short motor spin-up, short.", 1.0, batch=B, db=-4)
    # Yapi
    S("istasyon_kur", "yapi", "istasyon kurma", "Heavy machine set down on the ground: solid thud, metal frame settles with a creak and a bolt click.", 1.0, batch=B)
    S("yapi_yukselt", "yapi", "yapı yükseltme", "Building piece upgraded to stronger material: flurry of hammer taps, material clanks into place, satisfying final knock.", 1.5, batch=B)
    S("yapi_onar", "yapi", "onarım", "Quick repair: three light hammer taps and a wooden creak tightening, short.", 0.9, batch=B, db=-2)
    S("plan_isaret", "yapi", "plan işareti", "Holographic blueprint marker placed: soft digital blip with a faint shimmering hum tail, short.", 0.6, batch=B, db=-6)
    S("malzeme_teslim", "yapi", "malzeme teslimi", "Construction materials dropped onto a building frame: short clatter of planks and stones.", 0.9, batch=B, db=-2)
    # Guc
    S("kablo_tak", "guc", "kablo takma", "Power cable plugged into a socket: firm snap-in click followed by a tiny electric zap and hum start.", 0.7, batch=B, db=-2)
    S("kablo_sok", "guc", "kablo sökme", "Power cable pulled out of a socket: plastic pop with a fading electric hum.", 0.6, batch=B, db=-2)
    S("salter", "guc", "şalter", "Heavy industrial lever switch thrown: chunky metal clunk with a spring rebound.", 0.6, batch=B, db=-2)
    S("dugme", "guc", "düğme", "Big chunky push button pressed: plasticky click with a soft relay tick.", 0.5, batch=B, db=-4)
    # Hayvan
    S("hayvan_besle", "hayvan", "hayvan besleme", "Pouring grain feed into a wooden trough: dry seeds rattling and sliding, short.", 1.2, batch=B, db=-4)
    S("hayvan_sev", "hayvan", "hayvan sevme", "Petting a fluffy farm creature: soft fur ruffling pats and a tiny happy purr-coo, short.", 1.0, batch=B, db=-4)
    S("urun_topla", "hayvan", "ürün toplama", "Collecting animal produce like wool or eggs into a basket: soft bump into straw with a little pop.", 0.6, batch=B, db=-4)
    S("gubre", "hayvan", "gübre", "Scooping animal manure with a shovel: wet squelch and a comedic plop.", 0.8, batch=B, db=-4)
    # Savas
    S("oyuncu_darbe", "savas", "oyuncuya darbe", "Impact on a padded space suit: rubbery thump with a muffled fabric slap, no voice.", 0.5, batch=B, db=-2)
    S("tokat", "savas", "kaldırma tokadı", "Comedic face slap to revive a friend: crisp cartoon slap with a tiny electric zing.", 0.5, batch=B)
    S("mermi_dusus", "savas", "mermi düşüşü", "Lobbed projectile lands on dirt: dull thud with a small debris scatter.", 0.6, batch=B, db=-2)
    S("kazan_darbe", "kabarma", "Kazan'a darbe", "Creature smashes into a big brass cauldron: deep metallic bong with a wobble and rattle.", 1.2, batch=B)
    S("alev", "savas", "alev tutuşması", "Large flame ignites with a whoosh and a crackling roar burst.", 1.2, batch=B)
    S("kurt_ulumasi", "yaratik", "Azman kurt uluması", "Giant frost wolf-like beast howl, deep and echoing over a cold plateau, slightly comedic cartoon creature.", 2.5, batch=B)
    S("ruzgar", "ortam", "rüzgâr savrulması", "Sudden strong wind gust whooshing past, sand and debris hiss.", 1.8, batch=B)
    # Ayak sesleri (yeni biyomlar; ElevenLabs web min 0,5 sn, fazlasi audio_qc tarafindan kirpilir)
    S("adim_tas", "oyuncu", "adım: taş", "Single boot footstep on rocky stone ground, light gritty scrape.", 0.5, batch=B, maxv=2)
    S("adim_kum", "oyuncu", "adım: kum", "Single boot footstep on dry red canyon sand, soft crunchy shuffle.", 0.5, batch=B, maxv=2)
    S("adim_kar", "oyuncu", "adım: kar", "Single boot footstep in fresh snow, crisp squeaky crunch.", 0.5, batch=B, maxv=2)
    S("adim_camur", "oyuncu", "adım: çamur", "Single boot footstep in wet marsh mud, small squelch and water splash.", 0.5, batch=B, maxv=2)
    # Guc (yetenek)
    S("guc_kullan", "guc", "güç kullanıldı (genel)", "Sci-fi ability activation: energetic whoosh with a rising shimmering zap.", 1.0, batch=B)
    S("guc_hazir", "guc", "güç hazır", "Ability fully charged: short crystalline ping with a soft energy hum.", 0.7, batch=B, db=-6)
    S("kart_acilis", "kart", "kart seçimi açılışı", "Three magical cards fanned open: paper flutter with a sparkly synth swell.", 1.0, batch=B, db=-4)
    S("binek_bin", "hayvan", "bineğe binme", "Climbing onto a riding creature: saddle leather creak and a happy creature grunt.", 0.8, batch=B, db=-2)
    S("ata_kukreme", "ata", "Ata gelişi", "Colossal ancient creature arrives: earth-shaking roar with deep rumble and rocks falling, cartoonish but huge.", 3.0, batch=B, db=2)
    S("ata_yenilgi", "ata", "Ata yenildi", "Giant swollen boss creature deflates and bursts: long comedic balloon squeal ending in a massive wet pop and debris rain.", 3.0, batch=B, db=2)

    # ---------------- Batch 2: yaratiklar (Kabaran hali dahil) ----------------
    cre = load("creatures.json")["creatures"]
    roles = [
        ("bekleme", "idle", "calm idle vocalization", 1.5),
        ("uyari", "alert", "startled alert call", 1.0),
        ("saldiri", "attack", "aggressive attack lunge vocal", 1.0),
        ("aci", "hurt", "short pained yelp", 0.6),
        ("kabarma", "swell", "body inflating like a balloon with stretching rubbery creaks and a rising wheeze", 1.5),
        ("patlama", "pop", "swollen body bursting with a wet comedic pop and fluff scatter", 1.0),
    ]
    looks = {
        "zipzip": "small hopping moon rabbit creature", "gidak": "chubby alien hen", "pofuduk": "fluffy woolly sheep-like creature",
        "homur": "grumpy boar-like beast", "cekirge": "swarm of giant locusts", "sinsi": "sneaky slinking weasel creature",
        "dalli": "walking tree-branch creature", "hu": "large owl-like night creature", "vicik": "slimy gooey slug creature",
        "bozuk": "glitchy broken mechanical-organic beast", "vizviz": "buzzing bee swarm creature", "findikci": "nut-cracking squirrel creature",
        "vrak": "croaking marsh frog creature", "kiskac": "snapping crab creature", "tukurgen": "spitting reed creature",
        "cizbiz": "crackling glowing electric eel creature", "suluk_surusu": "swarm of wriggling leeches", "kosar": "fast sprinting lizard",
        "kivrik": "coiling snake creature", "kizgin": "hot-tempered fire beetle", "lesci": "vulture scavenger bird",
        "dehliz": "burrowing mole creature", "tosun": "heavy bull calf creature", "ayaz_kurdu": "frost wolf", "paytak": "waddling penguin-like creature",
        "billur": "crystal ice creature", "hamurcuk": "living dough blob",
    }
    for cr in cre:
        cid = cr["id"]
        if cid in ("zipzip", "gidak"):
            continue  # M1'de var (gidak_*, zipzip_*); kalan rollerini asagida ekle
        look = looks.get(cid, f"alien creature called {cid}")
        for rid, _en, what, sec in roles:
            S(f"{cid}_{rid}", "yaratik", f"{cid}: {rid}", f"{look.capitalize()}, {what}, cartoon creature sound, no human voice.", sec, batch=2, db=-2, maxv=3)
    for cid, look in (("zipzip", looks["zipzip"]), ("gidak", looks["gidak"])):
        for rid, _en, what, sec in roles:
            if (cid, rid) in (("zipzip", "aci"),):
                continue
            S(f"{cid}_{rid}", "yaratik", f"{cid}: {rid}", f"{look.capitalize()}, {what}, cartoon creature sound, no human voice.", sec, batch=2, db=-2, maxv=3)

    # ---------------- Batch 3: Atalar, Azmanlar, Oyuk koruyuculari, Holding ----------------
    ata_look = {
        "koca_pofuduk": "colossal woolly sheep boss", "boynuzlu_dede": "ancient horned forest elder",
        "kurbaga_aga": "enormous swamp frog lord", "ciyan_pasa": "giant centipede pasha",
        "buz_tosunu": "glacier-backed ice bull", "ana_maya": "mother of all yeast, a vast pulsing dough goddess",
    }
    for a in load("atalar.json")["atalar"]:
        look = ata_look.get(a["id"], a["id"])
        for rid, what, sec in (("giris", "arrival roar", 3.0), ("saldiri", "heavy attack bellow", 1.5), ("ozel", "special attack wind-up", 2.0),
                               ("aci", "hurt groan", 1.0), ("evre", "phase change enraged roar", 2.5), ("yenilgi", "defeat collapse and deflate", 3.0)):
            S(f"{a['id']}_{rid}", "ata", f"{a['id']}: {rid}", f"{look.capitalize()}, {what}, huge, cartoonish boss creature.", sec, batch=3, db=2, maxv=2)
    for a in load("atalar.json")["adds"]:
        S(f"{a['id']}_ses", "ata", f"{a['id']}: ses", f"Small minion creature of a boss ({a['id'].replace('_', ' ')}), squeaky battle chirp.", 0.8, batch=3, maxv=3)
    az_look = {"azman_homur": "giant grumpy boar", "azman_bozuk": "giant glitchy broken beast", "azman_kiskac": "giant snapping crab",
               "azman_kizgin": "giant flaming beetle", "surubasi": "herd leader brute", "azman_hamur": "giant dough blob"}
    for a in load("azman.json")["azmanlar"]:
        look = az_look.get(a["id"], a["id"])
        for rid, what, sec in (("kukreme", "roar", 2.0), ("saldiri", "charge attack", 1.2), ("aci", "hurt groan", 0.8), ("yenilgi", "defeat and burst", 2.0)):
            S(f"{a['id']}_{rid}", "azman", f"{a['id']}: {rid}", f"{look.capitalize()} mini-boss {what}, cartoonish.", sec, batch=3, db=1, maxv=2)
    oy_look = {"kostebek_bey": "giant mole lord", "yarasa_yumagi": "ball of bats", "camur_devi": "mud giant",
               "kuvars_akrebi": "quartz scorpion", "buz_aynasi": "living ice mirror"}
    for g in load("oyuk.json")["guardians"]:
        look = oy_look.get(g["id"], g["id"])
        for rid, what, sec in (("kukreme", "cave roar with echo", 2.0), ("saldiri", "attack", 1.0), ("yenilgi", "defeat", 2.0)):
            S(f"{g['id']}_{rid}", "oyuk", f"{g['id']}: {rid}", f"{look.capitalize()} {what}, inside a cave with reverb, cartoonish.", sec, batch=3, maxv=2)
    S("oyuk_ortam", "ortam", "Oyuk içi", "Underground cave ambience: dripping water, distant rumble, airy echo." + LOOP_TAIL, 8.0, True, "Ambience", 3, -10)
    for u in load("holding.json")["units"]:
        S(f"holding_{u['id']}", "holding", f"Holding {u['id']}", f"Corporate robot worker ({u['id']}) beeping order bark through a small loudspeaker, comedic, no words.", 1.0, batch=3, maxv=3)
    S("holding_hoparlor", "holding", "Holding hoparlörü", "Corporate camp loudspeaker chime and crackle before an announcement, no voice.", 1.5, batch=3)
    S("holding_alarm", "holding", "Holding alarmı", "Corporate camp intruder alarm: two-tone electronic siren with a buzzer.", 3.0, batch=3)
    S("holding_kervan", "holding", "Holding kervanı", "Small corporate cargo truck convoy driving by: electric motor whine and rattling crates." + LOOP_TAIL, 4.0, True, batch=3, db=-4)

    # ---------------- Batch 4: kuleler, tuzaklar, silah basliklari, gucler ----------------
    df = load("defense.json")
    tower_what = {"civi_kulesi": "rapid nail gun turret shots", "sapan_kulesi": "big slingshot turret twang and launch",
                  "sacma_kulesi": "pellet shotgun turret blast", "alev_kulesi": "flamethrower turret burst",
                  "havan_kulesi": "mortar turret deep thump launch", "ark_bobini": "tesla coil arc discharge zap",
                  "lazer_kulesi": "laser turret beam pulse", "maya_topu_kulesi": "glowing yeast cannon gooey boom"}
    for t in df["towers"]:
        S(f"{t['id']}_atis", "kule", f"{t['id']}: atış", f"Defense tower: {tower_what.get(t['id'], t['id'])}.", 0.8, batch=4, db=-4, maxv=4)
    S("kule_bos", "kule", "kule cephanesi bitti", "Turret out of ammo: dry mechanical click-click and a sad whir down.", 0.8, batch=4, db=-6)
    S("kule_aski", "kule", "kule aşınması", "Overworked turret creaking and sparking briefly.", 1.0, batch=4, db=-6)
    trap_what = {"diken_tarlasi": "metal spikes shooting up from the ground", "yapiskan_zemin": "creature stuck in sticky goo, squelch",
                 "firlatma_pedi": "spring launch pad catapults something into the air, boing", "cukur_kapagi": "trapdoor drops open, creature falls",
                 "elektrikli_cit": "electric fence zap and crackle", "mayin": "landmine explosion, cartoonish",
                 "yag_hendegi": "oil trench ignites with a whoosh", "dondurucu_puskurtucu": "freezing sprayer hiss and ice crackle"}
    for t in df["traps"]:
        S(f"{t['id']}_tetik", "tuzak", f"{t['id']}: tetik", f"Trap triggered: {trap_what.get(t['id'], t['id'])}.", 1.0, batch=4, db=-2, maxv=3)
    head_what = {"alev_puskurtecu": "handheld flamethrower burst", "havan": "handheld mortar thump", "ark": "handheld arc lightning zap",
                 "tohum_makinalisi": "seed machine gun rattling burst", "ayaz_lazeri": "frost laser beam freeze hiss",
                 "yercekimi": "gravity gun warping whoomp", "maya_topu": "glowing dough cannon blob shot"}
    for h in load("weapons.json")["weaponHeads"]:
        hid = h["id"]
        w = head_what.get(hid, hid)
        S(f"bas_{hid}_atis", "silah", f"{hid}: atış", f"Sci-fi farming tool weapon head: {w}.", 0.8, batch=4, db=-2, maxv=4)
        S(f"bas_{hid}_isabet", "silah", f"{hid}: isabet", f"Impact of {w} hitting a rubbery creature.", 0.6, batch=4, db=-2, maxv=4)
    ab_what = {"atilma": "quick dash whoosh", "kalkan_balonu": "bubble shield inflating", "sok_dalgasi": "shockwave blast",
               "yem_hologrami": "holographic bait flickering on", "sifa_sisi": "healing mist spray with sparkles",
               "suru_cagrisi": "herd call horn", "zaman_bali": "time honey slowdown gooey warp", "cekim_kuyusu": "gravity well vortex suck",
               "roket_ziplama": "rocket jump blast", "alev_cemberi": "ring of fire whoosh", "isinlan": "teleport zap",
               "buz_duvari": "ice wall forming crackle", "gorunmez_pelerin": "invisibility cloak shimmer fade",
               "yorunge_sulamasi": "orbital water strike splash from the sky", "zaman_durdu": "time stop deep reverse whoom",
               "dev_mod": "giant mode growth stomp and swell"}
    for a in load("abilities.json")["abilities"]:
        S(f"guc_{a['id']}", "guc", f"güç: {a['id']}", f"Sci-fi ability: {ab_what.get(a['id'], a['id'])}.", 1.5, batch=4, maxv=2)
    for s, w in (("yanik", "burning status crackle on a creature"), ("donma", "frozen status, ice forming crunch"), ("sok", "electric shock status buzz"),
                 ("zehir", "poison status bubbling hiss"), ("kabarik", "puffed up swollen status squeaky stretch")):
        S(f"durum_{s}", "durum", f"durum: {s}", f"Status effect: {w}.", 1.0, batch=4, db=-4, maxv=3)

    # ---------------- Batch 5: istasyon ve makine donguleri, guc/sinyal, araclar ----------------
    machines = {
        "komur_ocagi": "charcoal kiln burning", "demirci_ocagi": "blacksmith forge with bellows", "bicki": "sawmill blade cutting wood",
        "degirmen": "stone grain mill grinding", "dokuma_tezgahi": "weaving loom clacking", "kasap_tezgahi": "butcher table chopping",
        "kulucka": "egg incubator warm hum and tick", "asi_tezgahi": "plant grafting bench snipping", "arac_atolyesi": "vehicle workshop wrenches and drill",
        "oyma_iskelesi": "wood carving scaffold chiseling", "arastirma_masasi": "research desk scribbling and beeping gadget",
        "tas_firin": "stone oven roaring", "yuksek_firin": "blast furnace roaring", "kimya_tezgahi": "chemistry bench bubbling flasks",
        "pres": "hydraulic press thumping", "mutfak": "kitchen sizzling pan and chopping", "damitici": "distiller dripping and bubbling",
        "tursu_ficisi": "pickle barrel sloshing", "hasat_robotu": "harvest robot servo whirring", "otomatik_yemlik": "automatic feeder dispensing grain",
        "yumurta_toplayici": "egg collector conveyor rolling", "kompostor": "compost tumbler churning", "cam_ocagi": "glass furnace roaring",
        "elektronik_tezgahi": "electronics bench soldering and beeps", "montaj_makinesi": "assembly machine robotic arms",
        "rafineri": "refinery pumps and pipes hissing", "sera_kontrol_unitesi": "greenhouse control unit humming fans",
        "ekim_robotu": "seeding robot clicking and whirring", "sagim_kirkim_kolu": "milking and shearing robot arm", "paketleyici": "packaging machine taping boxes",
        "sondaj_kulesi": "drilling rig pounding", "kristal_kesici": "crystal cutter high pitched grinding", "batarya_tezgahi": "battery bench electric charging",
        "zeplin_hangari": "airship hangar cranes and echo", "maya_dokumhanesi": "glowing yeast foundry gooey bubbling",
        "kabartma_odasi": "swelling chamber pressurized hiss and deep pulse", "su_carki": "water wheel turning and splashing",
        "biyoyakit_jeneratoru": "biofuel generator chugging engine", "gunes_paneli": "solar panel faint electric hum",
        "cizbiz_tanki": "electric eel tank crackling water", "kabarma_toplayicisi": "swell collector sucking pump",
        "maya_reaktoru": "yeast reactor deep throbbing hum", "drone_istasyonu": "drone dock propellers spinning up",
        "teleferik_istasyonu": "cable car station pulley and motor", "bant": "conveyor belt rolling rattle", "pompa": "water pump chugging",
    }
    for mid, what in machines.items():
        S(f"{mid}_dongu", "makine", f"{mid}: çalışma", f"{what.capitalize()}." + LOOP_TAIL, 4.0, True, batch=5, db=-8, maxv=3)
        S(f"{mid}_bitti", "makine", f"{mid}: bitti", f"{what.capitalize()} finishing a job: final clunk and a small ding.", 1.0, batch=5, db=-4)
    for sid, w in (("siren_kucuk", "small alarm siren device wailing"), ("sensor_tik", "sensor trigger soft electronic beep"),
                   ("sinyal_lambasi", "signal lamp relay click on"), ("sigorta_atti", "fuse blowing with a pop and fizzle"),
                   ("aku_dolu", "battery fully charged chime"), ("guc_kesildi", "power outage hum dying out"),
                   ("guc_geldi", "power restored hum rising with clicks"), ("mantik_kapi", "logic gate relay clack"),
                   ("vinlama", "electric transformer hum" + LOOP_TAIL)):
        S(sid, "guc", sid, w.capitalize() + ".", 3.0 if "LOOP" in w or "Seamless" in w else 0.8, "Seamless" in w, batch=5, db=-6)
    S("drone_ucus", "tasima", "drone uçuşu", "Small cargo drone flying: buzzing propellers." + LOOP_TAIL, 3.0, True, batch=5, db=-8)
    S("teleferik_gidis", "tasima", "teleferik", "Cable car gondola gliding on a wire: rolling pulley squeak and hum." + LOOP_TAIL, 4.0, True, batch=5, db=-8)
    S("tasima_kolu", "tasima", "taşıma kolu", "Robotic transfer arm swinging and grabbing: servo whine and clamp click.", 1.0, batch=5, db=-6)
    veh = {"cekirge": "tiny hopping moon buggy", "traktor": "chugging old farm tractor", "kamyon": "heavy cargo truck diesel",
           "bicerdover": "combine harvester with rotating blades", "hava_yastikli": "hovercraft with fans", "zeplin": "small airship with propellers"}
    for v in load("vehicles.json")["vehicles"]:
        w = veh.get(v["id"], v["id"])
        S(f"{v['id']}_rolanti", "arac", f"{v['id']}: rölanti", f"{w.capitalize()} engine idling." + LOOP_TAIL, 4.0, True, batch=5, db=-6, maxv=2)
        S(f"{v['id']}_surus", "arac", f"{v['id']}: sürüş", f"{w.capitalize()} engine driving at high revs." + LOOP_TAIL, 4.0, True, batch=5, db=-4, maxv=2)
        S(f"{v['id']}_korna", "arac", f"{v['id']}: korna", f"{w.capitalize()} comedic horn honk.", 1.0, batch=5)
        S(f"{v['id']}_kapi", "arac", f"{v['id']}: kapı", f"Getting into a {w}: door open and shut, seat creak.", 1.0, batch=5, db=-2)
        S(f"{v['id']}_carpma", "arac", f"{v['id']}: çarpma", f"{w.capitalize()} crashing into something: metal crunch and bounce.", 1.2, batch=5)
    for a in load("vehicles.json")["attachments"]:
        S(f"eklenti_{a['id']}", "arac", f"eklenti: {a['id']}", f"Vehicle attachment ({a['id'].replace('_', ' ')}) working: mechanical clatter.", 1.5, batch=5, db=-4)

    # ---------------- Batch 6: ortam donguleri (6 bolge x gunduz/gece, hava), tarim, yapi, kabarma, fiziksel samata ----
    bio = {"altin_cayir": "golden meadow with birds and soft wind", "sis_korusu": "misty forest with creaking trees and owls",
           "isil_sazlik": "glowing marsh with frogs, reeds and water", "kizil_kanyon": "red canyon with dry wind and distant hawk",
           "ayaz_yaylasi": "frosty plateau with icy wind and crunching snow", "gobek": "crater core with deep pulsing hum and bubbling dough"}
    for b in bio:
        S(f"ortam_{b}_gunduz", "ortam", f"{b}: gündüz", f"Ambience, daytime, {bio[b]}, on an alien moon." + LOOP_TAIL, 12.0, True, "Ambience", 6, -12)
        S(f"ortam_{b}_gece", "ortam", f"{b}: gece", f"Ambience, night, {bio[b]}, crickets and calm, on an alien moon." + LOOP_TAIL, 12.0, True, "Ambience", 6, -12)
    for w, d in (("yagmur", "steady rain on grass and roofs"), ("firtina", "thunderstorm with rolling thunder and heavy rain"),
                 ("kar", "soft snowfall with muffled wind"), ("kum_firtinasi", "sandstorm hissing grit"), ("sis", "eerie damp fog drips"),
                 ("ruzgarli", "strong gusty wind"), ("maya_yagmuru", "glowing yeast drizzle sizzling softly"), ("tipi", "blizzard howling")):
        S(f"hava_{w}", "ortam", f"hava: {w}", f"Weather ambience: {d}." + LOOP_TAIL, 12.0, True, "Ambience", 6, -10)
    S("gece_ortam", "ortam", "Kabarma gecesi ortamı", "Tense night ambience on a farm under a swollen moon: low drone, distant creature calls." + LOOP_TAIL, 12.0, True, "Ambience", 6, -12)
    for sid, w in (("sera_kapi", "greenhouse glass door slide"), ("sulama_yagmurlama", "sprinkler ticking spray" + LOOP_TAIL),
                   ("alaca_cikti", "rare mutated crop appears: magical shimmer sting"), ("urun_soldu", "crop wilting sad deflate"),
                   ("zararli", "crop pest nibbling and buzzing"), ("asi_yapildi", "plant graft snip and magical click"),
                   ("kirkim", "shearing wool with clippers"), ("sagim", "milking into a bucket, rhythmic squirts"),
                   ("hayvan_adim", "small hooved farm creature footsteps on dirt"), ("hayvan_yeme", "animal munching food")):
        S(sid, "tarim", sid, w.capitalize() + ".", 3.0 if "Seamless" in w else 1.0, "Seamless" in w, batch=6, db=-4)
    for sid, w in (("yapi_cokme", "wooden structure collapsing, planks crashing"), ("metal_kapi", "heavy steel door sliding open"),
                   ("garaj_kapisi", "garage roller door rolling up"), ("cam_kirilma", "glass panel shattering"),
                   ("beton_dokum", "pouring wet concrete"), ("merdiven", "climbing a wooden ladder")):
        S(sid, "yapi", sid, w.capitalize() + ".", 1.5, batch=6, db=-2)
    for sid, w in (("takvim_can", "village bell tolling to announce the coming night"), ("kabarma_doruk", "climax of the night: deep rising boom and choir-like synth swell, no voice"),
                   ("kazan_dolu", "cauldron full of glowing yeast: bubbling triumphant gurgle"), ("kazan_devrildi", "cauldron knocked over: huge metallic clang and slosh"),
                   ("gosteri_artti", "show multiplier up: crowd-like synth whoosh and ding"), ("ks_artti", "difficulty rises: ominous low horn")):
        S(sid, "kabarma", sid, w.capitalize() + ".", 2.0, batch=6)
    for sid, w in (("carpma_govde", "body bonk into a wall, comedic"), ("firlatilma", "being launched into the air with a whoosh and yelp-free boing"),
                   ("ezilme", "getting squashed flat, cartoon squish"), ("mancinik", "catapult releasing with a wooden thwack"),
                   ("parasut", "parachute opening with a fabric flap"), ("su_sicrama", "big splash into water"),
                   ("bayilma", "fainting comedic slide whistle down and thud"), ("dirilme", "revive sparkle and gasp-free pop")):
        S(sid, "samata", sid, w.capitalize() + ".", 1.2, batch=6)
    for sid, w in (("ui_kaydet", "game saved chime"), ("ui_bildirim", "notification pop"), ("ui_harita", "map unfolding paper"),
                   ("ui_defter", "notebook page flip"), ("ui_is_emri", "new work order stamp thunk"), ("ui_ustalik", "mastery point unlocked chime"),
                   ("ui_cip", "chip slotted in with a click and glow"), ("ui_satis", "sale completed register ding")):
        S(sid, "arayuz", sid, f"UI sound: {w}, short and soft.", 0.8, bus="Ui", batch=6, db=-6)

    # ---------------- Muzik (SANAT-SES §10.2) ----------------
    MUS = "Space turku style: Anatolian folk instruments (baglama, kaval, davul) blended with warm analog synths."
    for b in bio:
        c.music.append({"id": f"{b}_gunduz", "prompt": f"{MUS} Calm, wide, sparse exploration music for a {bio[b]}, daytime. No vocals.", "seconds": 150, "batch": 7})
        c.music.append({"id": f"{b}_gece", "prompt": f"{MUS} Quiet, gentle night exploration music for a {bio[b]}, nighttime, very sparse. No vocals.", "seconds": 150, "batch": 7})
    c.music.append({"id": "us_temasi", "prompt": f"{MUS} Cozy home base theme, homely and warm, mid tempo. No vocals.", "seconds": 150, "batch": 7})
    c.music.append({"id": "menu", "prompt": f"{MUS} Main menu theme for a comedic moon farming game, inviting and memorable. No vocals.", "seconds": 120, "batch": 7})
    c.music.append({"id": "safak_rapor", "prompt": f"{MUS} Dawn after a long battle night, relieved and hopeful, soft. No vocals.", "seconds": 90, "batch": 7})
    kabarma_sets = {
        2: ("120 BPM, D minor Anatolian folk halay battle groove, deep davul bass pulse, plucked electric baglama riff, "
            "piercing zurna and warm analog synth lead, steady driving loop with no intro or outro. No vocals."),
        3: ("120 BPM, A minor urgent cosmic folk horon-halay battle drive, thunderous davul and darbuka percussion, "
            "pulsing analog bass synth, bright kaval and fiery zurna call-and-response melody, steady driving loop with no intro or outro. No vocals."),
    }
    for k, desc in kabarma_sets.items():
        c.music.append({"id": f"kabarma_set{k}", "prompt": f"{MUS} Kabarma night battle set {k}: {desc}",
                        "seconds": 120, "batch": 7, "stems": True, "bpm": 120,
                        "note": f"Kabarma set {k} (120 BPM): ElevenLabs Music web stem/zip veriyorsa indir; yoksa tek tam stereo mp3 indir (ses_al.py 3 katmana ayirir, ATLAma)."})
    for a in ata_look:
        c.music.append({"id": f"ata_{a}", "prompt": f"{MUS} Epic boss battle theme for the {ata_look[a]}, driving percussion, seamless loop. No vocals.", "seconds": 120, "batch": 7})
    for k, w in (("azman", "mini-boss brute battle"), ("holding_baskin", "corporate raid on an enemy camp, sneaky then frantic"), ("kucuk_kabarma", "small skirmish night, lighter battle")):
        c.music.append({"id": k, "prompt": f"{MUS} {w.capitalize()}, seamless loop. No vocals.", "seconds": 90, "batch": 7})
    for i, w in enumerate(("level up", "rare crop found", "boss defeated", "new tier unlocked", "night survived", "work order done"), 1):
        c.music.append({"id": f"stinger_{i}", "prompt": f"{MUS} Short victory stinger for '{w}', 3 seconds, ends cleanly. No vocals.", "seconds": 4, "batch": 7,
                        "name": f"{w} (Music web min 10s ise 3-4s stinger + sessiz kuyruk uret ya da SFX sekmesinde 4s uret; audio_qc kuyrugu kirpar)"})
    radio_vibes = [
        "warm acoustic baglama solo with soft analog synth pad, cozy farmhouse evening radio tune",
        "upbeat village folk groove with light bendir hand drum and bouncy bass synth, cheerful moon radio",
        "pastoral kaval flute melody over dreamy lo-fi analog chords, lazy afternoon farm radio",
        "funky Anatolian psychedelic groove with plucked saz and retro synth bass, quirky space radio",
        "gentle acoustic guitar and baglama duet, nostalgic campfire porch radio tune",
        "playful rhythmic halay-lite instrumental with soft percussion and warm keys, celebratory farm radio",
    ]
    for i, vibe in enumerate(radio_vibes, 1):
        c.music.append({"id": f"radyo_{i}", "prompt": f"{MUS} Short base radio instrumental track #{i}: {vibe}, seamless loop. No vocals.",
                        "seconds": 45, "batch": 7, "priority": 75, "name": f"us radyosu #{i}"})

    # ---------------- Suna (TTS, Filiz) ----------------
    suna = load("suna.json")["lines"]
    for lid, ln in suna.items():
        for lang in ("tr", "en"):
            if ln.get(lang):
                c.tts.append({"id": f"suna_{lang}_{lid}", "line": lid, "lang": lang, "text": ln[lang], "tone": ln.get("tone", ""), "batch": 1})
    # Boss, Holding, Tatbikat ve Director Hud.Say(Loc.T(...)) replikleri (ses.json voiceKeys + locale/*.loc)
    loc_rows = load_loc_tr_en()
    for loc_key, (vid, tone) in VOICE_KEYS.items():
        if loc_key not in loc_rows:
            raise SystemExit(f"voiceKeys anahtari locale'de yok: {loc_key}")
        tr_t, en_t = loc_rows[loc_key]
        for lang, txt in (("tr", tr_t), ("en", en_t)):
            if txt:
                c.tts.append({"id": f"suna_{lang}_{vid}", "line": vid, "lang": lang, "text": txt, "tone": tone, "batch": 1})
    return c


VOICE_KEYS = {
    "dir.say_no_swollen": ("dir_say_no_swollen", "kuru, tutanak tonu"),
    "tatbikat.say": ("tatbikat_say", "resmi, sakin"),
    "ata.say_wool": ("ata_say_wool", "sakin ama uyaran, hafif alaylı"),
    "ata.say_bare": ("ata_say_bare", "canlı, yönlendirici"),
    "ata.say_fog": ("ata_say_fog", "temkinli, alçak sesle"),
    "ata.say_roots": ("ata_say_roots", "hızlı, net, sakin"),
    "ata.say_antler": ("ata_say_antler", "yönlendirici, net"),
    "ata.say_swelled": ("ata_say_swelled", "dikkatli, net"),
    "ata.say_dive": ("ata_say_dive", "hızlı, uyaran"),
    "ata.say_swallowed": ("ata_say_swallowed", "kuru, şaşırmamış ama acil"),
    "ata.say_mesa": ("ata_say_mesa", "yönlendirici, sakin"),
    "ata.say_sandstorm": ("ata_say_sandstorm", "temkinli, gergin"),
    "ata.say_glacier": ("ata_say_glacier", "net, analitik"),
    "ata.say_blizzard": ("ata_say_blizzard", "uyaran, üşümüş"),
    "ata.say_melted": ("ata_say_melted", "memnun, net"),
    "ata.say_giants": ("ata_say_giants", "ciddi, hafif şaşkın"),
    "ata.say_floor": ("ata_say_floor", "acil ama kontrollü"),
    "holding.mudur_out": ("holding_mudur_out", "ciddi, işyeri tonu"),
    "holding.mudur_called": ("holding_mudur_called", "kuru, uyaran"),
    "holding.mudur_zeppelin": ("holding_mudur_zeppelin", "kuru, hafif alaycı"),
    "holding.hq_chip": ("holding_hq_chip", "sakin, bilgilendirici"),
    "holding.hq_yours": ("holding_hq_yours", "memnun, kuru tebrik"),
}


def load_loc_tr_en():
    import csv
    out = {}
    for p in sorted((ROOT / "game" / "locale").glob("*.loc")):
        if p.name == "languages.loc":
            continue
        with p.open("r", encoding="utf-8", newline="") as f:
            r = csv.reader(f)
            hdr = next(r, None)
            if not hdr or "tr" not in hdr or "en" not in hdr:
                continue
            itr, ien = hdr.index("tr"), hdr.index("en")
            for row_ in r:
                if len(row_) > max(itr, ien) and row_[0]:
                    out[row_[0]] = (row_[itr].strip(), row_[ien].strip())
    return out


def row(s):
    r = {"id": s["id"], "group": s["group"], "name": s["name"], "bus": s["bus"], "loop": s["loop"], "variants": VARIATIONS,
         "volumeDb": s["volumeDb"], "play": s["play"], "wired": False, "placeholder": True, "batch": s["batch"]}
    if s["maxVoices"]:
        r["maxVoices"] = s["maxVoices"]
    return r


def cmd_json(c):
    path = DATA / "ses.json"
    cur = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
    old = {r["id"]: r for r in cur.get("full", [])}
    keep = ("wired", "placeholder", "source", "play", "volumeDb", "maxVoices")
    full = []
    for s in c.sfx:
        r = row(s)
        if s["id"] in old:
            for k in keep:
                if k in old[s["id"]]:
                    r[k] = old[s["id"]][k]
        full.append(r)
    cur["full"] = full
    # music2: MusicDirector.States.cs durumlari; dosya yolu res://assets/audio/music/{id}.mp3
    old2 = cur.get("music2", {})
    stingers = {1: "seviye", 2: "alaca", 3: "ata", 4: "basamak", 5: "safak", 6: "is_emri"}

    def tr(mid, db=-8.0, loop=False, prev=None):
        t = {"file": f"res://assets/audio/music/{mid}.mp3", "volumeDb": db, "loop": loop, "placeholder": True}
        if prev:
            t.update({k: prev[k] for k in ("volumeDb", "placeholder") if k in prev})
        return t

    m2 = {"day": {}, "night": {}, "ata": {}, "special": {}, "stingers": {}, "kabarmaSets": [], "radio": []}
    old_sets = {s["id"]: s for s in old2.get("kabarmaSets", []) if isinstance(s, dict) and s.get("id")}
    old_radio = {t["file"]: t for t in old2.get("radio", []) if isinstance(t, dict) and t.get("file")}
    for m in c.music:
        mid = m["id"]
        if mid.endswith("_gunduz"):
            m2["day"][mid[:-7]] = tr(mid, prev=old2.get("day", {}).get(mid[:-7]))
        elif mid.endswith("_gece"):
            m2["night"][mid[:-5]] = tr(mid, -10.0, prev=old2.get("night", {}).get(mid[:-5]))
        elif mid.startswith("ata_"):
            m2["ata"][mid[4:]] = tr(mid, -6.0, True, old2.get("ata", {}).get(mid[4:]))
        elif mid in ("azman", "holding_baskin", "kucuk_kabarma"):
            m2["special"][mid] = tr(mid, -6.0, True, old2.get("special", {}).get(mid))
        elif mid == "menu":
            m2["menu"] = tr(mid, -8.0, True, old2.get("menu"))
        elif mid == "safak_rapor":
            m2["dawn"] = tr(mid, -8.0, False, old2.get("dawn"))
        elif mid == "us_temasi":
            m2["base"] = tr(mid, -8.0, False, old2.get("base"))
        elif mid.startswith("stinger_"):
            k = stingers[int(mid.split("_")[1])]
            m2["stingers"][k] = tr(mid, -4.0, prev=old2.get("stingers", {}).get(k))
        elif mid.startswith("radyo_"):
            f = f"res://assets/audio/music/{mid}.mp3"
            m2["radio"].append(tr(mid, -8.0, True, old_radio.get(f)))
        elif mid.startswith("kabarma_set"):
            prev = old_sets.get(mid)
            m2["kabarmaSets"].append({
                "id": mid,
                "bpm": prev.get("bpm", m.get("bpm", 120)) if prev else m.get("bpm", 120),
                "beatsPerBar": prev.get("beatsPerBar", 4) if prev else 4,
                "layers": [{"file": f"res://assets/audio/music/{mid}_{i}.mp3", "volumeDb": -6.0} for i in (1, 2, 3)],
                "placeholder": prev.get("placeholder", True) if prev else True,
            })
    cur["music2"] = m2
    cur["voiceKeys"] = {k: v[0] for k, v in VOICE_KEYS.items()}
    path.write_text(json.dumps(cur, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    print(f"{path}: {len(full)} ses, {len(m2['kabarmaSets'])} kabarma set, {len(cur['voiceKeys'])} voiceKeys")


def queued_ids():
    if not QUEUE.exists():
        return set()
    ids = set()
    for line in QUEUE.read_text(encoding="utf-8").splitlines():
        if line.strip():
            ids.add(json.loads(line)["id"])
    return ids


def cmd_queue(c, batch, probe):
    have = queued_ids()
    out = []
    if probe:
        out.append({"id": f"{FLOW}/suna_probe/tts", "tool": "eleven", "kind": "tts", "prompt": "Kayıt denemesi. Suna burada, telsiz açık.",
                    "settings": {**SUNA, "lang": "tr"}, "after": None, "priority": 1,
                    "note": "Deneme: hesapta Filiz sesi (voiceId PHNT5rJxxIZ4i7JkGLjC) var mi? Yoksa ses akisina bildir, ses tasarlama."})
    for t in c.tts:
        if t["batch"] != batch:
            continue
        out.append({"id": f"{FLOW}/{t['id']}/tts", "tool": "eleven", "kind": "tts", "prompt": t["text"],
                    "settings": {**SUNA, "lang": t["lang"], "tone": t["tone"]}, "after": f"{FLOW}/suna_probe/tts", "priority": 2,
                    "note": f"Suna replik {t['line']} ({t['lang']}); metin birebir, cikti mp3"})
    for s in c.sfx:
        if s["batch"] != batch:
            continue
        settings = {"duration_s": s["seconds"], "variations": VARIATIONS, "prompt_influence": 0.45, "loop": s["loop"]}
        out.append({"id": f"{FLOW}/{s['id']}/sfx", "tool": "eleven", "kind": "sfx", "prompt": s["prompt"] + " " + STYLE,
                    "settings": settings, "after": None, "priority": s["priority"], "note": s["name"]})
    for m in c.music:
        if m["batch"] != batch:
            continue
        settings = {"duration_s": m["seconds"], "variations": 1, "instrumental": True}
        if m.get("stems"):
            settings["stems"] = True
        out.append({"id": f"{FLOW}/muzik_{m['id']}/music", "tool": "eleven", "kind": "music", "prompt": m["prompt"],
                    "settings": settings, "after": None, "priority": m.get("priority", 70), "note": m.get("note", m.get("name", m["id"]))})
    new = [o for o in out if o["id"] not in have]
    QUEUE.parent.mkdir(parents=True, exist_ok=True)
    with QUEUE.open("a", encoding="utf-8", newline="\n") as f:
        for o in new:
            f.write(json.dumps(o, ensure_ascii=False) + "\n")
    print(f"{QUEUE}: {len(new)} yeni satir ({len(out) - len(new)} zaten kuyrukta)")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["list", "json", "queue"])
    ap.add_argument("--batch", type=int)
    ap.add_argument("--probe", action="store_true", help="Suna ses denemesini de ekle")
    a = ap.parse_args()
    c = build()
    if a.cmd == "list":
        from collections import Counter
        print("sfx:", len(c.sfx), dict(Counter(s["batch"] for s in c.sfx)), dict(Counter(s["group"] for s in c.sfx)))
        print("muzik:", len(c.music), "tts:", len(c.tts))
    elif a.cmd == "json":
        cmd_json(c)
    else:
        if a.batch is None:
            sys.exit("--batch gerekli")
        cmd_queue(c, a.batch, a.probe)


if __name__ == "__main__":
    main()
