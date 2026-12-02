using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Dunya: bitki ortusu ve sus kayalari (URETIM 6 M1: 8 bitki, 4 kaya). Her tur data/biomes.json'daki "decor" satiri:
/// model, adet, olcek, yerlestirme kurali. Ornekler 50 m'lik parcalarda MultiMesh olarak cizilir (TEKNIK §10).
/// Bicme verimi olan turler (ot, cali: Lif; yabani bugday: Bugday) ayni zamanda tutamdir (World.Resources.cs).
/// Kendi tohumlu RNG'si var: dekor sirasini degistirmek kayalari ve tutamlari etkilemez.
/// </summary>
public partial class World
{
    public readonly List<Vector3> TreePositions = new();
    const float DecorChunk = 50f;

    /// <summary>Yerlestirilen ornek (sinama ve goruntu araci okur).</summary>
    public readonly Dictionary<string, int> DecorCounts = new();

    /// <summary>Agacin verdigi odun (Koru agaci "hard_wood"); listede yoksa "wood" (Capa.Bicme okur).</summary>
    readonly Dictionary<Vector3, string> _treeWood = new();
    public string TreeWood(Vector3 tree) => _treeWood.TryGetValue(tree, out var w) ? w : "wood";

    void BuildDecor()
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)(T.Seed + 11) };
        float density = Preset.PlantDensity;
        // M1 kutusu (biomes.json area): ici M1 ile ayni tohum akisi; disi FillOutside ile ayri tohumdan (dunya2).
        var box = Biome.Area.Count == 4 ? Biome.Area : null;
        float boxArea = box != null ? (box[2] - box[0]) * (box[3] - box[1]) : 1f;
        float outArea = box != null && Biome.FillOutside ? BiomeAreaOutside(Biomes.World.Biome, box) : 0f;
        var fillRng = new RandomNumberGenerator { Seed = (ulong)(T.Seed + 11 + 1000 * (Biome.Seed + 1)) };
        foreach (var def in Biome.Decor)
        {
            var mesh = DecorMesh(def, out float modelHeight);
            if (mesh == null) { GD.PrintErr($"WORLD decor model yok: {def.Model}"); continue; }
            var placed = new List<Transform3D>();
            foreach (var patch in Biome.Patches.Where(p => p.Decor == def.Id))
                for (int i = 0; i < patch.Count; i++)
                {
                    for (int tries = 0; tries < 20; tries++)
                    {
                        float a = rng.Randf() * Mathf.Tau, d = Mathf.Sqrt(rng.Randf()) * patch.Radius;
                        var p = new Vector3(patch.Center[0] + Mathf.Cos(a) * d, 0, patch.Center[1] + Mathf.Sin(a) * d);
                        if (ShoreDistance(p.X, p.Z) < def.LakeClear) continue;
                        placed.Add(DecorTransform(def, p, rng));
                        break;
                    }
                }
            int want = Mathf.RoundToInt(def.Count * density);
            var core = SampleRect(Biomes.World.Biome, 4f);
            float x0 = box?[0] ?? core.Position.X, z0 = box?[1] ?? core.Position.Y, x1 = box?[2] ?? core.End.X, z1 = box?[3] ?? core.End.Y;
            for (int tries = 0; tries < want * 12 && placed.Count < want + PatchCount(def.Id); tries++)
            {
                var p = new Vector3(rng.RandfRange(x0, x1), 0, rng.RandfRange(z0, z1));
                float dist = new Vector2(p.X, p.Z).Length();
                if (dist < def.MinDistance || dist > def.MaxDistance || InClearing(p)) continue;
                float shore = ShoreDistance(p.X, p.Z);
                if (shore < def.LakeClear) continue;
                if (SlopeAt(p.X, p.Z) > (def.Tree ? 22f : 30f)) continue;
                placed.Add(DecorTransform(def, p, rng));
            }
            int inBox = placed.Count;
            if (outArea > 0)
                ScatterInBiome(def, Biomes.World.Biome, Mathf.RoundToInt(def.Count * density * outArea / boxArea), placed, fillRng, box);
            GD.Print($"WORLD decor {def.Id} box={inBox} outside={placed.Count - inBox}");
            // M4: M2 cekirdeginin disindaki Cayir (1800 m dunya): ayri tohum, adet = Count * OuterScale.
            if (def.OuterScale > 0 && Size > T.CoreSize && T.CoreSize > 0)
            {
                var orng = new RandomNumberGenerator { Seed = (ulong)(T.Seed + 11 + 5000 * (Biome.Seed + 1)) };
                ScatterInBiome(def, Biomes.World.Biome, Mathf.RoundToInt(def.Count * density * def.OuterScale), placed, orng, null, WorldRect(4f), skipCore: true);
            }
            FinishDecor(def, def.Id, mesh, placed);
        }
        // Diger biyomlar: kendi tohumu, adetler o biyomun alani icin (dunya2; M4: dunya karesinin tamami, Koru icin once eski cekirdek).
        foreach (var (id, b) in OtherBiomes)
        {
            var brng = new RandomNumberGenerator { Seed = (ulong)(T.Seed + 11 + 1000 * (b.Seed + 1)) };
            var orng = new RandomNumberGenerator { Seed = (ulong)(T.Seed + 11 + 5000 * (b.Seed + 1)) };
            foreach (var def in b.Decor)
            {
                var mesh = DecorMesh(def, out _);
                if (mesh == null) { GD.PrintErr($"WORLD decor model yok: {def.Model}"); continue; }
                var placed = new List<Transform3D>();
                ScatterInBiome(def, id, Mathf.RoundToInt(def.Count * density), placed, brng, null);
                // Ev biyomu (Koru): cekirdegin disindaki bolum (krater eteklerine dek) ayri tohumdan, Count * OuterScale.
                if (IsHome(id) && def.OuterScale > 0 && T.CoreSize > 0)
                    ScatterInBiome(def, id, Mathf.RoundToInt(def.Count * density * def.OuterScale), placed, orng, null, WorldRect(4f), skipCore: true);
                string key = DecorCounts.ContainsKey(def.Id) ? $"{id}_{def.Id}" : def.Id;
                FinishDecor(def, key, mesh, placed);
            }
        }
    }

    Rect2 WorldRect(float margin) { float h = Size / 2f - margin; return new Rect2(Center.X - h, Center.Y - h, 2 * h, 2 * h); }

    /// <summary>Biyomun kutu disinda kalan alani (m², 8 m'lik orneklemle; agirlik >= 0,5); orneklem alani = biyomun orneklem karesi.</summary>
    float BiomeAreaOutside(string biome, List<float> box)
    {
        float area = 0;
        var r = SampleRect(biome, 4f);
        for (float x = r.Position.X; x < r.End.X; x += 8f)
        for (float z = r.Position.Y; z < r.End.Y; z += 8f)
        {
            if (x >= box[0] && x <= box[2] && z >= box[1] && z <= box[3]) continue;
            if (Map.Weight(biome, x, z) >= 0.5f) area += 64f;
        }
        return area;
    }

    /// <summary>
    /// Biyomun icine serpme: agirligi rastgele esikten buyuk yer (gecis bandinda seyrelir), kutunun disi (box verilirse),
    /// aciklik, gol, egim kurallari Cayir'inkiyle ayni.
    /// </summary>
    void ScatterInBiome(DecorDef def, string biome, int want, List<Transform3D> placed, RandomNumberGenerator rng, List<float> box, Rect2? rect = null, bool skipCore = false)
    {
        var r = rect ?? BiomeRect(biome, 4f);
        int start = placed.Count;
        for (int tries = 0; tries < want * 40 && placed.Count - start < want; tries++)
        {
            var p = new Vector3(rng.RandfRange(r.Position.X, r.End.X), 0, rng.RandfRange(r.Position.Y, r.End.Y));
            if (skipCore && InCore(p.X, p.Z)) continue;
            if (box != null && p.X >= box[0] && p.X <= box[2] && p.Z >= box[1] && p.Z <= box[3]) continue;
            if (Map.Weight(biome, p.X, p.Z) < rng.Randf() * 0.9f + 0.1f) continue;
            float dist = new Vector2(p.X, p.Z).Length();
            if (dist < def.MinDistance || dist > def.MaxDistance || InClearing(p) || InPoiClear(p)) continue;
            if (ShoreDistance(p.X, p.Z) < def.LakeClear) continue;
            if (SlopeAt(p.X, p.Z) > (def.Tree ? 26f : 32f)) continue;
            placed.Add(DecorTransform(def, p, rng));
        }
    }

    /// <summary>Parcali cizim, agac listesi, carpisma, tutamlar.</summary>
    void FinishDecor(DecorDef def, string key, Mesh mesh, List<Transform3D> placed)
    {
        DecorCounts[key] = placed.Count;
        var chunks = AddChunkedInstances(key, mesh, placed, def.Shadow, def.ViewDistance);
        AddDecorLods(def, chunks, Mathf.Max(0.05f, mesh.GetAabb().End.Y)); // bitki-pbr: uzak LOD parcalari (World.DecorLod.cs)
        if (def.Tree)
        {
            TreePositions.AddRange(placed.Select(x => x.Origin));
            if (!string.IsNullOrEmpty(def.Wood) && def.Wood != "wood") foreach (var xf in placed) _treeWood[xf.Origin] = def.Wood;
        }
        if (def.CollideRadius > 0 && placed.Count > 0)
        {
            // Optimizasyon (PROGRESS.md): agac basina ayri StaticBody3D yerine 50 m'lik parca basina tek StaticBody3D + paylasilan silindir sekilleri.
            var shapes = new Dictionary<(int rq, int hq), CylinderShape3D>();
            var colGroups = new Dictionary<(int, int), List<Transform3D>>();
            foreach (var xf in placed)
            {
                var ck = (Mathf.FloorToInt(xf.Origin.X / DecorChunk), Mathf.FloorToInt(xf.Origin.Z / DecorChunk));
                if (!colGroups.TryGetValue(ck, out var cl)) colGroups[ck] = cl = new List<Transform3D>();
                cl.Add(xf);
            }
            foreach (var ((cx, cz), cl) in colGroups)
            {
                var chunkOrigin = new Vector3((cx + 0.5f) * DecorChunk, 0, (cz + 0.5f) * DecorChunk);
                var body = new StaticBody3D { Name = $"{key}_Col_{cx}_{cz}", Position = chunkOrigin };
                AddChild(body);
                foreach (var xf in cl)
                {
                    float r = def.CollideRadius * xf.Basis.Scale.X;
                    float h = def.CollideHeight * xf.Basis.Scale.Y;
                    var sk = (Mathf.Max(1, Mathf.RoundToInt(r * 20f)), Mathf.Max(1, Mathf.RoundToInt(h * 20f)));
                    if (!shapes.TryGetValue(sk, out var sh))
                        shapes[sk] = sh = new CylinderShape3D { Radius = sk.Item1 * 0.05f, Height = sk.Item2 * 0.05f };
                    uint owner = body.CreateShapeOwner(body);
                    body.ShapeOwnerAddShape(owner, sh);
                    body.ShapeOwnerSetTransform(owner, new Transform3D(Basis.Identity, xf.Origin - chunkOrigin + new Vector3(0, h * 0.5f, 0)));
                }
            }
        }
        if (!string.IsNullOrEmpty(def.Harvest)) AddTufts(def, chunks);
    }

    int PatchCount(string id) => Biome.Patches.Where(p => p.Decor == id).Sum(p => p.Count);

    /// <summary>Bu noktadaki agac turlerinin MultiMesh parcalari (Capa.Bicme agac esnemesi, capa akisi; entegrasyon).</summary>
    public IEnumerable<MultiMeshInstance3D> TreeChunksAt(Vector3 p) => Biome.Decor.Concat(OtherBiomes.SelectMany(b => b.def.Decor)).Where(d => d.Tree)
        .Select(d => GetNodeOrNull<MultiMeshInstance3D>($"{d.Id}_{Mathf.FloorToInt(p.X / DecorChunk)}_{Mathf.FloorToInt(p.Z / DecorChunk)}"))
        .Where(m => m != null);

    public bool InClearing(Vector3 p) =>
        Biomes.World.Clearings.Any(c => c.Count >= 3 && new Vector2(p.X - c[0], p.Z - c[1]).Length() < c[2]);

    Transform3D DecorTransform(DecorDef def, Vector3 p, RandomNumberGenerator rng)
    {
        float s = rng.RandfRange(def.Scale[0], def.Scale.Count > 1 ? def.Scale[1] : def.Scale[0]);
        var basis = Basis.FromEuler(new Vector3(0, rng.Randf() * Mathf.Tau, 0)).Scaled(Vector3.One * s);
        return new Transform3D(basis, Ground(p) + Vector3.Down * def.Sink * s);
    }

    /// <summary>Modelin mesh'i; ruzgarli turlerde her yuzeyin malzemesi dokuyu koruyan ruzgar malzemesine doner.</summary>
    Mesh DecorMesh(DecorDef def, out float height)
    {
        height = 1f;
        var swap = NesneModels.Swap(def.Id, def.Model); // nesne akisi: biyomun kendi Tripo modeli (ton kalkar)
        var node = Assets.Load(swap?.path ?? def.Model);
        var src = Assets.FirstMesh(node);
        node?.Free();
        if (src == null) return null;
        if (swap is { } sw && Mathf.Abs(sw.ratio - 1f) > 0.01f) src = NesneModels.Scaled(src, sw.ratio);
        height = Mathf.Max(0.05f, src.GetAabb().End.Y);
        bool tinted = swap == null && !string.IsNullOrEmpty(def.Tint);
        if ((def.Wind <= 0 && !tinted) || src is not ArrayMesh am) return src;
        var mesh = (ArrayMesh)am.Duplicate();
        if (tinted) TintMesh(mesh, new Color(def.Tint));
        if (def.Wind <= 0) return mesh;
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            mesh.SurfaceSetMaterial(i, WindMaterial(mesh.SurfaceGetMaterial(i), def, height));
        return mesh;
    }

    /// <summary>Yer tutucu: ayni model baska biyomda baska ton (malzemelerin albedosu tonla carpilir).</summary>
    public static void TintMesh(ArrayMesh mesh, Color tint)
    {
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            if (mesh.SurfaceGetMaterial(i) is BaseMaterial3D b)
            {
                var d = (BaseMaterial3D)b.Duplicate();
                d.AlbedoColor *= tint;
                mesh.SurfaceSetMaterial(i, d);
            }
    }

    /// <summary>Dugum modeli icin: sahnedeki MeshInstance3D yuzeylerini tonla boyar.</summary>
    public static void TintNode(Node root, Color tint)
    {
        if (root is MeshInstance3D mi && mi.Mesh != null)
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var m = mi.GetActiveMaterial(i);
                if (m is BaseMaterial3D b) { var d = (BaseMaterial3D)b.Duplicate(); d.AlbedoColor *= tint; mi.SetSurfaceOverrideMaterial(i, d); }
            }
        foreach (var c in root.GetChildren()) TintNode(c, tint);
    }

    Shader _plantShader;

    ShaderMaterial WindMaterial(Material from, DecorDef def, float height)
    {
        _plantShader ??= GD.Load<Shader>("res://shaders/plant_wind.gdshader");
        var m = new ShaderMaterial { Shader = _plantShader };
        if (from is BaseMaterial3D b)
        {
            m.SetShaderParameter("albedo_color", b.AlbedoColor);
            if (b.AlbedoTexture != null) { m.SetShaderParameter("albedo_tex", b.AlbedoTexture); m.SetShaderParameter("has_albedo_tex", true); }
            if (b.NormalEnabled && b.NormalTexture != null) { m.SetShaderParameter("normal_tex", b.NormalTexture); m.SetShaderParameter("has_normal_tex", true); }
            m.SetShaderParameter("roughness_value", Mathf.Max(0.6f, b.Roughness));
            PlantPbr(m, b, def); // bitki-pbr: alfa makasi, puruzluluk dokusu, yaprak arka isigi (World.DecorLod.cs)
        }
        m.SetShaderParameter("wind_strength", def.Wind);
        m.SetShaderParameter("model_height", height);
        m.SetShaderParameter("bend_start", def.Tree ? 0.45f : 0f);
        return m;
    }

    /// <summary>Bir parca (chunk) icindeki ornekler: MultiMesh, ornegin yerel donusumu.</summary>
    public sealed class DecorChunkRef
    {
        public MultiMesh Mm;
        public Vector3 Origin;
        public readonly List<int> Global = new();
    }

    /// <summary>Ornekleri 50 m'lik parcalara boler; her parca bir MultiMeshInstance3D (gorus mesafesiyle elenir).</summary>
    /// <remarks>Basliksiz calismada MultiMesh ornek donusumleri okunamaz (sahte cizici); yerel donusum burada tutulur.</remarks>
    Dictionary<int, (DecorChunkRef chunk, int index, Transform3D local)> AddChunkedInstances(string name, Mesh mesh, List<Transform3D> xfs, bool shadow, float viewDistance)
    {
        var map = new Dictionary<int, (DecorChunkRef, int, Transform3D)>();
        var groups = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < xfs.Count; i++)
        {
            var key = (Mathf.FloorToInt(xfs[i].Origin.X / DecorChunk), Mathf.FloorToInt(xfs[i].Origin.Z / DecorChunk));
            if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<int>();
            l.Add(i);
        }
        foreach (var ((cx, cz), list) in groups)
        {
            var origin = new Vector3((cx + 0.5f) * DecorChunk, 0, (cz + 0.5f) * DecorChunk);
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = list.Count };
            var chunk = new DecorChunkRef { Mm = mm, Origin = origin };
            for (int k = 0; k < list.Count; k++)
            {
                var xf = xfs[list[k]];
                var local = new Transform3D(xf.Basis, xf.Origin - origin);
                mm.SetInstanceTransform(k, local);
                chunk.Global.Add(list[k]);
                map[list[k]] = (chunk, k, local);
            }
            var mmi = new MultiMeshInstance3D
            {
                Name = $"{name}_{cx}_{cz}",
                Multimesh = mm,
                Position = origin,
                CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            };
            if (viewDistance > 0) { mmi.VisibilityRangeEnd = viewDistance + DecorChunk * 0.7f; mmi.VisibilityRangeEndMargin = 5f; }
            AddChild(mmi);
        }
        return map;
    }
}
