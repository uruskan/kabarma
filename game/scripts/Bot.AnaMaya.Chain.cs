using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Ana Maya botu, zincir bolumleri (--test=anamaya --anamaya_chain; M4 kabul). Hediyesiz: her esya oyun yolundan gelir
/// (Kazma, Bicme, istasyon kuyrugu, Cekim, E). Bolum 1 (Koca Pofuduk, T1 -> T2), ilk gunun zinciri bitince:
///   1. Hayvan: Pofuduk'u evcillestir ve agila sok (Bot.Hayvan.cs'nin yolu),
///   2. Yun: Pofuduk'un yununu topla (10), Yemlik'i Salgamla doldur,
///   3. Bakir: 40 cevher kaz, Tas Firin'da 20 Bakir Kulce eritip cantaya al (AmMake: tarif yolunu cozer),
///   4. Kabarik: tarladaki kabarik Salgami Cekim'le Ata Tasi'na tasi (5), gecelerde StepNight savunur,
///   5. Adak: Ata Tasi'nda E ile adak sun (Ata gercek adakla gelir; DevSummon yok),
///   6. Dovus: AtaTest'in dovus mantigi (gomulu, bitince geri doner).
/// GEVSETMELER (raporda): zaman TimeScale ile hizlandirilir; tarla ve Yemlik bakimi dogrudan Farm/Ranch kurallariyla
/// (yuruyerek yanina gidilir); yaratiklarla gunduz dovusulmez (can 40 alti yenilenir, sayaci yazilir).
/// </summary>
public partial class Bot
{
    enum AmStage { Hayvan, Yun, Bakir, Kabarik, Adak, Dovus, Bitti }
    AmStage _amStage = AmStage.Hayvan;
    bool _amChainOn;
    float _amNoteT;
    int _amSwollenOffered;
    AtaTest _amFight;
    bool _amFightDone, _amFightOk;
    string _amFightMsg = "";

    /// <summary>Zincirin su an kapsadigi Atalar (bolum eklendikce buyur; hedef: alti Ata, Ana Maya'ya dek).</summary>
    static readonly string[] AmChainAtas = { "koca_pofuduk" };
    readonly Dictionary<AmStage, int> _amStageHeals = new();
    string _amSig = "";
    float _amStallT, _amStageT;
    AmStage _amSigStage, _amCapStage;

    /// <summary>
    /// Kopma bekcisi: asamanin ilerleme imzasi (canta toplami, istasyon, sunulan adak, Ata cani) 600 oyun-sn degismezse
    /// RESULT fail. Gece ve safak sayilmaz (Kabarma suresince bolum isi durur).
    /// </summary>
    bool AmWatchdog(float dt)
    {
        if (_d.Phase == Director.Act.Night || _d.Phase == Director.Act.Dawn) { _amStallT = 0; return false; }
        // Asama tavani: asamanin gunduz suresi 4 oyun gununu (~16000 oyun-sn) asarsa kopma (imza oynasa bile).
        if (_amStage != _amCapStage) { _amCapStage = _amStage; _amStageT = 0; }
        _amStageT += dt * (float)Engine.TimeScale;
        if (_amStageT > 16000f) { AmFail($"kopma: asama {_amStage} 16000 oyun-sn gunduzde bitmedi"); return true; }
        // Bakim kopmasi: agildaki Pofuduk mutsuzlasiyorsa (aclik) erken dur.
        if (_amStage > AmStage.Hayvan && _amStage < AmStage.Dovus && HayvanPofuduk is { } hp && hp.Animal.Happiness < 20f) { AmFail($"kopma: Pofuduk mutsuz ({hp.Animal.Happiness:0}) asama {_amStage}"); return true; }
        var bag = _d.State.Backpack;
        var sys = _d.Atalar;
        string bagSig = string.Join(",", bag.Contents.Select(c => $"{c.id}{c.count}"));
        var pp = P.GlobalPosition;
        string sig = $"{_amStage}|{bagSig}|{Mathf.RoundToInt(pp.X / 20f)},{Mathf.RoundToInt(pp.Z / 20f)}|{_d.Stations.Count}|{sys?.Progress.Records.Sum(r => r.Offered.Values.Sum())}|{sys?.Fight?.Hp:0}|{_d.State.Research.Veri}|{_d.State.Farm.Plots.Count(p => p.Swollen != null)}|{Mathf.FloorToInt((HayvanPofuduk?.Animal.Timers.Values.Sum() ?? 0f) / 30f)}|{string.Join(",", _d.Stations.Select(s => s.Queue.Active?.Id))}";
        if (sig != _amSig || _amStage != _amSigStage) { _amSig = sig; _amSigStage = _amStage; _amStallT = 0; return false; }
        _amStallT += dt * (float)Engine.TimeScale;
        if (_amStallT > 600f) { AmFail($"kopma: asama {_amStage} 600 oyun-sn ilerlemedi ({sig})"); return true; }
        return false;
    }

    /// <summary>Zincir bolumu bitti mi (yuruyus bolumu ona gore baslar).</summary>
    bool AmChainDone => _amStage == AmStage.Bitti;

    void AmNote(string s) { if (_amNoteT <= 0) { GD.Print($"BOT anamaya {s}"); _amNoteT = 5f; } }

    /// <summary>Bir sonraki bolum icin gerekli: tek giris. Her cagri bir kare; bitince true.</summary>
    bool AmChain()
    {
        float dt = (float)GetProcessDeltaTime();
        _amNoteT -= dt;
        _menuT -= dt;
        // Gevsetme: gunduz is sirasinda can yenilenir (sayilir); Ata dovusunde ASLA (yenilgi gercek).
        if (_amStage != AmStage.Dovus && (P.Down || P.Hp < 40f)) { P.Hp = 100f; _amHeals++; _amStageHeals[_amStage] = _amStageHeals.GetValueOrDefault(_amStage) + 1; }
        if (AmWatchdog(dt)) return false;
        // Gece: Kabarma'yi savun (StepNight), gunduz bolum isi.
        if (_d.Phase == Director.Act.Night || _d.Phase == Director.Act.Dusk && false) { Engine.TimeScale = 1; StepNight(); return false; }
        if (_d.Phase == Director.Act.Dawn) { P.MoveOverride = Vector3.Zero; if (_d.Hud.ReportOpen) { if (_stepT > 1.5f) { CloseReport(); _stepT = 0; } } Engine.TimeScale = 3; return false; }
        Engine.TimeScale = _amStage == AmStage.Dovus ? 1 : 3;
        if (_amStage > AmStage.Yun && _amStage < AmStage.Dovus && AmUpkeep()) return false;
        switch (_amStage)
        {
            case AmStage.Hayvan:
                if (!_hayvanDone) { StepHayvan(); return false; }
                GD.Print("BOT anamaya hayvan tamam (Pofuduk agilda)");
                _amStage = AmStage.Yun; return false;
            case AmStage.Yun: AmYun(); return false;
            case AmStage.Bakir:
                AmNote($"bakir ingot={_d.State.Backpack.Count("copper_ingot")} ore={_d.State.Backpack.Count("copper_ore")} happy={HayvanPofuduk?.Animal.Happiness:0} yemlik={FeederFor("turnip") != null}");
                if (AmMake("copper_ingot", 20)) { GD.Print($"BOT anamaya bakir tamam ingots={_d.State.Backpack.Count("copper_ingot")}"); _amStage = AmStage.Kabarik; }
                return false;
            case AmStage.Kabarik: AmKabarik(); return false;
            case AmStage.Adak: AmAdak(); return false;
            case AmStage.Dovus: AmDovus(); return false;
        }
        return true;
    }

    // ---------- 2. Yun ----------

    void AmYun()
    {
        var bag = _d.State.Backpack;
        if (bag.Count("yun") >= 10) { GD.Print($"BOT anamaya yun tamam yun={bag.Count("yun")}"); _amStage = AmStage.Bakir; return; }
        var ag = HayvanPofuduk;
        if (ag == null) { AmNote("yun: Pofuduk yok"); P.MoveOverride = Vector3.Zero; return; }
        var a = ag.Animal;
        AmNote($"yun bekleniyor yun={bag.Count("yun")} pending={a.Pending.Sum(x => x.Count)} yemlik={(FeederFor("turnip") != null)} turnip={bag.Count("turnip")} happy={a.Happiness:0} seed={bag.Count("turnip_seed")} plots={string.Join("", _d.State.Farm.Plots.Select(p => !p.Planted ? '.' : p.Swollen != null ? 'K' : p.Stage == CropStage.Mature ? 'M' : 'g'))} p={P.GlobalPosition.X:0},{P.GlobalPosition.Z:0}");
        bool matureTurnip = _d.State.Farm.Plots.Any(p => p.Planted && p.Crop == "turnip" && p.Stage == CropStage.Mature);
        // Yemlik bos: Hayvan bolumunun doldurma yolu (Salgam hasat + Yemlik). Olgun Salgam yoksa once tarla.
        if (FeederFor("turnip") == null)
        {
            if (bag.Count("turnip") < 2 && !matureTurnip) { if (!AmLeavePen()) AmFarmCare(); return; }
            _hayvanDone = false; StepHayvan(); return;
        }
        if (a.Pending.Count == 0)
        {
            // Beklerken tarla: ekili ve sulu kalsin, olgun Salgam cantaya (Yemlik bosalinca hazir).
            if (AmFarmNeedsCare()) { if (!AmLeavePen()) AmFarmCare(); return; }
            if (bag.Count("turnip") < 6 && matureTurnip) { if (!AmLeavePen()) HarvestTurnip(); return; }
            if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
            if (!_d.Capa.InHand) { HoldItem(PlanTools.Capa); return; }
            Aim(ag.Host.GlobalPosition + Vector3.Up * 0.5f);
            if (_d.Pens.PenAt(P.GlobalPosition) == null) { var gate = PenGate; if (gate != null) { var (o, i) = GatePoints(gate); if (gate.Open) MoveRouted(i, 0.5f); else if (MoveRouted(o, 0.5f) && _menuT <= 0) { Use(); _menuT = 0.8f; } } return; }
            MoveTo(ag.Host.GlobalPosition, 2.2f, false);
            return;
        }
        Aim(ag.Host.GlobalPosition + Vector3.Up * 0.5f);
        if (MoveTo(ag.Host.GlobalPosition, 1.3f, false) && _menuT <= 0) { Use(); _menuT = 0.6f; }
    }

    // ---------- 3. Tarif yolu: AmMake ----------

    /// <summary>
    /// Cantada n tane `item` olana dek, tarifi cozerek uretir: girdileri (rekursif) toplar ya da uretir, istasyon yoksa uretip
    /// kurar, yakit icin Odun toplar, sirayi E menusuyle doldurur. Ham esya (tarifi olmayan): EnsureItem (Kazma/Bicme).
    /// Kilitli tarif (Ocak basamagi, arastirma) ise engeli yazar (kirilan adim).
    /// </summary>
    bool AmMake(string item, int n)
    {
        var bag = _d.State.Backpack;
        if (bag.Count(item) >= n) return true;
        var r = _d.Data.Tool.RecipeFor(item);
        if (r == null || r.Load) { EnsureItem(item, n); return false; }
        if (!_d.State.Craft.IsUnlocked(r) && !(StationOf(r.Station)?.Queue.IsUnlocked(r) ?? false)) { AmFail($"KILITLI tarif {item}: {r.UnlockOn}"); return false; }
        foreach (var (k, v) in r.In)
            if (bag.Count(k) < v) { AmMake(k, v); return false; }
        var st = StationOf(r.Station);
        if (st == null)
        {
            if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.4f; } return false; }
            if (EnsureCost(r.Station)) PlaceAt(r.Station, _d.OcakPos + new Vector3(-9f - 3f * _amPlaced, 0, -8f));
            if (StationOf(r.Station) != null) _amPlaced++;
            return false;
        }
        int fuel = st.Def.FuelPerJob;
        if (fuel > 0 && st.Def.Fuel.Count > 0 && bag.Count(st.Def.Fuel[0]) < fuel + (r.In.GetValueOrDefault(st.Def.Fuel[0]))) { EnsureItem(st.Def.Fuel[0], fuel + 2); return false; }
        if (st.Queue.Active != null) { WaitAt(st); return false; }
        if (_d.Hud.StationOpen && !_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.4f; } return false; }
        UseStation(st, RecipeIndex(st, item));
        return false;
    }

    int _amPlaced;
    bool _amEDown;

    // ---------- 4. Kabarik urun ----------

    void AmKabarik()
    {
        var def = _d.Atalar.Def("koca_pofuduk");
        int have = def.Offering.First(o => o.Swollen).Count - AtaRules.Missing(_d.Atalar.Progress, def, def.Offering.First(o => o.Swollen));
        AmNote($"kabarik sunulan={have}/5 plots={_d.State.Farm.Plots.Count()} swollenPlots={_d.State.Farm.Plots.Count(p => p.Swollen != null)} loose={GetTree().GetNodesInGroup("swollen").Count}");
        if (have >= 5) { _amStage = AmStage.Adak; return; }
        Head(Capa.Head.Cekim);
        var altar = _d.Atalar.AltarPos(def);
        var held = _d.Capa.Held;
        if (held == null)
        {
            var view = _d.FarmView.Views.Where(v => v.Plot.Swollen != null && v.Plot.Planted).OrderBy(v => v.GlobalPosition.DistanceTo(P.GlobalPosition)).FirstOrDefault();
            var loose = GetTree().GetNodesInGroup("swollen").OfType<SwollenCrop>().Where(s => !s.Sold && !s.Gone && s.CropId == "turnip").OrderBy(s => s.GlobalPosition.DistanceTo(P.GlobalPosition)).FirstOrDefault();
            Vector3? target = loose?.GlobalPosition ?? view?.CropTop;
            if (target == null) { AmFarmCare(); return; }
            Aim(_d.World.Ground(target.Value));
            if (MoveTo(target.Value, 4.5f, false) && _stepT > 0.6f) { FirePressed = true; _stepT = 0; }
            return;
        }
        // Tasi: Ata Tasi'nin dibine, birak (AtaSystem._Process sunaga kabul eder).
        var away = P.GlobalPosition - altar; away.Y = 0;
        Aim(altar + Vector3.Up * 0.5f);
        if (MoveTo(altar + away.Normalized() * 3.0f, 0.8f, false) && _stepT > 0.8f) { FirePressed = true; _stepT = 0; }
    }

    /// <summary>
    /// Surekli bakim (Yun sonrasi her asamada, oyuncunun yapacagi gibi): Pofuduk'un Salgam Yemlik'i bosaldiysa doldurur
    /// (Salgam yoksa hasat ya da tarla), Salgam azken tarlayi ekili ve sulu tutar. Kabarik asamasindan sonra kabarik
    /// kareler hasat edilmez (adak icin). Is aldiysa true.
    /// </summary>
    bool AmUpkeep()
    {
        _amKeepSwollen = _amStage >= AmStage.Kabarik;
        if (HayvanPofuduk == null) return false;
        if (_amStage == AmStage.Kabarik && _d.Capa.Held != null) return false; // Cekim'le tasirken birakma
        var bag = _d.State.Backpack;
        bool mature = _d.State.Farm.Plots.Any(p => p.Planted && p.Crop == "turnip" && p.Stage == CropStage.Mature && !(_amKeepSwollen && p.Swollen != null));
        if (FeederFor("turnip") == null)
        {
            if (!_amUpkeepOn) { _amUpkeepOn = true; GD.Print($"BOT anamaya bakim: Yemlik bos (asama {_amStage}, turnip={bag.Count("turnip")})"); }
            if (bag.Count("turnip") < 2 && !mature) { if (!AmLeavePen()) AmFarmCare(); return true; }
            _hayvanDone = false; StepHayvan(); return true;
        }
        if (_amUpkeepOn) { _amUpkeepOn = false; GD.Print("BOT anamaya bakim: Yemlik dolu"); _hayvanDone = true; }
        if (bag.Count("turnip") < 4 && AmFarmNeedsCare()) { if (!AmLeavePen()) AmFarmCare(); return true; }
        return false;
    }

    bool _amUpkeepOn, _amKeepSwollen;

    /// <summary>Agilin icindeyse kapidan cik (citler MoveTo'yu durdurur). Hala cikiyorsa true.</summary>
    bool AmLeavePen()
    {
        if (_d.Pens?.PenAt(P.GlobalPosition) == null) return false;
        var gate = PenGate;
        if (gate == null) return false;
        var (o, i) = GatePoints(gate);
        Aim(o + Vector3.Up);
        if (!gate.Open) { if (MoveRouted(i, 0.5f) && _menuT <= 0) { Use(); _menuT = 0.8f; } return true; }
        MoveRouted(o + (o - i).Normalized() * 1.5f, 0.6f);
        return true;
    }

    /// <summary>Tarlanin bakim isi var mi (bos kare ve tohum, susamis ekin).</summary>
    bool AmFarmNeedsCare()
    {
        var bag = _d.State.Backpack;
        bool seeds = bag.Count("turnip_seed") > 0 || AmSeedTuft() != null;
        return _d.State.Farm.Plots.Any(p => !p.Planted && seeds || p.Planted && p.Stage != CropStage.Mature && p.Moisture < 40f);
    }

    /// <summary>En yakin dolu Salgam tohumu tutami (Yabani Bahce, Bicme ile).</summary>
    World.Tuft AmSeedTuft()
    {
        var p = P.GlobalPosition;
        return _d.World.Tufts.Where(x => x.Left > 0 && x.Item == "turnip_seed").OrderBy(x => x.Position.DistanceTo(p)).FirstOrDefault();
    }

    /// <summary>
    /// Tarlayi oyuncu gibi bakimla: bos kareye Toprak basligiyla (H: Salgam tohumu secili) eker, susamisi Sulama ile sular.
    /// Ilk gunun StepTillPlant/StepWater yolu (nisan, ates).
    /// </summary>
    void AmFarmCare()
    {
        var farm = _d.State.Farm;
        var bag = _d.State.Backpack;
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
        if (!_d.Capa.InHand) { HoldItem(PlanTools.Capa); return; }
        var plots = farm.Plots.ToList();
        var empty = plots.Where(p => !p.Planted).OrderBy(p => _d.FarmView.CellCenter(p.X, p.Y).DistanceTo(P.GlobalPosition)).FirstOrDefault();
        // Tohum bitti: oyuncu gibi Yabani Bahce'nin tutamlarini Bicme ile keser (biomes.json yabani_bahce loot, gunde bir dolar).
        if (empty != null && bag.Count("turnip_seed") == 0 && AmSeedTuft() is { } st)
        {
            Head(Capa.Head.Bicme);
            Aim(st.Position + Vector3.Up * 0.3f);
            if (BackOffTuft(st.Position)) return;
            if (MoveTo(st.Position, 3.0f)) Fire = true;
            AmNote($"tohum: Yabani Bahce tutami {st.Position.X:0},{st.Position.Z:0} kalan={st.Left}");
            return;
        }
        if (empty != null && bag.Count("turnip_seed") > 0)
        {
            Head(Capa.Head.Toprak);
            if (farm.Selected != "turnip" && _stepT > 0.3f) { _d.FarmView.SelectSeed("turnip"); _stepT = 0; } // oyuncunun H tusu
            var c = _d.FarmView.CellCenter(empty.X, empty.Y);
            Aim(c);
            if (MoveTo(c + new Vector3(0, 0, -3.5f), 1.0f, false)) Fire = true;
            return;
        }
        var dry = plots.Where(p => p.Planted && p.Stage != CropStage.Mature && p.Moisture < 40f).OrderBy(p => _d.FarmView.CellCenter(p.X, p.Y).DistanceTo(P.GlobalPosition)).FirstOrDefault();
        if (dry != null)
        {
            Head(Capa.Head.Sulama);
            var c = _d.FarmView.CellCenter(dry.X, dry.Y);
            Aim(c);
            if (MoveTo(c + new Vector3(0, 0, -4f), 1.0f, false)) Fire = true;
            return;
        }
        P.MoveOverride = Vector3.Zero;
        // Olgun ama kabarmamis ekin: gece sismesini bekle (tarlada dur).
        Aim(_d.FarmCenter() + Vector3.Up);
        MoveTo(_d.FarmCenter() + new Vector3(-2.5f, 0, -2.5f), 1.5f, false);
    }

    // ---------- 5. Adak ----------

    void AmAdak()
    {
        var def = _d.Atalar.Def("koca_pofuduk");
        var sys = _d.Atalar;
        if (sys.Fight != null) { GD.Print("BOT anamaya Ata geldi (gercek adakla)"); _amStage = AmStage.Dovus; return; }
        var altar = sys.AltarPos(def);
        var toArena = (sys.ArenaCenter(def) - altar) with { Y = 0 };
        var spot = altar + toArena.Normalized() * 1.2f;
        Aim(sys.StonePos(def) + Vector3.Up * 2f);
        AmNote($"adak: {sys.OfferingText(def)}");
        // Gercek E: AtaSystem._Process yakindayken "interact" basisini okur (AtaTest.Altar gibi).
        if (_amEDown) { Input.ActionRelease("interact"); _amEDown = false; return; }
        if (MoveTo(spot, 1.6f) && _menuT <= 0) { Input.ActionPress("interact"); _amEDown = true; _menuT = 1.5f; }
    }

    // ---------- 6. Dovus ----------

    void AmDovus()
    {
        if (_amFight == null)
        {
            _amFight = new AtaTest { OrderOverride = new[] { "koca_pofuduk" }, StartInFight = true, OnDone = (ok, msg) => { _amFightDone = true; _amFightOk = ok; _amFightMsg = msg; } };
            GetParent().AddChild(_amFight);
            GD.Print("BOT anamaya dovus basladi (AtaTest gomulu)");
        }
        AmNote($"dovus hp={P.Hp:0}");
        if (!_amFightDone) return;
        GD.Print($"BOT anamaya dovus bitti ok={_amFightOk} {_amFightMsg} defeated={_d.Atalar.Progress.IsDefeated("koca_pofuduk")}");
        if (!_amFightOk) { AmFail($"Koca Pofuduk yenilmedi: {_amFightMsg}"); return; }
        _amStage = AmStage.Bitti;
    }
}
