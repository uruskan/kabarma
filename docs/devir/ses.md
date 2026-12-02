# Devir: ses akışı (2 Aralık 2026)

ElevenLabs web ile oyunun bütün sesi: SFX, müzik ve Suna. Üretimi `uretim-ses` oturumu sahibin Brave tarayıcısında yaptı. Bu akış istek yazdı, gelen dosyayı denetledi ve oyuna bağladı.

## Biten

- **Altyapı (main'de):**
  - `game/data/ses.json`: 548 sesin tam listesi (M1'in 60 sesi `audio.json`'da kalır), çağrı noktası yönlendirmeleri (`routes`), efekt→ses (`vfx`), yaratık rolleri (`wild`), biyom zeminleri (`surfaces`), müzik durumları (`music2`).
  - Kod:
    - `Sfx.Routes.cs`: `CallerFilePath`/`CallerMemberName` ile yedek `place/hit/pickup` yerine doğru ses; `@vfx` efekt sesiyle çakışmayı önler.
    - `Vfx.Play` → `Sfx.FromVfx`.
    - `Sfx.Events.cs`: yaratık, Ata, Azman ve Holding olayları.
    - `Foley.cs`: biyoma göre adım, yabani bekleme sesi, makine döngüsü ve bitti sesi.
    - `MusicDirector.States.cs`: biyom gündüz/gece, Ata/Azman/küçük gece parçası, şafak, stinger, biyom ortamı, menü müziği.
  - Dosyası gelmeyen ses eski yedeğine düşer ya da susar; oyun hep çalışır.
- **Oyunda:**
  - 357 SFX işi (çoğu 4 çeşitleme, `game/assets/audio/sfx/<id>_<n>.mp3`, toplam 1614 mp3).
  - Suna'nın 23 öğretici repliği (TR 11 + EN 12, `voice/<dil>/<kimlik>.mp3`).
  - Hepsi `audio_qc` denetiminden geçti. Kayıt: `progress/varlik/ses/alindi.json`, raporlar `progress/varlik/ses/qc_*.md`, lisans `pipeline/licenses.md`.
- **Testler:** derleme ve Sim 906/906 yeşil, `--test=audio` yeşil. Sim'deki `AudioFullTests` yönlendirme ve eşlemelerin geçerliliğini sınar.

## Kalan (sırayla)

1. **191 SFX** kuyrukta, üretilmedi. Kalanlar 4. gruptan sonrası: kalan makine döngüleri, güç/sinyal, taşıma, araçlar ve eklentiler, ortam (6 biyom × gündüz/gece, hava), tarım, yapı, Kabarma, şamata, arayüz.
   - Ayrıca 0,4 sn istenen 5 iş (`dugme`, `adim_tas`, `adim_kum`, `adim_kar`, `adim_camur`): 0,5 sn ile onaylandı, üretilmedi.
2. **32 müzik** (`ses/muzik_*/music`, öncelik 70), hiç üretilmedi:
   - 12 biyom (6 × gündüz/gece), üs, menü, şafak;
   - 2 Kabarma seti (`stems: true`; web stem vermiyorsa atlanır, katmanlar başka yolla tasarlanmalı);
   - 6 Ata, azman, Holding baskını, küçük Kabarma, 6 stinger.
   - Dosya gelince `MusicDirector` `ses.json` `music2` yolundan kendiliğinden çalar.
3. **Suna:** `ses/suna_tr_tut_biyom_ayaz_yaylasi/tts2` (ilk kayıtta metin yanlış yazıldı, onaylı, üretilmedi).
   - SANAT-SES'teki ~700 replik/dil hedefinin metni yok. Metin önce yazılmalı (öğretici/dil işi), sonra kuyruğa.

Kuyruk: `F:\KabarmaUretim\kuyruk\ses.jsonl` (606 satır). Alınmayan 224 satırı bulmak için kuyruktaki kimlikleri `alindi.json` anahtarlarıyla karşılaştır.

## Sürdürme

- **Kuyruğa ekleme:** `python -I pipeline/ses_katalog.py queue --batch N` (var olan kimlik atlanır; istemler ve liste `ses_katalog.py`'de).
- **Listeyi yenileme:** `python -I pipeline/ses_katalog.py json` (`ses.json` `full` ve `music2`'yi yeniden yazar, alınmış satırların `placeholder/source` alanını korur).
- **Gelenleri alma:** `python -I pipeline/ses_al.py`. Defterdeki `done` işleri alır:
  - mp3'e çevirir, `pipeline/audio_qc.py` ile denetler, düzeltilebileni düzeltir (sessizlik, tepe, döngü dikişi);
  - `game/assets/audio/` altına koyar, `ses.json`'da `placeholder:false, source:"elevenlabs-web"` yapar;
  - hiç dosyası geçmeyen iş için kuyruğa `retry` satırı yazar, lisans satırı ekler. Tekrar koşulabilir.
- **Tüm klasörü denetleme:** `python -I pipeline/audio_qc.py --out progress/varlik/ses --report-only`.
- **Kurallar:**
  - ElevenLabs web SFX en kısa 0,5 sn; daha kısası 0,5 sn üretilir, son sessizliği QC kırpar.
  - Son sessizlik sınırı SFX'te 0,25 sn: birkaç çeşitleme 0,25–0,27 sn ile elendi; o sesler 3 çeşitlemeyle kaldı.
  - Yeni kimlik `audio.json`'a değil `ses.json` `full`'a gelir. M1'in 60 sesi `audio.json`'da kalır (`AudioTests` 60 sayar).
  - Ses dosyası adı `sfx/<id>_<n>.mp3`; bağlamak için `routes`/`vfx`/`wild` satırı ya da `Sfx.PlayIf("<id>")`.
- **Suna:** kütüphane sesi Filiz (`PHNT5rJxxIZ4i7JkGLjC`, eleven_v4; sahibin 18 Kasım kararı). Yeni ses tasarlanmaz.

## Açık konular

- Boss ve Holding kodundaki düz `Hud.Say("...")` ipuçlarının kimliği yok, seslendirilmedi (dil akışı anahtara taşıyınca kuyruğa girer).
- Holding baskın müziği için oyunda bir durum kancası yok; `music2.special.holding_baskin` bağlı değil.
- Kabarma set 2/3 katmanları stem gerektirir; yoksa M1 katmanları sürer.
- Dinleme ve beğeni: sahibin onayını bekliyor. Yönlendirmelerin hissi (hangi menüde hangi tık) oynanarak denetlenmeli.
- Bu worktree'de `.godot/imported` yoktu; ses testindeki `layers=0/3 day_music=no` buna bağlı, kod hatası değil.
