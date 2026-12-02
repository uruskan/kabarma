using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Bot, hayvan akisi (M2; --test=hayvan): zincirin sonunda (end adimindan once) ikinci bir turu evcillestirir ve
/// urununu alir. Tur Pofuduk, yemi Salgam (ICERIK 3.1).
/// 1. Salgam: cantada yoksa tarladan Bicme ile hasat.
/// 2. Pofuduk'a Salgam ver (E) ve guveni doldur.
/// 3. Izleyen Pofuduk'u ilk gunun agilina acik kapidan sok; agil alani 18 m² (Gidak 4 + Pofuduk 9).
/// 4. Ikinci Yemlik'i uret, agila kur, Salgam koy.
/// 5. Sut cikinca Pofuduk'un yanina git, E ile al.
/// Hile yok: esya verilmez, adim atlanmaz, sure verideki urun araligi (husbandry.json).
/// </summary>
public partial class Bot
{
    bool _hayvanDone;
    int _hayvanStage, _hayvanGate;
    float _hayvanLog;

    /// <summary>Kurucunun sonunda: --test=hayvan ise "end" adimindan once hayvan isi.</summary>
    void RegisterHayvan()
    {
        if (!Main.Args.ContainsKey("hayvanbot") || !_steps.TryGetValue("end", out var end)) return;
        bool quitting = false;
        _steps["end"] = () =>
        {
            if (!_hayvanDone) { StepHayvan(); return; }
            end();
            if (Done && !quitting && Main.Args.ContainsKey("savashayvan")) { quitting = true; GetParent().AddChild(new SavasHayvanTest(_d)); return; } // M3: bilesen sinamasi (Husbandry.Combat.Test.cs) kendisi cikar
            if (Done && !quitting) { quitting = true; GetTree().CreateTimer(1.0).Timeout += () => GetTree().Quit(0); } // sinama bitti: sure dolmasini bekleme
        };
    }

    HusbandryAgent HayvanPofuduk => _d.Ranch?.Agents.FirstOrDefault(a => IsInstanceValid(a) && !a.Passive && a.Species.Id == "pofuduk" && a.Animal.AgeDays >= 1);

    void StepHayvan()
    {
        float dt = (float)GetProcessDeltaTime();
        _menuT -= dt;
        var ag = HayvanPofuduk;
        if (ag == null) { P.MoveOverride = Vector3.Zero; return; }
        var a = ag.Animal;
        var bag = _d.State.Backpack;
        _hayvanLog -= dt;
        if (_hayvanLog <= 0) { _hayvanLog = 5f; GD.Print($"BOT hayvan stage={_hayvanStage} trust={a.Trust:0.00} reg={a.Registered} turnip={bag.Count("turnip")} happy={a.Happiness:0} pending={a.Pending.Sum(x => x.Count)} timer={a.Timers.GetValueOrDefault("sut"):0}"); }
        // Acik kalan panel E'yi yutar: kapat.
        // (envanter / Uretim sayfasi HavePlaceable'in; ona dokunma)
        if (_d.Hud.StationOpen && !_d.Hud.ReportOpen && _hayvanShot == 0) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
        int need = (a.Tame ? 0 : Mathf.CeilToInt((1f - a.Trust) * _d.State.Ranch.Rules.Species("pofuduk").FoodToTrust - 0.001f)) + (FeederFor("turnip") == null ? 2 : 0);
        if (bag.Count("turnip") < need) { if (!AmLeavePen()) HarvestTurnip(); return; }
        // Ikinci Yemlik'in malzemesini agila girmeden topla (oyuncu da disarida toplar; agilin icinden kapiya donus bota takiliyordu).
        var animalPen = AnimalPen;
        if (!a.Registered && bag.Count("yemlik") == 0 && FeederFor("turnip") == null)
        {
            var pen0 = animalPen;
            bool spare = pen0 != null && _d.Pens.PropsIn(pen0, "yemlik").Any(y => y.Feeder.Amount == 0);
            var rec0 = _d.Data.Tool.RecipeFor("yemlik");
            if (!spare && rec0 != null)
            {
                foreach (var (item, n) in rec0.In)
                    if (bag.Count(item) < n) { if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; } EnsureItem(item, n); return; }
                // Malzeme tamam: Yemlik'i agila girmeden uret (el tarifi; Ana Maya botu: agilin icinde uretim paneli takiliyordu).
                if (!HavePlaceable("yemlik")) return;
            }
        }

        // 2. Guven
        if (!a.Tame)
        {
            _hayvanStage = 2;
            Aim(ag.Host.GlobalPosition + Vector3.Up * 0.6f);
            if (MoveTo(ag.Host.GlobalPosition, 1.6f, false) && _menuT <= 0) { Use(); _menuT = 0.7f; }
            return;
        }
        // 3. Agila sok
        var gate = GateOf(animalPen) ?? PenGate;
        if (gate == null) { P.MoveOverride = Vector3.Zero; return; }
        var (outside, inside) = GatePoints(gate, animalPen);
        if (!a.Registered)
        {
            _hayvanStage = 3;
            if (!gate.Open)
            {
                Aim(gate.Piece.GlobalPosition + Vector3.Up);
                if (MoveRouted(outside, 0.5f) && _menuT <= 0) { Use(); _menuT = 0.8f; }
                return;
            }
            var pen = animalPen;
            var deep = pen != null ? _d.World.Ground(new Vector3(pen.Centroid.X, 0, pen.Centroid.Z)) : inside;
            if (_hayvanGate == 0) { Aim(inside + Vector3.Up); if (MoveRouted(outside, 0.5f)) _hayvanGate = 1; return; }
            if (_hayvanGate == 1) { Aim(inside + Vector3.Up); if (MoveTo(inside, 0.5f, false)) _hayvanGate = 2; return; }
            Aim(ag.Host.GlobalPosition + Vector3.Up * 0.5f);
            MoveTo(deep + (deep - inside).Normalized() * 1.2f, 0.5f, false);
            return;
        }
        // 4. Salgamli Yemlik
        var penNow = _d.Pens.PenAt(ag.Host.GlobalPosition) ?? animalPen;
        var gateNow = GateOf(penNow) ?? gate;
        var (outNow, inNow) = GatePoints(gateNow, penNow);
        if (FeederFor("turnip") == null)
        {
            _hayvanStage = 4;
            if (penNow == null) return;
            if (_hayvanLog > 4.9f)
                GD.Print($"BOT hayvan s4 p={P.GlobalPosition} pof={ag.Host.GlobalPosition} pen={penNow.Area:0} c={penNow.Centroid} pens={string.Join("/", _d.Pens.Pens.Select(x => $"{x.Area:0}@{x.Centroid.X:0},{x.Centroid.Z:0}"))} yemlik={string.Join("/", _d.Pens.Props.Where(x => IsInstanceValid(x) && x.Feeder != null).Select(x => $"{x.Feeder.Food}:{x.Feeder.Amount}@{x.GlobalPosition.X:0},{x.GlobalPosition.Z:0}"))} bag_yemlik={bag.Count("yemlik")} wood={bag.Count("wood")} gate={gateNow.Open} vel={P.Velocity.Length():0.0} inv={_d.Hud.InventoryOpen} page={_d.Hud.InventoryPage} st={_d.Hud.CraftStation} station={_d.Hud.StationOpen} menuT={_menuT:0.0} jobs={string.Join(",", _d.State.Craft.Jobs.Select(j => j.Recipe.Id))}");
            float maxX = penNow.Polygon.Max(v => v.X), minZ = penNow.Polygon.Min(v => v.Z);
            var c = new Vector3(penNow.Centroid.X, 0, penNow.Centroid.Z);
            // Baska agildaysa (or. barinak) once ondan cik; disaridaki kapali kapiysa ac.
            var myPen = _d.Pens.PenAt(P.GlobalPosition);
            if (myPen != null && myPen != penNow) { AmLeavePen(); return; }
            if (myPen == null && !gateNow.Open)
            {
                Aim(gateNow.Piece.GlobalPosition + Vector3.Up);
                if (MoveRouted(outNow, 0.5f) && _menuT <= 0) { Use(); _menuT = 0.8f; }
                return;
            }
            // Bos Yemlik (ilk gunun Yemlik'i bugdayi bitirmis olabilir) varsa ona Salgam; yoksa ikinciyi kur.
            var empty = _d.Pens.PropsIn(penNow, "yemlik").FirstOrDefault(y => y.Feeder.Amount == 0);
            if (empty == null)
            {
                var at = _d.World.Ground(new Vector3(maxX - 0.8f, 0, minZ + 1.6f));
                var stand = _d.World.Ground(at + (c - at).Normalized() * 1.6f);
                // Malzeme eksikse once kapidan cik (agactan Odun: MoveTo duvari dolasmaz).
                var rec = _d.Data.Tool.RecipeFor("yemlik");
                bool mats = bag.Count("yemlik") > 0 || rec.In.All(x => bag.Count(x.Key) >= x.Value);
                if (!mats && _d.Pens.PenAt(P.GlobalPosition) != null) { AmLeavePen(); return; }
                if (HavePlaceable("yemlik")) PlacePropAt("yemlik", at, stand);
                return;
            }
            var ey = empty.GlobalPosition with { Y = 0 };
            var standY = _d.World.Ground(ey + (c - ey).Normalized() * 1.35f);
            // E en yakin nesneye gider (RanchSystem.Interact): ac hayvan (Pofuduk ya da Gidak) Yemlik'in dibinde durursa E onu okşar, Yemlik dolmaz.
            // Oyuncu gibi Yemlik'e agildaki butun hayvanlardan daha yakin ve citten en az 0,65 m icerde bir noktaya gec (Ana Maya botu).
            if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
            var penAnimals = _d.Ranch.Agents.Where(x => IsInstanceValid(x) && _d.Pens.PenAt(x.Host.GlobalPosition) == penNow)
                .Select(x => x.Host.GlobalPosition with { Y = 0 }).ToList();
            if (penAnimals.Count == 0) penAnimals.Add(ag.Host.GlobalPosition with { Y = 0 });
            Vector3? better = null; float bestScore = float.MinValue;
            foreach (float rad in new[] { 1.0f, 1.3f, 1.6f })
            {
                for (int k = 0; k < 12; k++)
                {
                    var dir = Vector3.Forward.Rotated(Vector3.Up, k * Mathf.Tau / 12f);
                    var q = ey + dir * rad;
                    if (_d.Pens.PenAt(q) != penNow || PenWallDist(penNow, q) < 0.65f) continue;
                    if (_d.Pens.Props.Any(o => IsInstanceValid(o) && o != empty && (o.GlobalPosition with { Y = 0 }).DistanceTo(q) < 0.85f)) continue;
                    float score = penAnimals.Min(aPos => q.DistanceTo(aPos)) - rad;
                    if (score > bestScore) { bestScore = score; better = q; }
                }
            }
            if (better != null) standY = _d.World.Ground(better.Value);
            if (_hayvanLog > 4.9f) GD.Print($"BOT hayvan fill p={P.GlobalPosition} stand={standY} yemlik={empty.GlobalPosition} pen={penNow.Area:0} inpen={_d.Pens.PenAt(P.GlobalPosition) == penNow} gate={gateNow.Open} vel={P.Velocity.Length():0.0} menu={_d.Hud.MenuOpen}");
            Aim(empty.GlobalPosition + Vector3.Up * 0.4f);
            float dYemlik = new Vector2(empty.GlobalPosition.X - P.GlobalPosition.X, empty.GlobalPosition.Z - P.GlobalPosition.Z).Length();
            bool animalCloser = dYemlik > 1.05f && penAnimals.Any(aPos => new Vector2(aPos.X - P.GlobalPosition.X, aPos.Z - P.GlobalPosition.Z).Length() < dYemlik);
            bool inReach = MoveRouted(standY, 0.5f) || (dYemlik < 1.85f && _d.Pens.PenAt(P.GlobalPosition) == penNow);
            if (inReach && _menuT <= 0 && (!animalCloser || _menuT < -3f)) { Use(); _menuT = 0.8f; GD.Print($"BOT hayvan fill yemlik food={_d.Pens.FoodFor(empty)}"); }
            return;
        }
        // 5. Urun: Pofuduk'un yanina (agilin icine) git, E ile al
        if ((bag.Count("sut") > 0 || bag.Count("yun") > 0) && Main.Args.ContainsKey("hayvanshots") && _hayvanShot < 3) { HayvanShots(ag); return; }
        if (bag.Count("sut") > 0 || bag.Count("yun") > 0)
        {
            _hayvanDone = true;
            P.MoveOverride = Vector3.Zero;
            GD.Print($"HAYVAN ok species=pofuduk sut={bag.Count("sut")} yun={bag.Count("yun")} happiness={a.Happiness:0} genes={a.Genes} t={_t:0.0}");
            return;
        }
        _hayvanStage = 5;
        if (AmEnterPen(penNow)) return;
        if (a.Pending.Count == 0)
        {
            // urun bekleniyor: agilin icinde, Pofuduk'un yakininda dur
            Aim(ag.Host.GlobalPosition + Vector3.Up * 0.5f);
            MoveTo(ag.Host.GlobalPosition, 2.2f, false);
            return;
        }
        Aim(ag.Host.GlobalPosition + Vector3.Up * 0.5f);
        if (MoveTo(ag.Host.GlobalPosition, 1.3f, false) && _menuT <= 0) { Use(); _menuT = 0.6f; }
    }

    int _hayvanShot;
    float _hayvanShotT;

    /// <summary>--hayvanshots: kanit goruntuleri (progress/m2/hayvan/): kart, okşama sonrasi panel (agil listesi).</summary>
    void HayvanShots(HusbandryAgent ag)
    {
        _hayvanShotT += (float)GetProcessDeltaTime();
        Aim(ag.Host.GlobalPosition + Vector3.Up * 0.5f);
        if (_hayvanShot == 0)
        {
            _d.Ranch.Card.Pin = ag; // kart ikinci ture (Pofuduk) sabit
            if (!MoveTo(ag.Host.GlobalPosition, 2.0f, false) || _hayvanShotT < 1.5f) return;
            Shot("kart"); _d.Ranch.Card.Pin = null; _hayvanShot = 1; _hayvanShotT = 0; return;
        }
        if (_hayvanShot == 1)
        {
            if (_d.Hud.MenuOpen) { if (_hayvanShotT > 1.2f) { Shot("panel"); _hayvanShot = 2; _hayvanShotT = 0; } return; }
            if (MoveTo(ag.Host.GlobalPosition, 1.3f, false) && _menuT <= 0) { Use(); _menuT = 0.5f; _hayvanShotT = 0; }
            return;
        }
        if (_d.Hud.MenuOpen) { if (_menuT <= 0) { MenuClose(); _menuT = 0.3f; } return; }
        _hayvanShot = 3;
    }

    void Shot(string name)
    {
        var dir = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../progress/m2/hayvan";
        DirAccess.MakeDirRecursiveAbsolute(dir);
        var img = GetViewport().GetTexture().GetImage();
        img.SavePng($"{dir}/{name}.png");
        GD.Print($"SCREENSHOT {dir}/{name}.png");
    }

    PenProp FeederFor(string food) => _d.Pens?.Props.FirstOrDefault(p => IsInstanceValid(p) && p.Feeder != null && p.Feeder.Food == food && p.Feeder.Amount > 0);

    /// <summary>Agilin en yakin duvarina 2B uzaklik (oyuncu carpismasi citten uzak dursun).</summary>
    static float PenWallDist(PenShape pen, Vector3 p)
    {
        float best = float.MaxValue;
        var poly = pen.Polygon;
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];
            float vx = b.X - a.X, vz = b.Z - a.Z;
            float len2 = vx * vx + vz * vz;
            float t = len2 > 1e-6f ? Mathf.Clamp(((p.X - a.X) * vx + (p.Z - a.Z) * vz) / len2, 0f, 1f) : 0f;
            float dx = p.X - (a.X + vx * t), dz = p.Z - (a.Z + vz * t);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < best) best = d;
        }
        return best;
    }

    /// <summary>Salgam: tarladaki olgun bitkiyi Bicme ile hasat (StepHasat'in yolu).</summary>
    void HarvestTurnip()
    {
        _hayvanStage = 1;
        Head(Capa.Head.Bicme);
        var v = _d.FarmView.Views.Where(x => x.Plot.Planted && !x.Plot.Wild && x.Plot.Crop == "turnip" && x.Plot.Stage == CropStage.Mature && !(_amKeepSwollen && x.Plot.Swollen != null))
            .OrderBy(x => x.GlobalPosition.DistanceTo(P.GlobalPosition)).FirstOrDefault();
        if (v == null) { if (_hayvanLog > 4.9f) GD.Print("BOT hayvan: olgun salgam yok"); P.MoveOverride = Vector3.Zero; return; }
        Aim(v.GlobalPosition + Vector3.Up * 0.3f);
        if (MoveTo(v.GlobalPosition, 3.2f, false)) Fire = true;
    }
}
