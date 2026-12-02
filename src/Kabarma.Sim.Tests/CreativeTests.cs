using Kabarma.Sim;
using Xunit;

namespace Kabarma.Sim.Tests;

public sealed class CreativeTests
{
    static GameData LoadData() => TestData.Load();

    [Fact]
    public void Creative_is_off_by_default_and_helpers_are_noop_in_normal_mode()
    {
        var s = new GameState(LoadData(), 42);
        Assert.False(s.Settings.Creative);
        Assert.False(s.IsCreative);

        s.CreativeGod = true;
        s.CreativeInfStamina = true;
        s.CreativeFly = true;
        s.CreativeFreeBuild = true;
        Assert.False(s.GodModeActive);
        Assert.False(s.InfStaminaActive);
        Assert.False(s.FlyModeActive);
        Assert.False(s.FreeBuildActive);

        int credits0 = s.Credits;
        int veri0 = s.Research.Veri;
        Assert.False(s.CreativeGrantResources());
        Assert.Equal(credits0, s.Credits);
        Assert.Equal(veri0, s.Research.Veri);
        Assert.Equal(0, s.CreativeUnlockAllResearchAndRecipes());
        Assert.Equal((0, 0), s.CreativeUnlockAllWardrobe());
        Assert.Equal(0, s.CreativeGrantAllHeadsAndGear());
        Assert.False(s.CreativeClearBackpack());
    }

    [Fact]
    public void Creative_setting_round_trips_in_save_and_old_saves_default_to_false()
    {
        var data = LoadData();
        var s1 = new GameState(data, 77);
        s1.Settings.Creative = true;

        var reg1 = new SaveRegistry().AddRange(s1.SaveSections());
        var save = reg1.Capture(SaveScope.World, s1.Manifest("creative_test", "test"));

        var s2 = new GameState(data, 77);
        Assert.False(s2.Settings.Creative);
        var reg2 = new SaveRegistry().AddRange(s2.SaveSections());
        reg2.Restore(save, SaveScope.World);
        Assert.True(s2.Settings.Creative);
        Assert.True(s2.IsCreative);

        // Eski kayit (Creative alani olmayan JSON): geriye donuk uyumlulukla false olarak yuklenir.
        var oldBytes = System.Text.Encoding.UTF8.GetBytes("""{"Preset":"normal","FriendlyFire":true}""");
        var s3 = new GameState(data, 77);
        s3.Settings.Creative = true;
        var reg3 = new SaveRegistry().AddRange(s3.SaveSections());
        var oldSave = new SaveGame { Manifest = s3.Manifest("legacy", "test") };
        oldSave.Sections["world.settings"] = new SaveBlob { Version = 1, Data = oldBytes };
        reg3.Restore(oldSave, SaveScope.World);
        Assert.False(s3.Settings.Creative);
    }

    [Fact]
    public void Achievements_are_suppressed_in_creative_mode_only()
    {
        var data = LoadData();
        var normal = new GameState(data, 99);
        normal.Orders.OpenDefter();
        normal.Orders.Report("kabarma_survived", 1);
        Assert.Contains("ilk_gece", normal.Achievements.Unlocked);

        var creative = new GameState(data, 99);
        creative.Settings.Creative = true;
        creative.Orders.OpenDefter();
        creative.Orders.Report("kabarma_survived", 10);
        Assert.Empty(creative.Achievements.Unlocked);
    }

    [Fact]
    public void Creative_unlocks_grants_and_free_craft_work_without_materials()
    {
        var data = LoadData();
        var s = new GameState(data, 123);
        s.Settings.Creative = true;
        s.CreativeFreeBuild = true;
        Assert.True(s.FreeBuildActive);

        Assert.True(s.CreativeGrantResources(10000, 5000, 5000));
        Assert.True(s.Credits >= 10000);
        Assert.True(s.Research.Veri >= 5000);
        Assert.True(s.Backpack.Count("maya") + s.MayaStock.Stock >= 5000);

        int unlocked = s.CreativeUnlockAllResearchAndRecipes();
        Assert.True(unlocked > 0);
        Assert.All(data.Research.Nodes, n => Assert.True(s.Research.IsDone(n.Id)));
        Assert.Equal(data.Kabarma.Full.MaxKs, s.UnlockedKs);

        var (m, c) = s.CreativeUnlockAllWardrobe();
        Assert.True(m > 0 && c > 0);
        Assert.Equal(data.Members.Members.Count, s.Wardrobe.Members.Count);
        Assert.Equal(data.Cosmetics.Cosmetics.Count, s.Wardrobe.Cosmetics.Count);

        int gear = s.CreativeGrantAllHeadsAndGear();
        Assert.True(gear > 0);
        Assert.All(data.Tool.WeaponHeads, h => Assert.True(s.Capa.IsUnlocked(h.Id)));

        Assert.True(s.CreativeClearBackpack());
        // Bedelsiz uretim: bos cantayla hem el hem istasyon tarifi kuyruga girer, malzeme istemez.
        var handRec = data.Tool.Recipes.First(r => CraftRules.IsHand(r) && r.In.Count > 0 && !r.Load);
        Assert.True(s.Craft.Enqueue(handRec, 2, s.Backpack, free: true));
        var stRec = data.Tool.Recipes.First(r => !CraftRules.IsHand(r) && r.In.Count > 0 && !r.Load);
        var sq = s.QueueFor(stRec.Station!);
        Assert.True(sq.Enqueue(stRec, s.Backpack, free: true));

        // Ekin buyutme ve kabartma
        Assert.True(s.Farm.Till(0, 0, 0f));
        s.Backpack.Add("turnip_seed", 1);
        Assert.True(s.Farm.Plant(0, 0, "turnip", s.Backpack, s.Rng));
        Assert.Equal(1, s.Farm.CreativeGrowNearby(0.5f, 0.5f, 10f, 5, swell: true));
        var plot = s.Farm.Get(0, 0)!;
        Assert.Equal(CropStage.Mature, plot.Stage);
        Assert.NotNull(plot.Swollen);

        // Holding kamplari
        Assert.True(s.Holding.CreativeEnsureCamps(1) >= 2);
        Assert.Contains(s.Holding.State.Camps, x => x.Kind == "hq");
    }
}
