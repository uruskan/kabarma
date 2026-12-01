using System.Linq;
using Godot;

namespace Kabarma.Game;

/// <summary>
/// canli akisi: Tripo modeli olan iskeletsiz canli parcalari (suru uyesi, kovan, Ata/Azman/Oyuk govdesi ve parcalari).
/// Model res://assets/models/&lt;kimlik&gt;/&lt;kimlik&gt;.glb'dedir; yoksa cagiran koddan kurulan yedegi kullanir (null doner).
/// Oyun geometrisi degismez: model, yerine gectigi govdenin kutusuna oturtulur (boy, taban, merkez).
/// </summary>
public static class CreatureModels
{
    public static string PathFor(string id) => $"res://assets/models/{id}/{id}.glb";
    public static bool Has(string id) => !string.IsNullOrEmpty(id) && ResourceLoader.Exists(PathFor(id));

    /// <summary>Modelin gorunur kutusu (kokun uzayinda).</summary>
    public static Aabb Bounds(Node3D root)
    {
        var meshes = root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
        if (meshes.Count == 0) return new Aabb(Vector3.Zero, Vector3.One);
        return meshes.Select(m => PoseLibrary.RelTo(m, root) * m.GetAabb()).Aggregate((a, b) => a.Merge(b));
    }

    /// <summary>Modeli yukler ve bir kaba sarar: boyu <paramref name="height"/>, tabani 0, XZ merkezi 0. Yoksa null.</summary>
    public static Node3D Fit(string id, float height, float yawDeg = 0f)
    {
        var m = Has(id) ? Assets.Load(PathFor(id)) : null;
        if (m == null) return null;
        var holder = new Node3D { Name = "Model_" + id };
        var yaw = new Node3D { Name = "Yaw", RotationDegrees = new Vector3(0, yawDeg, 0) };
        holder.AddChild(yaw);
        yaw.AddChild(m);
        var b = Bounds(m);
        float s = b.Size.Y > 0.001f ? height / b.Size.Y : 1f;
        m.Scale = Vector3.One * s;
        var c = b.GetCenter();
        m.Position = new Vector3(-c.X * s, -b.Position.Y * s, -c.Z * s);
        return holder;
    }

    /// <summary>Modeli <paramref name="target"/> kutusuna oturtur (en uzun kenar esitlenir, taban ve merkez hizalanir).</summary>
    public static Node3D FitBox(string id, Aabb target, float yawDeg = 0f)
    {
        var m = Has(id) ? Assets.Load(PathFor(id)) : null;
        if (m == null) return null;
        var holder = new Node3D { Name = "Model_" + id };
        var yaw = new Node3D { Name = "Yaw", RotationDegrees = new Vector3(0, yawDeg, 0) };
        holder.AddChild(yaw);
        yaw.AddChild(m);
        var b = Bounds(m);
        float big = Mathf.Max(b.Size.X, Mathf.Max(b.Size.Y, b.Size.Z));
        float want = Mathf.Max(target.Size.X, Mathf.Max(target.Size.Y, target.Size.Z));
        float s = big > 0.001f ? want / big : 1f;
        m.Scale = Vector3.One * s;
        var c = b.GetCenter();
        var tc = target.GetCenter();
        m.Position = new Vector3(tc.X - c.X * s, target.Position.Y - b.Position.Y * s, tc.Z - c.Z * s);
        return holder;
    }

    /// <summary>Modelin butun mesh'lerine ortak ust malzeme (durum rengi, isilti): alfa 0 ile baslar, cagiran rengi surer.</summary>
    public static StandardMaterial3D Overlay(Node3D model, Color c, bool additive = false)
    {
        var m = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(c, 0f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        if (additive) m.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
        foreach (var mi in model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverlay = m;
        return m;
    }

    /// <summary>Kendi kemikli Tripo govdesi (Ata, Azman): dosya varsa sentetik tur tanimiyla CreatureRig kurar, yoksa null.</summary>
    public static CreatureRig LoadRig(string id, Kabarma.Sim.RigDef rig, Kabarma.Sim.SwellDef swell, PoseLibrary poses, Node3D frame)
    {
        if (rig == null || string.IsNullOrEmpty(rig.Model) || CreatureBody.IsCode(rig.Model) || !ResourceLoader.Exists(rig.Model)) return null;
        return CreatureRig.Load(new Kabarma.Sim.CreatureDef { Id = id, Name = id, Rig = rig, Swell = swell ?? new() }, poses, frame);
    }

    /// <summary>Suru uyesi: modelin ilk (birlesik) mesh'i, hedef kutuya olceklenip tasinmis kopya. Yoksa null.</summary>
    public static ArrayMesh MemberMesh(string id, Aabb target, float yawDeg = 0f)
    {
        var m = Has(id) ? Assets.Load(PathFor(id)) : null;
        if (m == null) return null;
        var mi = m.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().FirstOrDefault();
        if (mi?.Mesh == null) { m.QueueFree(); return null; }
        var xf = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), Vector3.Zero) * PoseLibrary.RelTo(mi, m);
        var src = mi.Mesh;
        var b = xf * src.GetAabb();
        float big = Mathf.Max(b.Size.X, Mathf.Max(b.Size.Y, b.Size.Z));
        float want = Mathf.Max(target.Size.X, Mathf.Max(target.Size.Y, target.Size.Z));
        float s = big > 0.0001f ? want / big : 1f;
        var c = b.GetCenter(); var tc = target.GetCenter();
        var fit = new Transform3D(Basis.Identity.Scaled(Vector3.One * s), new Vector3(tc.X - c.X * s, target.Position.Y - b.Position.Y * s, tc.Z - c.Z * s)) * xf;
        var outMesh = new ArrayMesh();
        for (int i = 0; i < src.GetSurfaceCount(); i++)
        {
            var arr = src.SurfaceGetArrays(i);
            var v = (Vector3[])arr[(int)Mesh.ArrayType.Vertex];
            for (int k = 0; k < v.Length; k++) v[k] = fit * v[k];
            arr[(int)Mesh.ArrayType.Vertex] = v;
            if (arr[(int)Mesh.ArrayType.Normal].VariantType != Variant.Type.Nil)
            {
                var n = (Vector3[])arr[(int)Mesh.ArrayType.Normal];
                for (int k = 0; k < n.Length; k++) n[k] = (fit.Basis * n[k]).Normalized();
                arr[(int)Mesh.ArrayType.Normal] = n;
            }
            // Deri verisi suruye gerekmez (iskeletsiz ornekleme).
            arr[(int)Mesh.ArrayType.Bones] = default;
            arr[(int)Mesh.ArrayType.Weights] = default;
            arr[(int)Mesh.ArrayType.Tangent] = default;
            outMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
            outMesh.SurfaceSetMaterial(i, mi.GetActiveMaterial(i));
        }
        m.QueueFree();
        return outMesh;
    }
}
