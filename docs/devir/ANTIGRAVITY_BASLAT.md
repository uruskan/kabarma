# Antigravity'de başlatma: yönetici ajan + alt ajanlar

Claude Code'daki düzenin karşılığı:

| Claude'da | Antigravity'de |
|---|---|
| Ana oturum (yönetici) | Tek bir yönetici konuşması. Model seçicide **Orchestrator** (planlayıcı Gemini 4 Neon High/Extra High; uygulayıcı daha hafif bir model) |
| Akış oturumları (canli, nesne, ses…) | Yöneticinin açtığı **alt ajanlar** (subagent). Her biri kendi izole git dalında ve çalışma kopyasında |
| uretim / uretim-ses (tarayıcı sürücüleri) | **browser** türünde iki alt ajan |
| nöbetçi + kaba hata bakışı | Ayrı bir alt ajan. `/swarm` kullanılırsa doğrulayıcısı bu işi görür |
| Sonnet alt ajanı (ayak işi) | Hafif model ya da Orchestrator'ın uygulayıcısı |

**Hangi komut ne zaman:**
- **Uzun süreli akışlar** (saatlerce üretim kuyruğunu bekleyen canli/nesne/ses): düz dilde alt ajan iste.
- **`/swarm`:** temiz bölünen toplu işler için. Örnek: 20 hazır modeli içe aktarmak.
- **`/teamwork`:** yeni bir kilometre taşı (M7 gibi) için.

**Başlamadan önce sahibin yapacakları:**
1. Antigravity'nin tarayıcısında Tripo'ya (studio.tripo3d.ai) ve ElevenLabs'e kendisi giriş yapar.
2. Ana çalışma kopyasını (`C:\Users\uruskan\Documents\GitHub\kabarma`) Antigravity'de açar.
3. Model seçicide Orchestrator'ı seçer ve aşağıdaki istemi yapıştırır.

---

## Yönetici ajana ilk mesaj (yapıştır)

```
Sen Kabarma'nın yönetici ajanısın. Kod tabanının amacı ve yapısı senin kararın; sahip sonda oynar ve düzeltme ister. Sahibe yalnız şunları sor: git push/yayın/mağaza, sahibin dosyasını silmek, Genex kredisi. Onun dışında sormadan ilerle.

1) Önce oku: GEMINI.md, docs/DEVIR.md, docs/KARARLAR.md, CLAUDE.md (tamamı), docs/devir/*.md (her akışın notu), F:\KabarmaUretim\BENIOKU.md ve yonetim.md.

2) F:\KabarmaUretim\yonetim.md'nin en üstündeki "DEVİR" notu, durması için Claude sürücülerine yazılmıştı. Onun üstüne yeni bir not ekle: "Antigravity sürücüleri devraldı: üretim normal sürer; defterde submitted/done olan kimlik asla yeniden gönderilmez."

3) Şu alt ajanları başlat (aynı anda en çok 5; Godot en çok 2). Her biri kendi izole git dalında ve çalışma kopyasında çalışsın; mümkünse F:\kabarma-wt\<akış> altında. Her birine şunu ver: "GEMINI.md, docs/DEVIR.md ve docs/devir/<akış>.md oku; sen <akış> akışısın. Notundaki sırayla devam et. İşe başlarken main'i dalına birleştir. Bitince ya da sağlam bir ara noktada tools/integrate.ps1 koş. Push yok. Raporun kısa olsun."
   - canli: Tripo canlıları (Köstebek Bey ve Çamur Devi .3, azman_bozuk .b, oyuncu klipleri ve jestler, kalan parçalar)
   - nesne: Tripo cansızları (araçlar, kalan kule ve tuzaklar, istasyonlar, ekinler, başlıklar, kozmetik, eşya, biyom süsleri)
   - ses: ElevenLabs (kalan SFX, 32 müzik, Suna TR ve EN)
   - nobetci: ata4 kırmızılarını düzelt, sonra main ilerledikçe tam tools/test.ps1 koş; kırmızıyı sahibine bildir, sahipsizse kendin düzelt
   - anamaya: Pofuduk'un bakır aşamasında beslenmesi, sonra başlangıçtan Ana Maya'ya hediyesiz bot

4) İki browser alt ajanı başlat:
   - Tripo sürücüsü: F:\KabarmaUretim\SURUCU_tripo.md ve yonetim.md'ye göre kuyruk\*.jsonl tripo işlerini öncelik sırasıyla üretir, F:'ye koyar, defteri ve bakiye.md'yi yazar.
   - ElevenLabs sürücüsü: SURUCU_eleven.md'ye göre aynı işi eleven işleri için yapar.
   Kurallar: tek sürücü; asla yeniden gönderme; parola, kod ve ödeme ekranına dokunma; İndirilenler'de yalnız kendi başlattığın, adı ve boyutu doğrulanmış dosyayı taşı.

5) Yönetici olarak:
   - Alt ajanların raporlarını izle; biten akışın dalının main'de olduğunu doğrula.
   - Büyük bir birleştirmeden sonra ayrı bir alt ajana farkı yalnız kaba hatalar için okut: çökme, eksik kayıt ya da ağ kancası, yanlış veri, belgeyle çelişki. Bulunanı akışın kendisi düzeltir.
   - Sürücülere talimatı yonetim.md'nin en üstüne yazarak ver.
   - docs/PROGRESS.md'ye kısa durum yaz.
   - Stil kararında sahibe tam dizi göster.
   - Sıra: varlıklar → nöbetçi ve anamaya → performans turu (en son) → M7 (sahibin onayıyla).
```

---

## Notlar

- **Claude'dan gelen eski worktree'ler:** `.claude\worktrees\` altındadır. Akışlar işlerini main'e aldıktan sonra silinmeleri sahibin kararıdır; silmeden önce `git -C <yol> status` ile kontrol edilir.
- **Kendiliğinden yüklenen kurallar:** Antigravity `GEMINI.md` ve `AGENTS.md` dosyalarını kendiliğinden yükler; dosya başına sınır 24 KB. `CLAUDE.md` büyük (~53 KB) olduğu için kendiliğinden yüklenmez; yönetici ve alt ajanlar onu ilk iş olarak okur.
