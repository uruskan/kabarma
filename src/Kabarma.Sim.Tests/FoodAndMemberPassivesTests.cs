using System;
using System.Collections.Generic;
using System.Linq;
using Kabarma.Sim;
using Xunit;

namespace Kabarma.Sim.Tests;

/// <summary>
/// M4 yemek etkileri (foods.json) ve 12 uye pasifinin (members.json) Sim kural dogrulamasi.
/// </summary>
public class FoodAndMemberPassivesTests
{
    static readonly GameData D = TestData.Load();
    static FoodDef? FoodById(string id) => D.Tool.Foods.FirstOrDefault(f => f.Id == id);

    [Fact]
    public void Every_member_in_members_json_has_all_effect_keys_live()
    {
        foreach (var m in D.Members.Members)
        {
            Assert.NotEmpty(m.Effects);
            foreach (var key in m.Effects.Keys)
                Assert.Contains(key, m.LiveKeys);
        }
    }

    [Fact]
    public void Asci_extends_food_duration_and_grants_bonus_star_on_cook()
    {
        var buffs = new FoodBuffs();
        var soup = FoodById("sebze_corbasi")!;
        Assert.True(buffs.Eat(soup, 1.3f));
        Assert.Equal(soup.Seconds * 1.3f, buffs.Active[0].left, 2);

        var inv = new Inventory(12, 50);
        var recipe = D.Tool.Recipes.First(r => !r.Load && r.Station == "mutfak");
        foreach (var (id, n) in recipe.In) inv.Add(id, n);
        var q = new StationQueue(D, "mutfak") { BonusStars = r => r.Station == "mutfak" ? 1 : 0 };
        if (q.Def is { FuelPerJob: > 0, Fuel.Count: > 0 }) inv.Add(q.Def.Fuel[0], q.Def.FuelPerJob);
        Assert.True(q.Enqueue(recipe, inv));
        Assert.Equal(1, q.Tick(recipe.Seconds + 1f, inv));
        Assert.Equal(recipe.Out, inv.Count(recipe.Id));
        Assert.Equal(recipe.Out, inv.Count(recipe.Id, Inventory.BaseStars + 1));

        // ItemPool (ambardan uretim) yolu da yildizi korur
        var bag2 = new Inventory(12, 50);
        var chest = new Inventory(12, 50);
        foreach (var (id, n) in recipe.In) chest.Add(id, n);
        var pool = new ItemPool(bag2, chest);
        var q2 = new StationQueue(D, "mutfak") { BonusStars = r => r.Station == "mutfak" ? 1 : 0 };
        if (q2.Def is { FuelPerJob: > 0, Fuel.Count: > 0 }) chest.Add(q2.Def.Fuel[0], q2.Def.FuelPerJob);
        Assert.True(q2.Enqueue(recipe, pool));
        Assert.Equal(1, q2.Tick(recipe.Seconds + 1f, pool));
        Assert.Equal(recipe.Out, bag2.Count(recipe.Id, Inventory.BaseStars + 1));
    }

    [Fact]
    public void Robot_battery_buff_roundtrips_through_save_and_load()
    {
        var buffs = new FoodBuffs();
        Assert.True(buffs.Eat(FoodBuffs.RobotBatteryBuff));
        Assert.True(buffs.Has("aku_hucresi"));
        Assert.Equal(FoodBuffs.RobotBatteryBuff.MaxHp, buffs.BonusMaxHp);
        var saved = buffs.Save();
        var loaded = new FoodBuffs();
        loaded.Load(saved, FoodById);
        Assert.True(loaded.Has("aku_hucresi"));
        Assert.Equal(FoodBuffs.RobotBatteryBuff.MaxHp, loaded.BonusMaxHp);
        Assert.Equal(FoodBuffs.RobotBatteryBuff.Seconds, loaded.Active[0].left, 1);
    }

    [Fact]
    public void Food_effects_drive_ability_charge_regen_instant_charge_and_ulti_gain()
    {
        var f = D.Abilities;
        var l1 = new AbilityLoadout { Charge = 20f, SinceSpend = 10f };
        var l2 = new AbilityLoadout { Charge = 20f, SinceSpend = 10f };
        AbilityRules.Tick(f, l1, 2f, 1f);
        AbilityRules.Tick(f, l2, 2f, 1.3f); // Kaktus Serbeti +30% sarj yenilenmesi
        Assert.True(l2.Charge > l1.Charge + 0.1f);

        float before = l1.Charge;
        AbilityRules.AddCharge(f, l1, 25f); // Pancar Tatlisi +25 sarj
        Assert.Equal(before + 25f, l1.Charge, 2);

        l1.Meter = 0f; l2.Meter = 0f;
        AbilityRules.OnKill(f, l1, false, 1f);
        AbilityRules.OnKill(f, l2, false, 1.2f); // Maya Corbasi +20% ulti dolumu
        Assert.Equal(l1.Meter * 1.2f, l2.Meter, 3);

        l1.Meter = 0f; l2.Meter = 0f;
        AbilityRules.OnAtaDamage(f, l1, 0.25f, 1f);
        AbilityRules.OnAtaDamage(f, l2, 0.25f, 1.2f);
        Assert.Equal(l1.Meter * 1.2f, l2.Meter, 3);
    }

    [Fact]
    public void Baklava_slows_gosteri_meter_decay_by_half()
    {
        var n1 = new KabarmaNight(D, D.Kabarma.FirstNight, 42);
        var n2 = new KabarmaNight(D, D.Kabarma.FirstNight, 42) { GosteriDecayScale = 0.5f };
        var zip = D.Creature("zipzip");
        // Dalgalara gec ve Gosteriyi yukselt (seri oldurme)
        float alarm = D.Kabarma.FirstNight.AlarmSeconds + 0.5f;
        n1.Tick(alarm); n2.Tick(alarm);
        for (int i = 0; i < 8; i++) { n1.OnKill(zip); n2.OnKill(zip); }
        float start = n1.Gosteri;
        Assert.True(start > D.Kabarma.Gosteri.Min + 0.05f);
        n1.Tick(1f);
        n2.Tick(1f);
        float drop1 = start - n1.Gosteri;
        float drop2 = start - n2.Gosteri;
        Assert.True(drop1 > 0.001f);
        Assert.Equal(drop1 * 0.5f, drop2, 3);
    }

    [Fact]
    public void Climate_immune_and_food_resists_reduce_biome_hazard_drain()
    {
        var c = new BiomeClimate(D);
        var baseCold = c.Exposure("ayaz_yaylasi", new ClimateContext())[0];
        var immuneCold = c.Exposure("ayaz_yaylasi", new ClimateContext { ClimateImmune = true })[0];
        Assert.False(baseCold.Resisted);
        Assert.True(immuneCold.Resisted);
        Assert.Equal(0f, immuneCold.DrainPerSecond);

        // Acili Ezme coldResist 0.30 -> soguk suzmesini %30 azaltir
        var spicy = c.Exposure("ayaz_yaylasi", new ClimateContext { FoodEffects = new Dictionary<string, float> { ["coldResist"] = 0.3f } })[0];
        Assert.False(spicy.Resisted);
        Assert.Equal(baseCold.DrainPerSecond * 0.7f, spicy.DrainPerSecond, 3);

        // Karpuz Dilimi heatResist 0.35 -> sicak suzmesini %35 azaltir
        var baseHeat = c.Exposure("kizil_kanyon", new ClimateContext())[0];
        var melon = c.Exposure("kizil_kanyon", new ClimateContext { FoodEffects = new Dictionary<string, float> { ["heatResist"] = 0.35f } })[0];
        Assert.Equal(baseHeat.DrainPerSecond * 0.65f, melon.DrainPerSecond, 3);

        // Sarimsakli Yogurt poisonResist 0.50 -> zehirli gaz suzmesini %50 azaltir
        var baseGas = c.Exposure("isil_sazlik", new ClimateContext { Zones = new HashSet<string> { "gas_pit" } })[0];
        var garlic = c.Exposure("isil_sazlik", new ClimateContext { Zones = new HashSet<string> { "gas_pit" }, FoodEffects = new Dictionary<string, float> { ["poisonResist"] = 0.5f } })[0];
        Assert.Equal(baseGas.DrainPerSecond * 0.5f, garlic.DrainPerSecond, 3);

        // Maya Ezmesi mayaBurnResist 0.75 -> Gobek yanmasini %75 azaltir
        var baseBurn = c.Exposure("gobek", new ClimateContext())[0];
        var paste = c.Exposure("gobek", new ClimateContext { FoodEffects = new Dictionary<string, float> { ["mayaBurnResist"] = 0.75f } })[0];
        Assert.Equal(baseBurn.DrainPerSecond * 0.25f, paste.DrainPerSecond, 3);
    }

    [Fact]
    public void Coban_and_Nine_passives_affect_taming_happiness_and_commands()
    {
        var rules = new HusbandryRules(D.Husbandry, D.Calendar);
        var a1 = new PenAnimal { Species = "pofuduk", Genes = new AnimalGenes { B = 1, U = 1, V = 1, K = 1 } };
        var a2 = new PenAnimal { Species = "pofuduk", Genes = new AnimalGenes { B = 1, U = 1, V = 1, K = 1 } };
        string food = rules.Species("pofuduk").Food;
        rules.Feed(a1, food, 1f);
        rules.Feed(a2, food, 2f); // Coban x2 evcillestirme
        Assert.Equal(a1.Trust * 2f, a2.Trust, 3);

        // Coban mutluluk +10
        var needs = new Needs(true, true, false, true, false, false, 0);
        Assert.Equal(rules.Target(needs) + 10f, rules.Target(needs, 10f), 2);

        // Nine: hayvanlar dusuk uysallikta bile her zaman dinler
        var lowU = new PenAnimal { Species = "pofuduk", Trust = 1f, Genes = new AnimalGenes { B = 1, U = 1, V = 1, K = 1 } };
        var rng = new RanchRng { State = 7 };
        int ok = 0;
        for (int i = 0; i < 40; i++) if (rules.Command(lowU, "izle", rng, alwaysObey: true)) ok++;
        Assert.Equal(40, ok);
    }

    [Fact]
    public void Gidak_kostumlu_calms_shy_herbivores_but_not_aggressive_predators()
    {
        var shy = D.Creature("dalli");
        var h1 = new WildHerdState { HomeX = 0, HomeZ = 0, WanderX = 0, WanderZ = 0, Rand = 11 };
        var s1 = new WildState { X = 0, Z = 0, Hp = shy.Hp, Rand = 3 };
        var calmSense = new WildSense { PlayerX = shy.Wild!.FleeRadius - 1f, PlayerZ = 0f, HerbivoreCalm = true };
        var step1 = WildBrain.Step(shy, h1, s1, calmSense, 0.1f);
        Assert.NotEqual(WildMode.Flee, step1.Mode);
        Assert.NotEqual(WildMode.Alert, step1.Mode);

        // Yirtici (bozuk) yine de uyarir/saldirir
        var pred = D.Creature("bozuk");
        var h2 = new WildHerdState { HomeX = 0, HomeZ = 0, WanderX = 0, WanderZ = 0, Rand = 11 };
        var s2 = new WildState { X = 0, Z = 0, Hp = pred.Hp, Rand = 3 };
        var step2 = WildBrain.Step(pred, h2, s2, new WildSense { PlayerX = 2f, PlayerZ = 0f, HerbivoreCalm = true }, 0.1f);
        Assert.True(step2.Mode is WildMode.Warn or WildMode.Charge);
    }

    [Fact]
    public void Holding_firarisi_boosts_holding_parcasi_loot_by_25_percent()
    {
        var gs = new GameState(D);
        var loot = new HoldingLoot("camp", new Dictionary<string, int> { ["holding_parcasi"] = 4, ["bakir"] = 4 }, 0, "");
        var bag1 = new Inventory(12, 50);
        gs.ApplyLoot(loot, bag1);
        Assert.Equal(4, bag1.Count("holding_parcasi"));
        Assert.Equal(4, bag1.Count("bakir"));

        gs.Wardrobe.Unlock("member", "holding_firarisi");
        gs.Wardrobe.SetMember("holding_firarisi");
        var bag2 = new Inventory(12, 50);
        gs.ApplyLoot(loot, bag2);
        Assert.Equal(5, bag2.Count("holding_parcasi")); // 4 * 1.25 = 5
        Assert.Equal(4, bag2.Count("bakir"));           // diger ganimet degismez
    }
}
