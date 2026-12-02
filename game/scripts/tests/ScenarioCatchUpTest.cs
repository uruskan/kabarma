using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Senaryo geriye donuk tamamlama + tohum softlock kurtarma + menu UX sinamasi (--test=catchup):
/// 1) 1. adimdayken (mine) erken Ocak + Tezgah kurulumu + erken odun harcama -> mine bitince odun/ocak/tezgah takilmadan gecer.
/// 2) tarla adiminda baslangic tohumu eksildiyse tek seferlik kurtarma calisir (somuruye kapali); erken ekilip sulanan,
///    nemi kuruyan ve hasat edilen 9 parsel tarla adimini kilitlenmeden tamamlar.
/// 3) Erken copper_ore/clay (tuketilmis), copper_ingot (tuketilmis), civi_tabancasi + civi uretimi, uyku_tulumu mobilyasi,
///    kerpic_tas yukseltmesi ve save/load sonrasi CatchUp dogrulanir.
/// 4) Menu UX (#133): RustMenu ScrollContainer, Settings en ustte Dil satiri + tiklayinca sol sutun canli dil yenilemesi.
/// </summary>
public partial class ScenarioCatchUpTest : Node
{
    Director _d;
    readonly List<string> _fails = new();
    int _checks;

    public override void _Ready() => CallDeferred(nameof(Begin));

    async void Begin()
    {
        try { await Run(); }
        catch (Exception e) { _fails.Add("istisna: " + e.Message); GD.Print(e.ToString()); }
        Loc.SetLanguage("tr", persist: false);
        GD.Print(_fails.Count == 0
            ? $"RESULT ok catchup checks={_checks}"
            : $"RESULT fail catchup ({_fails.Count}/{_checks}) {string.Join("; ", _fails)}");
        GetTree().Quit(_fails.Count == 0 ? 0 : 1);
    }

    void Check(bool ok, string what) { _checks++; if (!ok) { _fails.Add(what); GD.Print("CATCHUP FAIL " + what); } }

    async Task Frames(int n)
    {
        for (int i = 0; i < n; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    async Task Run()
    {
        while ((_d = GetParent().GetNodeOrNull<Director>("Director")) == null || _d.Player == null || _d.Hud == null) await Frames(2);
        while (!(_d.Pod?.IntroDone ?? true)) await Frames(4);
        await Frames(6);

        var sc = _d.State.Scenario;
        var bag = _d.State.Backpack;
        Check(sc.Is("mine"), $"baslangic adimi mine olmali ({sc.Current?.Id})");

        // ---- 1) Erken Ocak + Tezgah + erken odun (harcanmis) ----
        _d.PlaceOcak(_d.World.Ground(Director.PodPos + new Vector3(4f, 0, 2f)));
        var tezgahDef = _d.Data.Tool.Placeables.First(p => p.Id == "tezgah");
        _d.PlaceStation(tezgahDef, _d.World.Ground(Director.PodPos + new Vector3(7f, 0, 2f)), 0f);
        bag.Add("wood", 25);
        Events.RaiseGathered("wood", 25);
        bag.Remove("wood", 25); // oyuncu odunu erken harcadi -> cantada 0 odun kaldi!
        await Frames(3);
        Check(sc.Is("mine"), "erken ocak/tezgah/odun mine adimini bozmamali");

        // 10 tas topla -> mine bitince odun, ocak, tezgah otomatik gecmeli ve tarla'ya inilmeli
        bag.Add("stone", 10);
        Events.RaiseGathered("stone", 10);
        await Frames(6);
        Check(sc.Is("tarla"), $"erken odun+ocak+tezgah sonrasi tarla beklenirdi ({sc.Current?.Id})");

        // ---- 2) Tohum softlock kurtarma (tek seferlik) + nemi kuruyup hasat edilmis 9 parsel ----
        int startSeeds = bag.Count("turnip_seed");
        if (startSeeds > 2) bag.Remove("turnip_seed", startSeeds - 2);
        Check(bag.Count("turnip_seed") == 2, "test oncesi tohum 2'ye indirildi");
        _d.CatchUp();
        Check(bag.Count("turnip_seed") == 9, $"tarla tohum kurtarma +7 vermeliydi (elde {bag.Count("turnip_seed")})");
        // Ikinci kez tohum eksilse bile kurtarma tekrar tetiklenmemeli (somuruye kapali)
        bag.Remove("turnip_seed", 3);
        _d.CatchUp();
        Check(bag.Count("turnip_seed") == 6, $"kurtarma yalniz bir kez calismali (elde {bag.Count("turnip_seed")})");
        bag.Add("turnip_seed", 3); // testin 9 ekim yapabilmesi icin geri koy

        // 9 tarlayi ek, sula -> ama once step'i gecici olarak 'mine' yerine test etmek icin tarlayi kurutup hasat etmeden once
        // erken ekim/kuruma senaryosunu dogrula: 9 parselin 5'ini sula, nemini 0'a indir, sonra kalan 4'unu sula
        var farm = _d.State.Farm;
        for (int x = 0; x < 3; x++)
        for (int y = 0; y < 3; y++)
        {
            farm.Till(x, y);
            farm.Plant(x, y, "turnip", bag);
            if (x * 3 + y < 5)
            {
                farm.Water(x, y);
                // Buyume ilerlesin, sonra karanlikta nemi tamamen kurut (olgun ekin su icmez, isiksiz buyumez ama nem kurur)
                farm.Tick(20f, true);
                var p = farm.Get(x, y)!;
                for (int k = 0; k < 400 && p.Moisture > 0f; k++) farm.Tick(1f, false);
            }
        }
        Check(sc.Is("tarla") && sc.Progress >= 5, $"nemi kuruyan 5 parsel sayilmali ({sc.Progress})");
        for (int i = 5; i < 9; i++) farm.Water(i / 3, i % 3);
        await Frames(4);
        Check(sc.Is("agil"), $"9 parsel sonrasi agil beklenirdi ({sc.Current?.Id})");

        // ---- 3) Erken copper_ore, clay, copper_ingot, civi_tabancasi+civi, uyku_tulumu, kerpic_tas ----
        bag.Add("copper_ore", 2); bag.Remove("copper_ore", 2); // Known'da kaldi, cantada 0
        bag.Add("clay", 2); bag.Remove("clay", 2);             // Known'da kaldi, cantada 0
        bag.Add("copper_ingot", 1); bag.Remove("copper_ingot", 1);
        Events.RaiseProduced("copper_ingot", 1);
        Events.RaiseProduced("civi_tabancasi", 1);
        Events.RaiseProduced("civi", 20);
        Events.RaiseAte("kozde_salgam");
        Events.RaiseSold("kargo_kasasi", 1, 100);
        Events.RaiseDelivered("salgam_tohumu", 1);
        Events.RaisePieceUpgraded("duvar", "kerpic_tas");

        var bagDef = _d.Data.Tool.Placeables.FirstOrDefault(p => p.Id == "uyku_tulumu");
        if (bagDef != null) _d.PlaceFurniture(bagDef, _d.World.Ground(Director.PodPos + new Vector3(10f, 0, 2f)), 0f);

        // agil -> gidak -> night -> sell -> hasat -> yemek -> bakir_kil -> firin -> civi -> kasa -> barinak
        sc.SetProgress("agil", 2);
        await Frames(3);
        Check(sc.Is("gidak"), $"agil -> gidak ({sc.Current?.Id})");
        Events.RaiseAnimalPenned("gidak");
        await Frames(3);
        // night adimi (gece yasandi say)
        Events.RaiseDawn();
        await Frames(3);
        Check(sc.Is("sell"), $"night -> sell ({sc.Current?.Id})");
        // sell adimini State.Night == null iken tamamla (Act.Report cokmesi olmamali, Defter acilmali!)
        Events.RaiseCropShipped("turnip", "M", 120);
        await Frames(4);
        Check(_d.State.Orders.DefterOpen, "sell sonrasi Night null olsa da Defter acilmali");
        Check(sc.Is("hasat"), $"sell -> hasat ({sc.Current?.Id})");
        _d.OnHarvest(5);
        await Frames(6);
        // yemek, bakir_kil, firin, civi, kasa hepsi erken yapildigi icin otomatik gecip barinak'ta durmali!
        Check(sc.Is("barinak"), $"erken yemek/bakir_kil/firin/civi/kasa otomatik gecip barinak'ta durmali ({sc.Current?.Id})");

        // Kayit/yukleme sonrasi CatchUp testi: uyku_tulumu Furniture'dan okunuyor mu + ScenarioSave.Recorded korunuyor mu
        var snap = sc.Save();
        sc.Load(new ScenarioSave { Step = "ocak", Index = 2, Progress = 0, Recorded = null }); // eski kayit simulasyonu
        Check(sc.Is("ocak"), "eski kayit yuklenince ocak adiminda");
        _d.CatchUp();
        await Frames(4);
        Check(!sc.Is("ocak") && !sc.Is("tezgah"), $"eski kayit yuklendikten sonra CatchUp ocak ve tezgah'i gecmeli ({sc.Current?.Id})");
        sc.Load(snap);

        // ---- 4) Menu UX (#133): ScrollContainer + Dil en ustte + sol sutun canli dil yenilemesi ----
        var pm = new PauseMenu(_d);
        AddChild(pm);
        await Frames(2);
        var scroll = pm.FindChild("ContentScroll", true, false) as ScrollContainer;
        Check(scroll != null, "RustMenu icerik paneli ScrollContainer icinde olmali");
        pm.OpenSettingsPage();
        await Frames(2);
        var contentButtons = scroll?.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => !b.IsQueuedForDeletion()).ToList() ?? new();
        Check(contentButtons.Count > 0 && contentButtons[0].Text.StartsWith(Loc.T("settings.language", "").Split(':')[0], StringComparison.Ordinal),
            $"Ayarlarda ilk satir Dil olmali ({contentButtons.FirstOrDefault()?.Text})");
        string trResume = UiTheme.Upper(Loc.T("menu.resume"));
        var leftBefore = pm.FindButton(trResume)?.Text;
        Check(leftBefore == trResume, $"Turkce sol sutunda {trResume} beklenirdi ({leftBefore})");
        contentButtons[0].EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
        Check(Loc.Language != "tr", $"Dil satirina tiklayinca dil degismeli ({Loc.Language})");
        Check(pm.FindButton(trResume) == null && pm.FindButton(UiTheme.Upper(Loc.T("menu.resume"))) != null,
            $"Dil degisince sol sutun canli yenilenmeli ({Loc.Language}: {Loc.T("menu.resume")})");
        Loc.SetLanguage("tr", persist: false);
        pm.QueueFree();
    }
}
