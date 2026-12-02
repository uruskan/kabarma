using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>Director: istasyonlar (kurma, uretim), menuler (istasyon, canta, kemer) ve Kargo Rampasi satisi.</summary>
public partial class Director
{
    public Station PlaceStation(PlaceableDef def, Vector3 at, float yaw)
    {
        var st = new Station(this, def);
        AddChild(st);
        st.GlobalPosition = at;
        st.Rotation = new Vector3(0, yaw, 0);
        Stations.Add(st);
        Sfx.Play("place", at, 2f);
        Fx.Burst(at + Vector3.Up * 0.3f, Palette.Ground, 26, 5f, 0.12f, 0.8f);
        GD.Print($"PLACED {def.Id} at {at}");
        Events.RaiseStationPlaced(def.Id);
        return st;
    }

    public void OnProduced(RecipeDef r)
    {
        Events.RaiseProduced(r.Id, r.Out);
        GD.Print($"PRODUCED {r.Id} civi={State.Backpack.Count("civi")} ingot={State.Backpack.Count("copper_ingot")} soup={State.Backpack.Count("sebze_corbasi")}");
    }

    // ---------- Menuler (istasyon, canta, satis) ----------

    public bool MenuOpen => Hud.MenuOpen;

    /// <summary>
    /// Istasyon menusu (E): Uretim paneli o istasyonun tarifleriyle acilir (karar 23; Hud.Craft.cs), tarifler veri sirasiyla.
    /// Paketleme Tezgahi'nin kendi menusu var (kasa doldurma).
    /// </summary>
    public void OpenStationMenu(Station st)
    {
        if (st.Def.Station == "paketleme") { OpenPackingMenu(st); return; }
        if (st.OpenMachineMenu()) return; // tasima M4: otomasyon makineleri, Montaj Makinesi ve Sirt Yazicisi (Station.Automation.cs)
        if (st.Def.Station == "asi_tezgahi") { OpenGraftMenu(st); return; } // tarim4: gen aktarma (Director.Asi.cs)
        if (st.Def.Station == "kabartma_odasi") { OpenSwellRoomMenu(st); return; } // gece4: tek kare ya da hayvan kabartir (Director.KabartmaOdasi.cs)
        if (st.Def.Station == Data.Research.Table) { Hud.OpenResearch(); return; } // zincir: Arastirma Masasi arastirilabilir tarifleri acar (Hud.Craft.Research.cs)
        Hud.OpenCraft(st.Def.Station);
    }

    public bool EatFood(FoodDef ff)
    {
        if (State.Wardrobe.Flag("no_food")) { Hud.Hint(Loc.T("dir.hint_robot_no_food"), 2f); return false; } // Robot Kahya: yemek yiyemez, akuyle sarj olur
        if (State.Backpack.Count(ff.Id) <= 0) { Hud.Hint(Loc.T("dir.hint_none_left", ff.Name), 1f); return false; }
        if (!State.Food.Eat(ff, State.Wardrobe.Mult("food_time"))) { Hud.Hint(Loc.T("dir.hint_food_slots_full"), 1.2f); return false; } // Asci: sure +%30
        State.Backpack.Remove(ff.Id, 1);
        float chargeAdd = ff.Effect("chargeAdd");
        if (chargeAdd > 0f) AbilityRules.AddCharge(Data.Abilities, State.Abilities.Local, chargeAdd); // Pancar Tatlisi: +25 sarj
        Net?.ForwardEat(ff.Id); // ortak: istemcinin cantasi host'ta; "table" ise tum ekibe yayilir
        if (ff.Effect("table") > 0f) { Net?.BroadcastFeast(ff.Id); Hud.Big(ff.Name, Palette.Warning, 2.2f); } // Kooperatif Ziyafeti
        ApplyFoodEffects();
        Sfx.Play("pickup", null, -2f);
        Hud.Hint(Loc.T("dir.hint_ate", ff.Name), 1.5f);
        GD.Print($"ATE {ff.Id}");
        Events.RaiseAte(ff.Id);
        return true;
    }

    /// <summary>Robot Kahya'nin cantadan sarj olabildigi aku esyalari.</summary>
    public static bool IsRobotBattery(string id) => id is "aku_hucresi" or "aku_mk1";

    /// <summary>Robot Kahya uye pasifi: yemek yerine cantadaki Aku Hucresi / Aku Mk1 ile sarj olur (can, dayaniklilik, sarj ve 20 dk guc).</summary>
    public bool ChargeRobotBattery(string itemId = "aku_hucresi")
    {
        if (!State.Wardrobe.Flag("no_food") || !IsRobotBattery(itemId)) return false;
        if (State.Backpack.Count(itemId) <= 0) { Hud.Hint(Loc.T("dir.hint_none_left", ItemNames.Of(itemId)), 1.2f); return false; }
        if (!State.Food.Eat(FoodBuffs.RobotBatteryBuff, State.Wardrobe.Mult("food_time"))) { Hud.Hint(Loc.T("dir.hint_food_slots_full"), 1.2f); return false; }
        State.Backpack.Remove(itemId, 1);
        Net?.ForwardEat(itemId);
        FinishRobotCharge(itemId);
        return true;
    }

    /// <summary>Robot Kahya: yerlestirilmis guc agi akusunden (PowerSystem, 50 Wh) ucretsiz sarj.</summary>
    public bool ChargeRobotFromPower()
    {
        if (!State.Wardrobe.Flag("no_food")) return false;
        if (!State.Food.Eat(FoodBuffs.RobotBatteryBuff, State.Wardrobe.Mult("food_time"))) { Hud.Hint(Loc.T("dir.hint_food_slots_full"), 1.2f); return false; }
        FinishRobotCharge("power");
        return true;
    }

    void FinishRobotCharge(string source)
    {
        ApplyFoodEffects();
        if (Player != null) Player.Hp = Player.MaxHp + State.Food.BonusMaxHp;
        State.Stamina.Refill();
        AbilityRules.AddCharge(Data.Abilities, State.Abilities.Local, 50f);
        Sfx.Play("pickup", null, 0f);
        Hud.Hint(Loc.T("dir.hint_robot_charged"), 1.8f);
        GD.Print($"ROBOT_CHARGE {source}");
    }

    /// <summary>Tab: envanter izgarasi (Hud.Inventory.cs; canta, kemer, 3 yemek yuvasi; ikinci sayfa Defter).</summary>
    public void OpenBagMenu() => Hud.OpenInventory();

    /// <summary>Kargo Rampasi (rampanin dibinde E). Mal cantadan satilmaz: kasayla ya da kabarik urun olarak gider (GDD 13).</summary>
    public void OpenSellMenu() => OpenRampMenu(); // Director.Economy.cs

    public void PlaceOcak(Vector3 at)
    {
        Ocak = new Ocak { Name = "Ocak" };
        AddChild(Ocak);
        Ocak.GlobalPosition = at;
        Player.RespawnPoint = at + new Vector3(0, 0.3f, -2.5f);
        Sfx.Play("place", at, 2f);
        Fx.Burst(at + Vector3.Up * 0.3f, Palette.Ground, 30, 5f, 0.12f, 0.8f);
        Fx.Burst(at + Vector3.Up * 1f, Palette.Warning, 16, 3f, 0.1f, 1f, true, -1f);
        Events.RaiseStationPlaced("ocak");
    }

    // ---------- Satis ----------

    /// <summary>
    /// Cekim'le rampaya birakilan yuk nesnesi (Capa.Cekim). Kargo kasasi rampaya yuklenir (E ile gonderilir);
    /// kabarik urun bos rampadan tek basina hemen firlatilir. Rampada kasa varken kabarik urun alinmaz (GDD 13).
    /// </summary>
    public void SellCrop(SwollenCrop s)
    {
        if (s.Sold) return;
        if (s is CargoCrateNode crate) { LoadCrateOnRamp(crate); return; }
        if (!State.Cargo.CanShipSwollen)
        {
            Hud.Hint(Loc.T("dir.hint_ramp_has_crates"), 2f);
            var g = World.Ground(Pod.PadCenter + (Player.GlobalPosition - Pod.PadCenter).Normalized() * 3.5f);
            s.CreateTween().TweenProperty(s, "global_position", g + Vector3.Up * s.Radius * 0.6f, 0.35f);
            return;
        }
        bool instant = !State.Cargo.FirstSaleDone && Data.Economy.Ramp.FirstSaleInstant;
        s.Sold = true;
        int v = State.Sell(s.CropId, s.Size);
        var tw = s.CreateTween();
        tw.TweenProperty(s, "global_position", Pod.PadCenter + Vector3.Up * s.Radius, 0.3f);
        tw.TweenProperty(s, "scale", Vector3.One * 0.01f, 0.4f).SetDelay(0.2f);
        tw.TweenCallback(Callable.From(s.QueueFree));
        Pod.Launch();
        Sfx.Play("rocket", Pod.PadCenter, 2f);
        if (!instant) Hud.Big(Loc.T("dir.big_sent", v, Data.Economy.Ramp.PayoutSeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture)), Palette.Warning, 3.5f);
        Fx.Burst(Pod.PadCenter + Vector3.Up, Palette.Warning, 40, 8f, 0.12f, 1.2f, true, 6f);
        GD.Print($"SOLD {s.CropId} {s.Size.Id} +{v} credits={State.Credits} instant={instant}");
        Events.RaiseCropShipped(s.CropId, s.Size.Id, v);
    }
}
