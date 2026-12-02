using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// P0 Oynanabilirlik UI/UX sinamasi (--test=uiux):
/// 1) Gercek kemer yuvalari + surukle-birak / yer degistirme / birlestirme + Shift+tik (kemer & Sandik) + KEMERE TAK dugmesi yok
/// 2) Envanterden yere atma (AT dugmesi, X/Del, alet korumasi) + dunyada gorunen paket + E ile toplama + kayit koruma
/// 3) Akici dondurme (R: 45° yerlestirilebilir / 90° yapi, Shift+R: ters, Alt+R: 15° ince, canli aci HUD)
/// 4) Temiz baglamsal kisayol haplari (1-8 Capa kalabaligi yok)
/// Pencereli kosuda progress/polish/ui_ux/ altina 5 dogrulama goruntusu yazar.
/// </summary>
public partial class UiUxTest : Node
{
    Director _d;
    readonly List<string> _fails = new();
    int _checks, _shots;
    bool _window;
    string _dir;

    public override void _Ready() { _window = DisplayServer.GetName() != "headless"; CallDeferred(nameof(Begin)); }

    async void Begin()
    {
        try { await Run(); }
        catch (Exception e) { _fails.Add("istisna: " + e.Message); GD.Print(e.ToString()); }
        GD.Print(_fails.Count == 0
            ? $"RESULT ok uiux checks={_checks} shots={_shots}"
            : $"RESULT fail uiux ({_fails.Count}/{_checks}) {string.Join("; ", _fails)}");
        GetTree().Quit(_fails.Count == 0 ? 0 : 1);
    }

    void Check(bool ok, string what) { _checks++; if (!ok) { _fails.Add(what); GD.Print("UIUX FAIL " + what); } }

    async Task Frames(int n)
    {
        for (int i = 0; i < n; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    async Task Shot(string name)
    {
        await Frames(8);
        if (!_window) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{_dir}/{name}.png");
        _shots++;
        GD.Print($"UIUX SHOT {name}.png");
    }

    async Task Run()
    {
        while ((_d = GetParent().GetNodeOrNull<Director>("Director")) == null || _d.Player == null || _d.Hud == null) await Frames(2);
        while (!(_d.Pod?.IntroDone ?? true)) await Frames(4);
        await Frames(12);

        _dir = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../progress/polish/ui_ux";
        DirAccess.MakeDirRecursiveAbsolute(_dir);

        // Oyuncuyu acik, aydinlik cayira al (kapsulun onunde, duz zemin)
        var spot = _d.World.Ground(Director.PodPos + new Vector3(-5f, 0, 10f)) + Vector3.Up * 0.15f;
        _d.Player.GlobalPosition = spot;
        _d.Player.Velocity = Vector3.Zero;
        _d.Player.Yaw.Rotation = new Vector3(0, Mathf.DegToRad(160f), 0);
        _d.Player.Pitch.Rotation = new Vector3(Mathf.DegToRad(-12f), 0, 0);
        if (_d.Hud.SubtitleBox != null) _d.Hud.SubtitleBox.Visible = false;
        await Frames(10);

        // Gercekci canta ve kemer icerigi kur
        var bag = _d.State.Backpack;
        var belt = _d.State.Belt;
        bag.Add("wood", 36);
        bag.Add("stone", 24);
        bag.Add("copper_ingot", 5);
        bag.Add("turnip", 8, 3);
        bag.Add("kozde_salgam", 3);
        bag.Add("mesale", 2);
        await Frames(4);

        // ---- 1) Normal oyun HUD + temiz kisayol haplari ----
        _d.SelectBelt(0); // Capa elde
        Check(belt.At(0) == PlanTools.Capa && _d.Capa.InHand, "Capa kemer 0'da ve elde");
        Check(!Loc.T("hud.head_hint_init").Contains("1–8") && !Loc.T("hud.head_hint_init").Contains("1-8"), "head_hint_init 1-8 icermemeli");
        await Shot("01_hud_clean");

        // ---- 2) Q Baslik Carki ----
        _d.Hud.OpenWheel((int)_d.Capa.Current);
        _d.Hud.WheelMotion(new Vector2(35, -18));
        Check(_d.Hud.WheelOpen && _d.Hud.OpenWheelKind == Hud.WheelKind.Heads, "Q baslik carki acildi");
        await Shot("02_radial_wheel");
        _d.Hud.CancelWheel();
        await Frames(4);

        // ---- 3) Envanter + gercek Kemer yuvalari + AT dugmesi + KEMERE TAK YOK ----
        int woodSlot = Enumerable.Range(0, bag.Slots).First(i => bag.SlotAt(i)?.id == "wood");
        int woodCount = bag.SlotAt(woodSlot)!.Value.count;
        // Surukle-birak: Odun'u kemerin 5. yuvasina (index 5) tasi
        Check(belt.MoveSlot(false, woodSlot, true, 5), "Odun cantadan kemer 6'ya tasindi");
        Check(bag.SlotAt(woodSlot) == null && belt.StackAt(5)?.id == "wood" && belt.StackAt(5)?.count == woodCount, "Odun ciftlenmeden kemerde");

        // Envanteri ac ve yemegi sec (YE + AT gorunsun, KEMERE TAK asla gorunmesin!)
        _d.Hud.OpenInventory(0);
        int foodBelt = belt.SlotOf("kozde_salgam");
        if (foodBelt >= 0) _d.Hud.InventorySelectBelt(foodBelt);
        else _d.Hud.InventorySelect("kozde_salgam");
        await Frames(4);

        var actions = _d.Hud.CurrentDetailActionLabels();
        Check(actions.Contains(Loc.T("inv.drop")), $"AT dugmesi gorunmeli ({string.Join(", ", actions)})");
        Check(!actions.Contains(Loc.T("inv.belt_add")) && !actions.Contains(Loc.T("inv.belt_remove")),
            $"KEMERE TAK / KEMERDEN CIKAR kalkmis olmali ({string.Join(", ", actions)})");
        await Shot("03_inventory_belt");

        // Shift+tik: kemerden cantaya, sonra Sandiga hizli aktarim
        _d.Hud.InventoryQuickMove(true, 5); // Odun kemer 5 -> canta
        Check(belt.StackAt(5) == null && bag.Count("wood") == woodCount, "Shift+tik kemerden cantaya tasidi");
        var chestDef = _d.Data.Tool.Placeables.First(p => p.Id == "sandik");
        var chest = _d.PlaceFurniture(chestDef, _d.World.Ground(spot + new Vector3(4f, 0, 0)), 0);
        _d.OpenChestMenu(chest);
        int stoneSlot = Enumerable.Range(0, bag.Slots).First(i => bag.SlotAt(i)?.id == "stone");
        _d.Hud.InventoryQuickMove(false, stoneSlot);
        Check(chest.Storage.Count("stone") == 24 && bag.Count("stone") == 0, "Sandik acikken Shift+tik dogrudan Sandiga aktardi");
        _d.Hud.HideMenu();
        chest.QueueFree();
        _d.Furniture.Remove(chest);
        await Frames(4);

        // ---- 4) Akici dondurme: yapi 90° / ters -90° / ince 15° + yerlestirilebilir 45° / ters -45° / ince 15° ----
        _d.SelectBelt(1); // Insa Plani
        _d.Capa.SelectPiece("kare_temel");
        _d.Player.Pitch.Rotation = new Vector3(Mathf.DegToRad(-26f), 0, 0);
        await Frames(6);
        int a0 = _d.Capa.GhostAngleDeg;
        _d.Capa.RotateGhost(1, fine: false);
        await Frames(3);
        int a1 = _d.Capa.GhostAngleDeg;
        Check(((a1 - a0 + 360) % 360) == 90, $"Insa Plani R 90° dondurmeli ({a0} -> {a1})");
        Check(_d.Hud.PlacementBannerActive, "Yerlestirme aci/dondurme seridi gorunmeli");
        await Shot("04_rotate_ghost");

        _d.Capa.RotateGhost(-1, fine: false);
        await Frames(2);
        Check(_d.Capa.GhostAngleDeg == a0, $"Shift+R ters 90° geri donmeli ({_d.Capa.GhostAngleDeg} == {a0})");
        _d.Capa.RotateGhost(1, fine: true);
        await Frames(2);
        Check(((_d.Capa.GhostAngleDeg - a0 + 360) % 360) == 15, $"Alt+R 15° ince dondurmeli ({a0} -> {_d.Capa.GhostAngleDeg})");

        // Serbest yerlestirilebilir (mesale): 45° / -45° / 15°
        int torchBelt = belt.SlotOf("mesale");
        Check(torchBelt >= 0, "mesale kemerde");
        if (torchBelt >= 0)
        {
            _d.SelectBelt(torchBelt);
            await Frames(3);
            int t0 = _d.Capa.GhostAngleDeg;
            _d.Capa.RotateGhost(1, fine: false);
            Check(((_d.Capa.GhostAngleDeg - t0 + 360) % 360) == 45, $"Yerlestirilebilir R 45° dondurmeli ({t0} -> {_d.Capa.GhostAngleDeg})");
            _d.Capa.RotateGhost(-1, fine: false);
            Check(_d.Capa.GhostAngleDeg == t0, $"Yerlestirilebilir Shift+R ters 45° ({_d.Capa.GhostAngleDeg} == {t0})");
            _d.Capa.RotateGhost(1, fine: true);
            Check(((_d.Capa.GhostAngleDeg - t0 + 360) % 360) == 15, $"Yerlestirilebilir Alt+R 15° ({t0} -> {_d.Capa.GhostAngleDeg})");
        }

        // ---- 5) Yere atma + alet korumasi + gorunen 3D paket + E ile geri toplama ----
        _d.SelectBelt(0); // Capa elde
        _d.Player.Pitch.Rotation = new Vector3(Mathf.DegToRad(-24f), 0, 0);
        await Frames(4);

        // Capa ve Insa Plani atilamaz
        Check(!_d.DropFromSlot(true, 0, false), "Capa yere atilamamali");
        Check(!_d.DropFromSlot(true, 1, false), "Insa Plani yere atilamamali");
        Check(_d.State.Drops.All.Count == 0, "Reddedilen alet dunyaya dusmemeli");

        // Odun yiginini oyuncunun onune yere at (gercek 3B esya_kereste.glb modeliyle)
        Check(DroppedItemNode.ResolveModelFamily("wood") == "esya_kereste"
            && DroppedItemNode.ResolveModelFamily("copper_ingot") == "esya_kulce"
            && DroppedItemNode.ResolveModelFamily("stone") == "esya_cevher"
            && DroppedItemNode.ResolveModelFamily("wheat") == "esya_cuval"
            && DroppedItemNode.ResolveModelFamily("milk") == "esya_sise"
            && DroppedItemNode.ResolveModelFamily("crystal") == "esya_kristal"
            && DroppedItemNode.ResolveModelFamily("fiber") == "esya_lif"
            && DroppedItemNode.ResolveModelFamily("turnip") == "esya_organik"
            && DroppedItemNode.ResolveModelFamily("bilinmeyen_kutu_99") == null,
            "8/8 esya_* ailesi dogru eslesiyor ve bilinmeyen yedek pakete dusuyor");
        int woodBag = Enumerable.Range(0, bag.Slots).First(i => bag.SlotAt(i)?.id == "wood");
        Check(_d.DropFromSlot(false, woodBag, false), "Odun yere atildi");
        await Frames(8);
        var dropNode = _d.NearestDrop(_d.Player.GlobalPosition, 5f);
        Check(dropNode != null && dropNode.ItemId == "wood" && dropNode.Count == woodCount, "Yerdeki 3D paket ve etiketi olustu");
        Check(dropNode != null && dropNode.Uses3DModel && dropNode.ModelFamily == "esya_kereste",
            $"Yerdeki Odun gercek 3B esya_kereste.glb ile cizildi (uses3d={dropNode?.Uses3DModel}, fam={dropNode?.ModelFamily})");
        if (dropNode != null)
        {
            // Kamera pakete hafifce sagdan baksin ki hem 3D paket+ikon+etiket hem [E] AL istemi net gorunsun
            var toDrop = dropNode.GlobalPosition + Vector3.Up * 0.42f - _d.Player.Cam.GlobalPosition;
            float wantYaw = Mathf.Atan2(-toDrop.X, -toDrop.Z);
            _d.Player.Yaw.Rotation = new Vector3(0, wantYaw, 0);
            _d.Player.Pitch.Rotation = new Vector3(Mathf.DegToRad(-16f), 0, 0);
        }
        await Shot("05_dropped_item");

        // E ile yerden geri topla
        int woodBeforePick = bag.Count("wood");
        _d.Interact();
        await Frames(4);
        Check(bag.Count("wood") == woodBeforePick + woodCount && _d.State.Drops.All.Count == 0, "E ile yerden geri toplandi");
    }
}
