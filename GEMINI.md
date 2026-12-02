# Kabarma: Antigravity / Gemini ajanları için proje kuralları

Bu dosya Antigravity'nin her konuşmada kendiliğinden yüklediği kural dosyasıdır. Proje 2 Aralık 2026'ya kadar Claude Code oturumlarıyla geliştirildi; sahip işi Antigravity'de sürdürüyor.

## Öncelik

1. **Sahibin kuralları önce gelir.** Bu dosya, `CLAUDE.md` ve `docs/KARARLAR.md`, `AGENTS.md` içindeki Genex sözleşmesiyle çeliştiği yerde **geçerlidir**.
2. **Genex madde 4 bu projede geçersizdir.** O madde "izin sormadan üret" der. Genex kredisi sahibin açık onayı olmadan harcanmaz.
3. **Genex madde 1 aynen geçerlidir:** sahibin dosyasını silme, taşıma, üzerine yazma.
4. **Claude'a özgü araç adları.** `CLAUDE.md` içinde Claude'a özgü araç adları geçer: Agent aracı, "Sonnet alt ajanı", "Opus medium", advisor, `start_session`. Bunları Antigravity karşılığıyla oku:
   - "Opus" = zor kod ve tasarım işi için güçlü model.
   - "Sonnet alt ajanı" = ayak işi için daha hafif model ya da ayrı bir ajan.
   - Oturum = Antigravity'de ayrı bir ajan konuşması, ayrı bir worktree'de.

## İlk iş: okuma sırası

1. `docs/DEVIR.md`: devir anındaki durum, akışlar, açık işler, nasıl devam edilir.
2. `docs/KARARLAR.md`: sahibin sözlü kararları ve pahalıya öğrenilmiş dersler.
3. `CLAUDE.md`: tamamı. İçinde akış tabloları, dosya sahiplikleri ve bağlanma notları var (ağ, kayıt, akış alanı, Kabarma, Ata, efekt, Holding, Çekişme, dost ateşi, dil, sunucu, Steam).
4. Kendi işinin `docs/devir/<akış>.md` notu.
5. Belgeler tek kaynaktır: `docs/PLAN.md` (buradan başla), `GDD.md`, `ICERIK.md`, `SANAT-SES.md`, `TEKNIK.md`, `URETIM.md`, `docs/stil/README.md`, `docs/PROGRESS.md`.

## Çekirdek kurallar

- **Sıra:** önce belge, sonra veri, sonra kod. Belgeyle çelişen bir şey gerekiyorsa koda geçmeden dur ve raporla.
- **Kurallar ve sayılar:**
  - Kurallar motordan bağımsız `src/Kabarma.Sim` içinde yazılır ve test edilir.
  - Sayılar `game/data/*.json` içinde durur; kodda sihirli sayı olmaz.
  - `Sim`'e giren her durum düz ve serileştirilebilir olur, kayda ve ağa bağlanır (TEKNIK §9, CLAUDE.md "Kayıt sözleşmesi" ve "Ortak oyuna bağlanma").
- **Sormadan ilerle.** Sahip sonda oynar ve düzeltme ister. Yalnız şunlar sorulur:
  - `git push`, yayın ve mağaza işleri;
  - sahibin dosyasını silmek;
  - Genex kredisi.

  Tripo web ve ElevenLabs web harcaması önceden onaylıdır; akış payları `F:\KabarmaUretim\bakiye.md` dosyasındadır.
- **"Bitti" tanımı:** PLAN §7.2. Sahibin yargısına kalan maddeler (his, dinleme, 30 dakika oynama, RTX 2070S FPS) asla "geçti" yazılmaz; "sahibin onayını bekliyor" yazılır.
- **Yer tutucular:** `data/assets.json` içinde işaretlenir (URETIM §3).

## Paralel çalışma ve git

- **Her ajan kendi git worktree'sinde ve dalında çalışır.** Disk için worktree'yi F:'de aç:
  `git worktree add F:\kabarma-wt\<akış> -b ag/<akış> main`. Yeni worktree'de ilk iş Godot içe aktarmasıdır (aşağıda).
- **Ana çalışma kopyası main'i detached tutar.** `C:\Users\uruskan\Documents\GitHub\kabarma` içinde `git checkout main` yapılmaz; tazelemek için `git checkout --detach main`.
- **Main'e alma:**
  - İşe başlarken main'i kendi dalına birleştir.
  - Sağlam bir noktada, her şey commit edilmişken `powershell -NoProfile -ExecutionPolicy Bypass -File tools/integrate.ps1` koş. Betik main'i birleştirir, derleme ve Sim testlerini koşar, main'i atomik olarak ilerletir. Çatışmayı akış kendisi çözer.
  - Yalnız belge değiştiyse `-SkipTests` kullanılabilir.
- **Dosya sahipliği:** `CLAUDE.md` tablolarında. Başka akışın dosyasına yalnız küçük, yerel değişiklik yapılır ve raporda sayılır.
- **Ortak noktalar yalnız satır eklenerek değişir:** `Bot` kurucusu, `WireScenario`, `Events.cs`, `ItemNames.cs`, `Main.Tests`, `tools/test.ps1`, `data/*.json` dizileri. Var olan satır yeniden düzenlenmez. Ortak kimlikler (`CLAUDE.md` ve `docs/kimlikler-m4.md`) yeniden adlandırılmaz.
- **Yeni iş yeni dosyaya:** partial class, yeni test dosyası, yeni veri dosyası, yeni `pipeline/*.py`.
- **Push yok.** origin'e push yalnız sahibin açık onayıyla.

## Test ve makine

- **Hafif test:** ara koşularda yalnız `tools/test.ps1 -Only build,sim` ve gerekirse kendi tek Godot testin. Tam `tools/test.ps1` main üzerinde nöbetçi işidir.
- **Godot sınırı:** aynı anda en çok 2 Godot çalışır (`test.ps1` uygular). Godot'u doğrudan yalnız ekran görüntüsü için ve tek başına aç. Bot ve Godot testlerinde `-BotTimeout 900`.
- **Otomatik koşular sessizdir** (`--test`, `--bot`, `--shots`). Sesi duymak gereken koşu `--ses` ekler.
- **Bot dürüst kalır:** kaynak oyun yolundan gelir; eşya verme, adım atlama yok.
- **`dotnet build -o <temp>` kullanma:** Godot'un DLL'ini bayat bırakır ve sonraki koşu eski kodu sınar.
- **Optimizasyon en sona:** ölçüm, profil, FPS ve stres koşusu yok. Aşan şeyi `docs/PROGRESS.md` "Optimizasyon listesi"ne bir satırla yaz.
- **Disk ve temizlik:**
  - C: dar; ham dosyalar F:'de kalır.
  - İş bitince geçici loglarını, TEMP worktree'lerini ve `__pycache__` klasörlerini sil.
  - Akış bitince her şey main'de olsun ve worktree'si kaldırılsın (`git worktree remove`).
- **Sahibin kaydına dokunma.** Testler ayrı kayıt yuvasında koşar.

## Komutlar (PowerShell)

- **Godot:** `$G = 'C:\Users\uruskan\Documents\GitHub\kabarma\.tools\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe'`. `.tools/` git'te yok; worktree'ler bu yolu kullanır.
- **İçe aktarma:** `& $G --headless --path game --import`
- **Derleme:** `dotnet build game/Kabarma.Game.csproj -nologo -v q`
- **Sim testleri:** `dotnet test src/Kabarma.Sim.Tests -nologo -v q`
- **Hepsi bir arada:** `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test.ps1 [-Only build,sim,...] [-BotTimeout 900]`
- **Tek Godot testi:** `& $G --headless --path game -- --test=<ad>`
- **Blender 5.3:** `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`; betikler `pipeline/` altında.

## Varlık üretimi

- **Tripo ve ElevenLabs:** her ikisi de web arayüzünden ve web kredisiyle sürülür; API kullanılmaz.
- **Kuyruk ve çıktılar:** git dışında, `F:\KabarmaUretim\` altında. Okunacak dosyalar:
  - `BENIOKU.md`: biçim;
  - `yonetim.md`: yönetim talimatları, en yenisi üstte;
  - `defter.jsonl`: defter;
  - `bakiye.md`: bakiye;
  - `SURUCU_tripo.md` ve `SURUCU_eleven.md`: arayüzü adım adım sürme kılavuzu.
- **İş akışı:** akışlar `kuyruk\<akış>.jsonl` dosyasına istek satırı ekler. Tarayıcıyı tek bir sürücü ajan sürer.
- **Asla yeniden gönderme.** Defterde `submitted` ya da `done` görünen bir kimlik yeniden üretilmez; yarım iş adresinden sürdürülür.
- **İndirilenler klasörü:** sahip aynı hesabı ve klasörü kullanıyor. Yalnız kendi başlattığın, adı ve boyutu doğrulanmış dosyayı F:'ye taşı.
- **Hat ve boyut:** oyuna giren model hattan geçer (`pipeline/clean_asset.py`, `pipeline/yaratik_rig.py`).
  - Varlık başına tek GLB, ~2–3 MB.
  - Doku GLB'nin yanında tek bir dış dosya olarak durur: makine, araç ve kulede 1K; küçük eşya, ekin ve kozmetikte 512.
  - Ayrı LOD dosyası yok.
  - Yeni model, yer tutucunun ayak izini, çarpışmasını ve etkileşim noktalarını korur.
- **Stil:**
  - İstem `docs/stil/README.md` stil cümlesiyle biter.
  - "toy-like", "cartoon", "big head", "cute chibi" yasak.
  - Dört ayaklı yeni canlılar B yoluyla yapılır: önce Tripo Image ile yandan bir referans görsel, sonra `image_to_3d` H3.5, sonra retopo ve iskelet.
  - Mevcut H3.1 canlılar kalır.
  - Stil kararında sahibe tam dizi gösterilir.
- **Tripo'ya gitmeyenler:** 112 parçalı yapı seti (Blender betiği), arazi, su ve gökyüzü shader'ları, efektler, arayüz ikonları, döşenen dokular (`F:\Assets`).
- **agy:** bir ajan `agy` CLI'ını başka bir ajan üzerinden sürmez; hesap yasağı riski var.
