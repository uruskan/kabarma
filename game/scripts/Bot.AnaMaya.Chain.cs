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
    float _amStallT, _amStageT, _amLeaveT;
    AmStage _amSigStage, _amCapStage;
    bool _amWaitingKabarma, _amRefillingWater;

    /// <summary>
    /// Kopma bekcisi: asamanin ilerleme imzasi (canta toplami, istasyon, sunulan adak, Ata cani) 600 oyun-sn degismezse
    /// RESULT fail. Gece, aksam, safak ve rapor sayilmaz (Kabarma suresince bolum isi durur).
    /// </summary>
    bool AmWatchdog(float dt)
    {
        if (_d.Phase is Director.Act.Night or Director.Act.Dawn or Director.Act.Dusk or Director.Act.Report) { _amStallT = 0; return false; }
        // Asama tavani: asamanin gunduz suresi 4 oyun gununu (~16000 oyun-sn) asarsa kopma (imza oynasa bile).
        if (_amStage != _amCapStage) { _amCapStage = _amStage; _amStageT = 0; }
        _amStageT += dt * (float)Engine.TimeScale;
        if (_amStageT > 16000f) { AmFail($"kopma: asama {_amStage} 16000 oyun-sn gunduzde bitmedi"); return true; }
        // Bakim kopmasi: Yun asamasinda Pofuduk mutsuzlasiyorsa (aclik) erken dur; sonraki bolumlerde uzak biyom seferlerinde yanlis iptal etmez.
        if (_amStage == AmStage.Yun && HayvanPofuduk is { } hp && hp.Animal.Happiness < 20f) { AmFail($"kopma: Pofuduk mutsuz ({hp.Animal.Happiness:0}) asama {_amStage}"); return true; }
        var bag = _d.State.Backpack;
        var sys = _d.Atalar;
        string bagSig = string.Join(",", bag.Contents.Select(c => $"{c.id}{c.count}"));
        var pp = P.GlobalPosition;
        string waitSig = _amWaitingKabarma ? $"|cal{_d.State.Calendar.Day}:{Mathf.FloorToInt(_d.State.Calendar.Seconds / 120f)}" : "";
        string sig = $"{_amStage}|{bagSig}|{Mathf.RoundToInt(pp.X / 20f)},{Mathf.RoundToInt(pp.Z / 20f)}|{_d.Stations.Count}|{sys?.Progress.Records.Sum(r => r.Offered.Values.Sum())}|{sys?.Fight?.Hp:0}|{_d.State.Research.Veri}|{_d.State.Farm.Plots.Count(p => p.Swollen != null)}|{Mathf.FloorToInt(_d.State.Tank.Liters / 10f)}|{Mathf.FloorToInt((HayvanPofuduk?.Animal.Timers.Values.Sum() ?? 0f) / 30f)}|{string.Join(",", _d.Stations.Select(s => s.Queue.Active?.Id))}{waitSig}";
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
        _amWaitingKabarma = false;
        // Ata dovusu suruyorsa gece/safak/bakim araya girmez; can yenilenmez (yenilgi gercek).
        if (_amStage == AmStage.Dovus || _d.Atalar?.Fight != null)
        {
            if (_amStage != AmStage.Dovus) _amStage = AmStage.Dovus;
            Engine.TimeScale = 1;
            if (AmWatchdog(dt)) return false;
            AmDovus();
            return false;
        }
        // Gevsetme: gunduz is sirasinda can yenilenir (sayilir); Ata dovusunde ASLA (yenilgi gercek).
        if (P.Down || P.Hp < 40f) { P.Hp = 100f; _amHeals++; _amStageHeals[_amStage] = _amStageHeals.GetValueOrDefault(_amStage) + 1; }
        if (AmWatchdog(dt)) return false;
        // Gece: Kabarma'yi savun (AmStepNight), safak/rapor bekle, normal gecede Uyku Tulumu'nda uyu.
        if (_d.Phase == Director.Act.Night) { Engine.TimeScale = _d.Night?.Phase == NightPhase.Alarm ? 3 : 1; AmStepNight(); return false; }
        if (_d.Phase is Director.Act.Dawn or Director.Act.Report) { P.MoveOverride = Vector3.Zero; if (_d.Hud.ReportOpen && _stepT > 1.5f) { CloseReport(); _stepT = 0; } Engine.TimeScale = 3; return false; }
        if (_d.Phase == Director.Act.Dusk) { P.MoveOverride = Vector3.Zero; Engine.TimeScale = 3; return false; }
        Engine.TimeScale = 3;
        if (_d.State.Calendar.IsNight && !_d.NightActive && _d.Capa.Held == null && AmSleepNormalNight()) return false;
        if (_amStage >= AmStage.Bakir && _amStage < AmStage.Adak && _d.Capa.Held == null && AmManageStorage()) return false;
        if (_amStage > AmStage.Yun && _amStage < AmStage.Adak && AmUpkeep()) return false;
        if (_amStage >= AmStage.Bakir && _amStage < AmStage.Dovus && _d.Capa.Held == null && AmLeavePen()) return false;
        switch (_amStage)
        {
            case AmStage.Hayvan:
                if (!_hayvanDone) { StepHayvan(); return false; }
                GD.Print("BOT anamaya hayvan tamam (Pofuduk agilda)");
                _amStage = AmStage.Yun; return false;
            case AmStage.Yun: AmYun(); return false;
            case AmStage.Bakir:
            {
                var bag = _d.State.Backpack;
                var fr = StationOf("tas_firin");
                AmNote($"bakir ingot={bag.Count("copper_ingot")}/{_d.StationStore().Count("copper_ingot")} ore={bag.Count("copper_ore")} wood={bag.Count("wood")} slots={bag.UsedSlots}/{bag.Slots} active={fr?.Queue.Active?.Id} menu={_d.Hud.MenuOpen} happy={HayvanPofuduk?.Animal.Happiness:0} yemlik={FeederFor("turnip") != null} p={P.GlobalPosition.X:0},{P.GlobalPosition.Z:0}");
                if (AmMake("copper_ingot", 20)) { GD.Print($"BOT anamaya bakir tamam ingots={bag.Count("copper_ingot")}"); _amStage = AmStage.Kabarik; }
                return false;
            }
            case AmStage.Kabarik: AmKabarik(); return false;
            case AmStage.Adak: AmAdak(); return false;
            case AmStage.Dovus: AmDovus(); return false;
        }
        return true;
    }

    static readonly string[] AmCombatCards = { "catal", "tirpan_carki", "kivilcim", "seken", "keskin_goz", "tokmak", "tez_el", "kazan_kapagi", "saglam", "yenilenme" };

    /// <summary>Kabarma gecesi savunmasi: acik menuyu kapat, agildan cik, hasar karti sec, tarlaya en yakin Zipzip/suruyu vur.</summary>
    void AmStepNight()
    {
        if (_d.Hud.MenuOpen && !_d.Hud.ReportOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
        if (AmLeavePen()) return;
        Head(Capa.Head.Tirpan);
        var n = _d.Night;
        if (n?.Offer != null && n.Offer.Age > 0.4f)
        {
            int pick = 0, bestRank = int.MaxValue;
            for (int i = 0; i < n.Offer.Cards.Count; i++)
            {
                int r = System.Array.IndexOf(AmCombatCards, n.Offer.Cards[i].Id);
                if (r >= 0 && r < bestRank) { bestRank = r; pick = i; }
            }
            Card(pick);
        }
        var fc = _d.FarmCenter();
        bool guardFarm = _d.State.Farm.Plots.Any(p => !p.Wild && p.Planted && p.Swollen != null);
        // Tarlayi koru: kabarik ekin varken tarla merkezinden (fc) 6 m'den fazla uzaklasma; Zipzip'ler tarlaya yurudugunden
        // Tirpan'in 11 m menzili tum tarlayi 360 derece korur. Sadece son kalan tek dusman uzaktaysa cikip bitirir.
        var allZ = Zipzip.All.Where(e => IsInstanceValid(e) && !e.Dead).ToList();
        var allSw = _d.Wildlife?.Swarms.Where(s => IsInstanceValid(s) && !s.Dead && s.GlobalPosition.DistanceTo(_d.OcakPos) < 90f).ToList() ?? new();
        var z = allZ.OrderBy(e => e.GlobalPosition.DistanceTo(fc)).FirstOrDefault();
        var sw = allSw.OrderBy(s => s.GlobalPosition.DistanceTo(fc)).FirstOrDefault();
        Vector3? tgt = null; Vector3? tgtPos = null;
        if (z != null && (sw == null || z.GlobalPosition.DistanceTo(fc) <= sw.GlobalPosition.DistanceTo(fc) + 6f))
        { tgt = z.Center; tgtPos = z.GlobalPosition; }
        else if (sw != null) { tgt = sw.GlobalPosition + Vector3.Up * 0.8f; tgtPos = sw.GlobalPosition; }
        var oz = NearestOz();
        if (tgt.HasValue && tgtPos.HasValue)
        {
            Aim(tgt.Value);
            float dist = tgtPos.Value.DistanceTo(P.GlobalPosition);
            float tgtFc = tgtPos.Value.DistanceTo(fc);
            bool waveDoneSpawning = n == null || (n.PendingSpawns == 0 && (n.CurrentWave == null || n.SpawnedThisWave >= n.CurrentWave.Count));
            bool lastStraggler = waveDoneSpawning && allZ.Count <= 1 && tgtFc > 14f;
            if (guardFarm && !lastStraggler)
            {
                // Tarla tasmasi yok: hedefe bakan 5.5 m yaricapli savunma cemberinde kal.
                var toTgt = (tgtPos.Value - fc) with { Y = 0 };
                var anchor = fc + (toTgt.LengthSquared() > 0.01f ? toTgt.Normalized() * Mathf.Min(5.5f, Mathf.Max(0f, tgtFc - 5f)) : Vector3.Zero);
                if (dist < 2.8f)
                {
                    var away = (P.GlobalPosition - tgtPos.Value) with { Y = 0 };
                    var side = away.LengthSquared() > 0.01f ? away.Normalized().Cross(Vector3.Up) : Vector3.Right;
                    var dodge = P.GlobalPosition + side * 2f;
                    if (dodge.DistanceTo(fc) > 6.5f) dodge = fc;
                    MoveRouted(dodge, 0.5f, true);
                }
                else MoveRouted(anchor, 0.8f, true);
            }
            else
            {
                if (dist > 8.5f) MoveRouted(tgtPos.Value, 6.5f, true);
                else if (dist < 2.8f)
                {
                    var away = (P.GlobalPosition - tgtPos.Value) with { Y = 0 };
                    var side = away.LengthSquared() > 0.01f ? away.Normalized().Cross(Vector3.Up) : Vector3.Right;
                    P.MoveOverride = side;
                }
                else P.MoveOverride = Vector3.Zero;
            }
            Fire = dist < 11.2f;
            return;
        }
        if (oz is Vector3 o && o.DistanceTo(fc) < (guardFarm ? 7f : 18f)) { Aim(o + Vector3.Up); MoveRouted(o, 0.5f, true); return; }
        Aim(fc + Vector3.Up);
        MoveRouted(fc + new Vector3(-1.5f, 0, -1.5f), 1.5f, true);
    }

    /// <summary>Normal gecede Uyku Tulumu'na gidip E ile sabaha atlar (oyuncunun yolu; karanlik ekin yoksa).</summary>
    bool AmSleepNormalNight()
    {
        var bed = _d.Furniture.FirstOrDefault(f => IsInstanceValid(f) && f.Def.Id == "uyku_tulumu");
        if (bed == null) return false;
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return true; }
        if (AmLeavePen()) return true;
        if (!_d.Capa.InHand) { HoldItem(PlanTools.Capa); return true; }
        Aim(bed.GlobalPosition + Vector3.Up * 0.2f);
        if (MoveRouted(bed.GlobalPosition, 1.5f) && _menuT <= 0) { Use(); _menuT = 1.0f; GD.Print($"BOT anamaya uyku day={_d.State.Calendar.Day}"); }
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
        bool matureTurnip = _d.State.Farm.Plots.Any(p => p.Planted && !p.Wild && p.Crop == "turnip" && p.Stage == CropStage.Mature);
        // Yemlik bos: Hayvan bolumunun doldurma yolu (Salgam hasat + Yemlik). Olgun Salgam yoksa once tarla.
        if (FeederFor("turnip") == null)
        {
            if (bag.Count("turnip") < 2 && !matureTurnip) { if (!AmLeavePen()) AmFarmCare(); return; }
            _hayvanDone = false; StepHayvan(); return;
        }
        var pofPen = _d.Pens.PenAt(ag.Host.GlobalPosition) ?? AnimalPen;
        if (a.Pending.Count == 0)
        {
            // Beklerken tarla + Sandik + Bakir kulce: oyuncu gibi bos beklemek yerine bakir eritir (yun dusunce agila doner).
            if (AmFarmNeedsCare()) { if (!AmLeavePen()) AmFarmCare(); return; }
            if (bag.Count("turnip") < 6 && matureTurnip) { if (!AmLeavePen()) HarvestTurnip(); return; }
            if (bag.Count("copper_ingot") < 20)
            {
                if (AmLeavePen()) return;
                if (AmManageStorage()) return;
                AmMake("copper_ingot", 20);
                return;
            }
            if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
            if (!_d.Capa.InHand) { HoldItem(PlanTools.Capa); return; }
            if (AmEnterPen(pofPen)) return;
            Aim(ag.Host.GlobalPosition + Vector3.Up * 0.5f);
            MoveTo(ag.Host.GlobalPosition, 2.2f, false);
            return;
        }
        _amGatherItem = null;
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
        if (!_d.Capa.InHand) { HoldItem(PlanTools.Capa); return; }
        if (AmEnterPen(pofPen)) return;
        Aim(ag.Host.GlobalPosition + Vector3.Up * 0.5f);
        if (MoveTo(ag.Host.GlobalPosition, 1.3f, false) && _menuT <= 0) { Use(); _menuT = 0.6f; }
    }

    // ---------- 3. Tarif yolu: AmMake & Depo (Sandik) ----------

    bool _amStashing;
    Vector3? _amChestSpot;

    /// <summary>Ocak'a yakin tapu icindeki Sandiklar.</summary>
    List<Furniture> AmClaimChests()
    {
        if (_d.Ocak == null) return new List<Furniture>();
        float r = _d.State.Research.ClaimRadius;
        var o = _d.OcakPos;
        return _d.Furniture.Where(f => IsInstanceValid(f) && f.Storage != null && new Vector2(f.GlobalPosition.X - o.X, f.GlobalPosition.Z - o.Z).Length() <= r).ToList();
    }

    /// <summary>Ocak cevresinde agil, duvar, istasyon, mobilya, tarla ve agactan uzak acik nokta bulur.</summary>
    Vector3 AmFreeSpotNear(Vector3 anchor, float rMin = 5.5f, float rMax = 15f, float clear = 3.0f)
    {
        float claim = _d.State.Research.ClaimRadius - 2f;
        for (float r = rMin; r <= Mathf.Min(rMax, claim); r += 2.2f)
        {
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.Tau / 16f + r * 0.3f;
                var q = _d.World.Ground(anchor + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                if (_d.World.IsWater(q)) continue;
                if (_d.Pens?.PenAt(q) != null) continue;
                if (_d.Ocak != null && new Vector2(q.X - _d.OcakPos.X, q.Z - _d.OcakPos.Z).Length() < 3.5f) continue;
                if (_d.Pod != null && new Vector2(q.X - _d.Pod.GlobalPosition.X, q.Z - _d.Pod.GlobalPosition.Z).Length() < 6f) continue;
                if (_d.Stations.Any(s => IsInstanceValid(s) && new Vector2(q.X - s.GlobalPosition.X, q.Z - s.GlobalPosition.Z).Length() < clear)) continue;
                if (_d.Furniture.Any(f => IsInstanceValid(f) && new Vector2(q.X - f.GlobalPosition.X, q.Z - f.GlobalPosition.Z).Length() < clear)) continue;
                if (_d.Pens?.Props.Any(p => IsInstanceValid(p) && new Vector2(q.X - p.GlobalPosition.X, q.Z - p.GlobalPosition.Z).Length() < clear) == true) continue;
                if (_d.FarmView.Views.Any(v => !v.Plot.Wild && new Vector2(q.X - v.GlobalPosition.X, q.Z - v.GlobalPosition.Z).Length() < 2.8f)) continue;
                if (_d.World.TreePositions.Any(t => new Vector2(q.X - t.X, q.Z - t.Z).Length() < 2.5f)) continue;
                if (_d.Pens?.Pens.Any(p => p.Polygon.Any(v => new Vector2(q.X - v.X, q.Z - v.Z).Length() < 2.5f)) == true) continue;
                return q;
            }
        }
        return _d.World.Ground(anchor + new Vector3(-9f - 3f * _amPlaced, 0, -8f));
    }

    /// <summary>Yerlestirilebiliri kurar; durus noktasi agil disinda ve acik alandan secilir.</summary>
    void AmPlaceAt(string id, Vector3 at)
    {
        var g = _d.World.Ground(at);
        var stand = g + new Vector3(0, 0, -3.5f);
        for (int k = 0; k < 8; k++)
        {
            float a = k * Mathf.Tau / 8f;
            var cand = _d.World.Ground(g + new Vector3(Mathf.Cos(a) * 3.2f, 0, Mathf.Sin(a) * 3.2f));
            if (!_d.World.IsWater(cand) && _d.Pens?.PenAt(cand) == null) { stand = cand; break; }
        }
        PlaceHeld(id, g, stand, routed: true);
    }

    /// <summary>Cantada tutulacak temel esyalar (alet, yem, tohum, aktif adak esyalari). Digerleri Sandiga konabilir.</summary>
    bool AmKeepInBag(string id)
    {
        if (id == PlanTools.Capa || id == PlanTools.Plan || id == "wood" || id == "turnip" || id.StartsWith("turnip_") || id == "sebze_corbasi" || id.EndsWith("_seed")) return true;
        if (id == "copper_ore" || id == "copper_ingot" || id == "yun") return true; // Bolum 1 aktif esyalari
        if (id.StartsWith("capa_mk") || id.EndsWith("_cekirdegi")) return true;
        var def = _d.Atalar?.Def("koca_pofuduk");
        if (def != null && def.Offering.Any(o => !o.Swollen && o.Item == id)) return true;
        return false;
    }

    /// <summary>
    /// Tapu icinde en az bir Sandik kurar ve canta dolmaya yaklasinca (Slots - 3) gereksiz yiginlari (Maya, sut, tuy,
    /// yumurta, maya_kesesi vb.) gercek Sandik E menusuyle Sandiga koyar. Istasyonlar Sandiktan uretir (StationStore).
    /// </summary>
    bool AmManageStorage()
    {
        var bag = _d.State.Backpack;
        var chests = AmClaimChests();
        // Ilk Sandigi Bakir basinda kur: Kabarma sonrasi Ocak Maya'si cantayi tikamadan Sandiga aksin.
        bool needChest = chests.Count == 0 || (chests.All(c => c.Storage.UsedSlots >= c.Storage.Slots - 3) && (bag.UsedSlots < bag.Slots || bag.Count("wood") >= 10));
        if (needChest && !_amStashing)
        {
            if (AmLeavePen()) return true;
            if (_amChestSpot is Vector3 sp && (_d.Furniture.Any(f => IsInstanceValid(f) && f.GlobalPosition.DistanceTo(sp) < 2.2f) || _d.Stations.Any(s => IsInstanceValid(s) && s.GlobalPosition.DistanceTo(sp) < 2.4f)))
                _amChestSpot = null;
            _amChestSpot ??= AmFreeSpotNear(_d.OcakPos, 5.5f, 18f, 3.2f);
            AmNote($"sandik kuruluyor wood={bag.Count("wood")} slots={bag.UsedSlots}/{bag.Slots} spot={_amChestSpot.Value.X:0},{_amChestSpot.Value.Z:0}");
            if (HavePlaceable("sandik"))
            {
                AmPlaceAt("sandik", _amChestSpot.Value);
                if (AmClaimChests().Count > chests.Count) { _amChestSpot = null; _amPlaced++; }
            }
            return true;
        }
        _amChestSpot = null;
        if (chests.Count == 0) return false;
        if (!_amStashing && bag.UsedSlots < bag.Slots - 3) return false;
        var stashIds = bag.Contents.Select(c => c.id).Distinct().Where(id => !AmKeepInBag(id)).ToList();
        var chest = chests.FirstOrDefault(c => stashIds.Any(id => c.Storage.Room(id) > 0));
        if (stashIds.Count == 0 || chest == null || (_amStashing && bag.UsedSlots <= bag.Slots - 5))
        {
            if (_amStashing)
            {
                if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return true; }
                _amStashing = false;
            }
            return false;
        }
        _amStashing = true;
        if (AmLeavePen()) return true;
        if (!_d.Capa.InHand) { HoldItem(PlanTools.Capa); return true; }
        string titlePrefix = chest.Def.Name;
        if (_d.Hud.StationOpen && _d.Hud.MenuTitleText.StartsWith(titlePrefix))
        {
            if (_menuT > 0) return true;
            var storeIds = chest.Storage.Contents.Select(c => c.id).Distinct().ToList();
            var bagIds = bag.Contents.Select(c => c.id).Distinct().ToList();
            string pick = stashIds.FirstOrDefault(id => chest.Storage.Room(id) > 0 && bagIds.Contains(id));
            if (pick != null)
            {
                int row = 2 + storeIds.Count + bagIds.IndexOf(pick);
                MenuPick(row);
                _menuT = 0.25f;
                GD.Print($"BOT anamaya sandik koy {pick} slots={bag.UsedSlots}/{bag.Slots}");
                return true;
            }
            MenuClose(); _menuT = 0.3f; _amStashing = false;
            return true;
        }
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return true; }
        Aim(chest.GlobalPosition + Vector3.Up * 0.4f);
        var away = P.GlobalPosition - chest.GlobalPosition; away.Y = 0;
        var dir = away.LengthSquared() > 0.01f ? away.Normalized() : Vector3.Back;
        if (MoveRouted(_d.World.Ground(chest.GlobalPosition + dir * 1.4f), 0.5f) && _menuT <= 0) { Use(); _menuT = 0.6f; }
        return true;
    }

    /// <summary>Tapudaki Sandikta bulunan `item`'i gercek Sandik E menusuyle cantaya alir.</summary>
    bool AmChestTake(string item)
    {
        var chest = AmClaimChests().FirstOrDefault(c => c.Storage.Count(item) > 0);
        if (chest == null) return false;
        if (AmLeavePen()) return true;
        if (!_d.Capa.InHand) { HoldItem(PlanTools.Capa); return true; }
        if (_d.Hud.StationOpen && _d.Hud.MenuTitleText.StartsWith(chest.Def.Name))
        {
            if (_menuT > 0) return true;
            var storeIds = chest.Storage.Contents.Select(c => c.id).Distinct().ToList();
            int idx = storeIds.IndexOf(item);
            if (idx >= 0) { MenuPick(2 + idx); _menuT = 0.3f; GD.Print($"BOT anamaya sandik al {item}"); return true; }
            MenuClose(); _menuT = 0.3f; return false;
        }
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return true; }
        Aim(chest.GlobalPosition + Vector3.Up * 0.4f);
        var away = P.GlobalPosition - chest.GlobalPosition; away.Y = 0;
        var dir = away.LengthSquared() > 0.01f ? away.Normalized() : Vector3.Back;
        if (MoveRouted(_d.World.Ground(chest.GlobalPosition + dir * 1.4f), 0.5f) && _menuT <= 0) { Use(); _menuT = 0.6f; }
        return true;
    }

    string _amGatherItem;
    int _amGatherGoal;

    /// <summary>
    /// Cantada n tane `item` olana dek, tarifi cozerek uretir: girdileri (rekursif) toplar ya da uretir, istasyon yoksa uretip
    /// kurar, yakit icin Odun/Komur toplar, sirayi E menusuyle doldurur. Ham esya (tarifi olmayan): toplu EnsureItem (tek seferde
    /// en fazla 30 birim, uzak damarlara 10 gidis-donus yerine 1 sefer). Kilitli tarif ise engeli yazar.
    /// </summary>
    bool AmMake(string item, int n)
    {
        var bag = _d.State.Backpack;
        if (bag.Count(item) >= n) { _amGatherItem = null; return true; }
        // Istasyon urunu Sandiga tasmis olabilir: Sandiktan cantaya al.
        if (_d.StationStore().Count(item) >= n && AmChestTake(item)) return false;
        // Baslatilmis toplu ham madde toplama suruyorsa bitir (canta dolmaya yakinsa erken don).
        if (_amGatherItem != null)
        {
            bool hasNode = _amGatherItem is "wood" or "hardwood" or "fiber" or "wheat"
                || _d.World.Rocks.Any(rk => IsInstanceValid(rk) && rk.Stones > 0 && rk.Item == _amGatherItem);
            if (!hasNode || _d.StationStore().Count(_amGatherItem) >= _amGatherGoal || bag.UsedSlots >= bag.Slots - 2) _amGatherItem = null;
            else { EnsureItem(_amGatherItem, _amGatherGoal); return false; }
        }
        var r = _d.Data.Tool.RecipeFor(item);
        if (r == null || r.Load) { EnsureItem(item, n); return false; }
        if (!_d.State.Craft.IsUnlocked(r) && !(StationOf(r.Station)?.Queue.IsUnlocked(r) ?? false)) { AmFail($"KILITLI tarif {item}: {r.UnlockOn}"); return false; }
        IItemStore store = CraftRules.IsHand(r) ? (IItemStore)bag : _d.StationStore();
        int rem = Mathf.Max(1, Mathf.CeilToInt((n - store.Count(item)) / (float)Mathf.Max(1, r.Out)));
        foreach (var (k, v) in r.In)
            if (store.Count(k) < v)
            {
                var kr = _d.Data.Tool.RecipeFor(k);
                if (kr == null || kr.Load)
                {
                    int batch = Mathf.Min(v * rem, 30);
                    if (batch > v) { _amGatherItem = k; _amGatherGoal = batch; }
                    EnsureItem(k, batch);
                }
                else AmMake(k, v * Mathf.Min(rem, 4));
                return false;
            }
        var st = StationOf(r.Station);
        if (st == null)
        {
            if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.4f; } return false; }
            if (EnsureCost(r.Station)) AmPlaceAt(r.Station, AmFreeSpotNear(_d.OcakPos, 6f, 15f, 3.2f));
            if (StationOf(r.Station) != null) _amPlaced++;
            return false;
        }
        int fuel = st.Def.FuelPerJob;
        if (fuel > 0 && st.Def.Fuel.Count > 0 && !st.Queue.HasFuel(r, store))
        {
            string fuelItem = st.Def.Fuel.Contains("wood") ? "wood" : st.Def.Fuel[0];
            int fneed = Mathf.Min(fuel * rem + r.In.GetValueOrDefault(fuelItem) + 2, 24);
            var fr = _d.Data.Tool.RecipeFor(fuelItem);
            if (fr == null) { _amGatherItem = fuelItem; _amGatherGoal = fneed; EnsureItem(fuelItem, fneed); }
            else AmMake(fuelItem, fneed);
            return false;
        }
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
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
        var def = _d.Atalar.Def("koca_pofuduk");
        var swOff = def.Offering.First(o => o.Swollen);
        int needSw = swOff.Count;
        int have = needSw - AtaRules.Missing(_d.Atalar.Progress, def, swOff);
        float maxKg = _d.Data.Tool.Carry.MaxKg;
        int carry = _d.State.Farm.Plots.Count(p => !p.Wild && p.Planted && p.Swollen != null && p.Crop == swOff.Item && p.Swollen.Kg <= maxKg);
        AmNote($"kabarik sunulan={have}/{needSw} day={_d.State.Calendar.Day} sec={_d.State.Calendar.Seconds:0} plots={_d.State.Farm.Plots.Count(p => !p.Wild)} swollen={_d.State.Farm.Plots.Count(p => p.Swollen != null)} carry={carry} held={_d.Capa.Held != null} loose={GetTree().GetNodesInGroup("swollen").Count} p={P.GlobalPosition.X:0},{P.GlobalPosition.Z:0}");
        if (have >= needSw) { _amStage = AmStage.Adak; return; }
        var altar = _d.Atalar.AltarPos(def);
        var held = _d.Capa.Held;
        if (held == null)
        {
            var view = _d.FarmView.Views.Where(v => v.Plot.Swollen != null && v.Plot.Planted && v.Plot.Crop == swOff.Item && v.Plot.Swollen.Kg <= maxKg)
                .OrderBy(v => v.GlobalPosition.DistanceTo(P.GlobalPosition)).FirstOrDefault();
            var loose = GetTree().GetNodesInGroup("swollen").OfType<SwollenCrop>().Where(s => !s.Sold && !s.Gone && s.CropId == swOff.Item && s.Kg <= maxKg)
                .OrderBy(s => s.GlobalPosition.DistanceTo(P.GlobalPosition)).FirstOrDefault();
            Vector3? target = loose?.GlobalPosition ?? view?.CropTop;
            if (target == null)
            {
                int matureCount = _d.State.Farm.Plots.Count(p => p.Planted && !p.Wild && p.Crop == swOff.Item && p.Stage == CropStage.Mature);
                _amWaitingKabarma = !AmFarmNeedsCare() && matureCount >= (needSw - have) && _d.State.Calendar.Running;
                AmFarmCare();
                return;
            }
            Head(Capa.Head.Cekim);
            Aim(_d.World.Ground(target.Value));
            if (MoveRouted(target.Value, 4.5f, true) && _stepT > 0.6f) { FirePressed = true; _stepT = 0; }
            return;
        }
        // Tasi: Ata Tasi'nin dibine, birak (AtaSystem._Process sunaga kabul eder).
        Head(Capa.Head.Cekim);
        var away = P.GlobalPosition - altar; away.Y = 0;
        var dir = away.LengthSquared() > 0.01f ? away.Normalized() : Vector3.Back;
        Aim(altar + Vector3.Up * 0.5f);
        if (MoveRouted(altar + dir * 2.8f, 0.8f, false) && _stepT > 0.8f) { FirePressed = true; _stepT = 0; }
    }

    /// <summary>
    /// Surekli bakim (Yun sonrasi her asamada, oyuncunun yapacagi gibi): Pofuduk'un Salgam Yemlik'i bosaldiysa doldurur
    /// (Salgam yoksa hasat ya da tarla), Salgam azken tarlayi ekili ve sulu tutar. Kabarik asamasindan sonra kabarik
    /// kareler adak icin korunur (tum tarla kabarik olup yem biterse bir kare acil hasat edilir). Is aldiysa true.
    /// </summary>
    bool AmUpkeep()
    {
        _amKeepSwollen = _amStage >= AmStage.Bakir;
        if (HayvanPofuduk == null) return false;
        if (_amStage == AmStage.Kabarik)
        {
            if (_d.Capa.Held != null) return false; // Cekim'le tasirken birakma
            // Kabarik urunler hazirsa once sunaga tasi (Pofuduk zaten 10 yun verdi).
            float maxKg = _d.Data.Tool.Carry.MaxKg;
            if (_d.State.Farm.Plots.Any(p => !p.Wild && p.Planted && p.Swollen != null && p.Swollen.Kg <= maxKg)) return false;
        }
        var bag = _d.State.Backpack;
        bool mature = _d.State.Farm.Plots.Any(p => p.Planted && !p.Wild && p.Crop == "turnip" && p.Stage == CropStage.Mature && !(_amKeepSwollen && p.Swollen != null));
        if (FeederFor("turnip") == null)
        {
            if (!_amUpkeepOn) { _amUpkeepOn = true; GD.Print($"BOT anamaya bakim: Yemlik bos (asama {_amStage}, turnip={bag.Count("turnip")})"); }
            if (bag.Count("turnip") < 2 && !mature)
            {
                bool allSwollen = _d.State.Farm.Plots.Any(p => !p.Wild) && _d.State.Farm.Plots.Where(p => !p.Wild).All(p => p.Planted && p.Swollen != null);
                if (allSwollen) { _amKeepSwollen = false; if (!AmLeavePen()) HarvestTurnip(); return true; }
                if (!AmLeavePen()) AmFarmCare();
                return true;
            }
            _hayvanDone = false; StepHayvan(); return true;
        }
        if (_amUpkeepOn) { _amUpkeepOn = false; GD.Print("BOT anamaya bakim: Yemlik dolu"); _hayvanDone = true; }
        // Tarlayi surekli ekili ve sulu tut ki 4. gun Kabarma geldiginde olgun Salgamlar hemen kabarsin.
        if (AmFarmNeedsCare()) { if (!AmLeavePen()) AmFarmCare(); return true; }
        return false;
    }

    bool _amUpkeepOn, _amKeepSwollen;

    Vector3? _amLeaveClear;

    /// <summary>Agilin icindeyse O agilin kendi kapisindan tam disari (kapidan 2 m uzağa) cikar. Hala cikiyorsa true.</summary>
    bool AmLeavePen()
    {
        var pen = _d.Pens?.PenAt(P.GlobalPosition);
        if (pen == null)
        {
            if (_amLeaveClear is Vector3 clr)
            {
                _amLeaveT += (float)GetProcessDeltaTime();
                if (_amLeaveT > 4f || new Vector2(P.GlobalPosition.X - clr.X, P.GlobalPosition.Z - clr.Z).Length() < 0.7f) { _amLeaveClear = null; _amLeaveT = 0; return false; }
                Aim(clr + Vector3.Up);
                MoveRouted(clr, 0.6f, true);
                return true;
            }
            _amLeaveT = 0; return false;
        }
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return true; }
        var gate = GateOf(pen) ?? PenGate;
        if (gate == null) return false;
        var (o, i) = GatePoints(gate, pen);
        var mid = gate.Piece.GlobalPosition with { Y = 0 };
        var n = (o - i) with { Y = 0 };
        n = n.LengthSquared() > 0.01f ? n.Normalized() : Vector3.Right;
        _amLeaveT += (float)GetProcessDeltaTime();
        if (_amLeaveT > 5f)
        {
            GD.Print($"BOT anamaya leavePen slow p={P.GlobalPosition} pen={pen.Area:0}@{pen.Centroid.X:0},{pen.Centroid.Z:0} gate={gate.Piece.Def.Id}@{mid.X:0},{mid.Z:0} open={gate.Open} o={o.X:0.0},{o.Z:0.0} i={i.X:0.0},{i.Z:0.0}");
            _amLeaveT = 0;
        }
        if (!gate.Open)
        {
            // Kapinin ic yuzune yakin dur (1,1 m): E yakindaki hayvan/Yemlik yerine kapiya/ahsap kapiya gitsin.
            var pressAt = _d.World.Ground(mid - n * 1.1f);
            Aim(gate.Piece.GlobalPosition + Vector3.Up);
            if (MoveRouted(pressAt, 0.45f) && _menuT <= 0) { Use(); _menuT = 0.8f; }
            return true;
        }
        _amLeaveClear = _d.World.Ground(o + n * 1.8f);
        Aim(_amLeaveClear.Value + Vector3.Up);
        MoveRouted(_amLeaveClear.Value, 0.6f, true);
        return true;
    }

    /// <summary>Hedef agila gir (baska agildaysa once ondan cikar). Hala giriyorsa true.</summary>
    bool AmEnterPen(PenShape targetPen)
    {
        if (targetPen == null) return false;
        _amLeaveClear = null;
        var cur = _d.Pens?.PenAt(P.GlobalPosition);
        if (cur == targetPen) return false;
        if (cur != null) return AmLeavePen();
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return true; }
        var gate = GateOf(targetPen) ?? PenGate;
        if (gate == null) return false;
        var (o, i) = GatePoints(gate, targetPen);
        var mid = gate.Piece.GlobalPosition with { Y = 0 };
        var n = (o - i) with { Y = 0 };
        n = n.LengthSquared() > 0.01f ? n.Normalized() : Vector3.Right;
        if (!gate.Open)
        {
            Aim(gate.Piece.GlobalPosition + Vector3.Up);
            if (MoveRouted(_d.World.Ground(mid + n * 1.2f), 0.45f) && _menuT <= 0) { Use(); _menuT = 0.8f; }
            return true;
        }
        Aim(i + Vector3.Up);
        MoveRouted(i, 0.5f);
        return true;
    }

    bool AmHasScarecrow()
    {
        var fc = _d.FarmCenter();
        return _d.Furniture.Any(f => IsInstanceValid(f) && f.Def.Id == "korkuluk" && f.GlobalPosition.DistanceTo(fc) < 10f)
            || (_d.Pens?.Props.Any(p => IsInstanceValid(p) && p.Def.Id == "korkuluk" && p.GlobalPosition.DistanceTo(fc) < 10f) ?? false);
    }

    /// <summary>Tarlanin bakim isi var mi (Korkuluk, su deposu doldurma, bos kare ve yakin tohum/yabani/katalog, susamis ekin).</summary>
    bool AmFarmNeedsCare()
    {
        if (!AmHasScarecrow()) return true;
        if (_amRefillingWater) return true;
        if (_d.State.Catalog.Deliveries.Count > 0 || GetTree().GetNodesInGroup("deliveries").OfType<EconomyDeliveryPod>().Any(x => x.Landed)) return true;
        var bag = _d.State.Backpack;
        bool seeds = bag.Count("turnip_seed") > 0 || AmSeedTuft() != null || AmWildCrop("turnip") != null || AmCanBuyCatalog("tohum_salgam");
        return _d.State.Farm.Plots.Any(p => !p.Wild && (!p.Planted && seeds || p.Planted && p.Stage != CropStage.Mature && p.Moisture < 40f));
    }

    /// <summary>Ocak'a 120 m icindeki en yakin dolu Salgam tohumu tutami (uzak biyoma yurumez).</summary>
    World.Tuft AmSeedTuft()
    {
        var p = P.GlobalPosition;
        var o = _d.OcakPos;
        return _d.World.Tufts.Where(x => x.Left > 0 && x.Item == "turnip_seed" && x.Position.DistanceTo(o) < 120f)
            .OrderBy(x => x.Position.DistanceTo(p)).FirstOrDefault();
    }

    /// <summary>Ocak'a 100 m icindeki en yakin olgun yabani bitki (Bicme ile hasat -> urun + tohum).</summary>
    PlotView AmWildCrop(string crop)
    {
        var w = _d.FarmView.NearestWild(P.GlobalPosition, crop);
        return w != null && w.GlobalPosition.DistanceTo(_d.OcakPos) < 100f ? w : null;
    }

    bool AmCanBuyCatalog(string entryId)
    {
        var e = _d.State.Catalog.Entry(entryId);
        return e != null && _d.State.Catalog.Visible.Any(x => x.Id == entryId) && _d.State.Credits >= _d.State.Catalog.Price(e);
    }

    /// <summary>Kargo Rampasi Katalogu'ndan paket alir ve inen kapsulu E ile acar (Bot.Market.cs yolu).</summary>
    bool AmBuyCatalog(string entryId)
    {
        var s = _d.State;
        var hud = _d.Hud;
        var pad = _d.Pod.PadCenter;
        var pod = GetTree().GetNodesInGroup("deliveries").OfType<EconomyDeliveryPod>().Where(x => x.Landed)
            .OrderBy(x => x.GlobalPosition.DistanceTo(P.GlobalPosition)).FirstOrDefault();
        if (pod != null)
        {
            if (hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.4f; } return true; }
            Aim(pod.GlobalPosition + Vector3.Up * 0.4f);
            if (MoveTo(pod.GlobalPosition, 1.3f, false) && _menuT <= 0) { Use(); _menuT = 0.8f; }
            return true;
        }
        if (s.Catalog.Deliveries.Count > 0)
        {
            if (hud.MenuOpen && _menuT <= 0) { MenuClose(); _menuT = 0.4f; }
            P.MoveOverride = Vector3.Zero;
            return true;
        }
        if (!AmCanBuyCatalog(entryId)) return false;
        if (!hud.MenuOpen)
        {
            Aim(pad + Vector3.Up);
            var away = P.GlobalPosition - pad; away.Y = 0;
            if (away.Length() < 0.1f) away = Vector3.Back;
            if (MoveTo(pad + away.Normalized() * 3.2f, 0.6f, false) && _menuT <= 0) { Use(); _menuT = 0.6f; }
            return true;
        }
        if (_menuT > 0) return true;
        if (hud.MenuTitleText == Loc.T("dir.ramp_title") && _d.RampTerminalRow >= 0) { MenuPick(_d.RampTerminalRow + 1); _menuT = 0.6f; return true; }
        if (hud.MenuTitleText == Director.CatalogTitle)
        {
            int row = s.Catalog.Visible.Select(e => e.Id).ToList().IndexOf(entryId);
            if (row >= 0) { MenuPick(row); GD.Print($"BOT anamaya katalog aldi {entryId}"); }
            _menuT = 0.8f;
            return true;
        }
        MenuClose(); _menuT = 0.4f;
        return true;
    }

    Vector3? _amScarecrowSpot;

    /// <summary>
    /// Tarlayi oyuncu gibi bakimla: tarla kenarina Korkuluk kurar (gunduz zararlisi ekinleri yemesin), bos kareye Toprak
    /// basligiyla (H: Salgam tohumu secili) eker, susamisi Sulama ile sular (su deposu biterse gole yuruyup doldurur).
    /// </summary>
    void AmFarmCare()
    {
        var farm = _d.State.Farm;
        var bag = _d.State.Backpack;
        var tank = _d.State.Tank;
        // Katalog menusu, teslimat yolda ya da inmis kapsul varsa once onu tamamla (MenuClose katalog menusunu kapatmasin).
        bool inCatalog = _d.Hud.StationOpen && (_d.Hud.MenuTitleText == Loc.T("dir.ramp_title") || _d.Hud.MenuTitleText == Director.CatalogTitle);
        if ((inCatalog || _d.State.Catalog.Deliveries.Count > 0 || GetTree().GetNodesInGroup("deliveries").OfType<EconomyDeliveryPod>().Any(x => x.Landed)) && AmBuyCatalog("tohum_salgam")) return;
        // Korkuluk (4 Odun + 3 Lif): tarladaki olgun ekinleri gunduz zararlilarindan korur (GDD 8.2).
        if (!AmHasScarecrow())
        {
            _amScarecrowSpot ??= AmFreeSpotNear(_d.FarmCenter(), 3.2f, 7.5f, 2.2f);
            AmNote($"korkuluk kuruluyor wood={bag.Count("wood")} fiber={bag.Count("fiber")}");
            if (HavePlaceable("korkuluk"))
            {
                AmPlaceAt("korkuluk", _amScarecrowSpot.Value);
                if (AmHasScarecrow()) { _amScarecrowSpot = null; GD.Print("BOT anamaya korkuluk kuruldu"); }
            }
            return;
        }
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
        if (!_d.Capa.InHand) { HoldItem(PlanTools.Capa); return; }
        // Su deposu dolumu: depo bosaldiysa gole gidip Sulama ile tam doldurur (Capa.Sulama.cs: IsWater(aim)).
        if (_amRefillingWater)
        {
            if (tank.Full || !_d.World.HasLake) { _amRefillingWater = false; GD.Print($"BOT anamaya su doldu tank={tank.Liters:0}"); return; }
            Head(Capa.Head.Sulama);
            var lake = _d.World.Ground(new Vector3(_d.World.LakeCenter.X, 0, _d.World.LakeCenter.Z));
            Aim(lake);
            AmNote($"su dolduruluyor tank={tank.Liters:0}/{tank.Capacity:0} dist={P.GlobalPosition.DistanceTo(lake):0}");
            if (MoveRouted(lake, 5f, true)) Fire = true;
            return;
        }
        var plots = farm.Plots.Where(p => !p.Wild).ToList();
        var empty = plots.Where(p => !p.Planted).OrderBy(p => _d.FarmView.CellCenter(p.X, p.Y).DistanceTo(P.GlobalPosition)).FirstOrDefault();
        // Tohum bitti: once yakin tutam (<120m), yoksa yakin yabani Salgam, yoksa Katalog.
        if (empty != null && bag.Count("turnip_seed") == 0)
        {
            if (AmSeedTuft() is { } st)
            {
                Head(Capa.Head.Bicme);
                Aim(st.Position + Vector3.Up * 0.3f);
                if (BackOffTuft(st.Position)) return;
                if (MoveRouted(st.Position, 3.0f, true)) Fire = true;
                AmNote($"tohum: tutam {st.Position.X:0},{st.Position.Z:0} kalan={st.Left}");
                return;
            }
            if (AmWildCrop("turnip") is { } wild)
            {
                Head(Capa.Head.Bicme);
                Aim(wild.GlobalPosition);
                if (MoveRouted(wild.GlobalPosition, 2.8f, true)) Fire = true;
                AmNote($"tohum: yabani salgam {wild.GlobalPosition.X:0},{wild.GlobalPosition.Z:0}");
                return;
            }
            if (AmBuyCatalog("tohum_salgam")) return;
        }
        if (empty != null && bag.Count("turnip_seed") > 0)
        {
            Head(Capa.Head.Toprak);
            if (farm.Selected != "turnip" && _stepT > 0.3f) { _d.FarmView.SelectSeed("turnip"); _stepT = 0; } // oyuncunun H tusu
            var c = _d.FarmView.CellCenter(empty.X, empty.Y);
            Aim(c);
            if (MoveRouted(c + new Vector3(0, 0, -3.5f), 1.0f)) Fire = true;
            return;
        }
        var dry = plots.Where(p => p.Planted && p.Stage != CropStage.Mature && p.Moisture < 40f).OrderBy(p => _d.FarmView.CellCenter(p.X, p.Y).DistanceTo(P.GlobalPosition)).FirstOrDefault();
        if (dry != null)
        {
            if (!tank.CanWater && _d.World.HasLake) { _amRefillingWater = true; GD.Print($"BOT anamaya su deposu bos ({tank.Liters:0}), gole gidiliyor"); return; }
            Head(Capa.Head.Sulama);
            var c = _d.FarmView.CellCenter(dry.X, dry.Y);
            Aim(c);
            AmNote($"sulama tank={tank.Liters:0} plot={dry.X},{dry.Y} m={dry.Moisture:0}");
            if (MoveRouted(c + new Vector3(0, 0, -4f), 1.0f)) Fire = true;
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
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
        // AtaSystem._Process'ten once calis ki Input.ActionPress("interact") ayni karede IsActionJustPressed olarak okunsun (AtaTest.cs:43 ile ayni).
        if (ProcessPriority != -500) ProcessPriority = -500;
        var def = _d.Atalar.Def("koca_pofuduk");
        var sys = _d.Atalar;
        if (sys.Fight != null)
        {
            if (_amEDown) { Input.ActionRelease("interact"); _amEDown = false; }
            ProcessPriority = 0;
            GD.Print("BOT anamaya Ata geldi (gercek adakla)");
            _amStage = AmStage.Dovus;
            return;
        }
        // Bugun Kabarma gecesi yaklasiyorsa (4 dk icinde) dovusun ortasina binmesin diye geceyi bekle.
        var cal = _d.State.Calendar;
        int every = _d.Data.Kabarma.Full.EveryDays;
        if (cal.Running && every > 0 && cal.Day - _d.State.Kabarma.LastDay >= every && cal.SecondsToNight < 240f)
        {
            _amWaitingKabarma = true;
            AmNote($"adak: Kabarma gecesi yakin ({cal.SecondsToNight:0} sn), bekleniyor");
            P.MoveOverride = Vector3.Zero;
            return;
        }
        Head(Capa.Head.Tirpan);
        var altar = sys.AltarPos(def);
        var toArena = (sys.ArenaCenter(def) - altar) with { Y = 0 };
        var spot = altar + toArena.Normalized() * 1.2f;
        Aim(sys.StonePos(def) + Vector3.Up * 2f);
        AmNote($"adak: {sys.OfferingText(def)} dist={P.GlobalPosition.DistanceTo(altar):0.0} bag_yun={_d.State.Backpack.Count("yun")} bag_ingot={_d.State.Backpack.Count("copper_ingot")}");
        // Gercek E: AtaSystem._Process yakindayken "interact" basisini okur (AtaTest.Altar gibi).
        if (_amEDown) { Input.ActionRelease("interact"); _amEDown = false; return; }
        if (MoveRouted(spot, 1.6f, true) && _menuT <= 0) { Input.ActionPress("interact"); _amEDown = true; _menuT = 1.5f; }
    }

    // ---------- 6. Dovus ----------

    void AmDovus()
    {
        if (_amFight == null)
        {
            ExternalInput = true;
            _amFightDone = false; _amFightOk = false; _amFightMsg = "";
            _amFight = new AtaTest { OrderOverride = new[] { "koca_pofuduk" }, StartInFight = true, OnDone = (ok, msg) => { _amFightDone = true; _amFightOk = ok; _amFightMsg = msg; } };
            // Main'in cocugu olarak ekle: AtaTest._Process GetParent().GetNodeOrNull<Director>("Director") ile bulur.
            _d.GetParent().AddChild(_amFight);
            GD.Print("BOT anamaya dovus basladi (AtaTest gomulu)");
        }
        AmNote($"dovus hp={P.Hp:0} ata={_d.Atalar?.Fight?.Hp:0}");
        if (!_amFightDone) return;
        ExternalInput = false;
        if (IsInstanceValid(_amFight)) _amFight.QueueFree();
        _amFight = null;
        GD.Print($"BOT anamaya dovus bitti ok={_amFightOk} {_amFightMsg} defeated={_d.Atalar.Progress.IsDefeated("koca_pofuduk")}");
        if (!_amFightOk) { AmFail($"Koca Pofuduk yenilmedi: {_amFightMsg}"); return; }
        _amStage = AmStage.Bitti;
    }
}
