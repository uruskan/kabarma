using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// M6 dil sinamasi (--test=dil). Dil degisince arayuz metni (Loc.T), veri metni (DataLoc: ekin ve kart adi), Suna repligi
/// (line.*) ve Turkce buyuk harf kurali degisir; Turkceye donunce asil metin geri gelir. Secim saklanmaz (sahibin dili
/// degismez). Pencereli kosuda her dil icin Dolap menusu ve ekin karti goruntusu progress/m6/dilcekisme/ altina yazilir
/// (Kiril ve CJK yazi tipi yedegi gozle denetlenir).
/// </summary>
public partial class DilTest : Node
{
    Director _d;
    readonly List<string> _fails = new();
    int _checks, _shots;
    bool _window;
    string _dir;

    public override void _Ready() { _window = DisplayServer.GetName() != "headless"; CallDeferred(nameof(Begin)); }

    async void Begin()
    {
        try { await Run(); } catch (Exception e) { _fails.Add("istisna: " + e.Message); GD.Print(e.ToString()); }
        Loc.SetLanguage("tr", persist: false);
        GD.Print(_fails.Count == 0 ? $"RESULT ok dil checks={_checks} shots={_shots}" : $"RESULT fail dil ({_fails.Count}/{_checks}) {string.Join("; ", _fails)}");
        GetTree().Quit(_fails.Count == 0 ? 0 : 1);
    }

    void Check(bool ok, string what) { _checks++; if (!ok) { _fails.Add(what); GD.Print("DIL FAIL " + what); } }
    async Task Seconds(float s) { int n = Mathf.CeilToInt(s * Engine.PhysicsTicksPerSecond); for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }

    async Task Shot(string name)
    {
        await Seconds(0.3f);
        if (!_window) return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"{_dir}/{name}.png");
        _shots++;
    }

    async Task Run()
    {
        while ((_d = GetParent().GetNodeOrNull<Director>("Director")) == null || _d.Player == null) await Seconds(0.05f);
        while (!(_d.Pod?.IntroDone ?? true)) await Seconds(0.05f);
        await Seconds(0.3f);
        _dir = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../progress/m6/dilcekisme";
        DirAccess.MakeDirRecursiveAbsolute(_dir);

        Check(Loc.Language == "tr", $"otomatik kosu Turkce baslamadi ({Loc.Language})");
        var crop = _d.Data.Crops.Crops.First(c => c.Id == "turnip");
        string cropTr = crop.Name, uiTr = Loc.T("dolap.title"), lineTr = Loc.Has("line.giris_1") ? Loc.T("line.giris_1") : "";
        string cardTr = _d.Data.Cards.Cards.FirstOrDefault()?.Name ?? "";
        Check(UiTheme.Upper("Çivi") == "ÇİVİ", "Turkce buyuk harf");

        foreach (var lang in new[] { "en", "de", "ru", "ja", "zh_CN" })
        {
            Loc.SetLanguage(lang, persist: false);
            await Seconds(0.1f);
            Check(Loc.Language == lang, $"{lang}: dil secilmedi");
            Check(Loc.T("dolap.title") != uiTr, $"{lang}: arayuz metni Turkce kaldi");
            Check(crop.Name != cropTr && crop.Name.Length > 0, $"{lang}: ekin adi cevrilmedi ({crop.Name})");
            if (cardTr.Length > 0) Check(_d.Data.Cards.Cards.First().Name != cardTr, $"{lang}: kart adi cevrilmedi");
            if (lineTr.Length > 0) Check(Loc.T("line.giris_1") != lineTr, $"{lang}: Suna repligi cevrilmedi");
            if (lang == "en")
            {
                Check(UiTheme.Upper("item") == "ITEM", "en: buyuk harf Turkce kurala gore (İTEM)");
                if (_d.Controls != null)
                {
                    Check(_d.Controls.Glyph("fire", InputDevice.Kbm) == "[Left Click]", $"en: fire glifi cevrilmedi ({_d.Controls.Glyph("fire", InputDevice.Kbm)})");
                    Check(_d.Controls.Glyph("jump", InputDevice.Kbm) == "[Space]", $"en: jump glifi cevrilmedi ({_d.Controls.Glyph("jump", InputDevice.Kbm)})");
                    Check(_d.Controls.Glyph("belt_use", InputDevice.Kbm) == "1–8 or wheel", $"en: belt_use glifi cevrilmedi ({_d.Controls.Glyph("belt_use", InputDevice.Kbm)})");
                    Check(_d.Controls.Glyph("move_forward", InputDevice.Pad) == "Left Stick", $"en: pad LS glifi cevrilmedi ({_d.Controls.Glyph("move_forward", InputDevice.Pad)})");
                }
            }
            _d.OpenWardrobe();
            await Shot($"dolap_{lang}");
            _d.Hud.HideMenu();
        }
        Loc.SetLanguage("tr", persist: false);
        await Seconds(0.1f);
        Check(crop.Name == cropTr, $"tr: ekin adi geri gelmedi ({crop.Name})");
        Check(Loc.T("dolap.title") == uiTr, "tr: arayuz metni geri gelmedi");
    }
}
