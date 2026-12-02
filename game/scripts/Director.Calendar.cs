using System.Globalization;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Director: gun dongusu ve takvim (GDD 2; URETIM 6 M1 Takvim). Saat Sim'de (GameState.Calendar); ilk Kabarma'nin
/// safagindan sonra isler, normal gece Kabarma'sizdir, Uyku Tulumu (Events.Slept) normal geceyi atlatir.
/// Gun saatinin isigi dunya akisinindir: burada yalnizca var olan World.SetDay/SetDawn ile kaba bir yer tutucu
/// (ApplyClockLight); dunya'nin 4 gun saati ve normal gece isigi gelince bu tek metot onunla degisir.
/// </summary>
public partial class Director
{
    /// <summary>Director._Ready'den bir kez (WireScenario'dan sonra).</summary>
    void WireNightAndDay()
    {
        var cal = State.Calendar;
        InitKabarma(); // Director.Kabarma.cs: takvim/Can tetigi, --kabarma (kabarma3)
        cal.Morning += day =>
        {
            Hud.Big(Loc.T("dir.big_day", day), Palette.Warning, 2.5f);
            if (Net is not { IsHost: false } && World != null)
            {
                int back = World.RespawnRocks(day, IsRockRespawnBlocked);
                if (back > 0) GD.Print($"WORLD rocks respawned={back} day={day}");
            }
            GD.Print($"CALENDAR morning day={day}");
        };
        cal.Dusk += day =>
        {
            Hud.Big(Loc.T("dir.big_night"), Palette.CoopBlue.Lerp(Palette.OffWhite, 0.4f), 2.5f);
            Hud.Hint(Loc.T("dir.hint_normal_night"), 4f);
            GD.Print($"CALENDAR dusk day={day}");
        };
        Events.Slept += OnSlept;
        State.Orders.StepDone += (chain, i) =>
        {
            var st = chain.Def.Steps[i];
            GD.Print($"ORDER {chain.Def.Id} step={i + 1} done{(State.Orders.DefterOpen ? "" : " (defter kapali)")}");
            if (!State.Orders.DefterOpen) return; // PLAN 1.4: Defter ilk geceden sonra acilir; oncesi sessizce sayilir
            Hud.Big(Loc.T("dir.big_ledger", st.Goal), Palette.CoopBlue.Lerp(Palette.OffWhite, 0.3f), 2.2f);
            Sfx.Play("levelup", null, -10f);
        };
        DebugHudArgs();
    }

    /// <summary>Uyku (GDD 2): normal gece atlanir; gunduz ve Kabarma gecesinde olmaz.</summary>
    void OnSlept()
    {
        var cal = State.Calendar;
        if (State.Sleep()) { GD.Print($"SLEPT night skipped -> day {cal.Day}"); return; }
        string why = !cal.Running || NightActive ? Loc.T("dir.hint_sleep_kabarma") : Loc.T("dir.hint_sleep_notnight");
        Hud.Hint(why, 2.5f);
        GD.Print($"SLEPT ignored running={cal.Running} night={cal.IsNight} kabarma={NightActive}");
    }

    bool IsRockRespawnBlocked(Vector3 at)
    {
        if (Ocak != null && at.DistanceTo(OcakPos) < 3f) return true;
        if (Stations.Any(s => IsInstanceValid(s) && s.GlobalPosition.DistanceTo(at) < 2.2f)) return true;
        if (Furniture.Any(f => IsInstanceValid(f) && f.GlobalPosition.DistanceTo(at) < 2.0f)) return true;
        if (Build?.System != null && Build.System.Pieces.Any(p => IsInstanceValid(p) && p.GlobalPosition.DistanceTo(at) < 2.2f)) return true;
        return false;
    }

    void TickCalendar(float dt)
    {
        if (State.Calendar.Running) State.Calendar.Tick(dt);
    }

    /// <summary>Ekin isigi (GDD 8.2: karanlikta x0): takvim islerken normal gecede buyume durur.</summary>
    bool ClockDaylight => !State.Calendar.IsNight;

    /// <summary>
    /// YER TUTUCU isik: gunun ilk parcasinda safak tonu soner, son gunduz parcasinda gun batimi artar, gece gun batimi
    /// tonunda kalir. Normal gecenin gercek isigi dunya akisinin (URETIM 6 M1 karar 7).
    /// </summary>
    void ApplyClockLight()
    {
        var c = State.Calendar;
        var parts = Data.Calendar.Parts;
        World.SetNight(0f);
        if (c.IsNight || parts.Count == 0) { World.SetDawn(0f); World.SetDay(1f); return; }
        float f = c.DaylightFraction;
        int idx = parts.FindIndex(p => f < p.Until);
        if (idx < 0) idx = parts.Count - 1;
        float start = idx == 0 ? 0f : parts[idx - 1].Until, end = parts[idx].Until;
        float k = end > start ? Mathf.Clamp((f - start) / (end - start), 0, 1) : 1f;
        World.SetDawn(idx == 0 ? 1f - k : 0f);
        World.SetDay(idx == parts.Count - 1 ? k : 0f);
    }

    readonly System.Collections.Generic.HashSet<string> _shotsTaken = new();

    /// <summary>
    /// --gecehud_shots: olay aninda (gercek saniye gecikmeyle) bir kez goruntu alir: progress/m1/gecehud/AD.png.
    /// holdBot: bot goruntu alinana dek durur (raporu ertesi karede kapatmasin); oyun durumuna dokunmaz.
    /// </summary>
    public void DebugShot(string name, float delayReal = 0.5f, bool holdBot = false)
    {
        if (!Main.Args.ContainsKey("gecehud_shots") || !_shotsTaken.Add(name)) return;
        bool held = holdBot && Bot != null && Bot.ProcessMode != ProcessModeEnum.Disabled;
        if (held) Bot.ProcessMode = ProcessModeEnum.Disabled;
        GetTree().CreateTimer(delayReal, true, false, true).Timeout += () =>
        {
            if (held) Bot.ProcessMode = ProcessModeEnum.Inherit;
            var img = GetViewport().GetTexture().GetImage();
            // --gecehud_shots=alt/klasor: goruntuler progress/m1/gecehud/alt/klasor altina (ornek: ui/once_1920x1080)
            string sub = Main.Args["gecehud_shots"] is var v && v != "1" ? "/" + v.Trim('/') : "";
            var dir = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../progress/m1/gecehud" + sub;
            DirAccess.MakeDirRecursiveAbsolute(dir);
            var path = $"{dir}/{name}.png";
            img.SavePng(path);
            GD.Print($"GECEHUD SHOT {path}");
        };
    }

    /// <summary>
    /// Goruntu ve sinama yardimcilari (komut satiri):
    ///   --gecehud_shots[=alt/klasor] olay aninda goruntu: gunduz panosu, kart teklifi, Kabarma panosu, rapor, envanter, Defter
    ///   --hudopen=bag:S,defter:S     S. oyun saniyesinde envanteri ya da Defter'i acar (3 sn sonra kapar);
    ///             wheel:S, station:S  baslik carkini ya da ilk istasyonun panelini acar (goruntu: cark, istasyon)
    ///   --shotat=ad:S,...             S. oyun saniyesinde goruntu
    ///   --clock=K                     takvim islerken saati gunun K kesrine alir (0..1)
    ///   --replay_at=S                 S. saniyede F1 dugmesinin yaptigini yapar (Kucuk Kabarma yeniden)
    /// </summary>
    void DebugHudArgs()
    {
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        if (Main.Args.TryGetValue("hudopen", out var ho))
            foreach (var item in ho.Split(','))
            {
                var p = item.Split(':');
                int page = p[0] == "defter" ? 1 : 0;
                if (p[0] == "wheel") // baslik carki: acilir, bir dilim secili gosterilir, 3 sn sonra secmeden kapanir
                {
                    GetTree().CreateTimer(p.Length > 1 ? F(p[1]) : 3f).Timeout += () =>
                    {
                        Hud.OpenWheel((int)Capa.Current);
                        Hud.WheelMotion(new Vector2(40, -30));
                        DebugShot("cark", 0.6f, holdBot: true);
                        GetTree().CreateTimer(3.0).Timeout += () => Hud.CloseWheel();
                    };
                    continue;
                }
                if (p[0] == "station") // ilk kurulan istasyonun paneli (envanter sablonunun sag sutunu)
                {
                    GetTree().CreateTimer(p.Length > 1 ? F(p[1]) : 3f).Timeout += () =>
                    {
                        if (Stations.Count == 0) return;
                        OpenStationMenu(Stations[0]);
                        DebugShot("istasyon", 0.6f, holdBot: true);
                        GetTree().CreateTimer(3.0).Timeout += () => Hud.HideMenu();
                    };
                    continue;
                }
                GetTree().CreateTimer(p.Length > 1 ? F(p[1]) : 3f).Timeout += () =>
                {
                    Hud.OpenInventory(page);
                    DebugShot(page == 1 ? "defter" : "envanter", 0.6f);
                    GetTree().CreateTimer(3.0).Timeout += () => Hud.HideMenu();
                };
            }
        if (Main.Args.TryGetValue("shotat", out var sa)) // --shotat=ad:S,...: S. oyun saniyesinde goruntu
            foreach (var item in sa.Split(','))
            {
                var p = item.Split(':');
                if (p.Length == 2) GetTree().CreateTimer(F(p[1])).Timeout += () => DebugShot(p[0], 0.05f);
            }
        if (Main.Args.TryGetValue("clock", out var ck))
            State.Calendar.Morning += _ => { if (State.Calendar.Seconds == 0) State.Calendar.SetTimeOfDay(F(ck)); };
        if (Main.Args.ContainsKey("gecetest")) AddChild(new GeceHudTest(this) { Name = "GeceHudTest" }); // --test=gece
        if (Main.Args.ContainsKey("gecehud_shots"))
        {
            Events.StepChanged += (_, to) => { if (to == "plant") DebugShot("gunduz_pano", 1.2f); if (to == "hasat") DebugShot("gunduz_pano_defter", 1.2f); };
            State.Calendar.Dusk += _ => DebugShot("normal_gece", 0.35f);
        }
        if (Main.Args.TryGetValue("replay_at", out var ra))
            GetTree().CreateTimer(F(ra)).Timeout += () => RestartKucukKabarma();
    }
}
