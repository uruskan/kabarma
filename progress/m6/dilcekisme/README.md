# dilcekisme (M6, 1 Aralık 2026)

Kanıt: `dolap_{en,de,ru,ja,zh_CN}.png` (`--test=dil`, pencereli koşu; Kiril ve CJK gerçek glif). Koşu: `test.ps1 -Only build,sim,dil,arayuz,coop -BotTimeout 900` hepsi PASS (Sim 904/904, coop `rivalry=ok … pvp=closed/allowed/friendly loot=3`, `dil checks=30`, `arayuz checks=36`).

## Çekişme
- Kural 3 gerçek hasar yolunda: `RivalrySystem.Pvp.cs` (Çivi, Tırpan → `pvp_hit` → host doğrular → `rivalry_hurt`; bayılma penceresinde yağma). `RivalryRules.CanHitPlayer` + Sim testi; coop probu kapalı/açık/takım arkadaşı ve yağmayı sınar (açık PvP vuruşu gerçek mermi girişinden geçer).
- İstemcinin kendi kimliği `n:<ad>` (eskiden `LocalTeam` istemciyi host'un takımı sayıyordu).
- Boşluk: Hit4 başlıkları ve yakın dövüş oyuncuya değmez; probe ölüm yağmasını `ResolvePvpKill` ile doğrudan tetikler (bayılma istemcide eşzamansız).

## Dil
- WIP'ten kalan 271 eksik anahtar 10 dilde (`ui_fill1-3.loc`), kalan oyuncuya görünen metinler (ekin kartı, Dolap, Çapa başlıkları, inşa nedenleri, Azman) `ui_fill4.loc`.
- Veri metinleri `DataLoc` (Sim): 1.790 metin, `data_reuse/1-6/goals1-2.loc`; dil değişince yeniden çevrilir, tablo Türkçesi eskiyse Türkçe gösterilir.
- Suna ve senaryo replikleri `lines.loc` (TR/EN veriden, 8 dil ek); `SunaLang` seçili dilden.
- `UiTheme.Upper`: i→İ yalnız Türkçede; Barlow'a Kiril/CJK sistem yedeği.
- Dışarıda kalanlar (oyuncuya görünmez ya da geliştirici): ağ reddetme nedenleri, F1 Feel paneli, sunucu konsolu, `GD.Print`. Birkaç panel sayıları `tr-TR` biçimiyle yazar (1.234).
- Makine çevirisi gözden geçirilmedi; terim seçimleri (Kadim Taş = Ancient Stone, Müdür = Director, Oyuk = Burrow…) sahibin onayını bekliyor.
