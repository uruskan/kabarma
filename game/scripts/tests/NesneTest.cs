using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// nesne akisi: Tripo modeli gelen her cansiz varligi yer tutucusuyla karsilastirir (basliksiz, --test=nesne).
/// Olcutler: model yer tutucunun kutusundan tasmaz (ayak izi ve carpisma korunur, %3 pay), hareketli dugumler
/// (head, muzzle, rotor, knob, bulb, Wheel.., lid, plate, leaf) ayni adla ve ayni yerde durur, gorunus bos degil.
/// Model yoksa varlik atlanir. Cikis: "RESULT ok n=.. skipped=.." ya da fail, kod 0/1.
/// </summary>
public partial class NesneTest : Node
{
    readonly List<string> _fail = new();
    int _n, _skipped;

    public override void _Ready()
    {
        var data = GameData.Load(f => FileAccess.GetFileAsString("res://data/" + f));
        foreach (var p in data.Tool.Placeables)
            Check(p.Id, () => p.Station != null ? Station.MakeVisual(p) : PlaceableVisuals.Make(p));
        foreach (var v in data.Vehicles.Vehicles) Check(v.Id, () => VehicleBodies.Build(v, new Node3D[8]));
        var any = data.Vehicles.Vehicles.FirstOrDefault();
        if (any != null) foreach (var a in data.Vehicles.Attachments) Check(a.Id, () => VehicleBodies.Attachment(a.Id, any));
        string res = _fail.Count == 0 ? "ok" : "fail";
        GD.Print($"RESULT {res} n={_n} skipped={_skipped}" + (_fail.Count > 0 ? " :: " + string.Join(" | ", _fail) : ""));
        GetTree().Quit(_fail.Count == 0 ? 0 : 1);
    }

    void Check(string id, System.Func<Node3D> make)
    {
        bool has = NesneModels.Has(id) || (id is "cekirge" or "traktor" or "kamyon" or "bicerdover" && NesneModels.Has(NesneModels.WheelOf(id)));
        if (!has) { _skipped++; return; }
        _n++;
        NesneModels.Disabled = true;
        var raw = make();
        NesneModels.Disabled = false;
        var up = make();
        AddChild(raw); AddChild(up); // dugum yollari ve kuresel donusumler icin
        var rb = Box(raw); var ub = Box(up);
        if (ub.Size.Length() < 0.01f) _fail.Add($"{id}: gorunus bos");
        // Ayak izi (XZ) siki: carpisma ve yerlesim buna bagli. Ince duvar/cit/pullukta dar yatay eksene %25 pay,
        // boyda %25 pay (kule basi tablanin ustune oturur), basik yer tutucuda boy serbest (NesneModels.Upgrade).
        float pad = Mathf.Max(0.03f, rb.Size.Length() * 0.03f);
        float maxXZ = Mathf.Max(rb.Size.X, rb.Size.Z);
        float thin = maxXZ * 0.25f;
        float halfX = Mathf.Max(rb.Size.X, thin) * 0.5f + pad, halfZ = Mathf.Max(rb.Size.Z, thin) * 0.5f + pad;
        var rc = rb.GetCenter();
        bool xz = ub.Position.X >= rc.X - halfX && ub.End.X <= rc.X + halfX && ub.Position.Z >= rc.Z - halfZ && ub.End.Z <= rc.Z + halfZ;
        float top = Mathf.Max(rb.End.Y + Mathf.Max(pad, rb.Size.Y * 0.25f), rb.Position.Y + maxXZ * 0.3f + pad);
        bool y = ub.Position.Y >= rb.Position.Y - pad && ub.End.Y <= top;
        if (!xz || !y) _fail.Add($"{id}: kutu tasiyor yer tutucu {Fmt(rb)} model {Fmt(ub)}");
        if (Main.Args.ContainsKey("nesne_dump")) Dump(up, up, "");
        var rn = Named(raw); var un = Named(up);
        foreach (var (name, pos) in rn)
        {
            if (!un.TryGetValue(name, out var p2)) _fail.Add($"{id}: '{name}' dugumu yok");
            else if (p2.DistanceTo(pos) > 0.01f) _fail.Add($"{id}: '{name}' yer degistirdi");
        }
        // Parcali tekerlekli araclarda DropBodyWheels govdedeki pisirilmis tekerlekleri temizlemis olmali
        var body = up.GetChildren().OfType<Node3D>().FirstOrDefault(n => n.Name.ToString().StartsWith("nesne_"));
        if (body != null && rn.Keys.Any(k => k.StartsWith("Wheel")))
        {
            var wheels = up.FindChildren("Wheel*", "Node3D", true, false).OfType<Node3D>().ToList();
            var bMeshes = body.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
            if (bMeshes.Count > 1)
                foreach (var mi in bMeshes)
                {
                    var mb = up.GlobalTransform.AffineInverse() * mi.GlobalTransform * mi.GetAabb();
                    var mc = mb.GetCenter();
                    foreach (var w in wheels)
                    {
                        float r = Mathf.Max(0.1f, w.Position.Y);
                        if (new Vector2(mc.X - w.Position.X, mc.Z - w.Position.Z).Length() < r * 0.9f && Mathf.Abs(mc.Y - w.Position.Y) < r * 0.9f
                            && Mathf.Max(mb.Size.X, Mathf.Max(mb.Size.Y, mb.Size.Z)) < r * 2.8f)
                            _fail.Add($"{id}: govdede '{mi.Name}' tekerlek parcasi kalmis");
                    }
                }
        }
        raw.QueueFree(); up.QueueFree();
    }

    static void Dump(Node3D root, Node n, string ind)
    {
        string box = n is MeshInstance3D mi ? " " + Fmt(root.GlobalTransform.AffineInverse() * mi.GlobalTransform * mi.GetAabb()) : "";
        GD.Print($"NESNE {ind}{n.Name} ({n.GetClass()}){box}{(n is Node3D n3 && !n3.Visible ? " gizli" : "")}");
        foreach (var c in n.GetChildren()) Dump(root, c, ind + "  ");
    }

    static string Fmt(Aabb b) => $"[{b.Position.X:0.00},{b.Position.Y:0.00},{b.Position.Z:0.00} +{b.Size.X:0.00},{b.Size.Y:0.00},{b.Size.Z:0.00}]";

    static Dictionary<string, Vector3> Named(Node3D root)
    {
        var d = new Dictionary<string, Vector3>();
        foreach (var n in root.FindChildren("*", "Node3D", true, false).OfType<Node3D>())
        {
            string s = n.Name.ToString();
            if (s is "head" or "muzzle" or "plate" or "leaf_l" or "leaf_r" or "rotor" or "knob" or "bulb" or "lid" || s.StartsWith("Wheel"))
                d.TryAdd(s, root.ToLocal(n.GlobalPosition));
        }
        return d;
    }

    static Aabb Box(Node3D root)
    {
        var box = new Aabb();
        bool first = true;
        foreach (var mi in root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Prepend(root as MeshInstance3D).Where(m => m != null)) // kok tek mesh olabilir (tuzaklar)
        {
            var b = root.GlobalTransform.AffineInverse() * mi.GlobalTransform * mi.GetAabb();
            box = first ? b : box.Merge(b);
            first = false;
        }
        return box;
    }
}
