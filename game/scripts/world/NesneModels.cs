using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Kabarma.Game;

/// <summary>
/// nesne akisi (1 Aralik 2026, Tripossible): cansiz varliklarin Tripo modelleri. Koddan kurulan yer tutucu gorunus
/// (MeshKit ya da eski glb) once kurulur, sonra burada gercek modelle degistirilir; model yoksa yer tutucu aynen kalir.
///
/// Dosyalar: res://assets/models/nesne/&lt;id&gt;/&lt;id&gt;.glb (sabit govde) ve &lt;id&gt;_&lt;parca&gt;.glb (hareketli parca:
/// head, plate, leaf, rotor; araclarda teker ayri varliktir). Hat: pipeline/nesne_process.py (clean_asset.py).
///
/// Oyun geometrisi korunur: govde, yer tutucunun sabit parcalarinin kutusuna esit olcekle sigdirilir (tabana ve XZ
/// merkezine oturur); hareketli parca kendi dugumunun yerel kutusuna. Dugum adlari (head, muzzle, rotor, knob, bulb,
/// Wheel0.., lid) ve konumlari degismez, bu yuzden DefenseNode, PowerDevice, VehicleNode ve carpisma (gorselin kutusu)
/// aynen calisir. Ayarlar (on yon, eksen, gizlenecek dugum): res://assets/models/nesne/nesne.json.
/// </summary>
public static class NesneModels
{
    public const string Dir = "res://assets/models/nesne";
    static readonly string[] Moving = { "head", "muzzle", "plate", "leaf_l", "leaf_r", "rotor", "knob", "bulb", "lid" };
    static Dictionary<string, JsonElement> _cfg;
    /// <summary>Test: yer tutucuyu olcmek icin degisimi kapatir (NesneTest).</summary>
    public static bool Disabled;

    /// <summary>Arac tekerlegi varligi (VehicleBodies).</summary>
    public static string WheelOf(string vehicle) => vehicle switch
    {
        "traktor" => "teker_traktor", "kamyon" or "bicerdover" => "teker_yol", _ => "teker_atv",
    };

    static bool IsMoving(Node n) => Moving.Contains(n.Name.ToString()) || n.Name.ToString().StartsWith("Wheel");

    static JsonElement? Cfg(string key)
    {
        if (_cfg == null)
        {
            _cfg = new();
            string path = Dir + "/nesne.json";
            if (FileAccess.FileExists(path))
                foreach (var p in JsonDocument.Parse(FileAccess.GetFileAsString(path)).RootElement.EnumerateObject()) _cfg[p.Name] = p.Value.Clone();
        }
        return _cfg.TryGetValue(key, out var v) ? v : null;
    }

    static float CfgFloat(string key, string field, float def) => Cfg(key) is { } e && e.TryGetProperty(field, out var v) ? v.GetSingle() : def;
    static string CfgString(string key, string field) => Cfg(key) is { } e && e.TryGetProperty(field, out var v) ? v.GetString() : null;

    static Node3D LoadPart(string id, string part)
    {
        string path = part == null ? $"{Dir}/{id}/{id}.glb" : $"{Dir}/{id}/{id}_{part}.glb";
        return ResourceLoader.Exists(path) ? Assets.Load(path) : null;
    }

    public static bool Has(string id) => ResourceLoader.Exists($"{Dir}/{id}/{id}.glb");

    /// <summary>Yer tutucu gorunusu (kokun altindaki agac) gercek modelle degistirir; model yoksa ayni dugumu dondurur.</summary>
    public static Node3D Upgrade(Node3D vis, string id)
    {
        if (Disabled || vis == null || vis.HasMeta("nesne")) return vis;
        var body = LoadPart(id, null);
        if (body == null) return vis;
        if (vis is MeshInstance3D) { var wrap = new Node3D { Name = vis.Name }; wrap.AddChild(vis); vis = wrap; } // kok tek mesh ise
        vis.SetMeta("nesne", id);

        // Sabit parcalar: hareketli dugum olmayan ve altinda hareketli dugum bulunmayan MeshInstance3D'ler
        var statics = Meshes(vis).Where(mi => !UnderMoving(mi, vis) && !mi.FindChildren("*", "", true, false).Any(IsMoving)).ToList();
        if (!BoxOf(vis, statics, out var box)) box = new Aabb(new Vector3(-0.5f, 0, -0.5f), Vector3.One);
        foreach (var mi in statics) Drop(mi);
        vis.AddChild(Fit(body, box, id, CfgFloat(id, "yaw", -90f), null));

        // Hareketli parcalar: kendi glb'si varsa yerel kutusuna; nesne.json "hide" listesindekiler (tek parca uretilen) gizlenir
        var hide = Cfg(id) is { } c && c.TryGetProperty("hide", out var h) ? h.EnumerateArray().Select(x => x.GetString()).ToHashSet() : new HashSet<string>();
        foreach (var node in vis.FindChildren("*", "Node3D", true, false).OfType<Node3D>().Where(IsMoving).ToList())
        {
            string name = node.Name.ToString();
            string part = name.StartsWith("leaf") ? "leaf" : name;
            var own = Meshes(node).Where(mi => mi == node || Owner(mi, vis) == node).ToList();
            if (hide.Contains(name)) { foreach (var mi in own) if (mi != node) Drop(mi); continue; }
            if (name is "head" or "plate" or "leaf_l" or "leaf_r" or "rotor" && LoadPart(id, part) is { } pm)
            {
                if (!BoxOf(node, own.Where(m => m != node).ToList(), out var pb)) { pm.Free(); continue; }
                foreach (var mi in own) if (mi != node) Drop(mi);
                float yaw = CfgFloat($"{id}_{part}", "yaw", part == "head" ? 90f : -90f) + (name == "leaf_r" ? 180f : 0f);
                node.AddChild(Fit(pm, pb, $"{id}_{part}", yaw, CfgString($"{id}_{part}", "axis")));
            }
        }
        return vis;
    }

    /// <summary>Arac tekerlegini (Wheel dugumu) teker varligiyla degistirir; aks X ekseni.</summary>
    public static void UpgradeWheel(Node3D wheel, string vehicle)
    {
        if (Disabled) return;
        string wid = WheelOf(vehicle);
        var m = LoadPart(wid, null);
        if (m == null) return;
        var own = Meshes(wheel).Where(mi => mi != wheel).ToList();
        if (!BoxOf(wheel, own, out var box)) { m.Free(); return; }
        foreach (var mi in own) Drop(mi);
        wheel.AddChild(Fit(m, box, wid, 0f, "x"));
    }

    /// <summary>
    /// Modeli hedef kutuya esit olcekle sigdirir: once on yonu (yaw) ya da ince ekseni (axis: x|y|z, modelin en ince ekseni
    /// oraya cevrilir), sonra en dar oranla olcek, XZ merkezine ve tabana oturtma.
    /// </summary>
    static Node3D Fit(Node3D model, Aabb target, string key, float yawDeg, string axis)
    {
        var holder = new Node3D { Name = "nesne_" + key };
        holder.AddChild(model);
        BoxOf(model, Meshes(model).ToList(), out var mb);
        var basis = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(yawDeg), 0));
        if (axis != null)
        {
            var s = mb.Size;
            int thin = s.X <= s.Y && s.X <= s.Z ? 0 : s.Y <= s.Z ? 1 : 2;
            int want = axis == "x" ? 0 : axis == "y" ? 1 : 2;
            basis = thin == want ? Basis.Identity
                : (thin, want) is (0, 2) or (2, 0) ? Basis.FromEuler(new Vector3(0, Mathf.Pi / 2f, 0))
                : (thin, want) is (0, 1) or (1, 0) ? Basis.FromEuler(new Vector3(0, 0, Mathf.Pi / 2f))
                : Basis.FromEuler(new Vector3(Mathf.Pi / 2f, 0, 0));
        }
        var rb = new Transform3D(basis, Vector3.Zero) * mb;
        var t = target.Size;
        float sc = Mathf.Min(t.X / Mathf.Max(rb.Size.X, 1e-4f), Mathf.Min(t.Y / Mathf.Max(rb.Size.Y, 1e-4f), t.Z / Mathf.Max(rb.Size.Z, 1e-4f)));
        sc *= CfgFloat(key, "scale", 1f);
        var fitted = new Transform3D(basis.Scaled(Vector3.One * sc), Vector3.Zero);
        var fb = fitted * mb;
        var c = target.GetCenter();
        bool centerY = axis != null; // teker ve rotor kutunun ortasina; govde tabana
        var off = new Vector3(c.X - fb.GetCenter().X, centerY ? c.Y - fb.GetCenter().Y : target.Position.Y - fb.Position.Y, c.Z - fb.GetCenter().Z);
        model.Transform = new Transform3D(fitted.Basis, off);
        return holder;
    }

    static IEnumerable<MeshInstance3D> Meshes(Node3D root)
    {
        if (root is MeshInstance3D self) yield return self;
        foreach (var mi in root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) yield return mi;
    }

    /// <summary>Dugumun hareketli atasi (yoksa null); kok haric.</summary>
    static Node Owner(Node n, Node root)
    {
        for (var cur = n.GetParent(); cur != null && cur != root; cur = cur.GetParent()) if (IsMoving(cur)) return cur;
        return null;
    }

    static bool UnderMoving(Node n, Node root) => IsMoving(n) || Owner(n, root) != null;

    static void Drop(Node n) { n.GetParent()?.RemoveChild(n); n.QueueFree(); }

    /// <summary>Verilen meshlerin root'a gore kapsayan kutusu.</summary>
    static bool BoxOf(Node3D root, List<MeshInstance3D> meshes, out Aabb box)
    {
        box = new Aabb();
        bool first = true;
        foreach (var mi in meshes)
        {
            var b = Rel(root, mi) * mi.GetAabb();
            box = first ? b : box.Merge(b);
            first = false;
        }
        return !first;
    }

    static Transform3D Rel(Node3D root, Node3D n)
    {
        if (n == root) return Transform3D.Identity;
        var xf = Transform3D.Identity;
        Node cur = n;
        while (cur != null && cur != root) { if (cur is Node3D n3) xf = n3.Transform * xf; cur = cur.GetParent(); }
        return xf;
    }
}
