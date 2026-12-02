# Devir: nöbetçi (2 Aralık 2026)

Son tam koşu: `progress/nobetci/2026-12-02_1.md` (main eb8b518, 37 yeşil, 6 kırmızı). Hiçbiri düzeltilmedi. Aşağıdaki nedenler kod okumasına dayanır; "kesin" yazmayanlar doğrulanmamış tahmindir.

## ata4 (`game/scripts/boss/Ata4Test.cs`, `AtaSystem.cs`)

1. **"dovus bitince boy normale dondu"** (kesin). `AtaSystem.SetSwell` boyu **kare başına** 0,02 adımla taşır (`Mathf.MoveToward(_swell, s, 0.02f)`), süreye bağlı değil. Ana Maya 3. evrede ölçek 1,80'e çıkıyor; geri dönüş 40 kare istiyor, test yenilgiden sonra yalnız 0,8 sn bekliyor. Yüklü makinede kare hızı düşünce yetişmiyor. Eski gövdeyle de kırılır, modelle ilgisi yok. **Düzeltme:** `SetSwell(float s, float dt)`, adım `rate * dt` (ör. 2/sn, sayı `atalar.json`'a); `Cleanup()` ve yenilgi anında `_swell = 1` ile anında sıfırla, `Player.Scale = Vector3.One`. Test değişmez.
2. **Kurbağa Ağa "asama 3", "karin kesesi isiyor ve hedef", "kese kirilinca sersemledi"** (tahmin). `ToFraction(0.3f)` 3. evreye geçirmiyor; sonraki iki kontrol buna bağlı (zincirleme). Test 2. evrede `SubmergedT = 1.2` kurup 3 sn bekliyor; Ağa yeniden dalmış ya da kalkanlı olabilir, o zaman `Smash` hasarı yenmiyor ve evre değişmiyor. **Düzeltme:** önce logda `ToFraction` anındaki `SubmergedT`/`ShieldT` değerini bas. Doğruysa testte `ToFraction`'dan önce `Defeat` gibi `SubmergedT = 0; StunT = 0` sıfırla (bu bot gevşetmesi değil, sınama kurulumu; sebebini yorumda yaz). Kural hatasıysa `AtaRules`'ta evre geçişini dalışta da işlet.
3. **"isinma noktasinda soguk yok"** (aralıklı, bu koşuda geçti). Isınma noktasında `ColdDamage` sıfır, ama Buz Tosunu'nun buz kırma saldırısı oyuncuya 3 sn içinde vurabiliyor ve `P.Hp` düşüyor. **Düzeltme:** testte ölçümü soğuk hasarına daralt (`AtaSystem`'e sınama için `ColdDealt` sayacı ekle ve onu kontrol et) ya da ölçüm süresince `S.Fight.StunT` ile saldırıyı durdur.
4. **`ObjectDisposedException AtaPoint` @ `CiyanPasa.ExtraTick` AtaActors4.cs:328** (kesin). Kırılan boğum `QueueFree` olunca `_segs` listesinde kalıyor. **Düzeltme:** döngüde `if (!IsInstanceValid(_segs[i])) continue;` ya da boğum serbest kalırken `_segs`'ten çıkar.

## save ve menu (`game/scripts/ui/Hud.cs`, `UserSettings.cs`)

Sahne yeniden yüklenince `Director._Ready → InitArayuz → UserSettings.Load → Hud.ApplySubtitleScale` serbest kalmış eski `_sunaText` Label'ına dokunuyor (Hud.cs:45). Büyük olasılıkla eski Hud statik bir `UserSettings` olayına bağlı kalıyor. İstisna `_Ready`'yi yarıda kesiyor, yükleme bitmiyor: save "yukleme 30 sn icinde bitmedi", menu "Devam kaydi yuklemedi". **Düzeltme:** Hud `_ExitTree`'de olaydan çıksın, `ApplySubtitleScale` başında `IsInstanceValid(_sunaText)` denetimi. Statik temizliği kayıt akışının kalıbına (`Godot statiklerinin temizlenmesi`) ekle.

## boss

Bot Koca Pofuduk 3. evrede öldü (Ata canı 28). Belirleyici değil: kare hızı yükü ya da yeni gövdeyle değişen çarpışma olabilir. **Düzeltme:** önce `-Only boss` tek başına yeniden koş. Yine düşerse `KocaPofuduk.cs`'te yeni `_baseScale`/çarpışma ile hücum (`charge`) menzilini karşılaştır. Botu gevşetme.

## steamsvc

Yerel başarım defteri (`user://test/steam_state.json`) yazılmıyor. İstisna yok. **Düzeltme:** `SteamService`'in `State.Achievements.UnlockedEvent`'e bağlanıp bağlanmadığına bak (`Director.Progress.cs` satırı); kayıt yolu otomasyonda `user://test/` mi, onu denetle.

## coop

Yalnız `power` ağ bölümü host ile istemcilerde farklı. Büyük olasılıkla `tasima` eklemelerinin (drone, teleferik) yazımı kanonik değil (sıra ya da kayan sayı). **Düzeltme:** `PowerSystem`'in ağ yazımında koleksiyonları kimliğe göre sırala, kayan sayıları yuvarla, istemcide türetilmiş alanı yazma.

## Süreç

Tam koşu: `tools/test.ps1 -BotTimeout 900` (~2,4 sa). Loglar `.tools/run/test/<test>.log(.err)`. Sahibi çalışan akışın kırmızısı ona bildirilir, arşivlenmiş akışın kırmızısı nöbetçinindir.
