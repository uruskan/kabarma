# Devir: nesne akışı (Tripo ile cansız varlıklar), 2 Aralık 2026

## Bitti (main'de)
- **Çalışma zamanı değişimi:** `game/scripts/world/NesneModels.cs`.
  - Önce koddaki yer tutucu kurulur. Sonra sabit meshleri, `res://assets/models/nesne/<id>/<id>.glb` ile değiştirilir.
  - Model yoksa kod gövdesi kalır.
  - Hareketli düğümler adları ve yerleri değişmeden korunur: `head`, `muzzle`, `plate`, `leaf_l`, `leaf_r`, `rotor`, `knob`, `bulb`, `lid`, `Wheel*`.
- **Kancalar (tek satır):** Placeables, Station.MakeVisual, PowerVisuals, VehicleBodies (gövde, teker, eklenti), FarmView (`ekin_<ekin>`), World.Decor/DecorLod/Resources (`Swap`), CosmeticView (`kask_`, `canta_`), Capa.HeadModel (`baslik_*`), Fx.FlyTo ve TransportView (`NesneModels.Items.cs`, 8 eşya ailesi).
- **Oyunda gerçek modelli:**
  - Kuleler (gövde + baş): alev, havan, lazer, maya_topu.
  - ark_bobini.
  - Tuzaklar: elektrikli_cit, mayin, yag_hendegi, dondurucu_puskurtucu.
  - Tekerler: teker_atv, teker_traktor, teker_yol.
- **Test:** `--test=nesne` (`tools/test.ps1 -Only nesne`).
  - Ayak izi sıkı denetlenir; boyda %25 pay var, basık yer tutucuda boy serbest.
  - Hareketli düğümler yerinde kalmalı.
  - Kanıt: `progress/varlik/nesne/`.

## Kalan (öncelik sırasıyla)
1. **Üretildi, işlenmedi:**
   - hava_yastikli/body, zeplin/body, romork, pulluk. Bunlar 5M üçgen ham dosya (pulluk 3 yerine 4 gövde verdi; kabul edildi).
   - traktor, kamyon, bicerdover ve cekirge gövdeleri. Bunlar segment işini bekler (aşağıya bak).
2. **Kuyrukta, üretilmedi (261 satır):** sıra `F:\KabarmaUretim\kuyruk\nesne.jsonl` içinde.
   - Grup 1: civi/sapan/sacma kuleleri; diken_tarlasi, yapiskan_zemin, firlatma_pedi (base+plate), cukur_kapagi (frame+leaf).
   - Grup 2: kalan araç eklentileri; 4 segment işi (cekirge, traktor, kamyon, bicerdover).
   - Grup 3: T1–T2 istasyon ve yerleştirilebilirler (79 parça; ruzgar_gulu ve hayvan_carki base+rotor).
   - Grup 4: T3–T6 istasyonlar (su_carki base+rotor).
   - Grup 5: 23 ekin ve korkuluk.
   - Grup 6: 14 Çapa başlığı.
   - Grup 7: 11 kask ve 12 çanta süsü.
   - Grup 8: 27 biyom süsü.
   - Grup 9: 8 eşya ailesi.
   - Manifestler: `pipeline/tripo/nesne_*.json`. Kuyruğa ekleme `python -I pipeline/tripo/nesne_queue.py` ile yapılır (yalnız eksik kimlikleri ekler).

## Nasıl sürdürülür
- **İşleme:** `python -I pipeline/nesne_process.py --jobs=2`.
  - Defterde `done` olan her işi bulur ve Blender `pipeline/clean_asset.py` ile işler. Blender'lar BelowNormal öncelikle koşar.
  - Ardından GLB dokuları dışarı alınır (`pipeline/glb_externalize.py`). Renk ve rm JPG, normal PNG olur; elle LOD yok, Godot üretir.
  - assets.json satırı ve `pipeline/tripo/ledger_nesne.jsonl` kopyası yazılır.
  - `--list` durum gösterir. Kimlik vermek o varlığı yeniden işler. `--rows` yalnız satırları yazar.
- **Doku boyu:** makine ve araç 1024, öteki 512. Üçgen tavanı: makine 12k, araç 16k.
- **Süre:** ham 2M dosya ~3 dk/parça, 5M dosya ~3,4 dk/parça.
- **Doğrulama:**
  - `& $G --headless --path game --import`, sonra `tools/test.ps1 -Only nesne`.
  - Görsel: `& $G --path game --audio-driver Dummy -- --test=lineup --lineup_only=nesne_<id>,... --lineup_tag=nesne`. Çıktı `progress/gorsel/model/nesne/` altına gelir; geçicidir, silinir.
  - **Import'u Blender çalışırken koşma:** yarım PNG `ERR_FILE_CORRUPT` verir.
- **Yerleştirme kuralları** (`NesneModels.Fit` ve `Upgrade`):
  - Tekdüze ölçek, XZ ortalı, tabana oturur.
  - Uzun yer tutucuda varsayılan yaw ile yaw+90'dan iyi oturanı seçilir.
  - Basık yer tutucuda boy en az 0,3 × en kabul edilir.
  - Kule başı gövdenin gerçek üstüne iner. Başın yönü `AutoYaw` ile bulunur: ince uç namludur.
  - Elle düzeltme: `game/assets/models/nesne/nesne.json`, varlık başına `yaw`, `scale`, `axis`, `hide[]`.
- **Segment:**
  - Segment işi bitince işleme `--parts` ile parçalı gövde üretir. Düz gövde, segment kuyrukta olduğu sürece atlanır.
  - Gövdedeki teker parçaları `DropBodyWheels` ile Wheel düğümlerine yakınlıkla atılır. Tekerler ayrı modeldir (`WheelOf`).
- **Biyom süsü:** `ayaz_cali` modeli gelince `biomes.json`'a satır eklenmeli (şu an yok).

## Açık hatalar ve riskler
- Segment çıktısının parça yapısı henüz görülmedi; `DropBodyWheels` parça konumuna dayanıyor.
- teker_atv 1024 ile işlendi, 512 olmalı. Yeniden işle: `python -I pipeline/nesne_process.py teker_atv` (kod sınıf kuralını düzeltirsen).
- Araç lineup'ı yalnız gövde modeli olan aracı gösterir (`NesneModels.Has`), bu yüzden yalnız tekerli araçlar orada henüz yok. Son koşu: `--test=nesne` n=13 ok, `vehicles` 34/34.
- Lineup koşusunda boş adlı bir düğüm için `set_name` hatası çıkıyor (zararsız görünüyor).
- elektrikli_cit modeli yer tutucudan küçük kalıyor (boy sınırlı); `nesne.json` `scale` ile büyütülebilir.
- Görünüş beğenisi sahibin onayını bekliyor.
