using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Kabarma.Sim;
using T = Kabarma.Game.UiTheme;

namespace Kabarma.Game;

/// <summary>
/// Envanter (Tab; GDD 5, 3.3; SANAT-SES 8.1 ve 8.2; M1 karari 20, Rust yerlesimi): solda kusam yuvalari (M1'de kusam yok:
/// bos ve kilitli), yemek yuvalari, Kredi ve yumurta; ortada 20 yuvali canta izgarasi ve altinda kemer; sagda secili
/// esyanin ayrintisi ya da acik istasyonun / rampanin paneli (Hud.Menu.cs). Ust ortada sekmeler: Canta ve Defter.
/// Fare: tikla sec, surukle-birak (cantadan kemere, kemer icinde, kemerden disari), Shift+tik ya da sag tik hizli aktarim.
/// Klavye ve kol: yon tuslari / d-pad secer, Enter / A ye ya da kemere tak, 1-8 secileni o kemer yuvasina koyar,
/// Q / omuz tuslari sayfa degistirir, Tab / E / Esc / X kapatir. Ikonlar yer tutucu (esya tonunda kare ve adi).
/// </summary>
public partial class Hud
{
    bool _invOpen;
    int _invSel;
    int _invPage; // 0 Canta, 1 Defter, 2 Uretim (Hud.Craft.cs)
    int _invFocusBelt = -1;
    float _invRefreshT;
    bool _joyL, _joyR;
    PanelContainer _defterPanel;
    VBoxContainer _defterPage;

    public bool InventoryOpen => _invOpen;
    /// <summary>Acik sayfa: 0 Canta, 1 Defter.</summary>
    public int InventoryPage => _invPage;
    /// <summary>Secili canta yuvasi.</summary>
    public int InventorySelected => _invSel;
    /// <summary>Envanterde secili kemer yuvasi (-1: odakta canta var).</summary>
    public int InventoryBeltSelected => _invFocusBelt;

    /// <summary>Canta izgarasinin sutun sayisi: yuva sayisini tam bolen ilk secenek (ui.json; 20 -> 5).</summary>
    public int InventoryColumns
    {
        get => UiScale.BagColumns(T.Data, _d.State.Backpack.Slots);
    }

    void BuildInventory(Control root)
    {
        _defterPanel = new PanelContainer { Name = "DefterPage", Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Theme = T.Theme };
        _defterPage = new VBoxContainer();
        _defterPanel.AddChild(_defterPage);
        root.AddChild(_defterPanel);
        root.MoveChild(_report, root.GetChildCount() - 1); // rapor her seyin ustunde
    }

    // ---------- Acma, kapama ----------

    public void OpenInventory(int page = 0)
    {
        if (_defterPanel == null) return;
        bool was = _invOpen;
        _invOpen = true;
        _invPage = StationOpen ? 0 : Mathf.Clamp(page, 0, CraftPage);
        if (_invPage != CraftPage) _craftStation = null;
        var inv = _d.State.Backpack;
        _invSel = Mathf.Clamp(_invSel, 0, Math.Max(0, inv.Slots - 1));
        _invFocusBelt = -1;
        _drag = null;
        if (_d.Bot == null)
        {
            _d.Player.MoveOverride = Vector3.Zero; // panel acikken yurume ve ziplama yok
            Input.MouseMode = Input.MouseModeEnum.Visible; // surukle-birak icin imlec
        }
        _d.Player.LookLocked = true;
        if (!was) Sfx.Play("place", null, -16f);
        RefreshInventoryPage();
    }

    sealed record ActiveContainer(Inventory Store, Func<bool> AllowPut, Action Refresh);
    ActiveContainer _activeContainer;

    /// <summary>Sandik / El Arabasi acikken Shift+tik bu kaba aktarir.</summary>
    public void SetActiveContainer(Inventory store, Func<bool> allowPut, Action refresh) =>
        _activeContainer = store == null ? null : new ActiveContainer(store, allowPut, refresh);

    void ClearActiveContainer() => _activeContainer = null;

    public void CloseInventory()
    {
        ClearActiveContainer();
        if (_menu != null) _menu.Visible = false; // acik istasyon paneli de kapanir
        if (!InventoryOpen) return;
        _invOpen = false;
        _drag = null;
        _defterPanel.Visible = false;
        if (_d.Bot == null)
        {
            _d.Player.MoveOverride = null;
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
        _d.Player.LookLocked = false;
    }

    public void SetInventoryPage(int page)
    {
        if (StationOpen) page = 0;
        _invPage = Mathf.Clamp(page, 0, CraftPage);
        _searchFocus = false;
        Sfx.Play("place", null, -18f);
        RefreshInventoryPage();
    }

    void RefreshInventoryPage()
    {
        _defterPanel.Visible = _invOpen && _invPage == 1;
        if (_defterPanel.Visible) RebuildDefter(); // Hud.Defter.cs
    }

    // ---------- Oyuncunun eylemleri (bot da bunlari cagirir) ----------

    /// <summary>Secili yuvadaki esyanin birincil eylemi: yemekse ye, akuyse sarj ol, degilse kemer/canta hizli aktar.</summary>
    public void InventoryAccept()
    {
        if (!InventoryOpen || _invPage != 0) return;
        var slot = SelectedSlot();
        if (slot is not { } s) { Sfx.Play("hit", null, -14f); return; }
        if (Director.IsRobotBattery(s.id) && _d.State.Wardrobe.Flag("no_food")) { _d.ChargeRobotBattery(s.id); return; }
        var food = _d.Data.Tool.Foods.FirstOrDefault(f => f.Id == s.id);
        if (food != null) { _d.EatFood(food); return; }
        InventoryQuickMove(_invFocusBelt >= 0, _invFocusBelt >= 0 ? _invFocusBelt : _invSel);
    }

    /// <summary>1-8: secili yuvayi o kemer yuvasiyla tasir / yer degistirir.</summary>
    public void InventoryNumber(int slot)
    {
        if (!InventoryOpen || _invPage != 0 || slot < 0 || slot >= Kabarma.Sim.Belt.Slots) return;
        bool fromBelt = _invFocusBelt >= 0;
        int fromIdx = fromBelt ? _invFocusBelt : _invSel;
        if (_d.State.Belt.MoveSlot(fromBelt, fromIdx, true, slot))
        {
            _invFocusBelt = slot;
            FlashBelt(slot);
            Sfx.Play("place", null, -12f);
        }
        else Sfx.Play("hit", null, -16f);
    }

    /// <summary>X / Del ya da AT dugmesi: secili kemer veya canta yuvasindan yere atar (Shift: tek adet).</summary>
    public void InventoryDropSelected(bool single = false)
    {
        if (!InventoryOpen || _invPage != 0) return;
        bool fromBelt = _invFocusBelt >= 0;
        int idx = fromBelt ? _invFocusBelt : _invSel;
        _d.DropFromSlot(fromBelt, idx, single);
    }

    /// <summary>Esyanin ilk durdugu yuvayi secer (once canta, sonra kemer).</summary>
    public bool InventorySelect(string id)
    {
        var inv = _d.State.Backpack;
        for (int i = 0; i < inv.Slots; i++) if (inv.SlotAt(i)?.id == id) { _invSel = i; _invFocusBelt = -1; return true; }
        int bi = _d.State.Belt.SlotOf(id);
        if (bi >= 0) { _invFocusBelt = bi; return true; }
        return false;
    }

    public void InventoryMove(int dx, int dy)
    {
        int n = _d.State.Backpack.Slots, cols = InventoryColumns;
        int rows = (n + cols - 1) / cols;
        if (_invFocusBelt >= 0)
        {
            if (dx != 0) _invFocusBelt = Mathf.PosMod(_invFocusBelt + dx, Kabarma.Sim.Belt.Slots);
            else if (dy < 0)
            {
                int col = Mathf.Clamp(_invFocusBelt, 0, cols - 1);
                _invSel = Mathf.Clamp((rows - 1) * cols + col, 0, n - 1);
                _invFocusBelt = -1;
            }
            else if (dy > 0)
            {
                int col = Mathf.Clamp(_invFocusBelt, 0, cols - 1);
                _invSel = Mathf.Clamp(col, 0, n - 1);
                _invFocusBelt = -1;
            }
            Sfx.Play("place", null, -24f);
            return;
        }
        int x = _invSel % cols, y = _invSel / cols;
        if (dy > 0 && y >= rows - 1) { _invFocusBelt = Mathf.Clamp(x, 0, Kabarma.Sim.Belt.Slots - 1); Sfx.Play("place", null, -24f); return; }
        if (dy < 0 && y <= 0) { _invFocusBelt = Mathf.Clamp(x, 0, Kabarma.Sim.Belt.Slots - 1); Sfx.Play("place", null, -24f); return; }
        x = Mathf.PosMod(x + dx, cols);
        y = Mathf.Clamp(y + dy, 0, rows - 1);
        _invSel = Mathf.Clamp(y * cols + x, 0, n - 1);
        Sfx.Play("place", null, -24f);
    }

    /// <summary>
    /// Hizli aktarim (Shift+tik, sag tik): Sandik / El Arabasi aciksa dogrudan kaba aktarir;
    /// degilse canta &lt;-&gt; kemer arasinda gercek yigin tasir (aletler kemerde kalir).
    /// </summary>
    public void InventoryQuickMove(bool fromBelt, int index)
    {
        var cell = fromBelt ? _d.State.Belt.StackAt(index) : _d.State.Backpack.SlotAt(index);
        if (cell is not { } c) return;
        if (_d.State.Belt.IsTool(c.id))
        {
            Sfx.Play("hit", null, -14f);
            Hint(Loc.T("inv.tool_stays_belt"), 1.3f);
            return;
        }
        if (StationOpen && _activeContainer != null && _activeContainer.AllowPut())
        {
            if (_d.QuickTransferToContainer(fromBelt, index, _activeContainer.Store))
            {
                Sfx.Play("place", null, -8f);
                _activeContainer.Refresh();
            }
            else
            {
                Sfx.Play("hit", null, -14f);
                Hint(Loc.T("inv.container_full"), 1.2f);
            }
            return;
        }
        if (_d.State.Belt.QuickMove(fromBelt, index))
        {
            if (!fromBelt) { int bi = _d.State.Belt.SlotOf(c.id); if (bi >= 0) FlashBelt(bi); }
            Sfx.Play("place", null, -12f);
        }
        else Sfx.Play("hit", null, -16f);
    }

    (string id, int count, int stars)? SelectedSlot() =>
        _invFocusBelt >= 0 ? _d.State.Belt.StackAt(_invFocusBelt) : _d.State.Backpack.SlotAt(_invSel);

    string SelectedItem() => SelectedSlot()?.id;

    // ---------- Kare ----------

    void UpdateInventoryFrame(float dt)
    {
        if (!InventoryOpen) return;
        // Baska bir sey fareyi kilitlediyse (odak geri geldi) imlec geri gelsin.
        if (_d.Bot == null && Input.MouseMode != Input.MouseModeEnum.Visible) Input.MouseMode = Input.MouseModeEnum.Visible;

        static bool JP(params string[] actions) => actions.Any(a => InputMap.HasAction(a) && Input.IsActionJustPressed(a));
        bool joyL = Input.IsJoyButtonPressed(0, JoyButton.LeftShoulder), joyR = Input.IsJoyButtonPressed(0, JoyButton.RightShoulder);
        if (CraftTyping) { _joyL = joyL; _joyR = joyR; return; } // arama kutusuna yaziliyor (Hud.Craft.cs)
        // Sayfalar: Canta, Defter, Uretim; Q / RB ileri, LB geri (karar 23: ucuncu sayfa Uretim).
        // LB kolda head_wheel ile ayni dugme: once LB (geri) bakilir.
        int pageDir = (joyL && !_joyL) || JP("ui_page_up") ? -1 : JP("head_wheel", "ui_page_down") || (joyR && !_joyR) ? 1 : 0;
        bool page = pageDir != 0;
        _joyL = joyL; _joyR = joyR;
        if (StationOpen)
        {
            int n = _menuItems.Count;
            if (n > 0)
            {
                if (JP("ui_down", "move_back")) _menuRow = (_menuRow + 1) % n;
                else if (JP("ui_up", "move_forward")) _menuRow = (_menuRow + n - 1) % n;
                else if (JP("ui_accept")) ActivateMenu(_menuRow);
            }
        }
        else if (page) SetInventoryPage((_invPage + pageDir + CraftPage + 1) % (CraftPage + 1));
        else if (_invPage == CraftPage)
        {
            if (JP("ui_left", "move_left")) CraftCountStep(-1);
            else if (JP("ui_right", "move_right")) CraftCountStep(1);
        }
        else if (_invPage == 1) DefterInput(); // Hud.Mastery.cs: Defter alt sekmeleri
        else if (_invPage == 0)
        {
            if (JP("ui_left", "move_left")) InventoryMove(-1, 0);
            else if (JP("ui_right", "move_right")) InventoryMove(1, 0);
            else if (JP("ui_up", "move_forward")) InventoryMove(0, -1);
            else if (JP("ui_down", "move_back")) InventoryMove(0, 1);
            else if (JP("ui_accept")) InventoryAccept();
        }
        _invRefreshT -= dt;
        if (_invRefreshT <= 0) { _invRefreshT = 0.5f; if (_invPage == 1) RebuildDefter(); } // gun saati, ilerleme
        if (_defterPanel.Visible)
        {
            _o = TopFrame;
            var at = At(0, 0);
            _defterPanel.Position = new Vector2(Mathf.Round((ScreenSize.X - _defterPanel.Size.X) / 2f), at.Y + T.Px(84));
        }
    }

    // ---------- Geometri (tiklama ve sinama ayni hesabi kullanir) ----------

    float BagX0 => (T.DesignW - ((InventoryColumns - 1) * T.Data.Inventory.Pitch + T.Data.Inventory.Slot)) / 2f;
    float BagY0
    {
        get
        {
            var iv = T.Data.Inventory;
            int rows = (_d.State.Backpack.Slots + InventoryColumns - 1) / InventoryColumns;
            return T.Data.Belt.Y - 31 - ((rows - 1) * iv.Pitch + iv.Slot);
        }
    }
    float BagX(int i) => BagX0 + i % InventoryColumns * T.Data.Inventory.Pitch;
    float BagY(int i) => BagY0 + i / InventoryColumns * T.Data.Inventory.Pitch;
    float RightX => Math.Max(1040f, BagX0 + InventoryColumns * T.Data.Inventory.Pitch + 18);
    const float LeftX = 70, ColW = 475;

    /// <summary>Canta yuvasinin ekrandaki alani (sinama ve tiklama).</summary>
    public Rect2 BagSlotRect(int i)
    {
        _o = CanvasFrame;
        float s = T.Data.Inventory.Slot;
        return Area(BagX(i), BagY(i), s, s);
    }

    Rect2 TabRect(int page) { _o = TopFrame; return Area(T.DesignW / 2f - 245 + page * 165, 0, 155, 54); }
    static string[] PageNames => new[] { Loc.T("inv.tab_bag"), Loc.T("inv.tab_defter"), Loc.T("inv.tab_craft") };

    /// <summary>Isaretcinin altindaki yuva: (kemer mi, sira); yoksa null.</summary>
    (bool belt, int index)? SlotAt(Vector2 screen)
    {
        if (!InventoryOpen || _invPage != 0) return null;
        for (int i = 0; i < _d.State.Backpack.Slots; i++) if (BagSlotRect(i).HasPoint(screen)) return (false, i);
        for (int i = 0; i < Kabarma.Sim.Belt.Slots; i++) if (BeltSlotRect(i).HasPoint(screen)) return (true, i);
        return null;
    }

    // ---------- Cizim ----------

    void PaintInventory()
    {
        // Sekmeler (ust orta)
        _o = TopFrame;
        for (int pg = 0; pg <= CraftPage; pg++)
        {
            Button(PageNames[pg], T.DesignW / 2f - 245 + pg * 165, 0, 155, 54, 28, null, !StationOpen || pg == 0, false, _invPage == pg);
        }
        string pk = _padLast ? "LB / RB" : "Q";
        Text(Loc.T("inv.page_key", pk), T.DesignW / 2f + 265, 18, T.Data.Type.Caption + 1, T.Muted, true, true);

        _o = CanvasFrame;
        string keys = _padLast
            ? Loc.T("inv.keys_pad")
            : Loc.T("inv.keys_kb");
        if (StationOpen) keys = _padLast ? Loc.T("inv.keys_station_pad") : Loc.T("inv.keys_station_kb");
        if (_invPage == CraftPage) keys = _padLast ? Loc.T("inv.keys_craft_pad") : Loc.T("inv.keys_craft_kb");
        if (_invPage == 1) keys = _padLast ? Loc.T("inv.keys_defter_pad") : Loc.T("inv.keys_defter_kb");
        CentreText(keys, T.DesignH - 20, T.Data.Type.Caption, T.A(T.Ink, 0.7f), true, true);
        if (_invPage == CraftPage) { PaintCraft(); return; } // Hud.Craft.cs
        if (_invPage != 0) return;

        if (!PaintMarket()) PaintGear(); // Hud.Market.cs: Kargo Rampasi terminali sol sutunu (ekonomi2)
        PaintBag();
        if (StationOpen) PaintStation(); // Hud.Menu.cs
        else PaintDetail();
    }

    /// <summary>Sol sutun: gercek kusam yuvalari (zirh + moduller + uye/dolap ozeti), yemek yuvalari, Kredi ve yumurta.</summary>
    void PaintGear()
    {
        var iv = T.Data.Inventory;
        float top = BagY0;
        Section(Loc.T("inv.gear"), LeftX, top - 34);
        var inv = _d.State.Backpack;
        int CountOf(string id) => inv.Count(id);
        var armor = _d.Data.Armor;
        var worn = ArmorRules.Worn(armor, CountOf);
        int modSlots = ArmorRules.ModuleSlots(armor, CountOf);
        var mods = ArmorRules.ActiveModules(armor, CountOf);
        int totalSlots = Math.Max(1, iv.GearSlots);
        float s = (ColW + 5) / totalSlots - 5;
        for (int i = 0; i < totalSlots; i++)
        {
            float x = LeftX + i * (ColW + 5) / totalSlots;
            bool unlocked = i == 0 || i <= modSlots;
            Rect(x, top, s, s, unlocked ? T.Panel : T.Locked);
            if (i == 0 && worn != null)
            {
                ItemIcon(worn.Id, x + 5, top + 5, s - 10, s - 10);
            }
            else if (i > 0 && i - 1 < mods.Count)
            {
                ItemIcon(mods[i - 1].Id, x + 5, top + 5, s - 10, s - 10);
            }
            else if (!unlocked)
            {
                Lock(x + s / 2f, top + s / 2f + 3, s * 0.24f, T.A(T.Muted, 0.45f));
            }
        }
        string memberName = _d.State.Wardrobe.ActiveDef?.Name ?? "";
        int armorPts = Mathf.RoundToInt(ArmorRules.ArmorPoints(armor, CountOf));
        string gearSub = worn != null || armorPts > 0
            ? Loc.T("inv.gear_line", worn?.Name ?? memberName, armorPts)
            : Loc.T("inv.gear_member", memberName);
        Text(Fit(T.Upper(gearSub), ColW, T.Data.Type.Caption, true, true), LeftX, top + 80, T.Data.Type.Caption, T.A(T.Ink, 0.78f), true, true);

        // Yemek yuvalari (GDD 3.3: uc yuva, ayni yemek iki yuvaya konmaz)
        float fy = top + 112;
        Section(Loc.T("inv.food"), LeftX, fy);
        var active = _d.State.Food.Active;
        int slots = Math.Max(1, _d.State.Food.Slots); // yuva sayisi tool.json "foodSlots" (ekonomi)
        float fw = (ColW - (slots - 1) * 8) / slots;
        for (int i = 0; i < slots; i++)
        {
            float x = LeftX + i * (fw + 8), y = fy + 36;
            Rect(x, y, fw, 60, T.Panel);
            if (i < active.Count)
            {
                var (food, left) = active[i];
                Text(Fit(T.Upper(food.Name), fw - 14, 15, true, true), x + 7, y + 6, 15, T.Ink, true, true);
                Text(Loc.T("inv.min", (left / 60f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)), x + 7, y + 26, 20, T.Green, true, true);
                float frac = Mathf.Clamp(left / Math.Max(1f, food.Seconds), 0, 1);
                Rect(x, y + 56, fw * frac, 4, T.Green);
            }
            else TextIn(Loc.T("inv.empty"), x, y + 20, fw, 15, T.A(T.Muted, 0.6f), HorizontalAlignment.Center, true, true);
        }

        // Kredi ve yumurta
        float sy = BagY0 + 3 * T.Data.Inventory.Pitch;
        float bw = (ColW - 15) / 2f;
        var s0 = _d.State;
        Rect(LeftX, sy, bw, T.Data.Inventory.Slot, T.Panel);
        Text(Loc.T("inv.credits"), LeftX + 10, sy + 7, T.Data.Type.Caption, T.Muted, true, true);
        Text(s0.Credits.ToString("N0", CultureInfo.GetCultureInfo("tr-TR")), LeftX + 10, sy + 28, 34, T.Short, true, true);
        Rect(LeftX + bw + 15, sy, bw, T.Data.Inventory.Slot, T.Panel);
        Text(Loc.T("inv.eggs"), LeftX + bw + 25, sy + 7, T.Data.Type.Caption, T.Muted, true, true);
        Text(s0.Eggs.ToString(CultureInfo.InvariantCulture), LeftX + bw + 25, sy + 28, 34, T.Ink, true, true);
    }

    /// <summary>Orta: konumlu canta izgarasi (secili yuva mavi), ustunde baslik ve doluluk.</summary>
    void PaintBag()
    {
        _o = CanvasFrame;
        var iv = T.Data.Inventory;
        var inv = _d.State.Backpack;
        Section(Loc.T("inv.bag_title", inv.UsedSlots, inv.Slots), BagX0, BagY0 - 34);
        for (int i = 0; i < inv.Slots; i++)
        {
            var st = inv.SlotAt(i);
            string id = st?.id;
            int count = st?.count ?? 0;
            int stars = st != null ? Shown(st.Value.stars) : 0;
            bool dragged = _drag is { Moving: true, FromBelt: false } d && d.Index == i;
            bool dropHover = _drag is { Moving: true } && BagSlotRect(i).HasPoint(_pointer);
            SlotBox(BagX(i), BagY(i), iv.Slot, id, count, true, i == _invSel && _invFocusBelt < 0, 0, ItemCondition(id), stars, dragged ? 0.35f : 1f);
            if (dropHover) Frame(BagX(i), BagY(i), iv.Slot, iv.Slot, T.SelectedEdge, 2f);
        }
    }

    /// <summary>Esyanin turu (ayrinti kutusunda bir satir).</summary>
    string ItemKind(string id)
    {
        if (_d.State.Belt.IsTool(id)) return Loc.T("inv.kind_tool");
        var tool = _d.Data.Tool;
        if (tool.Foods.Any(f => f.Id == id)) return Loc.T("inv.kind_food");
        if (id == tool.Nailgun.Ammo) return Loc.T("inv.kind_ammo");
        if (id.EndsWith("_seed")) return Loc.T("inv.kind_seed");
        if (tool.Recipes.Any(r => r.Id == id)) return Loc.T("inv.kind_product");
        return Loc.T("inv.kind_resource");
    }

    /// <summary>Sag sutun: secili canta veya kemer yuvasinin ayrintisi (ad, tur, bilgi satirlari, eylemler).</summary>
    void PaintDetail()
    {
        _o = CanvasFrame;
        float x = RightX, y = BagY0 - 34;
        var s = _d.State;
        var inv = s.Backpack;
        var slot = SelectedSlot();
        if (slot is not { } sel)
        {
            Section(Loc.T("inv.empty_slot"), x, y);
            Rect(x, y + 34, ColW, 60, T.Panel);
            Text(Loc.T("inv.bag_full", inv.UsedSlots, inv.Slots, inv.StackSize), x + 14, y + 52, 17, T.Ink);
            return;
        }
        string id = sel.id;
        bool isTool = s.Belt.IsTool(id);
        Section(Fit(T.Upper(ItemNames.Of(id)), ColW, T.Data.Type.Section, true, true), x, y);
        // Tur ve ikon
        Rect(x, y + 34, ColW, 86, T.Panel);
        Paragraph(ItemKind(id), x + 14, y + 46, ColW - 120, 16, T.Ink, 3);
        ItemIcon(id, x + ColW - 88, y + 41, 74, 72);
        for (int st = 0, n = Shown(sel.stars); st < n; st++) Star(x + ColW - 22 - st * 13, y + 50, 6, T.Star);

        // Bilgi satirlari (sol) ve eylemler (sag)
        float infoW = 300, actX = x + infoW + 10, actW = ColW - infoW - 10, ry = y + 126;
        var rows = new List<(string label, string value, bool good)>();
        if (!isTool)
        {
            rows.Add((Loc.T("inv.have"), inv.Count(id).ToString(CultureInfo.InvariantCulture), true));
            rows.Add((Loc.T("inv.stack"), $"{sel.count}/{inv.StackOf(id)}", true));
        }
        else
        {
            rows.Add((Loc.T("inv.have"), "1", true));
        }
        var food = _d.Data.Tool.Foods.FirstOrDefault(f => f.Id == id);
        if (food != null)
        {
            rows.Add((Loc.T("inv.hp"), $"+{food.MaxHp:0}", true));
            rows.Add((Loc.T("inv.regen"), Loc.T("inv.per_sec", food.Regen.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)), true));
            rows.Add((Loc.T("inv.dur"), Loc.T("inv.min", (food.Seconds / 60f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)), true));
        }
        Rect(x, ry, infoW, 26 + rows.Count * 22 + 6, T.Panel);
        Rect(x, ry, infoW, 26, T.Panel);
        Text(Loc.T("inv.info"), x + 8, ry + 4, 17, T.Ink, true, true);
        for (int i = 0; i < rows.Count; i++)
        {
            Text(rows[i].label, x + 10, ry + 30 + i * 22, 15, T.Ink, true, true);
            TextIn(rows[i].value, x, ry + 30 + i * 22, infoW - 10, 15, rows[i].good ? T.Green : T.Short, HorizontalAlignment.Right, true, true);
        }
        Rect(actX, ry, actW, 26, T.Panel);
        Text(Loc.T("inv.actions"), actX + 8, ry + 4, 17, T.Ink, true, true);
        int k = 0;
        foreach (var (label, _) in DetailActions(id)) { Button(label, actX, ry + 30 + k * 40, actW, 36, 19); k++; }
        Paragraph(Loc.T("inv.hint_belt"), x, ry + 26 + Math.Max(rows.Count * 22 + 12, k * 40 + 8) + 8, ColW, 14, T.A(T.Ink, 0.7f), 2);
    }

    /// <summary>Secili esyanin eylemleri (dugme etiketi, yaptigi). Tiklama ve cizim ayni listeyi kullanir. KEMERE TAK kaldirildi.</summary>
    public IReadOnlyList<string> CurrentDetailActionLabels() => DetailActions(SelectedItem()).Select(a => a.label).ToList();

    public void InventorySelectBelt(int slot)
    {
        if (slot < 0 || slot >= Kabarma.Sim.Belt.Slots) return;
        _invFocusBelt = slot;
    }

    List<(string label, Action act)> DetailActions(string id)
    {
        var l = new List<(string, Action)>();
        if (id == null) return l;
        if (Director.IsRobotBattery(id) && _d.State.Wardrobe.Flag("no_food")) l.Add((Loc.T("inv.charge_battery"), () => _d.ChargeRobotBattery(id)));
        var food = _d.Data.Tool.Foods.FirstOrDefault(f => f.Id == id);
        if (food != null) l.Add((Loc.T("inv.eat"), () => _d.EatFood(food)));
        if (!_d.State.Belt.IsTool(id))
            l.Add((Loc.T("inv.drop"), () => InventoryDropSelected(Input.IsKeyPressed(Key.Shift))));
        return l;
    }

    Rect2 DetailActionRect(int k)
    {
        _o = CanvasFrame;
        float x = RightX, infoW = 300;
        return Area(x + infoW + 10, BagY0 - 34 + 126 + 30 + k * 40, ColW - infoW - 10, 36);
    }

    /// <summary>Envanter ve kemer panellerinin disinda kalan bos ekran alani: surukleyip birakinca yere atilir.</summary>
    bool IsDropOutsidePoint(Vector2 screen)
    {
        if (SlotAt(screen) != null) return false;
        _o = CanvasFrame;
        var iv = T.Data.Inventory;
        int rows = (_d.State.Backpack.Slots + InventoryColumns - 1) / InventoryColumns;
        float bagW = (InventoryColumns - 1) * iv.Pitch + iv.Slot;
        float bagH = (rows - 1) * iv.Pitch + iv.Slot;
        if (Area(BagX0 - 12, BagY0 - 40, bagW + 24, bagH + 52).HasPoint(screen)) return false;
        var b = T.Data.Belt;
        float beltW = (Kabarma.Sim.Belt.Slots - 1) * b.Pitch + b.Size;
        if (Area(BeltX(0) - 12, b.Y - 12, beltW + 24, b.Size + 24).HasPoint(screen)) return false;
        return true;
    }

    /// <summary>Surukleme hayaleti (adet ve yere-at gostergesi) ve isaretcinin altindaki esyanin adi.</summary>
    void PaintDragAndTooltip()
    {
        if (!_pointerSeen || _invPage != 0) return;
        _o = CanvasFrame;
        var p = DesignPointer;
        if (_drag is { Moving: true } drag)
        {
            float s = T.Data.Inventory.Slot;
            ItemIcon(drag.Id, p.X - s / 2f, p.Y - s / 2f, s, s, 0.9f);
            if (drag.Count > 1 && !_d.State.Belt.IsTool(drag.Id))
                TextIn(Count(drag.Count), p.X - s / 2f + 4, p.Y + s / 2f - T.Data.Type.Count - 4, s - 8, T.Data.Type.Count, T.Ink, HorizontalAlignment.Right, true, false, true);
            if (IsDropOutsidePoint(_pointer))
            {
                bool blocked = _d.State.Belt.IsTool(drag.Id);
                string pill = blocked ? Loc.T("inv.drop_blocked_pill") : Loc.T("inv.drop_here_pill");
                float pw = Measure(pill, 15, true, true) + 20;
                float px = Mathf.Clamp(p.X - pw / 2f, 12, T.DesignW - 12 - pw);
                float py = Math.Min(p.Y + s / 2f + 6, T.DesignH - 34);
                Rect(px, py, pw, 26, blocked ? T.A(T.Red, 0.85f) : T.A(T.Brick, 0.92f));
                TextIn(pill, px, py + 4, pw, 15, T.Ivory, HorizontalAlignment.Center, true, true);
            }
            return;
        }
        if (SlotAt(_pointer) is not (bool belt, int index)) return;
        var cell = belt ? _d.State.Belt.StackAt(index) : _d.State.Backpack.SlotAt(index);
        if (cell is not { } c) return;
        string name = ItemNames.Of(c.id);
        if (c.count > 1 && !_d.State.Belt.IsTool(c.id)) name += $" ×{c.count}";
        float w = Measure(name, 18) + 24;
        float x = Math.Min(p.X + 16, T.DesignW - 10 - w), y = Math.Min(p.Y + 20, T.DesignH - 36);
        Rect(x, y, w, 31, T.Tooltip);
        Text(name, x + 12, y + 5, 18, T.Ink);
    }

    // ---------- Fare (Hud.Pointer.cs cagirir) ----------

    sealed class DragState { public bool FromBelt; public int Index; public string Id; public int Count; public Vector2 Origin; public bool Moving; }
    DragState _drag;

    void InventoryPress(InputEventMouseButton mb)
    {
        var at = mb.Position;
        if (mb.Pressed && QueuePress(mb)) return; // sag alttaki uretim sirasi: iptal (Hud.Craft.cs)
        if (CraftPress(mb)) return;               // Uretim sayfasi (Hud.Craft.cs)
        // Once yuvalar (asil hedef), sonra panel dugmeleri, en son sekmeler.
        if (SlotAt(at) is not (bool belt, int index))
        {
            if (mb.ButtonIndex != MouseButton.Left) return;
            if (_invPage == 0 && StationOpen)
                for (int i = 0; i < _menuItems.Count; i++)
                    if (MenuRowRect(i).HasPoint(at)) { _menuRow = i; ActivateMenu(i); return; }
            if (_invPage == 0 && !StationOpen && SelectedItem() is string sid)
            {
                var acts = DetailActions(sid);
                for (int k = 0; k < acts.Count; k++) if (DetailActionRect(k).HasPoint(at)) { acts[k].act(); return; }
            }
            for (int pg = 0; pg <= CraftPage; pg++)
                if (TabRect(pg).HasPoint(at)) { if (!StationOpen) { if (pg == CraftPage) _craftStation = null; SetInventoryPage(pg); } return; }
            return;
        }
        var cell = belt ? _d.State.Belt.StackAt(index) : _d.State.Backpack.SlotAt(index);
        string id = cell?.id;
        if (mb.ButtonIndex == MouseButton.Right || (mb.ButtonIndex == MouseButton.Left && mb.ShiftPressed))
        {
            if (id != null) InventoryQuickMove(belt, index);
            return;
        }
        if (mb.ButtonIndex != MouseButton.Left) return;
        if (belt) _invFocusBelt = index;
        else { _invSel = index; _invFocusBelt = -1; }
        Sfx.Play("place", null, -24f);
        if (cell is { } c) _drag = new DragState { FromBelt = belt, Index = index, Id = c.id, Count = c.count, Origin = at };
    }

    void InventoryMotion(InputEventMouseMotion mm)
    {
        if (_drag is { Moving: false } d && d.Origin.DistanceTo(mm.Position) > T.Pxf(T.Data.Inventory.DragStart)) d.Moving = true;
    }

    /// <summary>
    /// Surukle-birak: canta &lt;-&gt; kemer / canta ici / kemer ici (tasima, yigin birlestirme, yer degistirme);
    /// envanter ve kemer disindaki bos alana birakilirsa dunyaya yere atilir.
    /// </summary>
    void InventoryRelease(InputEventMouseButton mb)
    {
        if (mb.ButtonIndex != MouseButton.Left || _drag is not DragState d) return;
        _drag = null;
        if (!d.Moving) return;
        var target = SlotAt(mb.Position);
        if (target is (bool toBelt, int toIdx))
        {
            if (d.FromBelt == toBelt && d.Index == toIdx) return;
            if (_d.State.Belt.MoveSlot(d.FromBelt, d.Index, toBelt, toIdx))
            {
                if (toBelt) { _invFocusBelt = toIdx; FlashBelt(toIdx); }
                else { _invSel = toIdx; _invFocusBelt = -1; }
                Sfx.Play("place", null, -10f);
            }
            else if (_d.State.Belt.IsTool(d.Id) && !toBelt)
            {
                Sfx.Play("hit", null, -14f);
                Hint(Loc.T("inv.tool_stays_belt"), 1.3f);
            }
            return;
        }
        if (IsDropOutsidePoint(mb.Position))
            _d.DropFromSlot(d.FromBelt, d.Index, mb.ShiftPressed);
    }
}
