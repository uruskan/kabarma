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
        "traktor" or "bicerdover" => "teker_traktor", "kamyon" => "teker_kamyon", _ => "teker_atv",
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
    static bool CfgBool(string key, string field) => Cfg(key) is { } e && e.TryGetProperty(field, out var v) && v.ValueKind == JsonValueKind.True;

    static Node3D LoadPart(string id, string part)
    {
        string path = part == null ? $"{Dir}/{id}/{id}.glb" : $"{Dir}/{id}/{id}_{part}.glb";
        return ResourceLoader.Exists(path) ? Assets.Load(path) : null;
    }

    public static bool Has(string id) => ResourceLoader.Exists($"{Dir}/{id}/{id}.glb");

    /// <summary>Yer tutucu gorunusu (kokun altindaki agac) gercek modelle degistirir; model yoksa ayni dugumu dondurur.</summary>
    public static Node3D Upgrade(Node3D vis, string id, float defaultYaw = -90f)
    {
        if (Disabled || vis == null || vis.HasMeta("nesne")) return vis;
        var body = LoadPart(id, null);
        if (body == null) return vis;
        if (vis is MeshInstance3D) { var wrap = new Node3D { Name = string.IsNullOrEmpty(vis.Name) ? id : vis.Name }; wrap.AddChild(vis); vis = wrap; } // kok tek mesh ise
        vis.SetMeta("nesne", id);

        // Sabit parcalar: hareketli dugum olmayan ve altinda hareketli dugum bulunmayan MeshInstance3D'ler.
        // Parcali tekerlekli araclarda (segment) Tripo govdesi tekerleklerle yere basar; DropBodyWheels hemen sonra
        // tekerlekleri atacagi icin kutuyu tekerleklerle (tam arac) olcup yere ve aksa hizaliyoruz.
        var statics = Meshes(vis).Where(mi => !UnderMoving(mi, vis) && !mi.FindChildren("*", "", true, false).Any(IsMoving)).ToList();
        float liftY = CfgFloat(id, "liftY", 0f);
        bool fullBox = CfgBool(id, "fullBox") || (vis.FindChildren("Wheel*", "Node3D", true, false).Count > 0 && (liftY > 0f || Meshes(body).Skip(1).Any()));
        var boxMeshes = fullBox ? Meshes(vis).ToList() : statics;
        if (!BoxOf(vis, boxMeshes, out var box)) box = new Aabb(new Vector3(-0.5f, 0, -0.5f), Vector3.One);
        if (liftY > 0f) box = new Aabb(box.Position + new Vector3(0, box.Size.Y * liftY, 0), new Vector3(box.Size.X, box.Size.Y * (1f - liftY), box.Size.Z));
        foreach (var mi in statics) Drop(mi);
        float maxXZ = Mathf.Max(box.Size.X, box.Size.Z);
        float flat = maxXZ * 0.3f; // basik yer tutucu (hendek, kapak, hali): boy modeli ufaltmasin, ayak izi sinirlar
        if (box.Size.Y < flat) box = new Aabb(box.Position, new Vector3(box.Size.X, flat, box.Size.Z));
        float thin = maxXZ * 0.25f; // ince duvar/cit/pulluk yer tutucusu: dar derinlik modeli ufaltmasin
        if (box.Size.X < thin) box = new Aabb(new Vector3(box.GetCenter().X - thin * 0.5f, box.Position.Y, box.Position.Z), new Vector3(thin, box.Size.Y, box.Size.Z));
        if (box.Size.Z < thin) box = new Aabb(new Vector3(box.Position.X, box.Position.Y, box.GetCenter().Z - thin * 0.5f), new Vector3(box.Size.X, box.Size.Y, thin));
        var fitted = Fit(body, box, id, CfgFloat(id, "yaw", defaultYaw), CfgString(id, "axis"));
        vis.AddChild(fitted);
        float bodyTop = BoxOf(vis, Meshes(fitted).ToList(), out var fb) ? fb.End.Y : box.End.Y; // gercek govdenin ustu (bas buna oturur)

        // Hareketli parcalar: kendi glb'si varsa yerel kutusuna; nesne.json "hide" listesindekiler (tek parca uretilen) gizlenir
        var hide = Cfg(id) is { } c && c.TryGetProperty("hide", out var h) ? h.EnumerateArray().Select(x => x.GetString()).ToHashSet() : new HashSet<string>();
        foreach (var node in vis.FindChildren("*", "Node3D", true, false).OfType<Node3D>().Where(IsMoving).ToList())
        {
            string name = node.Name.ToString();
            string part = name.StartsWith("leaf") ? "leaf" : name;
            var own = Meshes(node).Where(mi => mi == node || Owner(mi, vis) == node).ToList();
            if (hide.Contains(name)) { foreach (var mi in own) { if (mi == node) mi.Mesh = null; else Drop(mi); } continue; }
            if (name is "head" or "plate" or "leaf_l" or "leaf_r" or "rotor" && LoadPart(id, part) is { } pm)
            {
                if (!BoxOf(node, own, out var pb)) { pm.Free(); continue; }
                if (name == "head") // kule basi govdenin gercek ustune oturur (bosluk kalmaz); yer tutucunun basik kutusu boyu sinirlamasin (en/derinlik sinirlar)
                {
                    float floor = Mathf.Min(0f, bodyTop - Rel(vis, node).Origin.Y);
                    float hgt = Mathf.Max(pb.Size.Y, Mathf.Max(pb.Size.X, pb.Size.Z) * 0.8f) - floor;
                    pb = new Aabb(new Vector3(pb.Position.X, floor, pb.Position.Z), new Vector3(pb.Size.X, hgt, pb.Size.Z));
                }
                foreach (var mi in own) { if (mi == node) mi.Mesh = null; else Drop(mi); }
                float yaw = CfgFloat($"{id}_{part}", "yaw", part == "head" ? AutoYaw(pm, -1) : -90f) + (name == "leaf_r" ? 180f : 0f);
                node.AddChild(Fit(pm, pb, $"{id}_{part}", yaw, CfgString($"{id}_{part}", "axis"), name == "rotor"));
            }
        }
        return vis;
    }

    static readonly Dictionary<string, float> _heights = new();

    /// <summary>Modelin boyu (kokten en yuksek nokta; onbellekli).</summary>
    static float HeightOf(string path)
    {
        if (_heights.TryGetValue(path, out var h)) return h;
        var n = Assets.Load(path);
        h = n != null && BoxOf(n, Meshes(n).ToList(), out var b) ? Mathf.Max(0.01f, b.End.Y) : 1f;
        n?.Free();
        return _heights[path] = h;
    }

    /// <summary>
    /// Biyom susu ve kaynak dugumu: Tripo modeli varsa yolu ve boy orani (eski modelin boyu / yeninin boyu; biomes.json
    /// olcek araliklari eski modele gore ayarli). Yoksa null.
    /// </summary>
    public static (string path, float ratio)? Swap(string id, string oldPath)
    {
        if (Disabled || string.IsNullOrEmpty(id) || !Has(id)) return null;
        string path = $"{Dir}/{id}/{id}.glb";
        float ratio = string.IsNullOrEmpty(oldPath) ? 1f : HeightOf(oldPath) / HeightOf(path);
        return (path, ratio * CfgFloat(id, "scale", 1f));
    }

    /// <summary>Mesh'in koselerini k ile olcekler (cokmus kopya; decor coklu mesh'i icin).</summary>
    public static ArrayMesh Scaled(Mesh src, float k)
    {
        var dst = new ArrayMesh();
        for (int i = 0; i < src.GetSurfaceCount(); i++)
        {
            var arr = src.SurfaceGetArrays(i);
            var v = (Vector3[])arr[(int)Mesh.ArrayType.Vertex];
            for (int j = 0; j < v.Length; j++) v[j] *= k;
            arr[(int)Mesh.ArrayType.Vertex] = v;
            dst.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
            dst.SurfaceSetMaterial(i, src.SurfaceGetMaterial(i));
        }
        return dst;
    }

    /// <summary>
    /// Parcali (segment) arac govdesinde Tripo'nun kendi tekerleklerini atar: kutusunun merkezi bir Wheel dugumune
    /// yaricapindan yakin ve boyu tekerlek capini cok asmayan parca. Tekerlekler koddaki donen dugumlerden cizilir.
    /// </summary>
    public static void DropBodyWheels(Node3D root, Node3D[] wheels, int count)
    {
        if (Disabled || !root.HasMeta("nesne")) return;
        var body = root.GetChildren().OfType<Node3D>().FirstOrDefault(n => n.Name.ToString().StartsWith("nesne_"));
        if (body == null) return;
        var parts = Meshes(body).ToList();
        if (parts.Count < 2) return; // parcalanmamis govde: tekerlek ayrilamaz
        foreach (var mi in parts)
        {
            var b = Rel(root, mi) * mi.GetAabb();
            for (int i = 0; i < count; i++)
            {
                var w = wheels[i];
                if (w == null) continue;
                float r = Mathf.Max(0.1f, w.Position.Y); // tekerlek merkezi yerden yaricap yukarida
                var c = b.GetCenter();
                if (new Vector2(c.X - w.Position.X, c.Z - w.Position.Z).Length() < r * 0.9f && Mathf.Abs(c.Y - w.Position.Y) < r * 0.9f
                    && Mathf.Max(b.Size.X, Mathf.Max(b.Size.Y, b.Size.Z)) < r * 2.8f) { Drop(mi); break; }
            }
        }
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
        wheel.AddChild(Fit(m, box, wid, 0f, "x", true));
    }

    /// <summary>
    /// Modeli hedef kutuya esit olcekle sigdirir: once on yonu (yaw) ya da ince ekseni (axis: x|y|z, modelin en ince ekseni
    /// oraya cevrilir), sonra en dar oranla olcek, XZ merkezine ve tabana oturtma.
    /// </summary>
    /// <summary>Serbest takilan model (Capa basligi): kutunun ortasina sigdirilmis kopya; model yoksa null.</summary>
    public static Node3D Attach(string id, Aabb box, float yawDeg)
    {
        if (Disabled || LoadPart(id, null) is not { } m) return null;
        return Fit(m, box, id, CfgFloat(id, "yaw", float.IsNaN(yawDeg) ? AutoYaw(m, +1) : yawDeg), null, true);
    }

    /// <summary>
    /// Namlulu parca (kule basi, Capa basligi) icin on yon: uzun yatay ekseni Z'ye cevirir, ince ucu (namlu) 'front'
    /// yonune (-1: -Z, +1: +Z) bakar. Tripo'nun on yonu modelden modele degistigi icin elle aci yerine olculur.
    /// nesne.json'da "yaw" yazilirsa o kazanir.
    /// </summary>
    static float AutoYaw(Node3D model, int front)
    {
        var pts = new List<Vector3>();
        foreach (var mi in Meshes(model))
        {
            if (mi.Mesh == null) continue;
            var xf = Rel(model, mi);
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                var v = (Vector3[])mi.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex];
                for (int j = 0; j < v.Length; j += 7) pts.Add(xf * v[j]);
            }
        }
        if (pts.Count < 10) return 0f;
        float minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minZ = pts.Min(p => p.Z), maxZ = pts.Max(p => p.Z);
        bool alongX = maxX - minX > maxZ - minZ;
        // uclardaki %20'lik dilimin enine yayilimi: dar uc namludur
        float Spread(bool lowEnd)
        {
            float lo = alongX ? minX : minZ, hi = alongX ? maxX : maxZ, cut = (hi - lo) * 0.2f;
            var sl = pts.Where(p => { float a = alongX ? p.X : p.Z; return lowEnd ? a < lo + cut : a > hi - cut; }).ToList();
            if (sl.Count == 0) return 0f;
            float w = sl.Max(p => alongX ? p.Z : p.X) - sl.Min(p => alongX ? p.Z : p.X);
            float h = sl.Max(p => p.Y) - sl.Min(p => p.Y);
            return w * h;
        }
        bool barrelLow = Spread(true) < Spread(false); // namlu eksenin eksi ucunda mi
        // namlu yonu (yerel): alongX ? (barrelLow ? -X : +X) : (barrelLow ? -Z : +Z); hedef: front * Z
        // Y etrafinda donus: +X -> -Z icin +90, -X -> -Z icin -90, +Z -> -Z icin 180, -Z -> -Z icin 0
        float toNegZ = alongX ? (barrelLow ? -90f : 90f) : (barrelLow ? 0f : 180f);
        return front < 0 ? toNegZ : toNegZ + 180f;
    }

    static Node3D Fit(Node3D model, Aabb target, string key, float yawDeg, string axis, bool middle = false)
    {
        var holder = new Node3D { Name = "nesne_" + key };
        holder.AddChild(model);
        BoxOf(model, Meshes(model).ToList(), out var mb);
        var basis = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(yawDeg), 0));
        bool hasYaw = Cfg(key) is { } ck0 && ck0.TryGetProperty("yaw", out _);
        if (axis != null)
        {
            var s = mb.Size;
            int thin = s.X <= s.Y && s.X <= s.Z ? 0 : s.Y <= s.Z ? 1 : 2;
            int want = axis == "x" ? 0 : axis == "y" ? 1 : 2;
            var ax = thin == want ? Basis.Identity
                : (thin, want) is (0, 2) or (2, 0) ? Basis.FromEuler(new Vector3(0, Mathf.Pi / 2f, 0))
                : (thin, want) is (0, 1) or (1, 0) ? Basis.FromEuler(new Vector3(0, 0, Mathf.Pi / 2f))
                : Basis.FromEuler(new Vector3(Mathf.Pi / 2f, 0, 0));
            basis = hasYaw ? basis * ax : ax;
        }
        var t = target.Size;
        float ScaleFor(Basis b)
        {
            var r = new Transform3D(b, Vector3.Zero) * mb;
            return Mathf.Min(t.X / Mathf.Max(r.Size.X, 1e-4f), Mathf.Min(t.Y / Mathf.Max(r.Size.Y, 1e-4f), t.Z / Mathf.Max(r.Size.Z, 1e-4f)));
        }
        float sc = ScaleFor(basis);
        if (axis == null && !middle && !hasYaw)
        {   // uzun govde (cit, hendek): yer tutucunun uzun ekseniyle hizalanan donus secilir (nesne.json "yaw" yoksa)
            var turned = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(yawDeg + 90f), 0));
            float st = ScaleFor(turned);
            if (st > sc * 1.15f) { basis = turned; sc = st; }
        }
        sc *= CfgFloat(key, "scale", 1f);
        var fitted = new Transform3D(basis.Scaled(Vector3.One * sc), Vector3.Zero);
        var fb = fitted * mb;
        var c = target.GetCenter();
        var off = new Vector3(c.X - fb.GetCenter().X, middle ? c.Y - fb.GetCenter().Y : target.Position.Y - fb.Position.Y, c.Z - fb.GetCenter().Z);
        if (Cfg(key) is { } cs && cs.TryGetProperty("shift", out var sh) && sh.GetArrayLength() == 3)
            off += new Vector3(sh[0].GetSingle(), sh[1].GetSingle(), sh[2].GetSingle());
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
