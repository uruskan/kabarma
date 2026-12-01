# Devir: canli akışı (2 Aralık 2026)

Tripo ile bütün canlılar (yaratıklar, Atalar, Azmanlar, Oyuk koruyucuları, Holding). Dal `claude/canli-a77802`, iş main'de.

## Bitenler (oyunda, main'de)

- **22 yaratık (H3.1):** Sinsi A, Dallı, Hu, Vıcık, Bozuk, Fındıkçı, Vrak, Kıskaç, Tükürgen, Çızbız, Koşar, Kıvrık, Kızgın, Leşçi, Dehliz, Tosun, Ayaz Kurdu, Paytak, Billur, Hamurcuk. Bunlara sürü üyeleri (Çekirge, Vızvız, Sülük) ve Vızvız kovanı da dahil.
- **Atalar (H3.1):** Koca Pofuduk, Boynuzlu Dede (.2), Kurbağa Ağa (.2; kemik rolleri elle eşlendi), Buz Tosunu. Parçalar: Dede boynuzu ve kovanı, Ağa kesesi.
- **Azman Homur (H3.1).**
- **H3.5 insan biçimliler:** Köstebek Bey, Çamur Devi (sahip beğenmedi, aşağıya bkz.), beş Holding birimi.
- **Bu devirde dalda içe alınanlar** (son commit, main'e alındı): Azman Kızgın, Sürübaşı (H3.1), Çıyan Paşa baş, boğum, kuyruk.
- **Dokular:** her doku tek kopya, GLB'nin yanında dış dosya (`pipeline/glb_external.py`). Statiklerde ayrı LOD dosyası yok.
- **Kanıt:** yaratık dizisi `progress/varlik/canli/dizi_1..8.png`; kemik dökümleri `progress/varlik/canli/<id>/kemikler.json`.

## Sahibin kararları

- Var olan H3.1 yaratıklar **kalır**.
- **B yolu yalnız yeni canlılar için:** Tripo Image (Nano Banana, 0 kredi) yandan dört ayak görseli → H3.5 görselden 3B → retopo → rig. Görsel isteminin sonunda stil föyü cümlesi olur. "toy-like", "cartoon", "chibi" ve "big head" yazılmaz.
- **Köstebek Bey ve Çamur Devi yeniden yapılır.** Okunur yüz, bağlı uzuvlar ve A duruşu şart.
- **Açık soru:** Gıdak, Pofuduk ve Zıpzıp (M1) B ile yeniden yapılsın mı (`dizi_8.png`)? Karar gelene kadar kuyruğa yazılmaz.
- **agy (Antigravity CLI) ajandan çağrılmaz** (hesap riski).

## Kalan işler (öncelik sırasıyla)

1. **Sinsi B'yi oyuna al.** `F:\KabarmaUretim\tripo\canli\sinsi\canli__sinsi__export_v35img.glb`. `python pipeline/tripo/canli_import.py sinsi` en yeni export'u alır, bu da v35img olur. Ardından `tools/test.ps1 -Only creatures`: yön testinin verdiği "doğrusu N" değerini `creatures.json` `sinsi.rig.yaw`'a yaz.
2. **Kuyrukta, üretilmedi** (`F:\KabarmaUretim\kuyruk\canli.jsonl`):
   - `canli/kostebek_bey/{image,model,retopo,rig,anim_idle,anim_walk,anim_dig,anim_stun,export}.3`
   - `canli/camur_devi/{image,model,retopo,rig,anim_idle,anim_walk,anim_slam,anim_hit,export}.3`
   - `canli/azman_bozuk/{image,model,retopo,rig,export}.b`

   Atlanacaklar: öteki `.b` zincirleri ve `azman_bozuk/*_img`.

   Gelince `canli_import.py kostebek_bey camur_devi azman_bozuk`. Önce/sonra görüntüsü için `pipeline/lineup_render.py` + `lineup_sheet.py` kullan.
3. **Henüz içe alınmamış bitmiş parçalar:** `ana_maya`, `tosunu_buzul`, `azman_hamur` (statik; TABLE'da var).
4. **Üretilmedi:**
   - Grup 3 kalanları: `aga_nilufer`, `yarasa`, `ana_yarasa`, `kuvars_akrebi`, `buz_aynasi`.
   - Grup 5: oyuncunun 23 klibi ve 12 jest (`canli_queue.py --group 5`). Oyuncu klibi bağlama hattı (`player_anims.json`, `build_player_tripo.py`) tasarlanmadı.
5. **`data/assets.json`:** yeni modellerin satırları eklenmedi.

## Nasıl sürdürülür

- **Kuyruk:** `python pipeline/tripo/canli_queue.py --group N [--dry]`. Yalnız yeni id ekler; yeniden deneme yeni `rev` ister, id asla yeniden kullanılmaz. Durum `F:\KabarmaUretim\defter.jsonl`'dadır.
- **İçe alma:** `python pipeline/tripo/canli_import.py <id>...`. TABLE türleri:
  - `rig`/`atarig`/`azrig`: Tripo dört ayaklı, `yaratik_rig.py` + `map_tripo_quad`.
  - `bird`: `rig_bird.py`.
  - `body`/`azbody`: koddan gövde iskeleti, `rig_from_body.py`.
  - `human`: Mixamo, `yaratik_rig.py` + `rename_anims`.
  - `holding`: `holding_rig.py`.
  - `static`: `clean_asset.py --lods=`.

  Veri satırını kendisi yazar, sonra `glb_external` ve `ledger_canli.jsonl` adımlarını yapar.
- **Test:** `tools/test.ps1 -Only build,creatures|boss,ata4,oyuk,holding -BotTimeout 900`. Sonra `tools/integrate.ps1`.
- **Görsel denetim:** `blender -b -P pipeline/lineup_render.py -- liste.json` ve `python pipeline/lineup_sheet.py liste.json klasör`.
- **Kod bağlantıları:**
  - `CreatureModels` (`Fit`, `FitBox`, `MemberMesh`, `LoadRig`).
  - `AtaActor.Canli.cs` (`CanliBody`, `CanliPart`, `CanliAnim`).
  - `WildSwarm`, `AzmanActor`, `HoldingUnitActor`, `OyukGuardians*.cs`.
  - Model yoksa kod gövdesi kalır.

## Tuzaklar

- **Tripo dört ayaklı iskeleti:**
  - Adlar yanıltıcıdır (Kurbağa: kalça `0_Left_Limb_0`, baş `Spine_0`).
  - Ön bacak baş zincirinden çıkabilir.
  - Model dosyada dönük durabilir.
- **Yön:** yaw kestirimi güvenilmez. Yaratıkta testin "doğrusu" değerini, Ata ve Azman'da render'ı esas al.
  - Render'da model kameranın soluna (−Y) bakıyorsa yaw 0, +X'e bakıyorsa −90.
  - Mixamo yaratıkları +Z'ye bakar. Holding ve oyuncu −Z'ye bakar.
- **H3.5:** metinden dört ayaklıyı dik üretir. Kapı dik modeli retopo'dan önce eler; görsel yolu bu sorunu çözer.
- **Godot:**
  - ICC'li JPEG'i ve çok uzun görüntü adını açamaz (`glb_icc.py`, `short_image_names`).
  - Tripo AI klip adları istemin kendisidir; `rename_anims` düzeltir.
- **PowerShell:** 5.1'de `Get-Content | ConvertFrom-Json` UTF-8'i bozar. JSON'u Python'la yaz.
- **Kuyruk ve maliyet:**
  - uretim'e "bekle" mesajı geç ulaşabilir: Kızgın ve Sürübaşı bekletilemeden üretildi.
  - Eski id'yi skip ettir, yoksa çift harcanır.
- **Harcama:** canli payı 8.000; 2 Aralık'ta yaklaşık 5.000 harcanmıştı.

## Açık hatalar

- **ata4 "dovus bitince boy normale dondu":** Ana Maya'dan sonra oyuncu ölçeği normale dönmüyor. Kod gövdesiyle de kalıyor, yani modelden değil; ata4 sahibinin işi.
- **ata4 "isinma noktasinda soguk yok":** zamanlama yarışı. Boss'un icebreak saldırısı ısınma noktasındaki oyuncuya isabet ediyor; koşudan koşuya değişiyor.
- **Eksik roller:** Boynuzlu Dede ve Buz Tosunu'nda `ear_l` yok. Bozuk'ta kulak, kuyruk ve hörgüç yok. Leşçi'nin kuş ağırlıkları %9.6 yanlış bölgede.
- **ata4 değişken denetimler:** Buz Tosunu'nun "asama 3", "karin kesesi isiyor ve hedef" ve "kese kirilinca sersemledi" denetimleri de koşudan koşuya kalıyor; logda "ok" yazdıkları koşularda bile.
- **Azman Kızgın kemik eşlemesi zayıf:** yalnız sol arka bacak ve gövde bulundu, `spine` bir bacak kemiğine düştü. Yürüme klibi GLB'den oynar. Pozlu klipler için Kurbağa Ağa'daki gibi elle eşle (`progress/varlik/canli/azman_kizgin/kemikler.json`).
- **Çıyan statikleri:** baş ve boğum kalınlık ölçütünü az farkla geçemiyor (ince pay 0.024 ve 0.032, sınır 0.02).
- **Yarasa:** `OyukGuardians.cs` `yarasa`/`ana_yarasa` FitBox ve MemberMesh'te yaw 180 kullanıyor. Modeller gelince render'la doğrula (Köstebek'te bu değer yanlış çıkmıştı).
