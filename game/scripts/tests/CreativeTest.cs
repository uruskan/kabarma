using System;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Basliksiz Yaratici Kip sinamasi (--test=creative):
///  1) Normal kipte F9 acilmaz ve yaratici dugmeler etkisizdir;
///  2) Yaratici kip acilinca F9 paneli acilir/kapanir, esya/kaynak/kilit/dolap/baslik verir;
///  3) Tanri kipi hasari engeller, Sinirsiz Dayaniklilik, Serbest Ucus, Bedelsiz Insa/Uretim calisir;
///  4) Biyom ve Ata arenasi isinlanmasi, arac + yaratik dogurma, saat/hava degisimi ve Kart Teklifi calisir;
///  5) Yaratici kipte basarim acilmaz.
/// Sonuc: "CREATIVE RESULT ok|fail ...", cikis kodu 0|1.
/// </summary>
public partial class CreativeTest : Node
{
    readonly Director _d;
    int _frame;
    int _checks;

    public CreativeTest(Director d) { _d = d; ProcessMode = ProcessModeEnum.Always; }

    void Check(bool ok, string what)
    {
        if (!ok) Fail(what);
        _checks++;
    }

    void Fail(string why)
    {
        GD.Print($"CREATIVE RESULT fail checks={_checks} {why}");
        GetTree().Quit(1);
        SetProcess(false);
        throw new OperationCanceledException(why);
    }

    public override void _Process(double delta)
    {
        _frame++;
        if (_frame < 4) return;
        SetProcess(false);
        try { Run(); }
        catch (OperationCanceledException) { }
        catch (Exception e) { GD.Print($"CREATIVE RESULT fail exc={e.GetType().Name}: {e.Message}"); GetTree().Quit(1); }
    }

    void Run()
    {
        // 1. Normal kipte CreativePanel reddedilir
        Check(!_d.State.Settings.Creative, "varsayilan Creative false olmali");
        var f9 = new InputEventKey { Keycode = Key.F9, PhysicalKeycode = Key.F9, Pressed = true };
        _d.CreativePanel._Input(f9);
        Check(!_d.CreativePanel.IsOpen, "normal kipte F9 paneli acmamali");
        Check(!_d.CreativePanel.Toggle(), "normal kipte Toggle false donmeli");
        Check(!_d.State.CreativeGrantResources(), "normal kipte kaynak verilmemeli");

        // 2. Yaratici kipi ac -> F9 acar, Esc/Toggle kapatir
        _d.State.Settings.Creative = true;
        _d.CreativePanel._Input(f9);
        Check(_d.CreativePanel.IsOpen, "yaratici kipte F9 paneli acmali");
        Check(_d.Player.UiCapture, "panel acikken UiCapture acik olmali");
        _d.CreativePanel.Close();
        Check(!_d.CreativePanel.IsOpen, "Close paneli kapatmali");

        // 3. Kaynak, Arastirma, Dolap, Ekipman, Esya ekleme
        int cr0 = _d.State.Credits;
        Check(_d.State.CreativeGrantResources(10000, 5000, 5000), "kaynak verilemedi");
        Check(_d.State.Credits >= cr0 + 10000, "kredi artmadi");
        Check(_d.State.CreativeUnlockAllResearchAndRecipes() > 0, "arastirmalar acilmadi");
        var (m, c) = _d.State.CreativeUnlockAllWardrobe();
        Check(m > 0 && c > 0, $"dolap acilmadi m={m} c={c}");
        Check(_d.State.CreativeGrantAllHeadsAndGear() > 0, "baslik ve ekipman verilmedi");
        int w0 = _d.State.Backpack.Count("copper_ingot");
        Check(_d.State.Backpack.Add("copper_ingot", 20) == 20 && _d.State.Backpack.Count("copper_ingot") == w0 + 20, "esya eklenmedi");

        // 4. Tanri kipi, Sinirsiz Dayaniklilik, Serbest Ucus, Bedelsiz Uretim
        _d.State.CreativeGod = true;
        float hp0 = _d.Player.Hp;
        _d.Player.Hurt(999f, _d.Player.GlobalPosition + Vector3.Forward * 2f);
        Check(_d.Player.Hp == hp0 && !_d.Player.Down, "Tanri kipi hasari engellemedi");

        _d.State.CreativeInfStamina = true;
        Check(_d.Player.InfStamina, "Sinirsiz Dayaniklilik etkin degil");

        _d.State.CreativeFly = true;
        Check(_d.Player.FlyMode, "Serbest Ucus etkin degil");
        _d.State.CreativeFly = false;

        _d.State.CreativeFreeBuild = true;
        _d.State.CreativeClearBackpack();
        var rec = _d.Data.Tool.Recipes.First(r => CraftRules.IsHand(r) && r.In.Count > 0 && !r.Load);
        Check(_d.Craft(rec, 1), "Bedelsiz uretim bos cantayla calismadi");

        // 5. Isinlanma (biyom + Ata arenasi + Oyuk + Holding)
        var p0 = _d.Player.GlobalPosition;
        Check(_d.CreativeTeleportBiome("sis_korusu"), "Sis Korusu isinlanma basarisiz");
        Check(_d.Player.GlobalPosition.DistanceTo(p0) > 50f, "biyoma isinlaninca konum degismedi");
        Check(_d.World.Map.Weight("sis_korusu", _d.Player.GlobalPosition.X, _d.Player.GlobalPosition.Z) >= 0.5f, "Sis Korusu biyomunda degil");
        Check(_d.CreativeTeleportAta("koca_pofuduk"), "Ata arenasi isinlanma basarisiz");
        Check(_d.CreativeTeleportOyuk("altin_cayir"), "Oyuk isinlanma basarisiz");
        Check(_d.CreativeTeleportHolding(1), "Holding kampi isinlanma basarisiz");

        // 6. Arac + Yaratik + Saat/Hava + Kart Teklifi
        int v0 = _d.Vehicles.Count;
        int carts0 = _d.Carts.Count;
        Check(_d.CreativeSpawnVehicle("cekirge"), "Cekirge dogurulamadi");
        Check(_d.Vehicles.Count == v0 + 1, "arac sayisi artmadi");
        Check(_d.CreativeSpawnVehicle("el_arabasi"), "El Arabasi dogurulamadi");
        Check(_d.Carts.Count == carts0 + 1, "El Arabasi sayisi artmadi");
        Check(_d.CreativeSpawnCreature("pofuduk"), "Pofuduk dogurulamadi");
        _d.CreativeSetTime("gunbatimi");
        _d.CreativeSetWeather("misty");
        Check(_d.World.CreativeFogOverride.HasValue, "sis ayari uygulanmadi");
        _d.CreativeSetWeather("default");
        Check(!_d.World.CreativeFogOverride.HasValue, "sis varsayilana donmedi");
        Check(_d.CreativeOpenCardOffer(), "Kart teklifi acilamadi");

        // 7. Basarimlar Yaratici kipte kapali
        _d.State.Orders.OpenDefter();
        _d.State.Orders.Report("kabarma_survived", 5);
        Check(_d.State.Achievements.Unlocked.Count == 0, $"yaratici kipte basarim acildi: {string.Join(",", _d.State.Achievements.Unlocked)}");

        GD.Print($"CREATIVE RESULT ok checks={_checks} vehicles={_d.Vehicles.Count} carts={_d.Carts.Count}");
        GetTree().Quit(0);
    }
}
