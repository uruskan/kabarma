# Kabarma: İlerleme günlüğü

> URETIM §7: ne doğrulandı, ne kısmen doğrulandı, ne yapılmadı. En yeni kayıt en üstte.
> Durum: ✅ doğrulandı · ⚠️ kısmen / doğrulanmadı · ❌ yok · 👤 sahibin onayını bekliyor.

## Yol haritası (canlı; ana oturum günceller)

Sahibin kararı 24 (18 Kasım 2026): ana oturum M2'den M7'ye sormadan ilerler; akışlar CLAUDE.md "M2 akışları" tablosunda. Sıra URETIM §6: M2 çekirdek sandbox → M3 Kabarma ve savaş → M4 dünya ve içerik → M5 çok oyunculu → M6 cila → M7 çıkış.

### Durum (2 Aralık 2026): %100 varlıklar + P0 cila + 46/46 tam regresyon + taze Windows Release dışa aktarma

- **Varlıklar (oyuna bağlandı ve teknik olarak doğrulandı; ölçüt 6–8 👤 sahibin onayını bekliyor):**
  - `ses`: ✅ **2.567 / 2.567 MP3** oyunda (`--test=audio`: 60/60 ses, 180 sürüm, 548/548 tam, 36/36 müzik, 84/84 Suna seslendirmesi).
  - `canli`: ✅ tüm yaratıklar (`24/24` tür, `192` klip), Atalar, Azmanlar, Oyuk koruyucuları, 5 Holding birimi (canlı `idle`/`walk`/`run`), 36 dokuda siyah UV-gutter temizliği, oyuncu modeli (`player.glb` 6,61 MB, düzeltilmiş sırt çantası + parmak kavrama + koşu/depar).
  - `nesne`: ✅ **281 / 281 (%100; 282 GLB, toplam 71,60 MB)** oyunda — 0 bozuk GLB, 0 > 3,5 MB, 0 gömülü doku, 0 eksik harici doku URI'si, 0 > 1K doku; `game/data/assets.json` 383 benzersiz kayıt; `ekin_chili`/`ekin_pumpkin`/`kask_takke`/`turba`/`kanyon_agac` görsel temizlikleri tamamlandı.
- **Oynanış & P0 Playtest cilası (verifier Batch 6–8 + 3B yer eşyası):**
  - ✅ **Creative Mod (`F9` / Menü):** serbest yapı, eşya/araç/canlı çağırma, hızlı saat/hava (`--test=creative` 32/32).
  - ✅ **UI/UX & 3B yer eşyası:** gerçek indeksli Kemer (`0..7`) + Çanta (`0..19`), sürükle-bırak ve `Shift+tık` aktarımı, yere eşya atma (`DroppedItemNode` 8/8 gerçek 3B `esya_*.glb` modeli + Save/Net senkronu), `R`/`Shift+R`/`Alt+R` akıcı döndürme, canlı `KUŞAM` paneli, 10 dilde geliştirici/kilometre taşı metin temizliği (`uiux` 25/25, `dil` 30/30, `arayuz` 36/36).
  - ✅ **4'lü görsel stil + FPS kıyaslaması (`--test=style_ab`, `progress/polish/style_ab/compare_4way.png`):** varsayılan görsel tarza dokunulmadı; RTX 2070 SUPER 1600×900 VSync kapalı 120 kare ort.: (1) Mevcut PBR `112,0 FPS` / `8,93 ms`, (2) Yumuşak Stilize Ramp + Depth Outline `118,4 FPS` / `8,44 ms` (`-0,49 ms`), (3) Hafif Painterly Kuwahara r=2 + Depth Outline `106,8 FPS` / `9,36 ms` (`+0,43 ms`), (4) Hafif Doku Yumuşatma (post-process yok) `109,2 FPS` / `9,16 ms` (`+0,23 ms`). 👤 Stil seçimi sahibin onayını bekliyor.
  - ✅ **Kabaran ekin yeme düzeltmesi (`#128`):** `CreatureDef.EatSeconds` varsayılanı `2.5f` yapıldı (`Zipzip.cs` koruma + Sim testi) — `zipzip` dışındaki 20+ Kabaran türünün tarlayı anında silmesi giderildi.
- **Tam regresyon (`tools/test.ps1 -BotTimeout 900` + `dil, creative, uiux`):** ✅ **46 / 46 PASS** (`build` 0w/0e, `sim` 938/938, `bench` 1000 gün `3,475 sn`, `bot`, `hayvan`, `savashayvan`, `buildtest` 95/95, `audio`, `world` `12,6 sn`, `explore`, `oyuk`, `server`, `steamsvc`, `nesne` 171/171, `ata4` 86/86, `boss`, `savas`, `camera` 73/73, `grip` 67/67, `vfx` 94/94, `dolap` 57/57, `arayuz` 36/36, `save` diff=0, `menu`, `tarim`, `creatures` 24/192, `latency`, `ekonomi` 109/109, `borsa` 25/25, `holding` 51/51, `kale` 50/50, `tasima` 39/39, `zincir`, `kabarma`, `kartlar`, `gece` 2545/2545, `ilerleme`, `savunma`, `vehicles` 34/34, `coop` 4p `1,009 mm`, `cip`, `input_kbm`, `input_pad`, `dil` 30/30, `creative` 32/32, `uiux` 25/25).
- **Taze Windows Release dışa aktarma (`F:\KabarmaExport\Kabarma.exe`):**
  - ✅ `Kabarma.exe` (`104,31 MB`) + `Kabarma.pck` (`1.727,25 MB`, PCK v4, `11.679` giriş: `67/67` `data/*.json`, `28/28` `locale/*.loc`, `5/5` `sockets.json`, `1/1` `nesne.json`, `282/282` `nesne` GLB, `2.567/2.567` MP3; toplam ~`1.916 MB`).
  - ✅ Dışa aktarılan `.exe` üzerinde **9/9 duman testi PASS**: `menu`, `world` (`12,39 sn` ≤ 15 sn), `audio`, `nesne` (`171/171`), `creatures` (`24/192`), `build` (`95/95`), `dil` (`30/30`), `creative` (`32/32`), `uiux` (`25/25`).
- **Açık / bekleyen:**
  - ⚠️ `anamayazincir` (sıfır-hile Bölüm 1–6 tam zincir botu): `anamaya` akışında sürüyor (Bölüm 1–2 geçti, Bölüm 3+ koşuyor).
  - 👤 **Sahibin onayını bekliyor:** 30 dk oynama (Creative Mod + normal oyun), kontrol/vuruş hissi, ses/müzik/Suna dinleme turu, varlık ölçüt 6–8, 4'lü görsel stil seçimi, RTX 2070S 1080p yüksek ≥ 90 FPS doğrulaması, `git push` ve M7 mağaza/yayın işleri.

### Durum (1 Aralık 2026): yeniden başlama

- **Kararlar:** CLAUDE.md "1 Aralık 2026 kararları" (sahibin kararı 26): Tripossible programıyla Tripo'nun üretebildiği her varlık üretilir; ElevenLabs serbest; kodlama akışları Opus medium, ayak işi Sonnet.
- **Akışlar:** dilcekisme, anamaya, canli, nesne, ses.
- **Engel (sahipte):** Tripo API anahtarı (`tripo doctor`: 401) ve `.env` içindeki ElevenLabs anahtarı (401) geçersiz. Yenilenene dek akışlar istem, manifest ve hat hazırlar, harcama yapmaz.
- **Varlık envanteri (main `1f80431`):** 47 `assets.json` satırının 44'ü yer tutucu, ama çoğunun gerçek .glb'si var. Kodla kurulan: 26 yaratığın 19'u ve 3 türün gövdesi, 6 Ata, 6 Azman, 5 Oyuk koruyucusu, 5 kule ve 4 tuzak (öteki 3+4 Blender betiği yer tutucusu), 6 aracın hepsi, 24 ekinin 23'ü, 174 yerleştirilebilirin yaklaşık 150'si. Kozmetik, Çapa başlığı ve Holding birimlerinin modeli denetlenmedi.

### Durum (19 Kasım 2026, öğlen): sahip çalışmayı haftaya kadar durdurdu

- **Yer:** main `ec84400`, origin'e push edildi. İki yarım iş origin'de ayrı dalda:
  - `wip/ana-maya-botu`: Ana Maya zincir botu, 1. bölüm.
  - `wip/dil-cekisme`: dil altyapısı, 10 dilde eşya adları, arayüz taşıma yarım. Çekişme'nin dört açığının düzeltmesi de burada; `coop` koşulmadı.
- **M4:** 13 akışın hepsi main'de. URETIM M4 kabulündeki adet ve RecipeGraph maddeleri tamam. Başlangıçtan Ana Maya'ya hediyesiz bot eksik: yalnız Ata Taşı'na yürüyen bot var, tamamı WIP dalında. Sahibin her biyomu 30 dk oynaması bekliyor.
- **M5:** sunucu, cekisme ve sekiz main'de. Opus bakışının bulduğu iki açık düzeltildi: yönetici kimliği ve devirde silinen çanta. Çekişme'nin on kuralı oyun yoluna yalnız WIP dalında bağlandı; haftaya ilk iş bu.
- **M6:** arayuz, ogretici, steam ve denge main'de, dil WIP. Ses, müzik ve Suna seslendirmesi Kredi kuyruğunda (ElevenLabs, sahibin onayı). Performans turu en sonda.
- **M7:** başlamadı. Mağaza, yayın ve demo işleri sahibin onayıyla.
- **Görünüş:** ana karakter Tripo'dan (insan biçimli iskelet). Yaratıkların, Ataların, istasyonların ve araçların çoğu hâlâ kodla yapılmış yer tutucu.
  - Homur pilotu hattı `pipeline/yaratik_rig.py` ile çalışıyor; tür başına yaklaşık 110 Tripo web kredisi, bakiye 1705.
  - Öncelik: Sinsi, Dallı, Hu, Bozuk, Fındıkçı, Vıcık, Tosun, Vrak; sonra Atalar.
- **Test düzeni:** akışlar yalnız `-Only build,sim` ve kendi Godot testlerini koşar. Tam koşu nöbetçi oturumun işi. Son tam koşuda bilinen kırmızı yok; `coop` yük altında ara ara sapıyor.
- **Haftalık kullanım:** durdurulurken yaklaşık %70.
### Durum (18 Kasım 2026, öğleden sonra)

- **M1:** main `9dd245a` sonrası. Teslimlerin çoğu main'de (Çapa elde, kemer ve Rust Üretim paneli, İnşa Planı, El Arabası iki elle, Suna'nın sesi, 75 ikon). Açık: `input_kbm`/`input_pad` testleri Taş Fırın ve Çivi adımında kırmızı (girdi); Taş Fırın ve ağaç modelleri (Tripo web, sahibin girişi); El Arabası LOD, çarpışma kabuğu ve rapor eski modeli anlatıyor, üçgen 14.747 > 14.000 (varlik); `kazma_isini_2` ~20 dB sessiz (ses); kapsül rampası pedin 0,4 m üstünde. 👤 his, 30 dk oynama, FPS, Megascans lisansı, ElevenLabs'teki 6 tasarlanmış ses.
- **Dışa aktarma:** Windows .NET şablonları kurulu; `export/Kabarma.zip` (353 MB, `2577bd8`) ayrı klasörde açılıp `--test=camera` 73/73 geçti.
- **M2:** akışların çoğu main'de (bcb5e4a). Kalan: kayit (12 commit dalda), hayvan, tarim; bot/input testleri `hasat` adımında kırmızı (tarim düzeltiyor). Kabul: 4 bot istemciyle senkron (`--test=coop` geçti), kayıt-yükleme farkı 0 (kayit), SimRunner T3 hedefi (ölçülmedi), 👤 sahip ve arkadaşı Steam'de 2 saat.
- **M3:** main'de (b64d3c4): savas, kabarma3, kartlar, savunma, gucler, holding, yolbulma, cip, oyuk, savas-hayvan. Kırmızı: `input_kbm`/`input_pad` (inceleniyor), `--test=world` (M4 biyom ilk iş). KS 10'da 200 düşman ~33 ms: Optimizasyon listesinde.
- **M4:** başladı (18 Kasım gece); akışlar CLAUDE.md "M4 akışları", aynı anda en çok 3, kimlikler `docs/kimlikler-m4.md`.

### M2 akışları

| Akış | Model | Durum |
|---|---|---|
| kayit | Opus high | dalda, main'e alınıyor |
| ortak | Opus high | main'de (2151474): coop ve steam testleri geçti → M3 yolbulma |
| yapi | Opus high | main'de (71e7aa5); bot `yukselt` adımı hasat yüzünden doğrulanmadı → M3 savunma |
| tarim | Opus medium | main'de; bot `hasat` kırığını düzeltiyor |
| hayvan | Opus medium | dalda, bitiyor → sonra M3 savas-hayvan |
| yaratik2 | Opus medium | main'de (68105e2) → M3 kabarma3 |
| boss | Opus medium | main'de (db010d2) → M3 savas |
| guc | Opus medium | main'de (96abc5c) → M3 gucler |
| zincir | Opus medium | main'de → M3 kartlar |
| ekonomi2 | Opus medium | main'de (51399ce) → M3 holding |
| ilerleme | Sonnet 5.5 | main'de (4b1c001) → M3 cip |
| dunya2 | Opus medium | main'de (79c94b1) → M3 oyuk |
| bitki | Opus medium | çizgi film ağaçlar → F:\Assets PBR ağaç ve bitki |
| girdi, varlik (M1) | — | main'de, arşivlendi |

### Kredi kuyruğu (sahibe tek listede sorulur)

| İstek | Hat | Adet | Tahmin | Durum |
|---|---|---|---|---|
| Suna M6 replikleri (ogretici), 12 adet, ElevenLabs, sahibin onayi. Kimlik, metin (TR ve EN) ve ton: `game/data/suna.json` `lines` (ornek: `tut_biyom_sis_korusu`, `tut_otomasyon_ilk`); dosya `assets/audio/voice/{dil}/{kimlik}.mp3` | ElevenLabs | 12 × 2 dil | — | sahibin onayi bekliyor (her kullanimda ayri onay; ses yokken altyazi calisir) |
| Ağaçlar (meşe, huş, turuncu, koru, ladin, çalı) | Tripo web | 7 iş + 1 yeniden doku | 405 | üretildi (18 Kasım). Ham dosyalar `.tools/tripo_web/agaclar/`; bitki oturumu hattan geçirip bağlıyor |
| Dalga 1: dev mantar, kütük, demir, reçine, güherçile, yuva, enkaz, oyuk ağzı | Tripo web | 8 iş + 1 yeniden doku | 460 | üretildi (18 Kasım). Ham dosyalar `.tools/tripo_web/dalga1/`, istemler `istemler.md`; bitki bağlıyor |
| Homur (yaratık denemesi) | Tripo web | 1 iş + iskelet | 55 + ? | model üretildi, iskelet ve yaratik2 doğrulaması bekliyor; öteki 6 tür ve Atalar bundan sonra |
| Taş Fırın, kuleler, tuzaklar, istasyonlar | Tripo web | — | — | sırada. Hareketli parçası olanlar (kule başı, kapak, mancınık kolu) önce parçalama planı ister |

### İstasyon işlevleri: sonraki akışlara bırakılanlar (tasima, 19 Kasım 2026; `automation.json` `functions`, `AutomationTests`)

| İstasyon | İşlev (ICERIK §11) | Sonraki akış | Durum |
|---|---|---|---|
| Kabartma Odası | tek kareyi ya da hayvanı gündüz kabartır (50 Maya, 800 W) | gece4 | ✅ tamamlandı (`Director.KabartmaOdasi.cs`, `NetSync.SwellRoom.cs`, `SwellRoom.cs`, `research.json` 800 W) |
| Zeplin Hangarı | Zeplin üretimi | arac | ✅ tamamlandı (`recipes.json` `zeplin`, `Director.Vehicles.cs`, `automation.json` `recipes`) |
| Mutfak, Aşı Tezgâhı | T2–T6 yemek; gen aktarma | tarim4 | ✅ tamamlandı (`recipes.json` 18 yemek + `automation.json` `recipes`; `Director.Asi.cs`, `NetSync.Stations.cs`, `Farm.Graft`; 15 yemek etkisi, 12/12 üye pasifi ve 42/42 iş emri ölçüsü verifier Batch 3–4B'de bağlandı) |

Kale açıkları: ✅ kapı varyantları (`celik_kapi`, `cift_kanat_kapi`, `garaj_kapisi`, `tavan_kapagi`) ve `el_merdiveni` etkileşim/çarpışma/FlowField/Save/Net ile bağlandı; ✅ `gardirop` (Dolap menüsü) ve `harita_masasi` (Harita paneli) bağlandı; ✅ `Havan Kulesi` kabarık Fındık gülle yüklemesi ve `DefenseSystem` uçan/Kabaran/Azman hedeflemesi bağlandı; ✅ Cam (sera) yapı kiti (`cam_duvar`, `cam_kapi`, `cam_zemin`, `cam_cati`) çelik çerçeve + saydam sera camı olarak `pipeline/build_kit_cam.py` ile üretilip `game/assets/models/build/cam/` altına bağlandı (sahibin görsel onayı bekliyor). Kalan görsel iş: henüz Tripo kuyruğundaki yerleşebilir modelleri (`nesne` akışı).

Kabul akışı: ✅ `rawSources` `pending:biyom` ve `pending:ata4` sıfırlandı (`AutomationTests.Raw_sources_need_an_in_game_producer_and_none_is_pending` yeşil), `zengin_yatak` POI düğümleri `biomes.json` ve `Station.Automation.cs` `DrillPoi` ile bağlandı.

### Optimizasyon listesi ve dışa aktarma (2 Aralık 2026, verifier Batch 5)

| Bulgu | Nerede | Durum / Not |
|---|---|---|
| KS 10'da 200 düşmanla kare ~33 ms (bütçe üstü) | `game/shaders/swell_tex.gdshader`, `Swellable.cs`, `Zipzip.cs`, `WildSwarm.cs` | ✅ Kod tarafı iyileştirildi: aynı türün tüm örnekleri tek paylaşılan `ShaderMaterial` kullanır; canlı parametreler (`swell_params`, `swell_motion`, `swell_tint`) `instance uniform` ile yalnızca değer değiştiğinde yazılır (`creatures`, `vfx`, `kabarma`, `tarim` yeşil). 👤 RTX 2070S 1080p ≥ 90 FPS sahibin onayını bekliyor. |
| `Capa.HeadNames` her çağrıda 14 öğelik dizi kuruyor (HUD dahil) | `game/scripts/actors/Capa.cs` | ✅ `Loc.Changed` ile önbelleğe alındı (`dil` 30/30 yeşil). |
| 1800 m dünyada kurulum ~16 → ~40 sn (başsız `--test=world`); TEKNIK §10 ≤ 15 sn hedefi | `World.cs`, `World.Ground.cs`, `World.Biomes.cs`, `World.Water.cs`, `World.Decor.cs`, `BiomeMap.cs` | ✅ Paralel yükseklik/zemin/biyom kurulumu + `BiomeMap` önbellekli dilim dizinleri + 50 m parça başına tek `StaticBody3D` dekor çarpışması: `--test=world` **38,95 sn → 12,68 sn** (başsız debug) ve dışa aktarılan Release sürümde **9,58 sn** (≤ 15 sn hedefi geçti). |
| Windows dışa aktarma (`export_presets.cfg`) | `game/export_presets.cfg` → `F:\KabarmaExport\Kabarma.exe` | ✅ `include_filter` tüm 5 yapı kitinin `build/*/sockets.json` ve `nesne/nesne.json` dosyalarını kapsayacak biçimde düzeltildi; `Kabarma.pck` (8.195 giriş: 67/67 `data/*.json`, 27/27 `locale/*.loc`, 5/5 `sockets.json`, `nesne.json`) doğrulandı ve dışa aktarılan `.exe` üzerinden `audio`, `nesne`, `build` (95/95), `world` (9,58 sn), `camera` (73/73) geçti. 👤 Görsel/his/30 dk oynama ve RTX 2070S FPS sahibin onayını bekliyor. |

## 17 Kasım 2026, akşam: M1 eksik denetimi

Dokuz ayrı denetim, M1 teslim listesinin (URETIM §6 M1) her satırını ve açık M0 denemelerini belgelere karşı kodla, veriyle ve kanıtla karşılaştırdı. Kod değişmedi. Bu kayıt o denetimin özetidir.

### Temel

- Commit `3857464`: önceki çalışanın yarım işi (PlayerRig, ragdoll, odun ve barınak adımları) + Genex CLI kurulumu (`@genex-ai/cli-demo` 1.43.4, URETIM §2.1) + `CLAUDE.md` proje kuralları.
- ✅ Derleme temiz. Sim testleri 11/11. Bot baştan sona `RESULT ok credits=210 eggs=1 kills=21 cards=3 maya=48 stations=3 harvests=4`.
- ✅ Temiz bir worktree'de derleme, 16 sn içe aktarma ve bot `RESULT ok`. Git'e girmeyen `game/assets/genex/` ve `.env` oyun için gerekmiyor.
- Bakiye: Tripo API 320 · Genex 2 (23 Kasım'da 200'e dolar) · Tripo web görülemedi (tarayıcıda oturum yok).

### M0 denemeleri (URETIM §2.3)

| # | Deneme | Durum | Not |
|---|---|---|---|
| 1 | Üç statik varlık | ⚠️ | Ağaç betik ölçütlerinden geçiyor; kaya (13) ve kova (83 manifold dışı kenar) ölçüt 4'te kalıyor. Ölçüt 6–8 puanlanmadı. |
| 2 | Taş Fırın parçaları | ⚠️ | Kapak açılıyor; dosyada `chimney`/`panel` düğümü yok, baca hareketi çalışmıyor. `--rename` ile yeniden işlenecek (0 kredi). |
| 3 | Oyuncu + klipler | ⚠️ | Kol IK kodu var, görüntüyle doğrulanmadı. `player.glb` içindeki 15 klibin 8'i boş (birleştirme hatası); yürürken `crouch_walk` seçiliyor. |
| 4 | Pofuduk, Gıdak | ❌ | Kodla yazılan poz kütüphanesi yok; Gıdak'ın iskeleti yok; Gıdak ve Pofuduk ortak şişme shader'ını kullanmıyor. |
| 5 | 10 ses + 1 döngü | ⚠️ 👤 | 12 dosya var; betikli denetim betiği yok; dinleme turu sahibinde. |
| 6 | 1 müzik, 3 katman | ⚠️ 👤 | Tek katman; katman ayrıştırma denenmedi. |
| 7 | Suna sesi | ❌ 👤 | ElevenLabs her kullanımda sahibin onayını istiyor. |

TEKNIK §1.2'nin sekiz adımı: Steam, ağ senkronu, Blender, sürü ✅ (deneme düzeyinde). Windows dışa aktarımı denenmedi (`export_presets.cfg` yok). 1.000 oyun günü kıyaslaması yok.

### M1 teslim listesi

| Teslim | Durum | Ana eksikler |
|---|---|---|
| 12 altın varlık ve stil föyü | ⚠️ 👤 | 13 rapordan 12'si betik ölçütünde kalıyor; ölçüt 6–8 puanı ve sahibin onayı yok; LOD, çarpışma kabuğu, ikon, varlık kartı adımları hatta yok; El Arabası oyunda kullanılmıyor; yer tutucu işareti `data/` içinde yok. |
| Arazi, gökyüzü, sis, su; 8 bitki, 4 kaya | ⚠️ | Su yok. Dünya 160 m (hedef 300 m). Parası ödenmiş 9 Tripo modeli (6 bitki, 3 kaya) içe aktarılmadı ve yalnızca git dışı `.tools/` içinde. Ay, bulut, yıldız, rüzgâr salınımı, `biomes.json` yok. |
| Oyuncu: 53 klip, IK ve yay, ragdoll, vizör | ⚠️ | 4 klip çalışıyor, 5 ücretli klip boş, 41 klip yok. Ayak IK, gövde dönüşü, çanta salınımı yok. Ragdoll'da Çapa havada kalıyor, kalkış yok. Vizör ifadeleri hiç yok. |
| Çapa: 6 iş başlığı, Tırpan, Çivi; vuruş hissi; F1 paneli | ⚠️ | Vuruş duraklaması kodda yazılanın yaklaşık 10 katı sürüyor (hata). 50 ms gecikme ölçümü yalnız silahlarda ve otomatik değil. Çivi tam otomatik ateşliyor. F1 paneli 4 sürgü, kaydetmiyor. Birçok sayı kodda. |
| Gıdak ve Zıpzıp, normal ve kabarmış | ⚠️ | Poz kütüphanesi yok; Zıpzıp 8 klibin 4'ü; ağıl yok; çit düşmanı durdurmuyor; tekme yere yapışık, "çitin üstünden" yok; oyunda normal Zıpzıp görünmüyor. |
| Ahşap yapı seti, 6 yerleştirilebilir, Ocak | ⚠️ | 26 şeklin hepsi var; 13'ünün oturması test edilmedi. 6 yerleştirilebilirin hiçbiri yok. Kapılar açılmıyor, söküm yok. |
| Şalgam tarlası | ✅ | Küçük kurallar eksik: eğim sınırı, kalite çarpanları, kabarık ürünün sönmesi. |
| Tezgâh, Taş Fırın, Paketleme, Kargo Rampası, El Arabası | ⚠️ | El Arabası'nın oynanışı yok. Kasa fiziksel yük değil; rampa ödemeyi anında yapıyor. Maliyet ve tarifler ICERIK §20'den sapıyor. |
| İlk gece: Küçük Kabarma, 10 kart, hasar sayıları, Hasat Raporu | ⚠️ | Çevik ve Mıknatıs oyunda etkisiz. Kart etkileri şafakta sıfırlanmıyor (hata). İlk kart Çatal değil, rastgele. |
| HUD, envanter, Defter'in ilk sayfası | ⚠️ | Dayanıklılık ve pusula yok; envanter metin menüsü; Defter ekranı ve iş emri verisi yok. |
| 60 ses, 2 müzik, Suna'dan 30 replik | ❌ 👤 | 12 ses (tek sürüm), 1 müzik (tek katman), 0 seslendirme. Ses kanalları, telsiz süzgeci, denetim betiği yok. |

PLAN §1.4 ilk 10 dakika: Kapak açılışı, ağıl, çit hücumu, çitin üstünden tekme, Çapa çatırtısı ve ilk kart Çatal eksik. Tezgâh gecenin sonrasına kaymış.

### M1 kabul ölçütleri

| Ölçüt | Durum |
|---|---|
| İlk 10 dakika botla hatasız | ✅ (bot girişi oyuncu girdisini atlıyor) |
| İlk 10 dakika insan girdisiyle hatasız | ❌ Gerçek girdi sürücüsü yok; oyun koluyla bitirilemiyor (sağ çubukla bakış yok) |
| Bütün varlıklar sekiz ölçütten geçti | ❌ |
| 16 ekran görüntüsü (4 yer imi × 4 gün saati) | ❌ Araç yok |
| Girişten tepkiye ≤ 50 ms | ⚠️ 👤 Ölçüm var, otomatik kayıt yok |
| RTX 2070S, 1080p yüksek, ≥ 90 FPS | 👤 Ölçüm aracı yok; "yüksek" ön ayarı tanımsız |
| Sahip 30 dakika oynar, iki "evet" | 👤 |

### PLAN §7.2 notu

Ortak oyun (koşul 4) ve kayıt (koşul 5) M2 teslimidir. M1'deki hiçbir özellik bu iki koşulu karşılayamaz; raporlarda "M2'de" yazılır.

### Sıradaki

1. Dikiş refaktörü: sıcak dosyaları partial dosyalara bölmek, bot adım kaydı, olay yolu, veri bölme, tek test koşucusu ve gerçek çıkış kodları. Davranış değişmez.
2. Belge kararları: M1'de belgelerin sustuğu yerler (6 yerleştirilebilir, 3 yemek, 60 ses listesi, 4 gün saati ve yer imleri, kartlar, başlık kapsamı) ve eskimiş bilgiler.
3. Ardından dokuz paralel akış: dünya, varlık hattı, oyuncu, Çapa ve his, yaratıklar, yapı-tarla-istasyon, gece-HUD-ilk 10 dakika, teknik ve girdi, ses kodu. Kredi gerektiren üretim sahibin onayıyla ayrıca yapılır.

- 2026-11-19 oyuncu2: yeni oyuncu modeli (Tripo, Mixamo iskeleti) player.glb; govde ~13,6k + canta 3k ucgen (butce 8k: optimizasyon listesine). Klipler Meshy'den yeniden hedeflendi; ayrinti game/assets/models/player/README.md.

- 2026-11-19 dolap: 12 uye tipi (pasifler: members.json liveKeys baglananlar), 72 kozmetik (kodla cizilen kask, vizor yuzu, tulum deseni golgelendiricisi, canta susu, Capa kaplamasi, jest klibi), karakter dosyasinda kayit, K dolap menusu, ortak oyunda gorunum. Canta artik gogse agirlikli ayri mesh (Godot kemik-cocugu yana kaydiriyordu).

- 2026-11-19 ilerleme4: 24 is emri zinciri (#13-24, #37-48; 36/48), olcu kaynaklari (9 bagli, 15 sistem bekliyor), zincir odulleri dolaba ve kartlara bagli, katalog (23 tohum, 36 kozmetik), cark kozmetik odulu.

- 2026-11-19 arayuz (M6): ayarlar sayfasi (arayuz boyu, renk korlugu suzgeci, sarsinti, altyazi ve boyu, tus atamalari), fotograf modu (P / Esc menusu), eski paneller tek Rust dilinde (UiPanels, Hud.Box). Renk korlugu: Machado tabanli daltonizasyon (gorsel dogrulama yalniz sahibin gozunde).

- 2026-11-19 ogretici (M6): data/suna.json (12 replik TR ve EN, ceviri anahtari suna.<kimlik>, ton), Director.Ogretici.cs (8 sistem tetikleyicisi, bir kez, kayitta saklanir), SayLine suna.json'a duser. Ses: Kredi kuyrugunda.
