namespace Kabarma.Sim;

/// <summary>Oyuncu-oyuncu dost atesi sayilari (net.json friendlyFire; GDD 16.1, 22.1).</summary>
public sealed class FriendlyFireDef
{
    /// <summary>Dunya ayari yokken varsayilan (sahibin karari, 1 Aralik 2026: acik).</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>Takim arkadasina hasar carpani.</summary>
    public float Mult { get; set; } = 0.5f;
    /// <summary>Vurulan takim arkadasi itilir mi.</summary>
    public bool Knockback { get; set; } = true;
}

/// <summary>
/// Bir oyuncunun Capa vurusu baska bir oyuncuya: ortak oyunda herkes ayni takimdir (dost atesi); Cekisme'de ayni takim dost
/// atesi, rakip takim RivalryRules.CanHitPlayer. Kuleler, tuzaklar ve yaratiklar bu yoldan gecmez.
/// </summary>
public static class PlayerHitRules
{
    /// <summary>Dunyanin dost atesi: dunya ayari, yoksa veri varsayilani.</summary>
    public static bool FriendlyFireOn(FriendlyFireDef d, WorldSettings w) => w.FriendlyFire ?? d.Enabled;

    /// <summary>
    /// Karar ve hasar carpani. Ayni takim (ortak oyunda herkes): dost atesi kapaliysa Friendly; aciksa Allowed ve ff.Mult
    /// (Cekisme'de tapu gunduz dokunulmaz, kural 2). Rakip takim: CanHitPlayer, carpan 1.
    /// </summary>
    public static (RivalryVerdict verdict, float mult) Decide(FriendlyFireDef ff, bool ffOn, RivalryFile rd, RivalryState s, bool night,
        float x, float z, string attackerTeam, string victimTeam)
    {
        bool sameTeam = !s.Enabled || (attackerTeam.Length > 0 && attackerTeam == victimTeam);
        if (!sameTeam) return (RivalryRules.CanHitPlayer(rd, s, night, x, z, attackerTeam, victimTeam), 1f);
        if (!ffOn) return (RivalryVerdict.Friendly, 0f);
        if (s.Enabled && !night && RivalryRules.PlotAt(s, x, z) != null) return (RivalryVerdict.DayProtected, 0f);
        return (RivalryVerdict.Allowed, ff.Mult);
    }
}
