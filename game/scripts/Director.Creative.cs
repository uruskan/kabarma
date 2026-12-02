using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Director: Yaratici / serbest deneme kipi (owner-requested sandbox). Yalniz State.IsCreative == true iken etkin.
/// F9 ile CreativePanel acilir; N tusu serbest ucusu acar/kapatir. Normal oyuna sifir etki.
/// </summary>
public partial class Director
{
    public CreativePanel CreativePanel { get; private set; }
    KabarmaNight _creativeCardNight;

    void InitCreative()
    {
        CreativePanel = new CreativePanel(this) { Name = "CreativePanel" };
        AddChild(CreativePanel);
        if (Main.Args.ContainsKey("creativetest"))
            AddChild(new CreativeTest(this) { Name = "CreativeTest" });
        if (State.IsCreative)
            GD.Print("CREATIVE mode active (F9 panel, N free flight, achievements disabled)");
    }

    /// <summary>Gunduz acilan Yaratici kart teklifinde kart secimi.</summary>
    void ChooseCreativeCard(int i)
    {
        if (!State.IsCreative || _creativeCardNight?.Offer == null) return;
        var card = _creativeCardNight.Choose(i);
        if (card != null)
        {
            int rank = _creativeCardNight.Rank(card.Id);
            Hud.Big($"{card.Name} {(rank > 1 ? Loc.T("dir.card_rank", rank) : "")}", Palette.MayaViolet, 1.6f);
            Sfx.Play("pickup", null, -4f);
        }
        Hud.ShowOffer(_creativeCardNight.Offer, _creativeCardNight);
        _slowMo = 1f;
    }

    /// <summary>Oyuncunun onunde yere oturan guvenli bir dogma noktasi.</summary>
    Vector3 CreativeAhead(float dist = 5.5f)
    {
        var fwd = -Player.Cam.GlobalBasis.Z;
        fwd.Y = 0;
        if (fwd.LengthSquared() < 0.01f) fwd = Vector3.Forward;
        fwd = fwd.Normalized();
        return World.Ground(Player.GlobalPosition + fwd * dist);
    }

    public bool CreativeTeleport(Vector3 pos, string label = null)
    {
        if (!State.IsCreative) return false;
        if (Riding != null) LeaveVehicle();
        var at = World.Ground(pos) + Vector3.Up * 0.45f;
        Player.GlobalPosition = at;
        Player.Velocity = Vector3.Zero;
        World.SnapBiomeMix(at);
        Sfx.Play("place", null, -10f);
        if (!string.IsNullOrEmpty(label)) Hud.Hint(Loc.T("creative.msg_tp", label), 2f);
        GD.Print($"CREATIVE teleport {label ?? "-"} -> ({at.X:0.0}, {at.Y:0.0}, {at.Z:0.0})");
        return true;
    }

    public Vector3 CreativeBiomePos(string biomeId)
    {
        if (biomeId == World.Biomes.World.Biome) return Ocak != null ? OcakPos + new Vector3(0, 0, 4f) : PodPos + new Vector3(0, 0, 4f);
        var rect = World.BiomeRect(biomeId, 16f);
        Vector3 best = World.Ground(new Vector3(rect.GetCenter().X, 0, rect.GetCenter().Y));
        float bestScore = -1e9f;
        float stepX = Mathf.Max(16f, rect.Size.X / 16f);
        float stepZ = Mathf.Max(16f, rect.Size.Y / 16f);
        for (float x = rect.Position.X; x <= rect.End.X; x += stepX)
        for (float z = rect.Position.Y; z <= rect.End.Y; z += stepZ)
        {
            float w = World.Map.Weight(biomeId, x, z);
            if (w < 0.5f) continue;
            float h = World.HeightAt(x, z);
            if (World.HasLake && h < World.WaterLevel + 0.4f) continue;
            float slope = World.SlopeAt(x, z);
            float score = w * 100f - slope * 2f;
            if (score > bestScore) { bestScore = score; best = new Vector3(x, h, z); }
        }
        return best;
    }

    public bool CreativeTeleportBiome(string biomeId)
    {
        if (!State.IsCreative) return false;
        string name = Data.Biomes.Biomes.TryGetValue(biomeId, out var b) ? b.Name : biomeId;
        return CreativeTeleport(CreativeBiomePos(biomeId), name);
    }

    public bool CreativeTeleportAta(string ataId)
    {
        if (!State.IsCreative || Atalar == null) return false;
        Atalar.Place(ataId);
        var def = Data.Atalar.Get(ataId);
        var pos = Atalar.AltarPos(def) + new Vector3(0, 0, -4f);
        return CreativeTeleport(pos, def.Name);
    }

    public bool CreativeTeleportOyuk(string biomeId)
    {
        if (!State.IsCreative) return false;
        var poi = World.Pois.FirstOrDefault(p => p.Type == "oyuk" && p.Biome == biomeId)
                  ?? World.Pois.FirstOrDefault(p => p.Type == "oyuk" && World.Map.BiomeAt(p.X, p.Z) == biomeId);
        if (poi == null) return false;
        string bName = Data.Biomes.Biomes.TryGetValue(biomeId, out var b) ? b.Name : biomeId;
        return CreativeTeleport(World.PoiPos(poi) + new Vector3(0, 0, 5f), $"{bName} ({Loc.T("creative.oyuk_word")})");
    }

    public bool CreativeTeleportHolding(int slot)
    {
        if (!State.IsCreative) return false;
        State.Holding.CreativeEnsureCamps(Mathf.Max(1, State.Calendar.Day));
        var camp = State.Holding.State.Camps.FirstOrDefault(c => c.Slot == slot);
        if (camp == null) return false;
        string label = camp.Kind == "hq" ? Loc.T("creative.holding_hq") : Loc.T("creative.holding_camp", slot);
        return CreativeTeleport(new Vector3(camp.X, 0, camp.Z + 18f), label);
    }

    public bool CreativeSpawnVehicle(string id)
    {
        if (!State.IsCreative) return false;
        var at = CreativeAhead(id == "zeplin" ? 10f : 5.5f);
        if (id == "el_arabasi")
        {
            var cart = new ElArabasi(this);
            AddChild(cart);
            cart.GlobalTransform = new Transform3D(new Basis(Vector3.Up, Player.Visual.Rotation.Y), at + Vector3.Up * 0.2f);
            Carts.Add(cart);
            cart.TreeExiting += () => Carts.Remove(cart);
            Fx.Burst(at + Vector3.Up * 0.5f, Palette.Warning, 16, 3f, 0.08f, 0.5f);
            Sfx.Play("place", at, -4f);
            Hud.Hint(Loc.T("creative.msg_spawned", ItemNames.Of(id)), 2f);
            GD.Print($"CREATIVE vehicle el_arabasi at {at}");
            return true;
        }
        var def = Data.Vehicles.Vehicles.FirstOrDefault(v => v.Id == id);
        if (def == null) return false;
        var st = Kabarma.Sim.Vehicles.New(def, _nextVehicleId++, at.X, at.Z, Player.Visual.Rotation.Y);
        st.Y = at.Y;
        st.Parked = def.Kind == "air";
        Kabarma.Sim.Vehicles.Refuel(def, st, def.TankUnits);
        var node = SpawnVehicle(def, st);
        Fx.Burst(node.GlobalPosition + Vector3.Up * 0.8f, Palette.Warning, 20, 4f, 0.1f, 0.6f);
        Sfx.Play("place", node.GlobalPosition, -4f);
        Hud.Hint(Loc.T("creative.msg_spawned", def.Name), 2f);
        GD.Print($"CREATIVE vehicle {def.Id}#{st.Id} at {at}");
        return true;
    }

    public bool CreativeSpawnCreature(string speciesId)
    {
        if (!State.IsCreative || Wildlife == null) return false;
        var def = Data.Creatures.Creatures.FirstOrDefault(c => c.Id == speciesId);
        if (def == null) return false;
        var at = CreativeAhead(6f);
        var list = Wildlife.Spawn(def, at, count: 1);
        if (list.Count == 0) return false;
        Fx.Burst(at + Vector3.Up * 0.5f, Palette.MayaTeal, 14, 3f, 0.08f, 0.5f);
        Hud.Hint(Loc.T("creative.msg_spawned", def.Name), 1.8f);
        GD.Print($"CREATIVE creature {def.Id} at {at}");
        return true;
    }

    public bool CreativeSpawnAzman(string azmanId)
    {
        if (!State.IsCreative || Azman == null) return false;
        var def = Data.Azman.Azmanlar.FirstOrDefault(a => a.Id == azmanId);
        if (def == null) return false;
        var at = CreativeAhead(10f);
        var actor = Azman.Summon(def.Id, Mathf.Max(1, State.UnlockedKs), at);
        if (actor == null) return false;
        Fx.Burst(at + Vector3.Up * 1.2f, Palette.HoldingRed, 24, 5f, 0.12f, 0.7f);
        Hud.Hint(Loc.T("creative.msg_spawned", def.Name), 2f);
        GD.Print($"CREATIVE azman {def.Id} at {at}");
        return true;
    }

    public bool CreativeSpawnAta(string ataId)
    {
        if (!State.IsCreative || Atalar == null) return false;
        Atalar.Place(ataId);
        var def = Data.Atalar.Get(ataId);
        var arena = Atalar.AltarPos(def);
        if (Player.GlobalPosition.DistanceTo(arena) > 45f) CreativeTeleportAta(ataId);
        bool ok = Atalar.DevSummon(ataId);
        if (ok) Hud.Hint(Loc.T("creative.msg_spawned", def.Name), 2.5f);
        return ok;
    }

    public bool CreativeSpawnHoldingUnit(string kind)
    {
        if (!State.IsCreative) return false;
        State.Holding.CreativeEnsureCamps(Mathf.Max(1, State.Calendar.Day));
        var camp = State.Holding.FirstCamp;
        if (camp == null) return false;
        var u = State.Holding.SpawnUnit(camp.Id, kind, "camp");
        if (u == null) return false;
        var at = CreativeAhead(7f);
        u.X = at.X; u.Z = at.Z;
        var ud = Data.Holding.Unit(kind);
        Hud.Hint(Loc.T("creative.msg_spawned", ud?.Name ?? kind), 1.8f);
        GD.Print($"CREATIVE holding unit {kind} at {at}");
        return true;
    }

    public bool CreativeStartKabarma(int ks)
    {
        if (!State.IsCreative) return false;
        if (NightActive) CreativeStopKabarma();
        if (Phase != Act.Free && Phase != Act.Report) Phase = Act.Free;
        if (State.Kabarma.HighestCleared < ks) State.Kabarma.HighestCleared = Math.Min(ks, Data.Kabarma.Full.MaxKs);
        bool ok = StartKabarma(KabarmaKind.Full, ks);
        if (ok) Hud.Hint(Loc.T("creative.msg_kabarma_start", ks), 2.5f);
        return ok;
    }

    public bool CreativeStopKabarma()
    {
        if (!State.IsCreative) return false;
        if (!NightActive && Phase != Act.Dusk) return false;
        if (Night != null && Night.Phase != NightPhase.Dawn)
        {
            BeginDawn();
        }
        Phase = Act.Free;
        if (Hud.ReportOpen) CloseReport();
        World.SetNight(0f);
        World.SetDay(0f);
        Hud.Hint(Loc.T("creative.msg_kabarma_stop"), 2f);
        GD.Print("CREATIVE kabarma stopped");
        return true;
    }

    public bool CreativeOpenCardOffer()
    {
        if (!State.IsCreative) return false;
        if (NightActive && Night != null)
        {
            var offer = Night.CreativeOpenOffer();
            RefreshOffer();
            return offer != null;
        }
        var spec = State.KabarmaSpecFor(KabarmaKind.Drill, 1, 1, OcakPos.X, OcakPos.Z);
        _creativeCardNight ??= new KabarmaNight(Data, Waves.Compose(Data, spec), spec.Seed + 17, null, State.CardBook);
        var o = _creativeCardNight.CreativeOpenOffer();
        if (o == null) return false;
        Hud.ShowOffer(o, _creativeCardNight);
        return true;
    }

    public int CreativeGrowNearbyCrops(bool swell)
    {
        if (!State.IsCreative) return 0;
        var p = Player.GlobalPosition;
        int n = State.Farm.CreativeGrowNearby(p.X, p.Z, 40f, Mathf.Max(1, State.UnlockedKs), swell);
        Hud.Hint(Loc.T(swell ? "creative.msg_swelled" : "creative.msg_grown", n), 2f);
        return n;
    }

    public void CreativeFullHeal()
    {
        if (!State.IsCreative) return;
        Player.Hp = Player.MaxHp;
        Player.Shield = Player.ShieldMax;
        State.Stamina.Refill();
        Sfx.Play("pickup", null, -6f);
        Hud.Hint(Loc.T("creative.msg_healed"), 1.6f);
    }

    public void CreativeSetTime(string key)
    {
        if (!State.IsCreative) return;
        World.ForceTime(key);
        Hud.Hint(Loc.T("creative.msg_time", key ?? Loc.T("creative.time_auto")), 1.6f);
    }

    public void CreativeSetWeather(string mode)
    {
        if (!State.IsCreative) return;
        float? fog = mode switch { "clear" => 0.0004f, "misty" => 0.011f, _ => null };
        string label = mode switch { "clear" => Loc.T("creative.weather_clear"), "misty" => Loc.T("creative.weather_misty"), _ => Loc.T("creative.weather_default") };
        World.SetCreativeFog(fog);
        Hud.Hint(Loc.T("creative.msg_weather", label), 1.6f);
    }
}
