using Godot;

namespace Kabarma.Game;

/// <summary>
/// Sfx: oyun olaylarina (Events) bagli sesler. Burada yalnizca o anda baska bir ses calmayan olaylar baglidir;
/// kod yerinde zaten ses calan olaylar (toplama, satis, parca) cift calmasin diye baglanmaz. Her sesin calma noktasi
/// audio.json "play" alaninda.
/// </summary>
public static partial class Sfx
{
    static void WireEvents(Director d)
    {
        Events.StationPlaced += id => { if (id == "ocak") Play("ocak_yanma", d.Ocak?.GlobalPosition); }; // Ocak yanmasi ve tapu kubbesi
        Events.CardPicked += _ => Play("kart_secimi");                                                    // kart secimi
        Events.Dawn += () => Play("safak_sonme");                                                         // safakta sonme
        Events.Produced += (_, _) => Play("ui_onay");                                                     // onay: uretim bitti
        Events.StepChanged += (_, _) => Play("ui_onay");                                                  // onay: adim tamam
        // Tam liste (1 Aralik 2026): dosyasi gelen ses calar, gelmeyen sessiz gecer (PlayIf).
        Events.WildActed += (sp, what, x, z) =>                                                           // yaratik: uyari, saldiri, patlama...
        {
            if (!_a.Wild.TryGetValue(what, out var role)) return;
            var at = new Vector3(x, d.World?.HeightAt(x, z) ?? 0f, z) + Vector3.Up * 0.6f;
            PlayIf($"{sp}_{role}", at);
        };
        Events.CreatureKilled += (id, swollen) => PlayIf(swollen ? $"{id}_patlama" : $"{id}_aci", d.Player?.GlobalPosition); // gece Kabaran'i
        Events.AtaPhase += (id, phase) => { if (phase > 0) PlayIf($"{id}_evre"); };                         // Ata evresi
        Events.AtaDefeated += id => PlayIf($"{id}_yenilgi");                                                // Ata yenildi (ses)
        Events.AzmanDefeated += (id, _, x, z) => PlayIf($"{id}_yenilgi", new Vector3(x, d.World?.HeightAt(x, z) ?? 0f, z));
        Events.Sold += (_, _, _) => PlayIf("ui_satis");                                                     // satis
        Events.AnimalTamed += _ => PlayIf("ui_basari", null, -6f);                                          // evcillestirme
        Events.HoldingAmbushed += _ => PlayIf("holding_alarm");                                             // Holding pususu
        Events.HoldingCoreDestroyed += _ => PlayIf("ata_yenilgi");                                          // Holding cekirdegi dustu
        Events.OyukCleared += _ => PlayIf("ui_basari");                                                     // Oyuk temizlendi
        Events.PlanCompleted += _ => PlayIf("ui_basari", null, -6f);                                        // plan tamam
        Events.NightStarted += () => PlayIf("takvim_can");                                                  // Kabarma gecesi: can
        d.State.Holding.RaidLaunched += (_, _) => PlayIf("holding_alarm");                                  // Holding baskini basladi
        d.State.Holding.MudurDefeated += _ => PlayIf("ata_yenilgi");                                        // Holding Muduru yenildi
        d.State.Achievements.UnlockedEvent += _ => PlayIf("ui_basari");                                     // basarim acildi
        d.State.Chips.Installed += (_, _, _) => PlayIf("ui_cip");                                           // cip takildi
        d.State.Orders.StepDone += (_, _) => PlayIf("ui_is_emri");                                          // is emri adimi
        d.State.Mastery.PerkUnlocked += (_, _) => PlayIf("ui_ustalik");                                     // ustalik puani
        d.State.Orders.DefterOpened += () => PlayIf("ui_defter");                                           // Defter acildi
    }
}
