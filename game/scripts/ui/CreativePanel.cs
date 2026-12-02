using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Kabarma.Sim;
using T = Kabarma.Game.UiTheme;

namespace Kabarma.Game;

/// <summary>
/// F9 Yaratici / serbest deneme paneli (SANAT-SES §8.1 Rust panel dili; 10 dil creative.loc).
/// Yalniz State.IsCreative == true iken F9 ile acilir/kapanir; normal kipte hic acilmaz.
/// Dort sekme: Esya &amp; Kilitler, Oyuncu &amp; Insa, Isinlanma, Dunya &amp; Dogurma.
/// </summary>
public partial class CreativePanel : CanvasLayer
{
    readonly Director _d;
    PanelContainer _panel;
    VBoxContainer _body;
    readonly List<Button> _tabBtns = new();
    int _tab;
    string _cat = "all";
    string _search = "";
    LineEdit _searchEdit;
    VBoxContainer _itemList;
    Label _badge;

    public bool IsOpen => _panel != null && _panel.Visible;

    public CreativePanel(Director d) { _d = d; Layer = 55; }

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false };
        UiPanels.Skin(_panel, T.Dialog, Palette.MayaTeal);
        _panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        _panel.CustomMinimumSize = new Vector2(920, 620);
        _panel.OffsetLeft = -460; _panel.OffsetRight = 460;
        _panel.OffsetTop = -310; _panel.OffsetBottom = 310;

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(root);

        // Ust baslik + kapatma
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 12);
        var title = UiPanels.Title(Loc.T("creative.title"), 26, Palette.MayaTeal);
        head.AddChild(title);
        _badge = UiPanels.Text(Loc.T("creative.badge"), 14, T.Warning, bold: true);
        _badge.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(_badge);
        var closeBtn = MakeBtn(Loc.T("creative.close"), Close, accent: true);
        head.AddChild(closeBtn);
        root.AddChild(head);

        // 4 sekme cubugu
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 6);
        string[] tabKeys = { "creative.tab_items", "creative.tab_player", "creative.tab_teleport", "creative.tab_world" };
        for (int i = 0; i < tabKeys.Length; i++)
        {
            int idx = i;
            var b = MakeBtn(Loc.T(tabKeys[i]), () => SelectTab(idx));
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _tabBtns.Add(b);
            tabs.AddChild(b);
        }
        root.AddChild(tabs);

        // Kaydirilabilir icerik alani
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _body.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_body);
        root.AddChild(scroll);

        AddChild(_panel);
        Loc.Changed += () => { if (IsOpen) Rebuild(); };
    }

    public override void _Input(InputEvent e)
    {
        if (!_d.State.IsCreative) return;
        if (e is not InputEventKey k || !k.Pressed || k.Echo) return;

        // F9: Yaratici panelini ac/kapa
        if (k.PhysicalKeycode == Key.F9 || k.Keycode == Key.F9)
        {
            Toggle();
            GetViewport().SetInputAsHandled();
            return;
        }
        // Panel acikken Esc kapatir
        if (IsOpen && (k.Keycode == Key.Escape || e.IsActionPressed("ui_cancel")))
        {
            Close();
            GetViewport().SetInputAsHandled();
            return;
        }
        // N tusu: panel ve menuler kapaliyken serbest ucusu acar/kapatir
        if ((k.PhysicalKeycode == Key.N || k.Keycode == Key.N) && !IsOpen
            && !_d.Hud.MenuOpen && !_d.Hud.CraftTyping && !(_d.ControlsPanel?.Visible ?? false))
        {
            _d.State.CreativeFly = !_d.State.CreativeFly;
            _d.Hud.Hint(Loc.T(_d.State.CreativeFly ? "creative.fly_on" : "creative.fly_off"), 1.6f);
            Sfx.Play("place", null, -12f);
            GetViewport().SetInputAsHandled();
        }
    }

    public bool Toggle()
    {
        if (!_d.State.IsCreative) return false;
        if (IsOpen) Close();
        else Open();
        return IsOpen;
    }

    public void Open()
    {
        if (!_d.State.IsCreative) return;
        if (_d.Hud.MenuOpen) _d.Hud.HideMenu();
        _panel.Visible = true;
        _d.Player.UiCapture = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Rebuild();
    }

    public void Close()
    {
        if (!_panel.Visible) return;
        _panel.Visible = false;
        _d.Player.UiCapture = false;
        if (!Main.Args.ContainsKey("bot") && DisplayServer.GetName() != "headless")
            Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    void SelectTab(int i) { _tab = i; Rebuild(); }

    void Rebuild()
    {
        string[] tabKeys = { "creative.tab_items", "creative.tab_player", "creative.tab_teleport", "creative.tab_world" };
        for (int i = 0; i < _tabBtns.Count; i++)
        {
            _tabBtns[i].Text = Loc.T(tabKeys[i]);
            _tabBtns[i].Modulate = i == _tab ? T.Warning : Colors.White;
        }
        _badge.Text = Loc.T("creative.badge");
        foreach (var c in _body.GetChildren()) c.QueueFree();
        switch (_tab)
        {
            case 0: BuildItemsTab(); break;
            case 1: BuildPlayerTab(); break;
            case 2: BuildTeleportTab(); break;
            case 3: BuildWorldTab(); break;
        }
    }

    // ---------- Tab 1: Esya & Kilitler ----------

    void BuildItemsTab()
    {
        // Hizli kaynak ve kilit acma dugmeleri
        var quick = FlowRow();
        quick.AddChild(MakeBtn(Loc.T("creative.grant_res"), () =>
        {
            _d.State.CreativeGrantResources();
            _d.Hud.Hint(Loc.T("creative.msg_res"), 2f);
            Sfx.Play("pickup", null, -4f);
        }, accent: true));
        quick.AddChild(MakeBtn(Loc.T("creative.unlock_all_tech"), () =>
        {
            int n = _d.State.CreativeUnlockAllResearchAndRecipes();
            _d.Hud.Hint(Loc.T("creative.msg_unlocked", n), 2f);
            Sfx.Play("levelup", null, -4f);
        }));
        quick.AddChild(MakeBtn(Loc.T("creative.unlock_all_wardrobe"), () =>
        {
            var (m, c) = _d.State.CreativeUnlockAllWardrobe();
            _d.Hud.Hint(Loc.T("creative.msg_wardrobe", m, c), 2f);
            Sfx.Play("levelup", null, -4f);
        }));
        quick.AddChild(MakeBtn(Loc.T("creative.all_heads_gear"), () =>
        {
            int n = _d.State.CreativeGrantAllHeadsAndGear();
            _d.Hud.Hint(Loc.T("creative.msg_gear", n), 2f);
            Sfx.Play("pickup", null, -4f);
        }));
        quick.AddChild(MakeBtn(Loc.T("creative.clear_bag"), () =>
        {
            _d.State.CreativeClearBackpack();
            _d.Hud.Hint(Loc.T("creative.msg_cleared"), 1.6f);
            Sfx.Play("place", null, -10f);
        }));
        _body.AddChild(quick);

        // Arama ve kategori suzgecleri
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 6);
        _searchEdit = new LineEdit { Text = _search, PlaceholderText = Loc.T("creative.search_hint"), CustomMinimumSize = new Vector2(220, 32) };
        _searchEdit.TextChanged += txt => { _search = txt ?? ""; PopulateItemList(); };
        bar.AddChild(_searchEdit);

        (string id, string key)[] cats =
        {
            ("all", "creative.cat_all"),
            ("res", "creative.cat_res"),
            ("seed", "creative.cat_seed"),
            ("crop", "creative.cat_crop"),
            ("food", "creative.cat_food"),
            ("place", "creative.cat_place"),
            ("gear", "creative.cat_gear"),
            ("chip", "creative.cat_chip"),
        };
        foreach (var (cid, ckey) in cats)
        {
            var id = cid;
            var b = MakeBtn(Loc.T(ckey), () => { _cat = id; Rebuild(); });
            if (_cat == id) b.Modulate = Palette.MayaTeal;
            bar.AddChild(b);
        }
        _body.AddChild(bar);

        _itemList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _itemList.AddThemeConstantOverride("separation", 4);
        _body.AddChild(_itemList);
        PopulateItemList();
    }

    sealed record SpawnEntry(string Id, string Label, string Cat, bool IsChip);

    List<SpawnEntry> AllEntries()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<SpawnEntry>();
        void Add(string id, string cat, string name = null)
        {
            if (string.IsNullOrEmpty(id) || !seen.Add(cat == "chip" ? "chip:" + id : id)) return;
            list.Add(new SpawnEntry(id, name ?? ItemNames.Of(id), cat, cat == "chip"));
        }

        // Ekinler ve tohumlar
        foreach (var c in _d.Data.Crops.Crops)
        {
            Add(c.SeedId, "seed");
            Add(c.ProductId, "crop");
        }
        // Yemekler
        foreach (var f in _d.Data.Tool.Foods) Add(f.Id, "food", f.Name);
        // Yerlestirilebilirler & istasyonlar
        foreach (var p in _d.Data.Tool.Placeables) Add(p.Id, "place", p.Name);
        // Capa silahlari, zirhlar, moduller, Mk
        if (!string.IsNullOrEmpty(_d.Data.Tool.Weapon.Id)) Add(_d.Data.Tool.Weapon.Id, "gear", _d.Data.Tool.Weapon.Name);
        if (!string.IsNullOrEmpty(_d.Data.Tool.Nailgun.Id)) Add(_d.Data.Tool.Nailgun.Id, "gear", _d.Data.Tool.Nailgun.Name);
        foreach (var h in _d.Data.Tool.WeaponHeads) Add(h.Id, "gear", h.Name);
        foreach (var a in _d.Data.Armor.Sets) Add(a.Id, "gear", a.Name);
        foreach (var m in _d.Data.Armor.Modules) Add(m.Id, "gear", m.Name);
        foreach (var mk in _d.Data.Armor.CapaMk) Add(mk.Id, "gear");
        // Cipler
        foreach (var ch in _d.Data.Chips.Chips) Add(ch.Id, "chip", ch.Name);
        // Tarif urunleri & kaynaklar (geriye kalan her sey)
        foreach (var r in _d.Data.Tool.Recipes)
        {
            Add(r.Id, "res", r.Name);
            foreach (var inp in r.In.Keys) Add(inp, "res");
        }
        foreach (var k in _d.Data.Tool.Prices.Keys) Add(k, "res");
        foreach (var b in _d.Data.Biomes.Biomes.Values)
            foreach (var n in b.Nodes) Add(n.Item, "res");
        return list.OrderBy(e => e.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    void PopulateItemList()
    {
        if (_itemList == null) return;
        foreach (var c in _itemList.GetChildren()) c.QueueFree();
        string q = (_search ?? "").Trim();
        var entries = AllEntries().Where(e =>
            (_cat == "all" || e.Cat == _cat)
            && (q.Length == 0 || e.Label.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Id.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .Take(80);
        string topRarity = _d.Data.Chips.Rarities.LastOrDefault()?.Id ?? "siradan";
        foreach (var e in entries)
        {
            var entry = e;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            var lbl = UiPanels.Text($"{entry.Label}   [{entry.Id}]", 16, T.Ivory);
            lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(lbl);
            if (entry.IsChip)
            {
                row.AddChild(MakeBtn("+1", () =>
                {
                    var chip = _d.State.Chips.Add(entry.Id, topRarity);
                    _d.Hud.Hint(chip != null ? Loc.T("creative.msg_added", entry.Label, 1) : Loc.T("creative.bag_full"), 1.4f);
                    Sfx.Play("pickup", null, -6f);
                }));
            }
            else
            {
                row.AddChild(MakeBtn("+1", () => GrantItem(entry.Id, entry.Label, 1)));
                row.AddChild(MakeBtn("+20", () => GrantItem(entry.Id, entry.Label, 20)));
            }
            _itemList.AddChild(row);
        }
    }

    void GrantItem(string id, string label, int count)
    {
        int got = _d.State.Backpack.Add(id, count);
        _d.State.Known.Add(id);
        _d.Hud.Hint(got > 0 ? Loc.T("creative.msg_added", label, got) : Loc.T("creative.bag_full"), 1.4f);
        Sfx.Play("pickup", null, -6f);
    }

    // ---------- Tab 2: Oyuncu & Insa ----------

    void BuildPlayerTab()
    {
        _body.AddChild(SectionHead("creative.sec_toggles"));
        var s = _d.State;
        AddToggle("creative.toggle_god", () => s.CreativeGod, v => { s.CreativeGod = v; if (v) _d.CreativeFullHeal(); });
        AddToggle("creative.toggle_stamina", () => s.CreativeInfStamina, v => { s.CreativeInfStamina = v; if (v) s.Stamina.Refill(); });
        AddToggle("creative.toggle_fly", () => s.CreativeFly, v => { s.CreativeFly = v; });
        AddToggle("creative.toggle_freebuild", () => s.CreativeFreeBuild, v => { s.CreativeFreeBuild = v; });

        _body.AddChild(SectionHead("creative.sec_actions"));
        var acts = FlowRow();
        acts.AddChild(MakeBtn(Loc.T("creative.grow_crops"), () => _d.CreativeGrowNearbyCrops(swell: false)));
        acts.AddChild(MakeBtn(Loc.T("creative.swell_crops"), () => _d.CreativeGrowNearbyCrops(swell: true), accent: true));
        acts.AddChild(MakeBtn(Loc.T("creative.full_heal"), () => _d.CreativeFullHeal()));
        _body.AddChild(acts);
    }

    void AddToggle(string labelKey, Func<bool> get, Action<bool> set)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var lbl = UiPanels.Text(Loc.T(labelKey), 18, T.Ivory);
        lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(lbl);
        bool on = get();
        var btn = MakeBtn(on ? Loc.T("ff.on") : Loc.T("ff.off"), () => { set(!get()); Rebuild(); }, accent: on);
        btn.CustomMinimumSize = new Vector2(110, 32);
        row.AddChild(btn);
        _body.AddChild(row);
    }

    // ---------- Tab 3: Isinlanma ----------

    void BuildTeleportTab()
    {
        _body.AddChild(SectionHead("creative.sec_biomes"));
        var bioRow = FlowRow();
        bioRow.AddChild(MakeBtn(Loc.T("creative.tp_home"), () => _d.CreativeTeleport(_d.Ocak != null ? _d.OcakPos + new Vector3(0, 0, 4f) : Director.PodPos + new Vector3(0, 0, 4f), Loc.T("creative.tp_home")), accent: true));
        foreach (var id in _d.World.Map.Order)
        {
            if (!_d.Data.Biomes.Biomes.TryGetValue(id, out var b)) continue;
            var bid = id;
            bioRow.AddChild(MakeBtn(b.Name, () => _d.CreativeTeleportBiome(bid)));
        }
        _body.AddChild(bioRow);

        _body.AddChild(SectionHead("creative.sec_atas"));
        var ataRow = FlowRow();
        foreach (var a in _d.Data.Atalar.Atalar)
        {
            var aid = a.Id;
            ataRow.AddChild(MakeBtn(a.Name, () => _d.CreativeTeleportAta(aid)));
        }
        _body.AddChild(ataRow);

        _body.AddChild(SectionHead("creative.sec_oyuks"));
        var oyukRow = FlowRow();
        foreach (var bid in new[] { "altin_cayir", "sis_korusu", "isil_sazlik", "kizil_kanyon", "ayaz_yaylasi" })
        {
            var id = bid;
            string name = _d.Data.Biomes.Biomes.TryGetValue(id, out var b) ? b.Name : id;
            oyukRow.AddChild(MakeBtn($"{name} ({Loc.T("creative.oyuk_word")})", () => _d.CreativeTeleportOyuk(id)));
        }
        _body.AddChild(oyukRow);

        _body.AddChild(SectionHead("creative.sec_holding"));
        var hRow = FlowRow();
        for (int slot = 1; slot <= 3; slot++)
        {
            int sl = slot;
            hRow.AddChild(MakeBtn(Loc.T("creative.holding_camp", sl), () => _d.CreativeTeleportHolding(sl)));
        }
        var hqSite = _d.Data.Holding.Sites.FirstOrDefault(x => x.Kind == "hq");
        int hqSlot = hqSite?.Slot ?? 4;
        hRow.AddChild(MakeBtn(Loc.T("creative.holding_hq"), () => _d.CreativeTeleportHolding(hqSlot), accent: true));
        _body.AddChild(hRow);
    }

    // ---------- Tab 4: Dunya & Dogurma ----------

    void BuildWorldTab()
    {
        _body.AddChild(SectionHead("creative.sec_vehicles"));
        var vRow = FlowRow();
        vRow.AddChild(MakeBtn(ItemNames.Of("el_arabasi"), () => _d.CreativeSpawnVehicle("el_arabasi")));
        foreach (var v in _d.Data.Vehicles.Vehicles)
        {
            var vid = v.Id;
            vRow.AddChild(MakeBtn(v.Name, () => _d.CreativeSpawnVehicle(vid)));
        }
        _body.AddChild(vRow);

        _body.AddChild(SectionHead("creative.sec_time_weather"));
        var tRow = FlowRow();
        tRow.AddChild(MakeBtn(Loc.T("creative.time_morning"), () => _d.CreativeSetTime("sabah")));
        tRow.AddChild(MakeBtn(Loc.T("creative.time_noon"), () => _d.CreativeSetTime("ogle")));
        tRow.AddChild(MakeBtn(Loc.T("creative.time_sunset"), () => _d.CreativeSetTime("gunbatimi")));
        tRow.AddChild(MakeBtn(Loc.T("creative.time_night"), () => _d.CreativeSetTime("normal_gece")));
        tRow.AddChild(MakeBtn(Loc.T("creative.time_kabarma_sky"), () => _d.CreativeSetTime("kabarma_gecesi")));
        tRow.AddChild(MakeBtn(Loc.T("creative.time_auto"), () => _d.CreativeSetTime(null)));
        tRow.AddChild(MakeBtn(Loc.T("creative.weather_clear"), () => _d.CreativeSetWeather("clear")));
        tRow.AddChild(MakeBtn(Loc.T("creative.weather_misty"), () => _d.CreativeSetWeather("misty")));
        tRow.AddChild(MakeBtn(Loc.T("creative.weather_default"), () => _d.CreativeSetWeather("default")));
        _body.AddChild(tRow);

        _body.AddChild(SectionHead("creative.sec_kabarma"));
        var kRow = FlowRow();
        foreach (int ks in new[] { 1, 5, 10, 15, 25 })
        {
            int level = ks;
            kRow.AddChild(MakeBtn($"KS {level}", () => { Close(); _d.CreativeStartKabarma(level); }));
        }
        kRow.AddChild(MakeBtn(Loc.T("creative.stop_kabarma"), () => _d.CreativeStopKabarma(), accent: true));
        kRow.AddChild(MakeBtn(Loc.T("creative.open_cards"), () => { Close(); _d.CreativeOpenCardOffer(); }, accent: true));
        _body.AddChild(kRow);

        _body.AddChild(SectionHead("creative.sec_bosses"));
        var bRow = FlowRow();
        foreach (var a in _d.Data.Atalar.Atalar)
        {
            var aid = a.Id;
            bRow.AddChild(MakeBtn(a.Name, () => { Close(); _d.CreativeSpawnAta(aid); }));
        }
        foreach (var az in _d.Data.Azman.Azmanlar)
        {
            var azid = az.Id;
            bRow.AddChild(MakeBtn(az.Name, () => _d.CreativeSpawnAzman(azid)));
        }
        foreach (var hu in _d.Data.Holding.Units)
        {
            var hk = hu.Id;
            bRow.AddChild(MakeBtn($"Holding: {hu.Name}", () => _d.CreativeSpawnHoldingUnit(hk)));
        }
        _body.AddChild(bRow);

        _body.AddChild(SectionHead("creative.sec_creatures"));
        var cRow = FlowRow();
        foreach (var cr in _d.Data.Creatures.Creatures)
        {
            var cid = cr.Id;
            cRow.AddChild(MakeBtn(cr.Name, () => _d.CreativeSpawnCreature(cid)));
        }
        _body.AddChild(cRow);
    }

    // ---------- Yardimcilar ----------

    static Label SectionHead(string locKey) => UiPanels.Title(Loc.T(locKey), 19, T.Warning);

    static HFlowContainer FlowRow()
    {
        var f = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        f.AddThemeConstantOverride("h_separation", 6);
        f.AddThemeConstantOverride("v_separation", 6);
        return f;
    }

    static Button MakeBtn(string text, Action onClick, bool accent = false)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, 30) };
        b.AddThemeFontOverride("font", T.Font(15, bold: accent));
        b.AddThemeFontSizeOverride("font_size", T.Px(15));
        if (accent) b.Modulate = T.Warning;
        b.Pressed += onClick;
        return b;
    }
}
