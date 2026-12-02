# Devir: Claude Code'dan Antigravity'ye (2 Aralık 2026)

> **Bu dosya kimin için:** sahibin kararıyla geliştirme Google Antigravity / Gemini'de sürüyor. Bu dosya oraya geçen ajanın ilk okuyacağı yerdir.
> **Kurallar:** `GEMINI.md`, `CLAUDE.md`, `docs/KARARLAR.md`.
> **Akış notları:** her akışın ayrıntılı notu `docs/devir/<akış>.md` dosyasındadır; akışlar devirde kendileri yazdı.

## 1. Nerede kaldık

- **Kilometre taşları** (URETIM §6, sıra M1 → M7):
  - M1–M5 main'de.
  - M6 cila main'de: arayüz, öğretici, Steam, denge, 10 dil, Çekişme'nin oyun yoluna bağlanması, dost ateşi ve anahtarı.
  - Performans turu en sona bırakıldı.
  - M7 (mağaza, yayın) başlamadı; sahibin onayıyla yapılır.
- **M4 kabulünde eksik tek madde:** başlangıçtan Ana Maya'ya hediyesiz bot (`anamaya` akışı).
- **1 Aralık'tan beri asıl iş gerçek varlıklar.** Tripossible programıyla gelen Tripo kredisiyle bütün modeller Tripo'da üretiliyor. Ses, müzik ve Suna repliklerinin hepsi ElevenLabs'ta. Kodla kurulmuş yer tutucular tek tek gerçeğiyle değişiyor.
- **Son main:** `git log -1 main`. `docs/PROGRESS.md` en üstteki "Durum" bölümleri günlüktür.

## 2. Akışlar (devir anında)

| Akış | İşi | Durum | Not |
|---|---|---|---|
| canli | Tripo ile bütün canlılar: yaratıklar, Atalar, Azmanlar, Oyuk koruyucuları, Holding birimleri, oyuncu klipleri ve jestler | 22 yaratık H3.1; Atalar ve Azmanların çoğu oyunda; Holding birimleri H3.5. Kuyrukta: Köstebek Bey ve Çamur Devi `.3` yeniden yapımı, azman_bozuk `.b`, oyuncu klipleri ve jestler (~700 kredi), 3. grubun kalan parçaları | `docs/devir/canli.md` |
| nesne | Tripo ile cansız her şey: istasyon, kule, tuzak, araç, ekin, Çapa başlığı, kozmetik, eşya, biyom süsü | 5 kule ve 4 tuzak oyunda. Araç tekerleri işleniyor; gövdeler ayrık teker sürümlerini bekliyor | `docs/devir/nesne.md` |
| ses | ElevenLabs ile SFX, müzik, Suna | Yaratık SFX setlerinin çoğu main'de. Kalanlar: diğer SFX, 32 müzik parçası, Suna TR ve EN | `docs/devir/ses.md` |
| anamaya | M4 kabul botu: başlangıçtan Ana Maya'ya | Koşu 9 en uzağa gitti: yün 10, bakır 15/20. Bakır aşamasında Pofuduk beslenmediği için mutluluk sınırında durdu | `docs/devir/anamaya.md` |
| nobetci | main üzerinde tam `test.ps1` ve sahipsiz kırmızılar | İlk tam koşu yapıldı. Bilinen kırmızılar `--test=ata4` içinde (Ana Maya sonrası oyuncu boyu; Buz Tosunu ısınma noktası zamanlama yarışı) | `docs/devir/nobetci.md`, `progress/nobetci/` |
| uretim | Tarayıcı sürücüsü: Tripo web | Yeni iş göndermeden durdu | `F:\KabarmaUretim\SURUCU_tripo.md` |
| uretim-ses | Tarayıcı sürücüsü: ElevenLabs web | Yeni iş göndermeden durdu | `F:\KabarmaUretim\SURUCU_eleven.md` |

dilcekisme (Çekişme bağlantısı, 10 dil, dost ateşi) bitti ve arşivlendi.

## 3. Üretim hattı (`F:\KabarmaUretim`, git dışında)

- **İstek:** akış `kuyruk\<akış>.jsonl` dosyasına satır ekler. Biçim `BENIOKU.md` dosyasındadır: `id`, `tool` tripo|eleven, `kind`, `prompt`, `settings` (`model`, `image`…), `after`, `priority`.
- **Sürücü:** tarayıcıda üretir; çıktıyı `tripo\<akış>\<id>\` ya da `ses\<akış>\<id>\` altına koyar; `defter.jsonl` dosyasına yazar.
  - Yönetim talimatları `yonetim.md` dosyasındadır; en yenisi üstte, sürücü her 10 işte bir yeniden okur.
  - Bakiye ve paylar `bakiye.md` dosyasındadır.
- **Tek sürücü:** aynı anda bir Tripo sürücüsü ve bir ElevenLabs sürücüsü çalışır. Defterde `submitted` ya da `done` görünen kimlik asla yeniden gönderilmez.
- **Antigravity'de tarayıcı:** Tripo ve ElevenLabs hesaplarına sahip kendisi giriş yapar. Ajan parola ya da kod girmez, ödeme ekranına girmez.
- **Akışın kullandığı defter satırları** kaynak bilgisi olarak repoda `pipeline/tripo/ledger_<akış>.jsonl` dosyasına kopyalanır.

## 4. Bütçe (ayrıntı ve güncel değer: `F:\KabarmaUretim\bakiye.md`)

- **Tripo web:** başlangıç 26.735. 2 Aralık 02:10'da bakiye 20.300; harcamanın ~4.450'si canli'nin, ~1.500'ü nesne'nin. Devirde açık iş yok. Başlamamış onaylı işler: azman_bozuk `.b`, Köstebek ve Çamur `.3`. Paylar:
  - canli 8.000 (yaklaşık 5.000'i harcandı);
  - nesne 16.500;
  - yedek 2.235.

  H3.5 iş başı 60, retopo 35, iskelet 20, AI klip 20 kredi.
- **ElevenLabs web:** 2 Aralık 02:50'de yaklaşık 95.270. Akış tavanı yok; %10 yedek bırakılır.
  - Üretilen: yaklaşık 392 SFX ve 25 TTS işi. Dosyalar `F:\KabarmaUretim\ses\ses\` altında; ses akışı bunların bir kısmını henüz oyuna bağlamadı.
  - Kuyrukta açık kalan: 156 SFX, 32 müzik, 1 TTS (`tts2`, Ayaz Yaylası düzeltmesi).
- **Genex:** her harcama sahibin onayını ister.

## 5. Sahibin kararını bekleyenler

- **Gıdak ve Pofuduk:** M1'den kalma en oyuncaksı iki model, B ile yeniden yapılsın mı (~230 kredi)? Öneri: evet. Dizi: `progress/varlik/canli/dizi_8.png`.
- **Sahibin onayı gereken her şey:** yeni modellerin görünüşü, bütün sesler ve müzikler (dinleme), her biyomda 30 dakika oynama, RTX 2070S FPS (PLAN §7.2).
- **İzin gereken işler:** `git push`, yayın ve mağaza işleri.

## 6. Sıradaki işler (öncelik sırası)

1. **Varlık akışlarını bitir:** canli, nesne, ses ve sürücüler. Her akış kendi notundaki sırayı izler.
2. **Nöbetçi:** `ata4` kırmızılarını düzelt. Sonra main ilerledikçe tam `test.ps1`'i düzenli koş.
3. **anamaya:** Pofuduk'un bakır aşamasında beslenmesini ekle, sonra botu Ana Maya'ya kadar götür. Bu, M4 kabulünü kapatır.
4. **Kaba hata bakışı:** büyük birleştirmelerden sonra (nesne, ses, canli) ayrı bir ajan farkı kısaca okur.
5. **Performans turu:** en son yapılır. Liste `docs/PROGRESS.md` "Optimizasyon listesi"nde.
6. **M7:** sahibin onayıyla.

## 7. Antigravity'de nasıl devam edilir

- **Akış başına bir ajan.** Her ajan kendi worktree'sinde çalışır:
  `git worktree add F:\kabarma-wt\<akış> -b ag/<akış> main`, sonra `& $G --headless --path game --import`.
  Ajanın ilk mesajı: "`GEMINI.md`, `docs/DEVIR.md` ve `docs/devir/<akış>.md` oku; sen <akış> akışısın."
- **Aynı anda en çok 4–5 ajan.** Godot zaten en çok 2.
- **Main'e alma:** her ajan iş bitince ya da sağlam bir ara noktada `tools/integrate.ps1` koşar.
- **Eski Claude worktree'leri:** `.claude\worktrees\` altında duruyor. Akışlar işlerini commit edip main'e aldı. Bu klasörleri silmek sahibin kararıdır; silmeden önce `git -C <yol> status` ile kirli dosya olmadığına bakılır.
- **Claude hafızası:** sahibin kararları `docs/KARARLAR.md` dosyasına aktarıldı. Claude tarafındaki hafıza klasörü artık başvuru kaynağı değil.
