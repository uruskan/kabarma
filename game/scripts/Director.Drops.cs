using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Director, yere atilan esyalar: envanterden/kemerden yere atma (surukle-birak, AT dugmesi, X/Del),
/// dunyada 3D dugumleri esitleme, E ile ve yuruyerek toplama, kayit ve ortak oyun (NetSync.World) baglantisi.
/// </summary>
public partial class Director
{
    readonly Dictionary<ulong, DroppedItemNode> _dropNodes = new();
    float _dropSyncT;
    const float DropReach = 2.8f;
    const float DropAutoPickupRadius = 0.85f;
    const float DropAutoPickupGrace = 2.0f;

    void InitDrops()
    {
        State.Drops.Changed += SyncDropNodes;
        Loaded += SyncDropNodes;
        SyncDropNodes();
    }

    void TickDrops(float dt)
    {
        _dropSyncT -= dt;
        if (_dropSyncT <= 0f)
        {
            _dropSyncT = 0.25f;
            if (_dropNodes.Count != State.Drops.All.Count) SyncDropNodes();
        }
        if (Hud.MenuOpen || Player.Down || _dropNodes.Count == 0) return;
        var p = Player.GlobalPosition;
        foreach (var node in _dropNodes.Values.ToList())
        {
            if (!IsInstanceValid(node) || node.Age < DropAutoPickupGrace) continue;
            float horiz = new Vector2(node.GlobalPosition.X - p.X, node.GlobalPosition.Z - p.Z).Length();
            if (horiz <= DropAutoPickupRadius && Mathf.Abs(node.GlobalPosition.Y - p.Y) < 1.8f)
            {
                TryPickupDrop(node.DropId);
                break;
            }
        }
    }

    /// <summary>3D DroppedItemNode listesini Sim State.Drops.All ile uzlastirir (kayit ve ortak oyun yuklemeleri dahil).</summary>
    public void SyncDropNodes()
    {
        var live = new HashSet<ulong>();
        foreach (var d in State.Drops.All)
        {
            live.Add(d.Id);
            if (_dropNodes.TryGetValue(d.Id, out var node) && IsInstanceValid(node))
            {
                node.Sync(d);
            }
            else
            {
                node = new DroppedItemNode();
                node.Init(d);
                AddChild(node);
                node.GlobalPosition = new Vector3(d.X, d.Y, d.Z);
                _dropNodes[d.Id] = node;
            }
        }
        foreach (var id in _dropNodes.Keys.Where(k => !live.Contains(k)).ToList())
        {
            if (IsInstanceValid(_dropNodes[id])) _dropNodes[id].QueueFree();
            _dropNodes.Remove(id);
        }
    }

    /// <summary>Oyuncunun onunde yere birakma noktasi (duvar icine girmesin, baska paketle ust uste binmesin).</summary>
    Vector3 DropPositionInFront()
    {
        var p = Player.GlobalPosition;
        var fwd = Player.Cam != null ? -Player.Cam.GlobalBasis.Z : -Player.Yaw.GlobalBasis.Z;
        fwd.Y = 0;
        fwd = fwd.LengthSquared() > 1e-4f ? fwd.Normalized() : Vector3.Forward;
        var right = new Vector3(-fwd.Z, 0, fwd.X);
        var from = p + Vector3.Up * 1.0f;
        var want = p + fwd * 2.05f + right * 0.25f;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var q = PhysicsRayQueryParameters3D.Create(from, want + Vector3.Up * 0.4f, 1u | BuildSystem.BuildLayer);
            q.Exclude = new Godot.Collections.Array<Rid> { Player.GetRid() };
            var hit = space.IntersectRay(q);
            if (hit.Count > 0)
            {
                var hp = (Vector3)hit["position"];
                want = hp - fwd * 0.4f;
            }
        }
        // Ayni noktada baska paket varsa hafifce yana kaydir.
        for (int tries = 0; tries < 6; tries++)
        {
            var check = want;
            bool clash = _dropNodes.Values.Any(n => IsInstanceValid(n) && new Vector2(n.GlobalPosition.X - check.X, n.GlobalPosition.Z - check.Z).Length() < 0.45f);
            if (!clash) break;
            float a = tries * 1.15f;
            want = p + fwd * 1.55f + new Vector3(Mathf.Cos(a) * 0.55f, 0, Mathf.Sin(a) * 0.55f);
        }
        return World.Ground(want);
    }

    /// <summary>Secili kemer ya da canta yuvasindan yere atar (kalici aletler korunur). single=true: 1 adet.</summary>
    public bool DropFromSlot(bool fromBelt, int slot, bool single = false)
    {
        var cell = fromBelt ? State.Belt.StackAt(slot) : State.Backpack.SlotAt(slot);
        if (cell is not { } c || c.count <= 0) return false;
        if (State.Belt.IsTool(c.id))
        {
            Sfx.Play("hit", null, -12f);
            Hud.Hint(Loc.T("inv.cant_drop_tool"), 1.6f);
            return false;
        }
        var pos = DropPositionInFront();
        int count = single ? 1 : c.count;
        if (Net?.ForwardDropItem(c.id, count, c.stars, pos) == true)
        {
            // Istemcide yerelde aninda yuvadan dus, host "bag" + "drops" bolumleriyle onaylar.
            State.Belt.TakeFromSlot(fromBelt, slot, count, out _);
            Sfx.Play("place", pos, -6f, 0.85f);
            Hud.Hint(Loc.T("inv.dropped", ItemNames.Of(c.id), count), 1.3f);
            return true;
        }
        var res = State.Drops.TryDropFromSlot(State.Backpack, State.Belt, fromBelt, slot, single, State.Ids, pos.X, pos.Y, pos.Z, out var spawned);
        if (res == DropResult.ProtectedTool)
        {
            Sfx.Play("hit", null, -12f);
            Hud.Hint(Loc.T("inv.cant_drop_tool"), 1.6f);
            return false;
        }
        if (res != DropResult.Ok || spawned == null) return false;
        SyncDropNodes();
        Sfx.Play("place", pos, -6f, 0.85f);
        Fx.Burst(pos + Vector3.Up * 0.18f, Palette.Wood, 8, 2.2f, 0.06f, 0.35f);
        Hud.Hint(Loc.T("inv.dropped", ItemNames.Of(spawned.ItemId), spawned.Count), 1.3f);
        GD.Print($"DROPPED {spawned.ItemId} x{spawned.Count} id={spawned.Id} at {pos}");
        Net?.Flush();
        return true;
    }

    public DroppedItemNode NearestDrop(Vector3 from, float maxDist = DropReach)
    {
        DroppedItemNode best = null;
        float bd = maxDist;
        foreach (var n in _dropNodes.Values)
        {
            if (!IsInstanceValid(n)) continue;
            float d = n.GlobalPosition.DistanceTo(from);
            if (d <= bd) { bd = d; best = n; }
        }
        return best;
    }

    /// <summary>Director.Interact: en yakindaki yere atilmis esyayi E ile toplar.</summary>
    public bool InteractDrops()
    {
        var node = NearestDrop(Player.GlobalPosition);
        if (node == null) return false;
        return TryPickupDrop(node.DropId);
    }

    public bool TryPickupDrop(ulong dropId)
    {
        var item = State.Drops.Find(dropId);
        if (item == null) return false;
        var pos = new Vector3(item.X, item.Y, item.Z);
        if (Net?.ForwardPickupDrop(dropId) == true)
        {
            Sfx.Play("pickup", pos, -4f);
            return true;
        }
        string itemId = item.ItemId;
        int got = State.Drops.TryPickup(dropId, State.Backpack);
        if (got <= 0)
        {
            Sfx.Play("hit", null, -12f);
            Hud.Hint(Loc.T("inv.bag_full_drop"), 1.4f);
            return false;
        }
        SyncDropNodes();
        Sfx.Play("pickup", pos, -4f);
        Fx.FlyTo(pos + Vector3.Up * 0.45f, () => Player.BackpackPoint.GlobalPosition, UiTheme.ItemTone(itemId), 0.12f);
        GD.Print($"PICKED_DROP {itemId} x{got} id={dropId}");
        Net?.Flush();
        return true;
    }
}
