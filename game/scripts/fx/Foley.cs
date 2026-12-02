using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Izleyerek calan sesler (audio.json "foley"): oyuncunun adimlari (zemine gore ot, toprak, tahta) ve inisi,
/// Gidak'in bekleme gidaklamasi, Ocak'in ates dongusu. Durumu okur; oyuncu, Gidak ve Ocak koduna dokunmaz.
/// Sahip akislar bu sesleri animasyon olayina baglarsa buradaki karsiligi kaldirilir.
/// </summary>
public partial class Foley : Node
{
    readonly Director _d;
    readonly FoleyDef _f;
    float _walked, _fallSpeed, _cluckT;
    bool _airborne;
    AudioStreamPlayer3D _fire;

    public Foley(Director d)
    {
        _d = d;
        _f = d.Data.Audio.Foley;
        _cluckT = _f.CluckMin;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Steps(dt);
        Gidak(dt);
        WildIdle(dt);
        Machines(dt);
        VehiclesAndTransport(dt);
        // Ocak kurulunca bir kez: ates dongusu (dosyasi yoksa bir daha denenmez).
        if (_d.Ocak != null && _d.Ocak != _fireFor && IsInstanceValid(_d.Ocak))
        {
            _fireFor = _d.Ocak;
            if (_fire != null && IsInstanceValid(_fire)) _fire.QueueFree();
            _fire = Sfx.Emitter("ates_citirti", _d.Ocak, _f.FireDistance);
        }
    }

    Node3D _fireFor;

    void Steps(float dt)
    {
        var p = _d.Player;
        if (p == null || !p.IsInsideTree() || p.Down) { _walked = 0; return; }
        var v = p.Velocity;
        if (!p.IsOnFloor())
        {
            _airborne = true;
            _fallSpeed = Mathf.Max(_fallSpeed, -v.Y);
            return;
        }
        if (_airborne && _fallSpeed >= _f.LandSpeed) Sfx.Play("inis", p.GlobalPosition);
        _airborne = false;
        _fallSpeed = 0;

        float speed = new Vector2(v.X, v.Z).Length();
        if (speed < _f.MinSpeed) { _walked = 0; return; }
        _walked += speed * dt;
        float stride = speed > p.WalkSpeed + 0.5f ? _f.SprintStride : _f.Stride;
        if (_walked < stride) return;
        _walked -= stride;
        Sfx.Play(Surface(p.GlobalPosition), p.GlobalPosition, _f.StepDb);
    }

    /// <summary>Ayagin altindaki zemin: yapi parcasi (arazinin ustunde), surulmus tarla karesi ya da cayir.</summary>
    string Surface(Vector3 at)
    {
        if (at.Y - _d.World.Ground(at).Y > _f.WoodHeight) return "adim_tahta";
        var (x, y) = FarmView.Cell(at);
        if (_d.State.Farm.Get(x, y) != null) return "adim_toprak";
        // Biyoma gore zemin (ses.json "surfaces"); dosyasi yoksa cayir.
        string biome = _d.World?.Map != null ? _d.World.BiomeAt(at) : null;
        return biome != null && _d.Data.Audio.Surfaces.TryGetValue(biome, out var s) && Sfx.Playable(s) ? s : "adim_ot";
    }

    // ---------- Yabani yaratiklarin bekleme sesi ve makine donguleri (tam liste, 1 Aralik 2026) ----------

    float _idleT = 4f, _machineT;
    readonly System.Collections.Generic.Dictionary<Station, float> _progress = new();

    void WildIdle(float dt)
    {
        var w = _d.Data.Audio.WildIdle;
        if (w.Max <= 0 || _d.Player == null) return;
        _idleT -= dt;
        if (_idleT > 0) return;
        _idleT = (float)GD.RandRange(w.Min, w.Max);
        var me = _d.Player.GlobalPosition;
        Node3D best = null; string sp = null;
        foreach (var n in GetTree().GetNodesInGroup("wild"))
        {
            if (n is WildCreature c && !c.Dead && c.GlobalPosition.DistanceTo(me) < w.Distance && GD.Randf() < 0.5f) { best = c; sp = c.Def.Id; }
            else if (n is WildSwarm s && !s.Dead && s.GlobalPosition.DistanceTo(me) < w.Distance && GD.Randf() < 0.5f) { best = s; sp = s.Def.Id; }
            if (best != null) break;
        }
        if (best != null) Sfx.PlayIf($"{sp}_bekleme", best.GlobalPosition + Vector3.Up * 0.5f, -2f);
    }

    /// <summary>Calisan istasyon "{istasyon}_dongu" dongusunu tutar; bir adet bitince "{istasyon}_bitti".</summary>
    void Machines(float dt)
    {
        _machineT -= dt;
        if (_machineT > 0) return;
        _machineT = 0.15f; // audio.json holdSeconds (0,3) icinde yenilenir
        if (_d.Stations == null || _d.Player == null) return;
        var me = _d.Player.GlobalPosition;
        foreach (var st in _d.Stations)
        {
            if (!IsInstanceValid(st) || !st.IsInsideTree() || st.Queue == null) continue;
            var q = st.Queue;
            float prog = q.Active != null ? q.Progress : 0f;
            if (_progress.TryGetValue(st, out var was) && prog + 0.01f < was) Sfx.PlayIf($"{st.Def.Id}_bitti", st.GlobalPosition);
            _progress[st] = prog;
            bool running = q.Active != null && !q.Blocked && (q.PowerOk?.Invoke() ?? true);
            if (!running || st.GlobalPosition.DistanceTo(me) > 40f) continue;
            var s = Sfx.Find($"{st.Def.Id}_dongu");
            if (s == null || !Sfx.Playable(s.Id)) continue;
            Sfx.HoldStream($"machine{st.GetInstanceId()}", Sfx.Stream(s.Id, true), st.GlobalPosition, s.VolumeDb, s.Bus);
        }
    }

    void Gidak(float dt)
    {
        var g = _d.Gidak;
        if (g == null || !g.Visible || !g.IsInsideTree()) return;
        _cluckT -= dt;
        if (_cluckT > 0) return;
        _cluckT = (float)GD.RandRange(_f.CluckMin, _f.CluckMax);
        Sfx.Play("gidak_gidaklama", g.GlobalPosition + Vector3.Up * 0.5f, 0f, g.Swollen ? 0.75f : 1f);
    }
}
