using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kabarma.Sim;
using Xunit;

namespace Kabarma.Sim.Tests;

/// <summary>
/// Tum 42 orders.json is emri olcusunun kodda canli baglantisi, Sim olcu testleri ve
/// Nine (20 Kabarma) uye acilis kuralinin dogrulamasi.
/// </summary>
public class OrdersWiringTests
{
    static readonly GameData D = TestData.Load();

    [Fact]
    public void Every_measure_in_orders_json_is_reported_by_production_code()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var roots = new[] { Path.Combine(repoRoot, "src", "Kabarma.Sim"), Path.Combine(repoRoot, "game", "scripts") };
        var code = string.Join("\n", roots.SelectMany(r => Directory.EnumerateFiles(r, "*.cs", SearchOption.AllDirectories))
            .Where(p => !Path.GetFileName(p).Contains("Test", StringComparison.OrdinalIgnoreCase)
                     && !Path.GetFileName(p).StartsWith("Bot", StringComparison.OrdinalIgnoreCase))
            .Select(File.ReadAllText));

        var measures = D.Orders.Chains.SelectMany(c => c.Steps).Select(s => s.Measure).Distinct().OrderBy(x => x).ToList();
        Assert.NotEmpty(measures);
        var missing = measures.Where(m => !code.Contains($"\"{m}\"", StringComparison.Ordinal)).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Sim_measures_report_alaca_scan_power_signal_hot_cargo_kg_and_animal_gene()
    {
        var gs = new GameState(D, 4417);
        gs.Orders.OpenDefter();

        // 1) scan_entry (Ansiklopedist)
        var scanEntry = D.Research.Scan.Entries[0];
        Assert.True(gs.Research.Scan(scanEntry.Kind, scanEntry.Id) > 0);
        Assert.Equal(1, gs.Orders.Chain("ansiklopedist")!.Count("scan_entry"));

        // 2) alaca_crop & alaca_line (Alaca Bahce & Koleksiyoncu)
        var crop = D.Crops.Crops[0];
        int ax = -1;
        for (int x = 0; x < 30; x++)
        {
            gs.Backpack.Add(crop.SeedId, 1);
            gs.Farm.Seeds.Add(crop.Id, new Genes { V = 1, H = 1, D = 1, M = 1 }, "benekli");
            Assert.True(gs.Farm.Till(x, 0));
            Assert.True(gs.Farm.Plant(x, 0, crop.Id, gs.Backpack, gs.Rng));
            if (gs.Farm.Get(x, 0)!.Alaca != null) { ax = x; break; }
        }
        Assert.True(ax >= 0);
        Assert.True(gs.Farm.Water(ax, 0));
        gs.Farm.Tick(crop.GrowSeconds + 100f, light: true);
        var h = gs.Farm.HarvestFull(ax, 0, gs.Rng);
        Assert.NotNull(h);
        Assert.Equal(1, gs.Orders.Chain("alaca_bahce")!.Count("alaca_crop"));
        Assert.Equal(1, gs.Orders.Chain("koleksiyoncu")!.Count("alaca_line"));

        // 3) animal_gene & animal alaca_line (Cins Hayvan & Koleksiyoncu)
        gs.ReportAnimalProgress(new PenAnimal
        {
            Species = "pofuduk",
            Alaca = "altin",
            Genes = new AnimalGenes { B = 4, U = 8, V = 3, K = 5 },
        });
        Assert.Equal(8, gs.Orders.Chain("cins_hayvan")!.Count("animal_gene"));
        Assert.Equal(2, gs.Orders.Chain("koleksiyoncu")!.Count("alaca_line"));

        // 4) power_w & signal_receiver (Elektrikci & Mantikci)
        var gen = gs.Power.Add(D.Power, "ruzgar_gulu", 0, 0, 0);
        var btn = gs.Power.Add(D.Power, "dugme", 1, 0, 0);
        var lamp = gs.Power.Add(D.Power, "elektrik_lambasi", 2, 0, 0);
        Assert.NotNull(gs.Power.Connect(D.Power, gen.Id, lamp.Id, signal: false));
        Assert.NotNull(gs.Power.Connect(D.Power, btn.Id, lamp.Id, signal: true));
        gs.TickPower(1f);
        Assert.True(gs.Orders.Chain("elektrikci")!.Count("power_w") > 0);
        Assert.Equal(1, gs.Orders.Chain("mantikci")!.Count("signal_receiver"));

        // 5) cargo_kg & hot_cargo (Nakliyeci & Borsaci)
        for (int day = 2; day <= 10 && !D.Market.Categories.Any(c => gs.Market.IsHot(c.Id)); day++) gs.Market.OnMorning(day);
        var hotCat = D.Market.Categories.First(c => gs.Market.IsHot(c.Id));
        var hotItem = D.Tool.Prices.Keys.First(id => gs.Market.Category(id) == hotCat.Id && gs.Cargo.Pricing.Sellable(id));
        gs.Backpack.Add(hotItem, 5);
        Assert.True(gs.Cargo.Pack(gs.Backpack, hotItem, 5) > 0);
        var crate = gs.Cargo.Close()!;
        Assert.True(gs.Cargo.LoadCrate(crate));
        Assert.True(gs.Cargo.LaunchCrates() > 0);
        Assert.Equal(1, gs.Orders.Chain("borsaci")!.Count("hot_cargo"));
        Assert.True(gs.Orders.Chain("nakliyeci")!.Count("cargo_kg") >= (int)MathF.Round(crate.Kg));

        var sizeM = D.Crops.SizeClasses.First(s => s.Id == "M");
        int kgBefore = gs.Orders.Chain("nakliyeci")!.Count("cargo_kg");
        Assert.True(gs.Sell(crop.Id, sizeM) > 0);
        Assert.Equal(kgBefore + (int)MathF.Round(sizeM.Kg), gs.Orders.Chain("nakliyeci")!.Count("cargo_kg"));
    }

    [Fact]
    public void Twenty_kabarma_nights_unlocks_nine_member()
    {
        var gs = new GameState(D, 4417);
        Assert.False(gs.Wardrobe.HasMember("nine"));
        for (int i = 0; i < 20; i++)
        {
            var n = gs.StartNight();
            int guard = 0;
            while (n.Phase != NightPhase.Dawn && guard++ < 200) n.Tick(10f);
            Assert.Equal(NightPhase.Dawn, n.Phase);
        }
        Assert.True(gs.Wardrobe.HasMember("nine"));
    }
}
