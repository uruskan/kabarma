using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using T = Kabarma.Game.UiTheme;

namespace Kabarma.Game;

/// <summary>
/// Baglamsal tus kisayol haplari (sol alt) ve yerlestirme dondurme seridi (kemerin ustunde).
/// Yalniz elde tutulan esyaya gore 2-4 temiz tus kapakcigi gosterir; eski "1-8 / Alt+1..8" Capa baslik yigini yoktur.
/// </summary>
public partial class Hud
{
    double _placeAt = -10;
    string _placeTitle = "", _placeMeta = "", _placeErr = "";
    int _placeAngle;
    bool _placeIsPlan, _placeSnapped;

    /// <summary>Yerlestirme hayaleti acikken (Capa.Insa / BuildBridge) her kare yenilenir.</summary>
    public void SetPlacementBanner(string title, string meta, string error, int angleDeg, bool isPlan, bool isSnapped)
    {
        _placeAt = _now;
        _placeTitle = title ?? "";
        _placeMeta = meta ?? "";
        _placeErr = error ?? "";
        _placeAngle = ((angleDeg % 360) + 360) % 360;
        _placeIsPlan = isPlan;
        _placeSnapped = isSnapped;
    }

    public bool PlacementBannerActive => _now - _placeAt <= 0.22;

    /// <summary>
    /// Sol altta minimal baglamsal kisayol haplari (yalniz su an elde tutulanla ilgili 2-4 ipucu).
    /// Capa: [Q] Baslik Carki; Insa Plani: [Sag Tik] Yapi Carki, [R] Dondur; Yerlestirilebilir: [R] Dondur;
    /// Her zaman: [Tab] Canta; Yaratici kip aciksa: [F9] Yaratici.
    /// </summary>
    void PaintShortcuts()
    {
        var pills = new List<(string key, string label, bool pad)>(4);
        bool pad = PadDevice;
        bool placing = _d.Capa.CurrentPlaceable != "" && _d.Capa.CurrentPlaceable is not (BuildBridge.Sok or BuildBridge.Onar);

        if (_d.Capa.InHand)
        {
            pills.Add((KeyText("head_wheel", pad ? "LB" : "Q"), Loc.T("hud.pill_head_wheel"), pad));
        }
        else if (_d.Capa.PlanInHand)
        {
            pills.Add((KeyText("build_wheel", pad ? "LB" : Loc.T("hud.key_right_click")), Loc.T("hud.pill_build_wheel"), pad));
            pills.Add((KeyText("build_rotate", pad ? "✚↓" : "R"), Loc.T("hud.pill_rotate"), pad));
        }
        else if (placing)
        {
            pills.Add((KeyText("build_rotate", pad ? "✚↓" : "R"), Loc.T("hud.pill_rotate"), pad));
        }
        else
        {
            pills.Add((pad ? "RB / LT" : "1–8", Loc.T("hud.pill_belt"), pad));
        }

        pills.Add((KeyText("bag", pad ? "Y" : "Tab"), Loc.T("hud.pill_bag"), pad));
        if (_d.State.IsCreative)
            pills.Add(("F9", Loc.T("hud.pill_creative"), false));

        _o = BottomLeftFrame;
        const float h = 30f, gap = 6f, capH = 22f, padX = 8f, fontSize = 15f;
        float bottom = T.Data.Belt.Y + T.Data.Belt.Size;
        float y = bottom - pills.Count * h - (pills.Count - 1) * gap;
        float x = 22f;

        for (int i = 0; i < pills.Count; i++)
        {
            var (key, label, isPad) = pills[i];
            float capW = isPad ? capH : Math.Max(capH, Measure(key, capH * 0.66f, true, true) + capH * 0.5f);
            string up = T.Upper(label);
            float lblW = Measure(up, fontSize, true, true);
            float w = padX + capW + 9f + lblW + padX + 2f;
            float py = y + i * (h + gap);

            Rect(x, py, w, h, T.A(T.HudSlot, 0.92f));
            Rect(x, py, 3f, h, T.A(T.Ivory, 0.35f));
            Keycap(key, x + padX, py + (h - capH) / 2f, capH, T.Ink, isPad);
            Text(up, x + padX + capW + 9f, py + (h - fontSize) / 2f - 1.5f, fontSize, T.Ink, true, true, true);
        }
    }

    /// <summary>Yerlestirme hayaleti acikken kemerin hemen ustunde okunur aci ve dondurme ipucu seridi.</summary>
    void PaintPlacementBanner()
    {
        if (!PlacementBannerActive) return;
        _o = CanvasFrame;
        var b = T.Data.Belt;
        bool pad = PadDevice;

        string rotKey = KeyText("build_rotate", pad ? "✚↓" : "R");
        string angleText = _placeAngle.ToString(CultureInfo.InvariantCulture) + "°";

        var hints = new List<(string key, string label, bool isPad)>(4)
        {
            (rotKey, Loc.T("hud.pill_rotate"), pad),
            (pad ? "LT+" + rotKey : "Shift+" + rotKey, Loc.T("hud.rot_rev"), false),
        };
        if (!_placeSnapped)
            hints.Add((pad ? "LB+" + rotKey : "Alt+" + rotKey, Loc.T("hud.rot_fine"), false));
        if (_placeIsPlan)
            hints.Add((KeyText("build_wheel", pad ? "LB" : Loc.T("hud.key_right_click")), Loc.T("hud.pill_build_wheel"), pad));

        // Ust satir olcusu: ad · bedel [· hata]   [90°]
        string head = T.Upper(_placeTitle);
        string meta = string.IsNullOrEmpty(_placeMeta) ? "" : "  ·  " + _placeMeta;
        string err = string.IsNullOrEmpty(_placeErr) ? "" : "  ·  " + _placeErr;
        float topW = Measure(head, 18, true, true) + Measure(meta, 16, false, true) + Measure(err, 16, true, true) + 22f + Measure(angleText, 18, true, true) + 26f;

        // Alt satir olcusu: tus kapakciklari
        const float capH = 20f, hintSize = 14f, itemGap = 16f;
        float botW = 0f;
        var widths = new float[hints.Count];
        for (int i = 0; i < hints.Count; i++)
        {
            var (k, l, ip) = hints[i];
            float cw = ip ? capH : Math.Max(capH, Measure(k, capH * 0.66f, true, true) + capH * 0.5f);
            widths[i] = cw + 6f + Measure(T.Upper(l), hintSize, true, true);
            botW += widths[i] + (i > 0 ? itemGap : 0f);
        }

        float w = Math.Max(340f, Math.Max(topW, botW) + 32f);
        float h = 62f;
        float x = (T.DesignW - w) / 2f;
        float y = b.Y - h - 14f;

        Rect(x, y, w, h, T.A(T.Dialog, 0.88f));
        Frame(x, y, w, h, string.IsNullOrEmpty(_placeErr) ? T.A(T.SelectedEdge, 0.65f) : T.A(T.Red, 0.85f), 1.5f);

        // Ust satir
        float tx = x + 16f, ty = y + 7f;
        tx += Text(head, tx, ty, 18, T.Ink, true, true, true);
        if (!string.IsNullOrEmpty(meta)) tx += Text(meta, tx, ty + 2f, 16, T.A(T.Ink, 0.8f), false, true, true);
        if (!string.IsNullOrEmpty(err)) Text(err, tx, ty + 2f, 16, T.Red, true, true, true);

        // Sag ustte canli aci rozeti (ornek: 90°)
        float aw = Math.Max(46f, Measure(angleText, 17, true, true) + 16f);
        float ax = x + w - 14f - aw, ay = y + 6f;
        Rect(ax, ay, aw, 24f, T.A(T.Selected, 0.9f));
        TextIn(angleText, ax, ay + 2f, aw, 17, T.Ivory, HorizontalAlignment.Center, true, true);

        // Alt satir: ortali tus kapakciklari
        float bx = x + (w - botW) / 2f;
        float by = y + 35f;
        for (int i = 0; i < hints.Count; i++)
        {
            var (k, l, ip) = hints[i];
            float cw = Keycap(k, bx, by, capH, T.Ink, ip);
            Text(T.Upper(l), bx + cw + 6f, by + 2f, hintSize, T.A(T.Ink, 0.88f), true, true, true);
            bx += widths[i] + itemGap;
        }
    }
}
