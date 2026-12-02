using System.Collections.Generic;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Foley (2. dalga): araclar ({arac}_rolanti, {arac}_surus, {arac}_kapi, {arac}_korna, {arac}_carpma, eklenti_*),
/// El Arabasi tekerlegi (el_arabasi_teker) ve tasima donguleri (bant_dongu, drone_ucus, teleferik_gidis).
/// Durumu okur; arac, el arabasi ve tasima koduna dokunmaz.
/// </summary>
public partial class Foley
{
    VehicleNode _lastRiding;
    float _vehT, _hornCd, _attachCd, _transportT;
    readonly Dictionary<VehicleNode, (float Speed, float Hp)> _vehPrev = new();
    readonly Dictionary<ElArabasi, Vector3> _cartPrev = new();

    void VehiclesAndTransport(float dt)
    {
        if (_d.Player == null) return;
        _hornCd = Mathf.Max(0f, _hornCd - dt);
        _attachCd = Mathf.Max(0f, _attachCd - dt);

        // Araca binis / inis kapisi ({arac}_kapi)
        var riding = _d.Riding;
        if (riding != _lastRiding)
        {
            var target = riding ?? _lastRiding;
            if (target != null && IsInstanceValid(target)) Sfx.PlayIf($"{target.Def.Id}_kapi", target.GlobalPosition);
            _lastRiding = riding;
        }

        // Korna (H tusu, menuler kapaliyken ve aractayken)
        if (riding != null && IsInstanceValid(riding) && _d.Hud is { MenuOpen: false } && _hornCd <= 0f && Input.IsPhysicalKeyPressed(Key.H))
        {
            _hornCd = 0.65f;
            Sfx.PlayIf($"{riding.Def.Id}_korna", riding.GlobalPosition);
        }

        _vehT -= dt;
        if (_vehT <= 0f)
        {
            _vehT = 0.14f; // audio.json holdSeconds (0,3) icinde yenilenir
            TickVehicles(0.14f);
            TickCarts(0.14f);
        }

        _transportT -= dt;
        if (_transportT <= 0f)
        {
            _transportT = 0.18f;
            TickTransport();
        }
    }

    void TickVehicles(float stepDt)
    {
        if (_d.Vehicles == null || _d.Vehicles.Count == 0) return;
        var me = _d.Player.GlobalPosition;
        foreach (var v in _d.Vehicles)
        {
            if (!IsInstanceValid(v) || !v.IsInsideTree()) continue;
            var s = v.State;
            float absSpd = Mathf.Abs(s.Speed);
            if (_vehPrev.TryGetValue(v, out var prev))
            {
                if (prev.Speed - absSpd > 5.5f || s.Hp + 0.5f < prev.Hp)
                    Sfx.PlayIf($"{v.Def.Id}_carpma", v.GlobalPosition);
            }
            _vehPrev[v] = (absSpd, s.Hp);

            bool active = (s.Riders.Count > 0 || v == _d.Riding) && s.Fuel > 0f && !s.Flipped && !s.Parked;
            if (!active || v.GlobalPosition.DistanceTo(me) > 55f) continue;

            float ratio = absSpd / Mathf.Max(1f, v.Def.MaxSpeed);
            var (sid, pitch, dbOff) = AudioMix.VehicleEngine(v.Def.Id, ratio, Sfx.Playable);
            if (sid != null)
            {
                var def = Sfx.Find(sid);
                Sfx.HoldStream($"veh_{v.GetInstanceId()}_{sid}", Sfx.Stream(sid, true), v.GlobalPosition, (def?.VolumeDb ?? -6f) + dbOff, def?.Bus ?? "Sfx", pitch);
            }

            // Hareket halinde calisan arac eklentileri (pulluk, ekim_makinesi, su_tankeri, kepce)
            if (absSpd > 0.5f && _attachCd <= 0f && s.Attachments.Count > 0)
            {
                foreach (var att in s.Attachments)
                {
                    if (att is "pulluk" or "ekim_makinesi" or "su_tankeri" or "kepce" && Sfx.PlayIf($"eklenti_{att}", v.GlobalPosition))
                    {
                        _attachCd = 1.5f;
                        break;
                    }
                }
            }
        }
    }

    /// <summary>El Arabasi itilirken hiza gore tekerlek dongusu (SANAT-SES §10.1: el_arabasi_teker).</summary>
    void TickCarts(float stepDt)
    {
        var def = Sfx.Find("el_arabasi_teker");
        if (def == null || !Sfx.Playable(def.Id)) return;
        foreach (var node in GetTree().GetNodesInGroup("carts"))
        {
            if (node is not ElArabasi cart || !IsInstanceValid(cart) || !cart.IsInsideTree()) continue;
            var pos = cart.GlobalPosition;
            float spd = _cartPrev.TryGetValue(cart, out var prev) ? pos.DistanceTo(prev) / Mathf.Max(0.05f, stepDt) : 0f;
            _cartPrev[cart] = pos;
            if (!cart.Pushed || spd < 0.35f) continue;
            float norm = Mathf.Clamp(spd / 4f, 0f, 1.2f);
            Sfx.HoldStream($"cart_{cart.GetInstanceId()}", Sfx.Stream(def.Id, true), pos, def.VolumeDb - 4f + norm * 4f, def.Bus, 0.85f + norm * 0.35f);
        }
    }

    /// <summary>Yakin calisan bant, ucan drone ve giden teleferik icin en yakin konumlu dongu.</summary>
    void TickTransport()
    {
        var net = _d.State?.Power;
        if (net?.Transport == null || _d.Player == null) return;
        var tr = net.Transport;
        var me = _d.Player.GlobalPosition;

        if (Sfx.Playable("bant_dongu"))
        {
            Vector3? best = null; float bd = 35f * 35f;
            foreach (var (id, lane) in tr.Lanes)
            {
                if (lane.Items.Count == 0) continue;
                var n = net.Get(id);
                if (n == null) continue;
                var p = new Vector3(n.X, n.Y, n.Z);
                float d2 = p.DistanceSquaredTo(me);
                if (d2 < bd) { bd = d2; best = p; }
            }
            if (best is Vector3 bp)
            {
                var def = Sfx.Find("bant_dongu");
                Sfx.HoldStream("transport_bant", Sfx.Stream("bant_dongu", true), bp, def?.VolumeDb ?? -8f, def?.Bus ?? "Sfx");
            }
        }

        if (Sfx.Playable("drone_ucus"))
        {
            Vector3? best = null; float bd = 45f * 45f;
            foreach (var (_, st) in tr.Drones.Stations)
                foreach (var dr in st.Fleet)
                {
                    if (dr.Phase == 0) continue;
                    var p = new Vector3(dr.X, (_d.World?.HeightAt(dr.X, dr.Z) ?? me.Y) + 3.2f, dr.Z);
                    float d2 = p.DistanceSquaredTo(me);
                    if (d2 < bd) { bd = d2; best = p; }
                }
            if (best is Vector3 dp)
            {
                var def = Sfx.Find("drone_ucus");
                Sfx.HoldStream("transport_drone", Sfx.Stream("drone_ucus", true), dp, def?.VolumeDb ?? -8f, def?.Bus ?? "Sfx");
            }
        }

        if (Sfx.Playable("teleferik_gidis"))
        {
            Vector3? best = null; float bd = 45f * 45f;
            foreach (var line in tr.Ropeways.Lines)
            {
                if (line.Cars.Count == 0) continue;
                var a = net.Get(line.A); var b = net.Get(line.B);
                if (a == null || b == null) continue;
                var pa = new Vector3(a.X, a.Y, a.Z); var pb = new Vector3(b.X, b.Y, b.Z);
                foreach (var c in line.Cars)
                {
                    var p = pa.Lerp(pb, c.T);
                    float d2 = p.DistanceSquaredTo(me);
                    if (d2 < bd) { bd = d2; best = p; }
                }
            }
            if (best is Vector3 cp)
            {
                var def = Sfx.Find("teleferik_gidis");
                Sfx.HoldStream("transport_teleferik", Sfx.Stream("teleferik_gidis", true), cp, def?.VolumeDb ?? -8f, def?.Bus ?? "Sfx");
            }
        }
    }
}
