# Kabarma: sahibin kararları ve öğrenilen dersler

> **Kaynak:** Claude ana oturumunun hafıza dosyaları (`~/.claude/projects/.../memory/`), 2 Aralık 2026'da Antigravity'ye geçiş için repoya aktarıldı.
> **Öncelik:** CLAUDE.md ve bu dosya çelişirse daha yeni tarihli karar geçerlidir. Belgelerde (PLAN, GDD, ICERIK, SANAT-SES, TEKNIK, URETIM) yazanlar tek kaynaktır; burası yalnız sahibin sözlü kararlarını ve pahalıya öğrenilmiş dersleri toplar.

## Yönetim ve hız

- **Sahip sormadan ilerlenmesini istiyor (18 Kasım).** Kilometre taşları M2 → M7 sahibe "devam edeyim mi" diye sorulmadan yapılır; sahip sonda oynar ve düzeltme ister. Sahip, M1'den sonra durup soru sorulmasına kızdı.
- **Kod tabanı yöneticinindir (1 Aralık).** Sahip şöyle dedi: "This codebase is yours: what it's for and how it's built are your call." Tasarım ve mimari kararlarını yönetici ajan verir; iş akışlarda yürür.
- **Hâlâ sorulanlar:**
  - `git push`, yayın ve mağaza işleri;
  - sahibin dosyasını silmek;
  - Genex kredisi harcamak.

  Bunların dışında soru sorulmaz.
- **İçerik kısılmaz (19 Kasım).** PLAN'daki tam içerik kalır; tasarruf model seçiminden yapılır, kapsamdan değil.
- **Model kullanımı:** zor tasarım ve kod işinde güçlü model kullanılır. Test koşusu, log taraması, veri girişi, tarayıcı sürme, indirme ve dosya taşıma gibi ayak işleri daha hafif bir modele verilir. Sahip "medium" düzeyde kalitenin düşük kalmasından endişe ediyor; zor işte düşük efor kullanılmaz.
- **Kaba hata bakışı (19 Kasım).** Büyük bir akış main'e girince ayrı bir ajan farkı yalnız kaba hatalar için kısaca okur: çökme, eksik kayıt ya da ağ kancası, yanlış veri, belgeyle çelişki. Bu bakışta test koşulmaz, düzeltme yapılmaz; bulunanı akışın kendisi düzeltir.

## Test ve makine

- **Hafif test (18 Kasım).** Ara koşularda yalnız `tools/test.ps1 -Only build,sim` ve gerekirse ilgili tek Godot testi koşulur. Tam `test.ps1` (bot dahil) main üzerinde nöbetçi akışın işidir. Ekran görüntüsü en sonda bir kez alınır.
- **Makine (18 Kasım):** bilgisayar dondu ve disk doldu.
  - Aynı anda en çok 2 Godot çalışır (`KABARMA_GODOT_MAX`, `test.ps1` bunu uygular).
  - En çok 4–5 akış açık olur.
  - İş bitince worktree'ler, TEMP kopyaları, büyük loglar ve `__pycache__` silinir.
  - C: dardır; ham Tripo ve ses dosyaları F:'de kalır.
- **Optimizasyon en sona (18 Kasım).** Bütçe ölçümü, profil çıkarma, FPS ya da stres koşusu şimdi yapılmaz. Bütçeyi aşan şey `docs/PROGRESS.md` "Optimizasyon listesi"ne tek satır yazılır ve iş devam eder. Kararlar sektörün olağan yoluna göre verilir.
- **Otomatik koşular sessizdir.** Sahip çalışırken müzik dinliyor; sesi duymak gereken koşu `--ses` ekler.
- **Bot dürüst kalır.** Kaynak oyun yolundan gelir: eşya verilmez, adım atlanmaz. Gevşetilen her bot adımı rapora yazılır.
- **`dotnet build -o <temp>` ile tip denetimi yapma (2 Aralık).** Bu komut ortak `obj/` klasörünü günceller; ardından olağan derleme Godot'un `game/.godot/mono/temp/bin/Debug/Kabarma.Game.dll` dosyasını yenilemez. Bir sonraki bot koşusu eski kodu sınar (anamaya koşu 8 böyle boşa gitti). Bir koşuya güvenmeden önce DLL saatinin düzenlenen kaynaktan yeni olduğuna bak.

## Git ve birleştirme

- **Akış kendini main'e alır (karar 25, 18 Kasım).** Her akış kendi dalında çalışır ve `tools/integrate.ps1` ile main'e girer. Betik main'i birleştirir, derleme ve Sim testlerini koşar, main'i atomik olarak ilerletir.
- **Ana çalışma kopyası main'i detached tutar.** Orada `git checkout main` yapılmaz; tazelemek için `git checkout --detach main` kullanılır.
- **Push yalnız sahibin açık onayıyla.** origin: github.com/uruskan/kabarma.

## Oynanış ve görünüş kararları

- **Kamera (karar 21).** Birinci şahıs yok. V tuşu normal üçüncü şahıs ile Astroneer tarzı yakın omuz görünüşü arasında geçer; tekerlek normal modda yaklaştırır. Eldeki eşya el soketinde durur ve IK ile tutulur.
- **Çapa başlıkları (karar 20).** Başlıklar yalnız Q tekerleğiyle seçilir; 1–8 kemer seçimidir.
- **Arayüz:** Rust tarzı. Referans sahibin açık kaynak reposu github.com/uruskan/Hollow-Universe (hollow-orbit değil).
- **Dost ateşi açık (1 Aralık).** Sahibin sözü: "teammates being able to hurt each other always makes a fun gameplay".
  - Takım arkadaşı hasarı ×0,5'tir ve itme verir.
  - Yalnız oyuncu silahları vurur; kule, tuzak ve yaratık vurmaz.
  - Dünya ayarıdır ve yeni oyun ekranında anahtarı vardır.

  Benzer tasarım seçimlerinde oyuncular arası kaosa izin ver, kapatma ayarı koy.
- **Varlık kitaplığı:** `F:\Assets` (~80 GB) serbestçe kullanılır. Kullanılan her varlığın kaynağı ve lisansı kaydedilir.

## Varlık üretimi (Tripo, ElevenLabs, Genex)

- **Tripossible (1 Aralık).** Tripo'nun üretebildiği her varlık Tripo'da üretilir; Tripo harcaması önceden onaylıdır. Akış payları `F:\KabarmaUretim\bakiye.md` dosyasındadır.
- **Web, API değil.**
  - Tripo ve ElevenLabs sahibin tarayıcısında, web kredisiyle sürülür; API kredisi ayrı bir havuzdur.
  - API anahtarları 1 Aralık'ta geçersizdi: Tripo API 401, `.env` içindeki ElevenLabs 401.
  - Anahtar hiçbir çıktıya yazılmaz.
- **ElevenLabs serbest (1 Aralık).** Sahip şöyle dedi: "istediğin gibi kullanabilirsin ... çekinmeden harcayabilirsin". %10 yedek bırakılır.
- **Genex:** eski kural sürer; her harcama sahibin onayını ister. AGENTS.md'deki "izin sormadan üret" maddesi bu projede geçersizdir.
- **Her zaman en yeni Tripo modeli seçilir.** 1 Aralık'ta en yenisi H3.5'ti.
- **Tripo fiyatları:**

  | İş | Kredi |
  |---|---|
  | H3.5 | 60 |
  | H3.1 | 55 |
  | Retopo | 35 |
  | İskelet | 20 |
  | AI klip | 20 |

- **Tripo ayarları:** Ultra Mesh açık, 4K PBR, "Aydınlatmayı kaldır" açık, poligon 2.000.000. 5M 150 MB dosya veriyor; 12.000 gibi düşük bir tavan işi %99'da kilitliyor.
- **Tripo tuzakları:**
  - "teal/blue-green" camgöbeği çıkar; sade renk adı yaz.
  - Tek seferde 4'ten çok klip dışa aktarmak arayüzü kilitler.
  - Bir işi asla yeniden gönderme; iki kez faturalanır. Yarım iş adresinden sürdürülür.
  - Sahip aynı Tripo hesabını ve İndirilenler klasörünü kullanıyor. Yalnız kendi başlattığın, adı ve boyutu doğrulanmış dışa aktarımı taşı; şüpheli dosyaya dokunma.
- **Canlı stili (2 Aralık).** Sahip, başta yapılmış "oyuncak gibi" görünüşten nefret ediyor.
  - Stil föyü (`docs/stil/README.md`) istemde "toy-like", "cartoon", "big head", "cute chibi" kelimelerini yasaklar. İstem her zaman föyün stil cümlesiyle biter.
  - Sinsi karşılaştırmasında sahip B'yi seçti: önce Tripo Image ile yandan, dört ayak üstünde bir referans görsel, sonra `image_to_3d` H3.5, sonra retopo ve iskelet. Metinden H3.5 dört ayaklıları dik üretiyor.
  - 41 canlının dizisini gördükten sonraki karar:
    - mevcut H3.1 canlılar kalır;
    - B yalnız yeni canlılar için kullanılır;
    - Sinsi'nin hazır B modeli kullanılır;
    - Köstebek Bey ve Çamur Devi "çalışmayacakmış gibi" göründüğü için yeniden yapılır (yüzsüz top, okunmayan gövde);
    - Holding birimleri iyi.
  - **Açık soru:** Gıdak ve Pofuduk, M1'den kalma en oyuncaksı iki model. B ile yeniden yapılsın mı (~230 kredi)? Öneri: evet. Dizi: `progress/varlik/canli/dizi_8.png`.
- **Stil kararlarında sahibe tam dizi gösterilir.** Tek örnek ya da eski M1 yer tutucu görüntüsü gösterilmez. Bir akışın stil iddiası onaylanmadan önce stil föyüyle karşılaştırılır.
- **agy (Antigravity CLI).** Sahip, başka bir yapay zekâ ajanının agy'yi sürmesinin hesabın yasaklanmasına yol açabileceğini söyledi. Ajanlar agy'yi sürmez; ajan istemi insan yazmış gibi de gizlenmez. Gerekirse istem bir dosyaya yazılır, sahip kendisi koşar. Antigravity'nin kendi ajanlarını sahip kendi kullanır; bu kural dışarıdan sürmeyle ilgilidir.

## Ses

- **Klip uzunluğu:** ElevenLabs web 0,5 sn'den kısa ses üretmez. Kısa sesler 0,5 sn üretilir; `audio_qc.py` fazlasını kırpar.
- **Kalite denetimi:** sessiz kuyruk sınırı 0,25 sn.
- **Sahibin dinlemesi:** hiçbir ses ya da müzik sahip dinlemeden "geçti" sayılmaz.
