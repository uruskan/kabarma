using System.Collections.Generic;
using Godot;

namespace Kabarma.Game;

/// <summary>
/// nesne akisi: kaynak esyalarinin dunyadaki gorunusu (bant, boru, teleferik, toplama ucusu). Aile basina bir Tripo modeli
/// (esya_cevher, esya_kulce, ...), esyanin rengi dokunun ustune ton olarak biner. Model yoksa null: cagiran eski geometriyi kullanir.
/// </summary>
public static partial class NesneModelsItems
{
    static readonly Dictionary<string, (Mesh mesh, Material mat)?> _cache = new();

    /// <summary>Esya kimliginden aile (ad parcasina gore; bilinmeyen organik).</summary>
    public static string FamilyOf(string item)
    {
        string s = item ?? "";
        bool Has(params string[] keys) { foreach (var k in keys) if (s.Contains(k)) return true; return false; }
        if (Has("ingot", "kulce", "alasim", "celik", "sac", "tel", "civi")) return "esya_kulce";
        if (Has("ore", "cevher", "stone", "tas", "kukurt", "obsidyen", "titan", "kemik", "copper", "demir", "kil", "clay", "kum", "tuz", "balcik", "turba")) return "esya_cevher";
        if (Has("kristal", "crystal", "kuvars", "lens", "cam", "glass", "buz")) return "esya_kristal";
        if (Has("wood", "odun", "kereste", "plank", "kalas", "reed", "kamis")) return "esya_kereste";
        if (Has("fiber", "lif", "yun", "wool", "ip", "kumas", "cloth", "deri", "keten", "flax")) return "esya_lif";
        if (Has("milk", "sut", "oil", "yag", "katran", "su_", "water", "juice", "suyu", "sirke", "recine", "kaucuk", "yakit", "fuel", "bal")) return "esya_sise";
        if (Has("seed", "tohum", "flour", "un", "wheat", "bugday", "rice", "pirinc", "yem", "gubre", "kompost", "charcoal", "komur")) return "esya_cuval";
        return "esya_organik";
    }

    /// <summary>Esyanin mesh'i (en buyuk boyu size m, merkezli) ve tonlu malzemesi; aile modeli yoksa null.</summary>
    public static (Mesh mesh, Material mat)? Look(string item, Color tint, float size = 0.26f)
    {
        if (NesneModels.Disabled) return null;
        string key = item + "@" + size;
        if (_cache.TryGetValue(key, out var hit)) return hit;
        (Mesh, Material)? res = null;
        string fam = FamilyOf(item);
        string path = $"{NesneModels.Dir}/{fam}/{fam}.glb";
        if (ResourceLoader.Exists(path) && Assets.Load(path) is { } n)
        {
            var src = Assets.FirstMesh(n);
            n.Free();
            if (src != null)
            {
                var b = src.GetAabb();
                float k = size / Mathf.Max(0.001f, Mathf.Max(b.Size.X, Mathf.Max(b.Size.Y, b.Size.Z)));
                var mesh = NesneModels.Scaled(src, k);
                var c = b.GetCenter() * k;
                // merkezle: koseleri yeniden kaydir
                var dst = new ArrayMesh();
                for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                {
                    var arr = mesh.SurfaceGetArrays(i);
                    var v = (Vector3[])arr[(int)Mesh.ArrayType.Vertex];
                    for (int j = 0; j < v.Length; j++) v[j] -= c;
                    arr[(int)Mesh.ArrayType.Vertex] = v;
                    dst.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
                }
                Material mat = null;
                if (src.SurfaceGetMaterial(0) is BaseMaterial3D bm)
                {
                    var m2 = (BaseMaterial3D)bm.Duplicate();
                    m2.AlbedoColor = bm.AlbedoColor * tint.Lerp(Colors.White, 0.35f);
                    mat = m2;
                }
                res = (dst, mat);
            }
        }
        _cache[key] = res;
        return res;
    }
}
