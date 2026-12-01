using Kabarma.Sim;
using Xunit;

namespace Kabarma.Sim.Tests;

/// <summary>Tam ses listesi (ses.json, ses akisi 1 Aralik 2026): yonlendirmeler, efekt sesleri, yaratik rolleri, muzik durumlari.</summary>
public class AudioFullTests
{
    static GameData D => TestData.Load();

    [Fact]
    public void Full_list_does_not_shadow_M1_sounds_and_ids_are_unique()
    {
        var a = D.Audio;
        Assert.True(a.Full.Count >= 500, $"tam liste {a.Full.Count}");
        Assert.Equal(a.Full.Count, a.Full.Select(s => s.Id).Distinct().Count());
        var m1 = a.Sounds.Select(s => s.Id).Concat(a.Sounds.Where(s => s.M0 != null).Select(s => s.M0!)).ToHashSet();
        Assert.Empty(a.Full.Where(s => m1.Contains(s.Id)).Select(s => s.Id));
        Assert.All(a.Full, s => Assert.True(s.Variants >= 3 && !string.IsNullOrEmpty(s.Bus), s.Id));
    }

    [Fact]
    public void Every_route_vfx_and_surface_target_is_a_known_sound()
    {
        var a = D.Audio;
        foreach (var (key, cands) in a.Routes)
        {
            Assert.Equal(3, key.Split(':').Length);
            Assert.NotEmpty(cands);
            foreach (var c in cands)
                Assert.True(c == "@vfx" || c == "-" || a.Find(c) != null, $"{key} -> {c}");
        }
        foreach (var (fx, id) in a.Vfx) Assert.True(a.Find(id) != null, $"vfx {fx} -> {id}");
        foreach (var (b, id) in a.Surfaces) Assert.True(a.Find(id) != null, $"zemin {b} -> {id}");
        Assert.Contains("ui_red", a.RouteFor("Hud.Menu.cs", "ActivateMenu", "hit")!);
        Assert.Contains("ui_tik", a.RouteFor("Hud.Craft.cs", "CraftPress", "place")!);
        Assert.Null(a.RouteFor("Hud.Craft.cs", "CraftPress", "levelup"));
    }

    [Fact]
    public void Every_creature_Ata_and_Azman_has_its_sounds()
    {
        var d = D;
        var a = d.Audio;
        foreach (var c in d.Creatures.Creatures)
            foreach (var role in a.Wild.Values.Distinct())
                Assert.True(a.Find($"{c.Id}_{role}") != null || (c.Id == "zipzip" && role == "aci"), $"{c.Id}_{role}");
        foreach (var ata in d.Atalar.Atalar)
            foreach (var r in new[] { "evre", "yenilgi" }) Assert.NotNull(a.Find($"{ata.Id}_{r}"));
        foreach (var az in d.Azman.Azmanlar) Assert.NotNull(a.Find($"{az.Id}_yenilgi"));
    }

    [Fact]
    public void Music_states_cover_every_biome_and_Ata()
    {
        var d = D;
        var m = d.Audio.Music2;
        foreach (var b in d.Biomes.Biomes.Keys)
        {
            Assert.True(m.Day.ContainsKey(b), $"gunduz {b}");
            Assert.True(m.Night.ContainsKey(b), $"gece {b}");
        }
        foreach (var ata in d.Atalar.Atalar) Assert.True(m.Ata.ContainsKey(ata.Id), ata.Id);
        Assert.NotNull(m.Menu);
        Assert.NotNull(m.Dawn);
        Assert.All(m.Day.Values.Concat(m.Night.Values).Concat(m.Ata.Values), t => Assert.StartsWith("res://assets/audio/music/", t.File));
    }
}
