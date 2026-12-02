using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Director: ilk gunun adim tepkileri (GDD 24 sirasi; PLAN 1.4): adim sayaclari, adim baslangici, Suna'nin
/// replikleri (kimlikle, Director.Pen.cs SayLine), rapor kapanisi, hasat sayaci, sinama kisayolu.
/// Yeni adim: scenario.json'a adim, WireScenario'ya bir sayac satiri (gerekirse bir OnStepStart satiri), Bot.Xxx.cs'e bir isleyici.
/// </summary>
public partial class Director
{
    readonly HashSet<(int, int)> _wateredPlots = new();
    readonly HashSet<string> _madeThisStep = new();
    readonly HashSet<string> _placedIds = new();

    /// <summary>
    /// Oyun olaylarini (Events) senaryo adim sayaclarina baglar: adim basina bir satir.
    /// Her olay adim sirasi gelmeden once de geriye donuk kaydedilir (Scenario.Record / RecordMax);
    /// boylece erken kurulan Ocak/Tezgah, erken ekilen tarla veya erken uretilen esya asla kilitlemez.
    /// </summary>
    void WireScenario()
    {
        var sc = State.Scenario;
        foreach (var (s, miss) in sc.Skipped) GD.Print($"SCENARIO skip {s.Id}: missing {string.Join(",", miss)}");
        // Siki kip (--strict-scenario): atlanan adim basarisizliktir (birlestirme sonrasi dogrulama).
        if (Main.Args.ContainsKey("strict-scenario") && sc.Skipped.Count > 0)
        {
            GD.Print($"RESULT fail scenario_skipped={SkippedIds} (--strict-scenario)");
            GetTree().Quit(1);
        }
        // 1-9: ilk 10 dakika
        Events.Gathered += (item, n) => { if (item == "stone") sc.Record("mine", n); };                                    // 1 mine (Tas)
        Events.Gathered += (item, n) => { if (item == "wood") { sc.Record("odun", n); sc.SetProgress("odun", System.Math.Max(sc.Recorded("odun"), State.Backpack.Count("wood"))); } }; // 2 odun
        Events.StationPlaced += id => { if (id == "ocak") sc.Record("ocak"); };                                            // 3 ocak
        Events.StationPlaced += id => { if (id == "tezgah") sc.Record("tezgah"); };                                        // 4 tezgah
        State.Farm.Watered += p => { if (p.Planted && !p.Wild) { _wateredPlots.Add((p.X, p.Y)); int n = TarlaProgress(); sc.RecordMax("tarla", n); sc.SetProgress("tarla", n); } }; // 5 tarla
        State.Farm.Harvested += p => { if (!p.Wild) { _wateredPlots.Add((p.X, p.Y)); sc.RecordMax("tarla", TarlaProgress()); } }; // 5 tarla (erken hasat korumasi)
        Events.PenChanged += cells => { sc.RecordMax("agil", cells); sc.SetProgress("agil", System.Math.Max(cells, sc.Recorded("agil"))); }; // 6 agil
        Events.AnimalPenned += species => { if (species == "gidak") sc.Record("gidak"); };                                 // 7 gidak
        Events.Dawn += () => sc.Record("night");                                                                           // 8 night (Kucuk Kabarma)
        Events.CropShipped += (_, _, _) => sc.Record("sell");                                                              // 9 sell (Kargo)
        // 10-18: ilk 10 dakikadan sonra
        Events.Harvested += n => { sc.Record("hasat", n); sc.SetProgress("hasat", System.Math.Max(System.Math.Max(sc.Recorded("hasat"), Harvests), State.Backpack.Count("turnip"))); }; // 10 hasat
        Events.Ate += _ => sc.Record("yemek");                                                                             // 11 yemek
        Events.Gathered += (item, _) => { if (item is "copper_ore" or "clay") { int n = OreAndClay(); sc.RecordMax("bakir_kil", n); sc.SetProgress("bakir_kil", n); } }; // 12 bakir_kil
        Events.Produced += (item, _) => { if (item == "copper_ingot") sc.Record("firin"); };                               // 13 firin
        Events.Produced += (item, _) =>
        {
            if (item == "civi_tabancasi") { _madeThisStep.Add(item); sc.Record("civi_gun"); sc.SetProgress("civi", CiviProgress()); }
            else if (item == "civi") { _madeThisStep.Add(item); sc.Record("civi_nails"); sc.SetProgress("civi", CiviProgress()); }
        };                                                                                                                 // 14 civi
        Events.Sold += (item, _, _) => { if (item == "kargo_kasasi") sc.Record("kasa"); };                                 // 15 kasa
        Events.PiecePlaced += _ => { int n = ShelterParts(); sc.RecordMax("barinak", n); sc.SetProgress("barinak", System.Math.Max(n, sc.Recorded("barinak"))); }; // 16 barinak
        Events.StationPlaced += id => { _placedIds.Add(id); int n = ShelterParts(); sc.RecordMax("barinak", n); sc.SetProgress("barinak", System.Math.Max(n, sc.Recorded("barinak"))); }; // 16 barinak
        Events.Delivered += (_, n) => { if (n > 0) sc.Record("katalog"); };                                                // 17 katalog (ekonomi2)
        Events.PieceUpgraded += (_, mat) => { if (mat is "kerpic_tas" or "tugla" or "celik") sc.Record("yukselt"); };      // 18 yukselt (M2 yapi)

        // GDD 24: ilk gece ekin evresine bakmadan butun ekinleri kabartir (Kabarma ani gecenin icinde gelir).
        Events.NightStarted += () => { if (sc.Is("night") && Data.Scenario.FirstNightSwellsAll) GD.Print($"FIRSTNIGHT ripen={FirstDayRules.RipenForFirstNight(State.Farm)}"); };

        // Adim baslarken: dogru basligi tak, sahneyi hazirla. Erken tamamlanmis adimda gereksiz yan etki acilmaz.
        OnStepStart("odun", () => Capa.Select(Capa.Head.Bicme));
        OnStepStart("tarla", () => { Capa.Select(Capa.Head.Toprak); EnsureTarlaSeeds(); });
        OnStepStart("gidak", () => { if (!GidakAlreadyPenned()) ShowGidak(); });
        OnStepStart("night", () => { if (!NightAlreadySurvived()) BeginDusk(); });
        OnStepStart("sell", () => Capa.Select(Capa.Head.Cekim));
        OnStepStart("hasat", () => Capa.Select(Capa.Head.Bicme));
        OnStepStart("bakir_kil", () => Capa.Select(Capa.Head.Kazma));
    }

    /// <summary>Yuklemede atlanan adimlar, virgulle ("-" yoksa). Bot sonuc satiri ve siki kip kullanir.</summary>
    public string SkippedIds => State.Scenario.Skipped.Count == 0 ? "-" : string.Join(",", State.Scenario.Skipped.Select(x => x.step.Id));

    int OreAndClay() =>
        ((State.Backpack.Count("copper_ore") > 0 || State.Known.Contains("copper_ore")) ? 1 : 0)
      + ((State.Backpack.Count("clay") > 0 || State.Known.Contains("clay")) ? 1 : 0);

    int CiviProgress()
    {
        var sc = State.Scenario;
        bool gun = _madeThisStep.Contains("civi_tabancasi") || sc.Recorded("civi_gun") > 0
            || State.Capa.Unlocked.Contains("civi_tabancasi") || State.Known.Contains("civi_tabancasi");
        // Not: tool.json startItems 40 civi verdigi icin yalnizca uretilen civi sayilir (baslangic civisi erken atlatmaz).
        bool nails = _madeThisStep.Contains("civi") || sc.Recorded("civi_nails") > 0;
        return (gun ? 1 : 0) + (nails ? 1 : 0);
    }

    int TarlaProgress()
    {
        foreach (var p in State.Farm.Plots)
        {
            if (p.Wild) continue;
            if ((p.Planted && (p.Moisture > 0f || p.Growth > 0f || p.Stage > CropStage.Seed || p.Swollen != null)) || p.Harvested)
                _wateredPlots.Add((p.X, p.Y));
        }
        return System.Math.Max(System.Math.Max(_wateredPlots.Count, State.Scenario.Recorded("tarla")), Harvests);
    }

    /// <summary>
    /// Tohum softlock korumasi: oyuncu baslangic salgam tohumlarini erken tuketir/kaybeder ve tarla adiminda 9 parsele
    /// yetecek ekili+tohum kalmazsa (henuz Defter/Katalog acilmamisken) yalnizca bir kez eksik tohum tamamlanir.
    /// </summary>
    void EnsureTarlaSeeds()
    {
        var sc = State.Scenario;
        if (State.Orders.DefterOpen || !sc.Is("tarla") || sc.Recorded("tarla_seed_rescue") > 0) return;
        int prog = TarlaProgress();
        if (prog >= 9) return;
        int planted = State.Farm.Plots.Count(p => p.Planted && !p.Wild);
        int ownedSeeds = State.Backpack.Count("turnip_seed")
            + State.Drops.All.Where(x => x.ItemId == "turnip_seed").Sum(x => x.Count)
            + Furniture.Where(f => IsInstanceValid(f) && f.Storage != null).Sum(f => f.Storage.Count("turnip_seed"));
        int usable = System.Math.Max(prog, planted) + ownedSeeds;
        if (usable >= 9) return;
        int missing = 9 - usable;
        State.Backpack.Add("turnip_seed", missing);
        sc.Record("tarla_seed_rescue", 1);
        GD.Print($"SCENARIO tarla seed rescue +{missing} (usable={usable})");
    }

    bool GidakAlreadyPenned() =>
        (Gidak != null && Gidak.Penned)
        || State.Coop.Animals.Any(a => a.Species == "gidak" && a.Registered)
        || State.Scenario.Recorded("gidak") > 0;

    bool NightAlreadySurvived() =>
        State.Orders.Stats.GetValueOrDefault("kabarma_survived") > 0
        || State.Scenario.Recorded("night") > 0;

    bool SwollenAlreadyShipped() =>
        State.Scenario.Recorded("sell") > 0
        || State.Sales.Any(x => Data.Crops.Crops.Any(c => x.crop.StartsWith(c.Id + " ", System.StringComparison.Ordinal)));

    bool CrateAlreadySold() =>
        State.Scenario.Recorded("kasa") > 0
        || State.Sales.Any(x => x.crop.StartsWith("kargo_kasasi", System.StringComparison.OrdinalIgnoreCase))
        || (State.Orders.StatKeys.TryGetValue("sold_kind", out var sk) && sk.Contains("kargo_kasasi"));

    bool CatalogAlreadyDelivered() =>
        State.Scenario.Recorded("katalog") > 0
        || (State.Catalog.State.Bought.Values.Sum() > State.Catalog.State.Deliveries.Count);

    /// <summary>Barinak (GDD 24 adim 16): temel, duvar, kapi kasasi, Kapi kasada, cati, Uyku Tulumu (kayit-yukleme dayanikli).</summary>
    int ShelterParts()
    {
        var pieces = Build?.System?.Pieces ?? (IReadOnlyList<BuildPiece>)System.Array.Empty<BuildPiece>();
        int n = 0;
        if (pieces.Any(p => p.Def.Kind == "foundation")) n++;
        if (pieces.Any(p => p.Def.Kind == "wall" && p.Def.Id != "kapi_kasasi")) n++;
        if (pieces.Any(p => p.Def.Id == "kapi_kasasi")) n++;
        if (Pens != null && Pens.Props.Any(p => IsInstanceValid(p) && p.Kasa != null)) n++;
        if (pieces.Any(p => p.Def.Kind == "roof")) n++;
        if (_placedIds.Contains("uyku_tulumu")
            || Furniture.Any(f => IsInstanceValid(f) && f.Def.Id == "uyku_tulumu")
            || Stations.Any(s => IsInstanceValid(s) && s.Def.Id == "uyku_tulumu"))
            n++;
        return n;
    }

    /// <summary>GDD 24 adim 7 / PLAN 1.4 6:00: "Bir Gidak geciyor." Agilin kapisinin onunden biraz uzakta belirir.</summary>
    void ShowGidak()
    {
        var at = GidakHome + new Vector3(-6, 0, 4);
        var gate = Pens?.Walls.FirstOrDefault(w => w.Gate);
        var pen = Pens?.Pens.FirstOrDefault();
        if (gate != null && pen != null)
        {
            var mid = new Vector3(gate.Mid.X, 0, gate.Mid.Z);
            var c = pen.Centroid;
            var outward = (mid - new Vector3(c.X, 0, c.Z)).Normalized();
            at = mid + outward * 7f + outward.Cross(Vector3.Up) * 2f;
        }
        Gidak.GlobalPosition = World.Ground(at);
        Gidak.Visible = true;
        GD.Print($"GIDAK appears at {Gidak.GlobalPosition}");
    }

    /// <summary>Adim <paramref name="id"/> basladiginda (adim degisiminde, Suna satirlarindan sonra) calisir.</summary>
    static void OnStepStart(string id, System.Action react) => Events.StepChanged += (_, to) => { if (to == id) react(); };

    void OnStepChanged(StepDef done, StepDef next)
    {
        SayLine(done.Done);
        // Kargo bitince Hasat Raporu acilir, Defter acilir (PLAN 1.4, 10:00); sonraki adimin repligi rapor kapaninca.
        if (done.Id == "sell") SayLine(Data.Scenario.NextOrderLine);
        else if (next?.Start != null) SayLine(next.Start);
        GD.Print($"STEP {done.Id} -> {next?.Id ?? "end"} t={Time.GetTicksMsec() / 1000f:0.0}");
        Events.RaiseStepChanged(done.Id, next?.Id ?? "end"); // OnStepStart tepkileri burada calisir
        if (done.Id == "sell")
        {
            if (State.Night != null) { Phase = Act.Report; _actT = 0; }
            else { State.Orders.OpenDefter(); Phase = Act.Free; }
        }
        if (next == null) GD.Print("CHAIN done");
        CallDeferred(nameof(CatchUp));
    }

    /// <summary>
    /// Yeni adim basladiginda ya da kayit yuklendiginde tum 18 adim icin onceden yapilmis isi canli dunyadan ve
    /// kaydedilmis gecmisten geriye donuk sayar (softlock korumasi).
    /// </summary>
    public void CatchUp()
    {
        var sc = State?.Scenario;
        if (sc == null || sc.Finished) return;

        // 1 mine
        if (sc.Is("mine"))
        {
            int p = System.Math.Max(sc.Recorded("mine"), State.Backpack.Count("stone"));
            if (Stations.Any(s => IsInstanceValid(s) && s.Def.Id == "tas_firin")) p = System.Math.Max(p, 10);
            sc.SetProgress("mine", p);
        }
        // 2 odun
        if (sc.Is("odun"))
            sc.SetProgress("odun", System.Math.Max(sc.Recorded("odun"), State.Backpack.Count("wood")));
        // 3 ocak
        if (sc.Is("ocak") && ((Ocak != null && IsInstanceValid(Ocak)) || sc.Recorded("ocak") > 0))
            sc.SetProgress("ocak", 1);
        // 4 tezgah
        if (sc.Is("tezgah") && (Stations.Any(s => IsInstanceValid(s) && s.Def.Id == "tezgah") || sc.Recorded("tezgah") > 0))
            sc.SetProgress("tezgah", 1);
        // 5 tarla (+ tohum softlock kurtarma)
        if (sc.Is("tarla"))
        {
            sc.SetProgress("tarla", TarlaProgress());
            if (sc.Is("tarla")) EnsureTarlaSeeds();
        }
        // 6 agil
        if (sc.Is("agil"))
        {
            int cells = Pens != null ? Pens.Pens.Where(x => x.HasGate).Select(x => x.Cells(Data.Pen.CellArea)).DefaultIfEmpty(0).Max() : 0;
            sc.SetProgress("agil", System.Math.Max(cells, sc.Recorded("agil")));
        }
        // 7 gidak
        if (sc.Is("gidak") && GidakAlreadyPenned())
            sc.SetProgress("gidak", 1);
        // 8 night
        if (sc.Is("night") && NightAlreadySurvived())
            sc.SetProgress("night", 1);
        // 9 sell
        if (sc.Is("sell") && SwollenAlreadyShipped())
            sc.SetProgress("sell", 1);
        // 10 hasat
        if (sc.Is("hasat"))
            sc.SetProgress("hasat", System.Math.Max(System.Math.Max(sc.Recorded("hasat"), Harvests), State.Backpack.Count("turnip")));
        // 11 yemek
        if (sc.Is("yemek") && (sc.Recorded("yemek") > 0 || State.Food.Active.Count > 0))
            sc.SetProgress("yemek", 1);
        // 12 bakir_kil
        if (sc.Is("bakir_kil"))
            sc.SetProgress("bakir_kil", System.Math.Max(sc.Recorded("bakir_kil"), OreAndClay()));
        // 13 firin
        if (sc.Is("firin") && (sc.Recorded("firin") > 0 || State.Known.Contains("copper_ingot") || State.Backpack.Count("copper_ingot") > 0))
            sc.SetProgress("firin", 1);
        // 14 civi
        if (sc.Is("civi"))
            sc.SetProgress("civi", System.Math.Max(sc.Recorded("civi"), CiviProgress()));
        // 15 kasa
        if (sc.Is("kasa") && CrateAlreadySold())
            sc.SetProgress("kasa", 1);
        // 16 barinak
        if (sc.Is("barinak"))
            sc.SetProgress("barinak", System.Math.Max(ShelterParts(), sc.Recorded("barinak")));
        // 17 katalog
        if (sc.Is("katalog") && CatalogAlreadyDelivered())
            sc.SetProgress("katalog", 1);
        // 18 yukselt
        if (sc.Is("yukselt") && (sc.Recorded("yukselt") > 0 || (Build?.System?.Pieces.Any(p => p.Material is "kerpic_tas" or "tugla" or "celik") == true)))
            sc.SetProgress("yukselt", 1);
    }

    /// <summary>Sinama kisayolu: gunduz adimlarini kurallar uzerinden hizla yapar, gece basinda birakir.</summary>
    void SkipToNight()
    {
        var sc = State.Scenario;
        for (int i = 0; i < 10; i++) { State.Backpack.Add("stone", 1); sc.Report("mine"); }
        State.Backpack.Add("wood", 25); sc.SetProgress("odun", 25);
        PlaceOcak(World.Ground(new Vector3(0, 0, 0)));
        sc.Report("tezgah");
        var f = State.Farm;
        for (int x = 3; x < 6; x++) for (int y = -1; y < 2; y++) { f.Till(x, y); f.Plant(x, y, "turnip", State.Backpack); f.Water(x, y); }
        while (f.MatureCount < 9) f.Tick(1f, true);
        sc.SetProgress("agil", 2);
        sc.Report("gidak");
        Player.GlobalPosition = World.Ground(new Vector3(1, 0, -5)) + Vector3.Up * 0.3f;
        Player.Yaw.Rotation = new Vector3(0, Mathf.DegToRad(200), 0);
    }

    public int Harvests { get; private set; }
    public void OnHarvest(int n)
    {
        Harvests += n;
        Events.RaiseHarvested(n);
        GD.Print($"HARVEST {n} total={Harvests} turnips={State.Backpack.Count("turnip")}");
    }

    public void CloseReport()
    {
        if (!Hud.ReportOpen) return;
        Hud.HideReport();
        Phase = Act.Free;
        var cur = State.Scenario.Current;
        if (cur?.Start != null) SayLine(cur.Start);
        if (cur?.Id == "hasat") Capa.Select(Capa.Head.Bicme);
    }
}
