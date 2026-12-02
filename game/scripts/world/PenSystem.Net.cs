using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Agil ve Kale kapilari/merdivenleri ortak oyun senkronu (CLAUDE.md "Ortak oyuna baglanma").
/// Host "pen.doors" bolumunde tum kapi ve merdiven PenProp'larinin yerini ve acik/kapali durumunu yayinlar;
/// istemciler E ile kapi acip kapamak icin "door_toggle" istegi yollar.
/// </summary>
public partial class PenSystem
{
    bool _netBound;

    void BindNet()
    {
        var net = _d.Net;
        if (net == null || _netBound) return;
        _netBound = true;
        net.Register("pen.doors", false, WriteDoorsNet, ReadDoorsNet);
        net.On("door_toggle", HostDoorToggle);
    }

    static bool IsSyncedProp(PenProp p) => p != null && (p.IsDoor || p.IsLadder);

    void WriteDoorsNet(NetWriter w, int peer)
    {
        var list = _props.Where(p => IsInstanceValid(p) && IsSyncedProp(p))
            .OrderBy(p => p.Def.Id, StringComparer.Ordinal)
            .ThenBy(p => Mathf.RoundToInt(p.GlobalPosition.X * 16f))
            .ThenBy(p => Mathf.RoundToInt(p.GlobalPosition.Z * 16f))
            .ToList();
        w.VarU((uint)list.Count);
        foreach (var p in list)
        {
            w.Str(p.Def.Id);
            w.F32(p.GlobalPosition.X); w.F32(p.GlobalPosition.Y); w.F32(p.GlobalPosition.Z);
            w.F32(p.Rotation.Y);
            w.Bool(p.DoorOpen);
        }
    }

    void ReadDoorsNet(NetReader r)
    {
        int n = (int)r.VarU();
        var want = new List<(string id, Vector3 at, float yaw, bool open)>(n);
        for (int i = 0; i < n; i++)
            want.Add((r.Str(), new Vector3(r.F32(), r.F32(), r.F32()), r.F32(), r.Bool()));

        var matched = new HashSet<PenProp>();
        foreach (var (id, at, yaw, open) in want)
        {
            var p = _props.FirstOrDefault(x => IsInstanceValid(x) && !matched.Contains(x) && x.Def.Id == id && x.GlobalPosition.DistanceTo(at) < 0.35f);
            if (p == null)
            {
                var def = _d.Data.Tool.Placeables.FirstOrDefault(x => x.Id == id);
                if (def == null) continue;
                p = PlaceProp(def, at, yaw);
            }
            matched.Add(p);
            if (p.IsDoor && p.DoorOpen != open) p.SetDoorOpen(open, animate: true);
        }
        foreach (var p in _props.Where(x => IsInstanceValid(x) && IsSyncedProp(x) && !matched.Contains(x)).ToList())
        {
            _props.Remove(p);
            p.QueueFree();
        }
    }

    /// <summary>Istemcide kapi acma/kapamayi host'a iletir (true); host ve tek oyuncuda false.</summary>
    internal bool ForwardDoorToggle(PenProp p) =>
        _d.Net?.Forward("door_toggle", w =>
        {
            w.Str(p.Def.Id);
            w.F32(p.GlobalPosition.X); w.F32(p.GlobalPosition.Y); w.F32(p.GlobalPosition.Z);
        }) == true;

    void HostDoorToggle(NetActor actor, NetReader r)
    {
        string id = r.Str();
        var at = new Vector3(r.F32(), r.F32(), r.F32());
        if (!NetRules.InRange(actor, at.X, at.Y, at.Z, 6f)) return;
        var p = _props.FirstOrDefault(x => IsInstanceValid(x) && x.Def.Id == id && x.CanToggleDoor && x.GlobalPosition.DistanceTo(at) < 0.8f);
        if (p == null) return;
        p.SetDoorOpen(!p.DoorOpen, animate: true);
        _d.Net.Flush();
    }
}
