# Devir: anamaya akışı (M4 kabul botu), 2 Aralık 2026

Hedef: oyunun başından Ana Maya'nın yenilmesine kadar giden, hediyesiz bot (`--test=anamayazincir`). Bot hiçbir eşyayı hediye almaz, her şey oyun yolundan gelir. Kod `game/scripts/Bot.AnaMaya.cs` (altı biyomluk yürüyüş ve RESULT) ve `game/scripts/Bot.AnaMaya.Chain.cs` (zincir bölümleri) dosyalarında. Atalar `AmChainAtas` listesinde ve şu an yalnız `koca_pofuduk` var.

## Nereye kadar geliyor

Bölüm 1, Koca Pofuduk. Aşamalar: Hayvan → Yun → Bakir → Kabarik → Adak → Dovus.

- **Hayvan:** her koşuda geçiyor. İlk gün tamamlanıyor, Pofuduk evcilleşip ağıla giriyor, ikinci Yemlik kuruluyor.
- **Yun:** en iyi koşu 9 numara. 10 yün toplandı, sonra Bakır aşamasında 15/20 külçe üretildi. Koşu orada "Pofuduk mutsuz (20)" bekçisiyle durdu, çünkü o anda Yemlik'e bakan yoktu.
- **Bakım düzeltmesi:** 86fc19c ile Yun'dan sonraki her aşamada Yemlik ve tarla bakımı eklendi (`AmUpkeep`). Bu düzeltme **hiç koşulmadı**.
- **Koşu 10** (86fc19c'den önceki Yun mantığıyla aynı): Yun aşamasında, 4 yünde "Pofuduk mutsuz" ile düştü. Bot (3,-4)'te duruyordu. Tarla boştu, 27 tohum vardı, Yemlik boştu. Ekim hiç yapılmadı. Olası sebep: `AmLeavePen` döngüsü. Bot ikinci ağıldaydı (alan 9, merkez 6,2), ama `PenGate` birinci ağılın kapısını veriyor, bu yüzden bot hiç çıkamıyor. **İlk iş:** `AmLeavePen` botun içinde durduğu ağılın kapısını kullansın.
- Kabarik, Adak ve Dovus hiç denenmedi. Bölüm 2 ile 6 arası (Boynuzlu Dede'den Ana Maya'ya) yazılmadı. Plan `progress/m4/kabul/ANAMAYA_BOT_PLANI.md` dosyasında.

## Kalan iş (sırayla)

1. `AmLeavePen` için doğru ağıl kapısı. Sonra koşu: Yun ve Bakır, `AmUpkeep` ile geçmeli.
2. Kabarik: Çekim ile 5 kabarık şalgamı Ata Taşı'na taşımak. Kabarma bir gece sürer, gece `StepNight` savunur.
3. Adak: gerçek E tuşuyla. Ardından Dovus: gömülü `AtaTest`, can yenileme yok. Hedef satır: `RESULT ok defeated=koca_pofuduk`. Sonra `tools/integrate.ps1`.
4. Bölüm 2 ile 6 arası, Ata başına genel döngü (`def.Offering` sürer):
   - kabarık ürünler tarla ve taşımayla gelir, gerisi `AmMake` ile üretilir;
   - araştırma `StepScan` ve `ResearchAt` ile yapılır;
   - Ocak çekirdeği taşınarak yükseltilir;
   - biyom tehlikeleri için giriş donanımı gerekir;
   - Ata 3 ile 6 için genel bir dövüş sürücüsü yazılır;
   - mantar tohumu katalogdan alınır.

   Her bölümde `AmChainAtas` listesi büyür.
5. Kanıtlar `progress/m4/anamaya/` altına. Rapor PLAN §7.2 koşullarını tek tek yazar.

## Koşu komutu

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/test.ps1 -Only anamayazincir -BotTimeout 7200
```

- Bölüm 1 bir koşuda 18–25 dakika sürüyor. Koşu arka planda yürütülür, log `.tools\run\test\anamayazincir.log` dosyasına yazılır.
- **Takılma kuralı:** log 15 dakika değişmezse ya da 2,5 saat geçerse koşu takılmış sayılır. O zaman yalnız komut satırında `anamayazincir` geçen Godot süreçleri durdurulur.
- `quit_after` 40000'dir (`Main.cs` ve `test.ps1` içinde).
- Zaman 3 kat hızlıdır. Dövüş 1 kat hızda koşar.

**Bekçiler** (`AmWatchdog`):

- **İmza bekçisi:** aşamanın ilerleme imzası 600 oyun-saniye değişmezse koşu "kopma" ile düşer. İmzada çanta, 20 m'lik konum, istasyon sayısı, adak, Ata canı, Veri, kabarık kareler, Pofuduk sayaçları ve istasyon kuyruğu var.
- **Aşama tavanı:** bir aşama gündüz 16000 oyun-saniyede bitmezse koşu düşer.
- **Mutluluk bekçisi:** Hayvan ile Dovus arasında Pofuduk mutluluğu 20'nin altına düşerse koşu düşer.
- Gece ve şafak sayılmaz.

## Tuzaklar

- **`dotnet build -o <geçici>` kullanma.** Ortak `obj/` dizinini günceller, `game/.godot/mono/temp/bin/Debug/Kabarma.Game.dll` eski kalır. Sonraki koşu sessizce eski kodu çalıştırır (koşu 8 böyle boşa gitti). Düz derleme kullan ve DLL saatine bak.
- **Tohum:** hasat yalnız 2 tohum geri verir, tarla birkaç günde biter. Oyundaki tohum kaynağı Yabani Bahçe'dir: Biçme ile kesilir, 6 tohum verir, her gün dolar (`AmSeedTuft`). Katalogda tohum paketi de var.
- **Alaca şalgamlar:** `turnip_aurora` ve `turnip_benekli` çantada ayrı kimlikle durur, `Count("turnip")` onları saymaz. `PenSystem.FoodFor` da Alaca şalgamı Yemlik'e koymaz.
- **Pofuduk mutluluğu:** `husbandry.json` hedefi = taban 10 + yem 30 + su 20 + çatı 10 + alan 20 + fırça 10 + okşama 15 − gübre (en çok 24). Yemlik boşalınca mutluluk 20'nin altına iner ve hayvan kaçar. Su yalağı ve çatı yok, bu yüzden pay dar. Yemlik her aşamada dolu kalmalı.
- **Yemlik'e E:** hayvan Yemlik'ten yakınsa E hayvanı okşar (`RanchSystem.Interact`). Bot doldurma noktasını hayvanın uzak tarafından seçiyor (`Bot.Hayvan.cs`).
- Ata adağına E gerçek tuşla basılır (`Input.ActionPress`). `DevSummon` kullanılmaz.

## Oyun hatası olabilecekler

- **Alaca yem:** Yemlik Alaca şalgamı yem saymıyor. Oyuncu açısından hâlâ şalgam. Bilerek yapılmış olabilir, karar hayvan akışının.
- **Alaca sıklığı:** koşu 8'de ilk günün 7 hasadından ikisi Alaca çıktı (Aurora 1/2000, Benekli 1/40). Tohumlu rng'de ihtimal dışı görünüyor, `Genetics.RollAlaca` çağrısına bakılmalı.
- **Kırpılan bekleyen ürün:** Pofuduk'ta bekleyen ürün (`Pending`) 3'te kalınca üretim duruyor gibi. Doğrulanmadı.
- **Ağıl kapısı:** iki ağıl varken `PenGate` tek kapı döndürüyor. Bu bir bot yardımcısı, ama oyunda da kapı seçimine bakılmalı.

Gevşetmeler (raporda yazılacak):

- zaman 3 kat hızlı;
- dövüş dışında can 40'ın altına inince yenilenir (aşama başına sayılır);
- dövüşte can yenilenmez;
- tarla bakımı gerçek aletlerle yapılır (Toprak, Sulama, Biçme).
