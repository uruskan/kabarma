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
- **Oyunda (100% üretim tamamlandı, 2 Aralık 2026 — 0 yer tutucu):**
  - **548 / 548 SFX** (`ses.json full`: 100% `placeholder: false`, 2.183 varyant + M1/M0 dosyalarıyla toplam 2.375 SFX mp3, hepsi `.mp3.import` yan dosyalarıyla).
  - **144 / 144 Suna seslendirmesi** (TR 72 + EN 72; Filiz `PHNT5rJxxIZ4i7JkGLjC`, `eleven_v4`; 10 dilde `.loc` anahtarıyla bağlı, EN dışı 8 dil İngilizce Filiz sesini çalar; `suna.json` 20 öğretici + 22 Boss/Holding/Director/Tatbikat `voiceKeys` eksiksiz).
  - **32 / 32 ana müzik + 6 / 6 üs radyosu** (`music2` 0 yer tutucu; 48 müzik mp3):
    - 12 biyom gündüz/gece, `us_temasi`, `menu`, `safak_rapor`, 6 Ata, `azman`, `holding_baskin`, `kucuk_kabarma`, 6 stinger (`seviye`, `alaca`, `ata`, `basamak`, `safak`, `is_emri`);
    - **3 / 3 dinamik Kabarma 3-katman seti** (`kabarma` M1 + `kabarma_set2` 120 BPM + `kabarma_set3` 119.9 BPM; sıfır-fazlı tamamlayıcı 3-katman bölünmesi + BPM ayarı + çapraz dikiş, 9/9 katman `audio_qc` 0 KALDI);
    - **6 / 6 üs radyosu parçası** (`radyo_1..6`, 45 sn; 3B konumlu `RadioPlayer.cs` + `Director.Props.cs` `radyo` etkileşimi).
  - **Yeni kod bağlanmaları:** Holding baskın müziği (`music2.special.holding_baskin`, `AudioMix.HoldingRaidActive`/`ResolveFightKey`), 3-set Kabarma rotasyonu, `us_temasi` & tüm stinger olayları, Oyuk/göl/gece/hava ortam katmanları (`hava_*`, `oyuk_ortam`, `ortam_gol_kiyisi`, `gece_ortam`), araç/el arabası/bant/drone/teleferik döngüleri (`Foley.Vehicles.cs`), `RadioPlayer.cs`, `lines_ses.loc` 10-dil yerelleştirme.
  - Hepsi `audio_qc` denetiminden geçti (0 KALDI). Kayıt: `progress/varlik/ses/alindi.json`, raporlar `progress/varlik/ses/qc_*.md`, lisans `pipeline/licenses.md`.
- **Testler:** Godot `--import` exit=0, `build` PASS, `sim` PASS, `--test=audio` PASS (`sounds=60 playable=60 full=548/548 layers_loaded=3/3 kabarma_sets=3 music2=36/36 radio=6/6 day_music=yes voices=84/84`), `dil` PASS (30/30).

## Kalan

- Üretim kuyruğu (`F:\KabarmaUretim\kuyruk\ses.jsonl`, 672 satır) **672 / 672 tamamlandı** (0 bekleyen SFX, 0 bekleyen müzik, 0 bekleyen TTS).
- Kalan tek madde sahibin öznel değerlendirmesidir (aşağıda "Açık konular").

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

## Açık konular (sahibin onayını bekliyor)

- **Dinleme, denge ve his (PLAN §7.2):** Tüm SFX, 32 müzik, 6 üs radyosu ve 144 Suna kaydı betikli `audio_qc` ve `--test=audio` denetiminden 0 KALDI ile geçti; kulak yargısı, müzik/efekt/Suna dengesi ve arayüz yönlendirmelerinin oynanıştaki hissi **sahibin onayını bekliyor**.
- İsteğe bağlı genişletme: SANAT-SES'teki uzun vadeli ~700 replik/dil Suna genişlemesi (metinleri henüz yazılmadı; çekirdek 72 replik × 2 dil eksiksiz).
