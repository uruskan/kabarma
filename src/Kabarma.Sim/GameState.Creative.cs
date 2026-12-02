namespace Kabarma.Sim;

/// <summary>
/// Yaratici / serbest deneme kipi (owner-requested sandbox): yalniz WorldSettings.Creative == true iken etkin.
/// Normal oyun kipinde hicbir kurala, basarima ya da kayda dokunmaz; Creative acikken Steam/Sim basarimlari durur.
/// </summary>
public sealed partial class GameState
{
    public bool IsCreative => Settings.Creative;

    /// <summary>Oturum ici yaratici anahtarlar (yalniz IsCreative == true iken etkin).</summary>
    public bool CreativeGod { get; set; }
    public bool CreativeInfStamina { get; set; }
    public bool CreativeFly { get; set; }
    public bool CreativeFreeBuild { get; set; }

    public bool GodModeActive => IsCreative && CreativeGod;
    public bool InfStaminaActive => IsCreative && CreativeInfStamina;
    public bool FlyModeActive => IsCreative && CreativeFly;
    public bool FreeBuildActive => IsCreative && CreativeFreeBuild;

    /// <summary>Kredi, Maya ve Veri verir (normal kipte no-op). Maya canta yuvalarini doldurmasin diye 1 yigin cantaya, kalani Maya Kazani'na gider.</summary>
    public bool CreativeGrantResources(int credits = 10000, int maya = 5000, int veri = 5000)
    {
        if (!IsCreative) return false;
        if (credits > 0) Credits += credits;
        if (maya > 0)
        {
            int bagChunk = Math.Min(maya, Math.Max(1, Data.Tool.StackOf("maya")));
            int added = Backpack.Add("maya", bagChunk);
            int rem = maya - added;
            if (rem > 0) MayaStock.Deposit(rem);
        }
        if (veri > 0) Research.AddVeri(veri, "creative");
        return true;
    }

    /// <summary>Butun arastirma dugumlerini, tarif kilitlerini, Ocak basamaklarini, Capa basliklarini ve KS'yi acar.</summary>
    public int CreativeUnlockAllResearchAndRecipes()
    {
        if (!IsCreative) return 0;
        int n = 0;
        foreach (var node in Data.Research.Nodes)
            if (Known.Add(ResearchState.Token(node.Id))) n++;
        int maxTier = Math.Max(1, Data.Research.TierCores.Count - 1);
        Research.SetOcakTier(maxTier);
        foreach (var r in Data.Tool.Recipes)
            if (!string.IsNullOrEmpty(r.UnlockOn) && Known.Add(r.UnlockOn)) n++;
        if (!string.IsNullOrEmpty(Data.Tool.Weapon.Id) && Capa.Unlock(Data.Tool.Weapon.Id)) n++;
        if (!string.IsNullOrEmpty(Data.Tool.Nailgun.Id) && Capa.Unlock(Data.Tool.Nailgun.Id)) n++;
        foreach (var h in Data.Tool.WeaponHeads)
            if (Capa.Unlock(h.Id)) n++;
        foreach (var c in Data.Cards.Cards)
            if (!c.IsAsi && !CardBook.IsUnlocked(c.Id)) { CardBook.Unlock(c.Id, "creative"); n++; }
        if (Kabarma.HighestCleared < Data.Kabarma.Full.MaxKs)
            Kabarma.HighestCleared = Data.Kabarma.Full.MaxKs;
        Orders.OpenDefter();
        return n;
    }

    /// <summary>Butun uye tiplerini ve kozmetikleri acar (normal kipte no-op).</summary>
    public (int members, int cosmetics) CreativeUnlockAllWardrobe()
    {
        if (!IsCreative) return (0, 0);
        int m = 0, c = 0;
        foreach (var mem in Data.Members.Members)
            if (Wardrobe.Unlock("member", mem.Id)) m++;
        foreach (var cos in Data.Cosmetics.Cosmetics)
            if (Wardrobe.Unlock("cosmetic", cos.Id)) c++;
        return (m, c);
    }

    /// <summary>Butun Capa basliklarini acar, en yuksek zirh takimi + moduller + Capa Mk + ornek cipler verir.</summary>
    public int CreativeGrantAllHeadsAndGear()
    {
        if (!IsCreative) return 0;
        int n = 0;
        if (!string.IsNullOrEmpty(Data.Tool.Weapon.Id) && Capa.Unlock(Data.Tool.Weapon.Id)) n++;
        if (!string.IsNullOrEmpty(Data.Tool.Nailgun.Id) && Capa.Unlock(Data.Tool.Nailgun.Id)) n++;
        foreach (var h in Data.Tool.WeaponHeads)
            if (Capa.Unlock(h.Id)) n++;
        var bestArmor = Data.Armor.Sets.OrderByDescending(s => s.Armor).FirstOrDefault();
        if (bestArmor != null && Backpack.Count(bestArmor.Id) == 0 && Backpack.Add(bestArmor.Id, 1) > 0) n++;
        var bestMk = Data.Armor.CapaMk.OrderByDescending(m => m.Mk).FirstOrDefault();
        if (bestMk != null && Backpack.Count(bestMk.Id) == 0 && Backpack.Add(bestMk.Id, 1) > 0) n++;
        foreach (var mod in Data.Armor.Modules.Take(2))
            if (Backpack.Count(mod.Id) == 0 && Backpack.Add(mod.Id, 1) > 0) n++;
        string topRarity = Data.Chips.Rarities.LastOrDefault()?.Id ?? "siradan";
        foreach (var chip in Data.Chips.Chips.Take(6))
            if (Chips.Add(chip.Id, topRarity) != null) n++;
        foreach (var ammo in new[] { "civi", "yakit" })
            if (Backpack.Add(ammo, 20) > 0) n++;
        return n;
    }

    /// <summary>Cantayi temizler (Capa ve Insa Planini korur; normal kipte no-op).</summary>
    public bool CreativeClearBackpack()
    {
        if (!IsCreative) return false;
        var keep = new List<(string id, int count, int stars)>();
        foreach (var s in Backpack.Stacks)
            if (s.id is "capa" or "insa_plani") keep.Add(s);
        Backpack.Load(keep);
        return true;
    }
}
