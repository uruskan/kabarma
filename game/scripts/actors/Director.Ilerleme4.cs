using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Director, ilerleme4 (M4): zincir odullerinin sahiplerine baglanmasi (kart, Nisan, uye, kozmetik, plan, esya) ve
/// tum 42 orders.json is emri olcusunun kaynaklari. Kural Sim'dedir (Orders, Wardrobe, CardBook, Catalog); burasi baglanti.
/// </summary>
public partial class Director
{
    bool _wasKnocked;

    void WireProgress4()
    {
        var s = State;
        // --- zincir odulleri: kart, Nisan, plan, esya (uye ve kozmetik: InitDolap) ---
        void Grant(string kind, string id, bool live)
        {
            if (kind == "card") s.CardBook.Unlock(id, "order");
            else if (kind == "nisan" && live) s.CardBook.AddPoint(id);
            else if (kind == "plan")
            {
                s.Known.Add(id);
                if (live) s.Backpack.Add(id, 1);
            }
            else if (kind == "item")
            {
                if (id == "plan_defteri_yuva") s.Build.PlanBook.EnsureSlots(Data.Build.PlanBook.Slots + 4);
                else { s.Known.Add(id); if (live) s.Backpack.Add(id, 1); }
            }
        }
        s.Orders.GrantMade += (_, g) => Grant(g.Kind, g.Id, live: true);
        foreach (var key in s.Orders.Granted.ToList())
        {
            int i = key.IndexOf(':');
            if (i > 0 && key[..i] is "card" or "plan" or "item") Grant(key[..i], key[(i + 1)..], live: false);
        }

        // --- is emri olculeri ---
        Events.PiecePlaced += _ => s.Orders.Report("build_piece");
        Events.StationPlaced += id =>
        {
            s.Orders.ReportKey("machine_kind", id);
            UpdateComfortAllBeds();
        };
        Events.Produced += (item, n) =>
        {
            if (n <= 0) return;
            s.Orders.Report("machine_output", n);
            if (Data.Tool.Foods.Any(f => f.Id == item)) s.Orders.ReportKey("dish_kind", item);
        };
        Events.Sold += (item, _, _) => s.Orders.ReportKey("sold_kind", item);   // credits_earned, cargo_kg, hot_cargo ve wheel_spin Sim'de
        Events.CropShipped += (crop, _, _) => s.Orders.ReportKey("sold_kind", crop);
        Events.OyukCleared += id => s.Orders.ReportKey("oyuk_cleared", id);
        Events.AtaDefeated += _ => s.Orders.Report("ata_defeated");
        Events.HoldingCoreDestroyed += _ => s.Wardrobe.Unlock("member", "holding_firarisi"); // Holding Belasi 4. adim (ICERIK §9)
        void SyncAnimalOrders() { foreach (var a in s.Coop.Animals) s.ReportAnimalProgress(a); }
        Events.AnimalPenned += _ => SyncAnimalOrders();
        Events.AnimalTamed += _ => SyncAnimalOrders();
        Events.AnimalBorn += _ => SyncAnimalOrders();

        // --- katalog kozmetigi ve Cark ---
        s.Catalog.OwnsCosmetic = id => s.Wardrobe.HasCosmetic(id);
        s.Catalog.CosmeticBought += id => s.Wardrobe.Unlock("cosmetic", id);
    }

    /// <summary>GDD §3.4 Konfor puani (1-20): yatagin 10 m cevresindeki farkli mobilya ve sus turlerinin sayisi.</summary>
    public int ComputeComfort(Vector3 bedPos)
    {
        var kinds = new System.Collections.Generic.HashSet<string>();
        foreach (var f in Furniture)
            if (IsInstanceValid(f) && !f.Def.Spawn && f.GlobalPosition.DistanceTo(bedPos) <= 10f)
                kinds.Add(f.Def.Id);
        if (Pens != null)
            foreach (var p in Pens.Props)
                if (IsInstanceValid(p) && !p.IsDoor && p.GlobalPosition.DistanceTo(bedPos) <= 10f)
                    kinds.Add(p.Def.Id);
        return Mathf.Clamp(kinds.Count, 0, 20);
    }

    /// <summary>Yatagin yanindaki konfor puanini hesaplar ve Mimar zincirine bildirir.</summary>
    public int UpdateComfortNear(Vector3 bedPos)
    {
        int c = ComputeComfort(bedPos);
        if (c > 0) State.Orders.Level("comfort", c);
        return c;
    }

    void UpdateComfortAllBeds()
    {
        foreach (var f in Furniture)
            if (IsInstanceValid(f) && f.Def.Spawn) UpdateComfortNear(f.GlobalPosition);
    }

    /// <summary>Yere serilme sayaci (Ezilenler Kulubu): Player.Down gecisi.</summary>
    public void TickProgress4Public() => TickProgress4();

    void TickProgress4()
    {
        bool down = Player != null && Player.Down;
        if (down && !_wasKnocked) State.Orders.Report("knockdown");
        _wasKnocked = down;
    }

    /// <summary>Tohum Carki "kozmetik" odulu: dolapta acilmamis bir cark/katalog kozmetigi.</summary>
    void WheelCosmetic(string rewardId)
    {
        if (rewardId != "kozmetik") return;
        var id = State.Wardrobe.WheelPick(State.MasteryRng);
        if (id == null) { Hud?.Hint(Loc.T("wheel.all_cosmetics_owned"), 3f); return; }
        State.Wardrobe.Unlock("cosmetic", id);
    }
}
