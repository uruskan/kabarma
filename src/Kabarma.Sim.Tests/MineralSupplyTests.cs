using System;
using System.Collections.Generic;
using System.Linq;
using Kabarma.Sim;
using Xunit;

namespace Kabarma.Sim.Tests;

/// <summary>
/// v1.0 dunya maden arz-talep guvencesi (biomes.json + recipes.json + atalar.json):
/// Bolum 1-6 zorunlu istasyon ve Ata adaklarinin gerektirdigi kil, bakir, demir ve titan cevheri
/// dunyadaki en dusuk toplam maden verimini asla asamaz; tukenmis dugumler gunluk yenilenir.
/// </summary>
public class MineralSupplyTests
{
    static readonly GameData D = TestData.Load();

    static int MinWorldUnits(string item)
    {
        int total = 0;
        foreach (var b in D.Biomes.Biomes.Values)
            foreach (var n in b.Nodes)
            {
                if (n.Item != item) continue;
                int count = n.Positions.Count + n.ShoreCount + n.ScatterCount;
                int minPerNode = n.Units.Count > 0 ? n.Units[0] : 1;
                total += count * minPerNode;
            }
        return total;
    }

    static Dictionary<string, int> ExpandRaw(Dictionary<string, int> need, HashSet<string> rawItems)
    {
        var recipes = D.Tool.Recipes.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First());
        var acc = new Dictionary<string, int>();
        var stack = new Stack<(string id, int qty)>();
        foreach (var (k, v) in need) stack.Push((k, v));
        int guard = 0;
        while (stack.Count > 0 && guard++ < 5000)
        {
            var (id, qty) = stack.Pop();
            if (qty <= 0) continue;
            if (rawItems.Contains(id) || !recipes.TryGetValue(id, out var r) || r.In.Count == 0)
            {
                acc[id] = acc.GetValueOrDefault(id) + qty;
                continue;
            }
            int runs = (qty + Math.Max(1, r.Out) - 1) / Math.Max(1, r.Out);
            foreach (var (inId, inQty) in r.In) stack.Push((inId, inQty * runs));
        }
        return acc;
    }

    [Fact]
    public void World_mineral_respawn_days_is_configured_in_biomes_json()
    {
        Assert.InRange(D.Biomes.World.MineralRespawnDays, 1, 14);
    }

    [Fact]
    public void Island_minimum_mineral_supply_comfortably_exceeds_mandatory_campaign_demand()
    {
        // Bolum 1-6 zorunlu istasyonlar + Ata adaklari (tek oyunculu asgari agac)
        var mandatory = new Dictionary<string, int>();
        string[] coreStations =
        {
            "tezgah", "tas_firin", "arastirma_masasi", "komur_ocagi", "demirci_ocagi",
            "bicki", "yuksek_firin", "cam_ocagi", "kimya_tezgahi", "elektronik_tezgahi",
            "rafineri", "kristal_kesici", "batarya_tezgahi", "maya_dokumhanesi",
        };
        foreach (var st in coreStations) mandatory[st] = mandatory.GetValueOrDefault(st) + 1;
        // Ata adaklari (atalar.json offering)
        foreach (var a in D.Atalar.Atalar)
            foreach (var off in a.Offering)
                if (!off.Swollen && !string.IsNullOrEmpty(off.Item))
                    mandatory[off.Item] = mandatory.GetValueOrDefault(off.Item) + off.Count;

        var rawSet = new HashSet<string> { "clay", "copper_ore", "iron_ore", "titan_ore", "stone", "wood", "hard_wood" };
        var rawDemand = ExpandRaw(mandatory, rawSet);

        // Tek oyuncu zorunlu talebinin ustunde en az %50 pay + ortak oyun payi
        foreach (var item in new[] { "clay", "copper_ore", "iron_ore", "titan_ore" })
        {
            int supply = MinWorldUnits(item);
            int demand = rawDemand.GetValueOrDefault(item);
            Assert.True(supply >= (int)(demand * 1.5f),
                $"{item}: dunya en dusuk arzi ({supply}) zorunlu kampanya talebinin 1.5x'inden ({(int)(demand * 1.5f)}; talep={demand}) az!");
        }
    }

    [Fact]
    public void Clay_exists_in_both_altin_cayir_and_isil_sazlik()
    {
        Assert.Contains(D.Biomes.Biomes["altin_cayir"].Nodes, n => n.Item == "clay");
        Assert.Contains(D.Biomes.Biomes["isil_sazlik"].Nodes, n => n.Item == "clay");
        Assert.True(MinWorldUnits("clay") >= 250);
        Assert.True(MinWorldUnits("copper_ore") >= 250);
        Assert.True(MinWorldUnits("iron_ore") >= 800);
        Assert.True(MinWorldUnits("titan_ore") >= 220);
    }
}
