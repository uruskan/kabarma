# Ana Maya Kabul Botu — Bölüm 1 Kanıtı (`--test=anamayazincir`)

- **Tarih:** 2026-12-02
- **Dal / Temel:** `ag/anamaya` (taban `b8bd32a6`)
- **Komut:** `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test.ps1 -Only anamayazincir -BotTimeout 7200`
- **Sonuç:** **PASS** (`exit=0`, `2341.1 sn`, 0 derleme uyarısı, 0 hata)
- **Çıktı satırı:**
  ```
  RESULT ok anamaya defeated=koca_pofuduk/6 chain_heals= biomes=6 metres=3373 mined=koru:iron_ore,sazlik:turba,kanyon:kum,ayaz:ayaz_kristali,gobek:ham_maya,ana_maya_arena heals=0 stations=4 t=528.9
  ```

## Dürüst İlerleme Kilometre Taşları (0 hediye, 0 atlama, 0 can yenileme)
1. **İlk gün + Kabarma Gece 1:** `REPORT shown night=1 kills=21 maya=48 swollen=9 eaten=0 sold=120 defter=True`
2. **Hayvancılık (`Hayvan`):** `HAYVAN ok species=pofuduk sut=1 yun=0 happiness=54 genes=B3 U3 V1 K3 t=742.7`
3. **Depo + Yün + Bakır (`Yun` + `Bakir`):** `PLACED sandik`, `yun tamam yun=10`, `bakir tamam ingots=20` (Korkuluk + toplu maden + Taş Fırın + gerçek Sandık E menüsü)
4. **4. Gün Tam Kabarma:** `KABARMA end reason=Dawn ks=1 kills=124 maya=812 kazan=560/600`, `swollen=9 eaten=0`, `MAYA withdrawn 811` (Sandık)
5. **Kabarık Adak (`Kabarik`):** 5/5 kabarık şalgam Çekim ile Koca Pofuduk sunağına taşındı
6. **Gerçek E Adağı + Gömülü Dövüş (`Adak` + `Dovus`):** `DevSummon` yok; gerçek `interact` ile çağrıldı, gömülü `AtaTest` 0 can yenilemeyle yendi:
   `BOSS defeated koca_pofuduk fight_s=44.5 hp=78/100 shears=4 pillar_stuns=1 shard_hits=0`
7. **Altı Biyom Yürüyüşü:** `3373 m`, 5 biyomda gerçek Kazma madenciliği, `heals=0`, `chain_heals=` (boş — tüm koşuda 0 can yenileme).

## Kayıtlı Gevşetmeler
- Gündüz ve Alarm fazında `Engine.TimeScale = 3` (Kabarma dalgalarında ve Ata dövüşünde `TimeScale = 1`).
- Gündüz can `< 40` koruması tanımlı, bu koşuda **0 kez** tetiklendi (`chain_heals=`, `heals=0`); Ata dövüşünde kapalıdır.

## PLAN §7.2 Notu
- Sahibin öznel yargısına kalan maddeler (oyun hissi, dinleme, 30 dk oynama, RTX 2070S 1080p ≥ 90 FPS): **sahibin onayını bekliyor**.
