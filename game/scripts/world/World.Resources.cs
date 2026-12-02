using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Dunya: toplanan kaynaklar (URETIM 6 M1 kapsami, "Kaynaklar" ve "Capa" satirlari). Yer tutucularin yerine gelenler:
///  - Kazma (Rock): tas (yalniz altin kaya; ussun cevresi + dunyaya serpili), gol kiyisindaki kil yataklari (Blender betigi), bakir damari.
///  - Bicme (Tuft): ot ve cali Lif, yabani bugday Bugday verir; geri gelmez.
/// Dugumler ve verimler data/biomes.json "nodes" ve "decor" satirlarinda. Arayuz MVP ile ayni: Rocks, Rock.Item,
/// Tuft, Tufts, NearestTuft, TakeTuft (Capa.Kazma.cs, Capa.Bicme.cs ve bot buna dayanir).
/// </summary>
public partial class World
{
    readonly List<Rock> _rocks = new();
    public IReadOnlyList<Rock> Rocks => _rocks;
    /// <summary>Tukenmis yenilenebilir maden dugumleri (kaya adi -> yeniden cikacagi oyun gunu; kayitla saklanir).</summary>
    public readonly Dictionary<string, int> RockRefill = new();

    public void RemoveRock(Rock r) { if (r != null && !r.Renewable) _rocks.Remove(r); }

    /// <summary>Yenilenebilir kaya tukenince yeniden cikacagi gunu isaretler (biomes.json world.mineralRespawnDays).</summary>
    public void MarkRockDepleted(Rock r, int day, int respawnDays)
    {
        if (r == null || !r.Renewable || r.Stones > 0) return;
        if (!RockRefill.ContainsKey(r.Name)) RockRefill[r.Name] = Mathf.Max(1, day) + Mathf.Max(1, respawnDays);
    }

    /// <summary>Her sabah: suresi dolan ve uzerinde yapi/istasyon bulunmayan maden dugumlerini geri cikarir.</summary>
    public int RespawnRocks(int day, System.Func<Vector3, bool> blocked = null)
    {
        int n = 0;
        foreach (var (name, due) in RockRefill.ToList())
        {
            if (day < due) continue;
            var r = _rocks.FirstOrDefault(x => IsInstanceValid(x) && x.Name == name);
            if (r == null) { RockRefill.Remove(name); continue; }
            if (blocked != null && blocked(r.GlobalPosition)) continue;
            r.Restore(r.MaxStones);
            RockRefill.Remove(name);
            n++;
        }
        return n;
    }

    /// <summary>Bicme ile toplanan tutam: ot ve cali Lif, yabani bugday Bugday verir; geri gelmez (URETIM 6 M1, Capa).</summary>
    public sealed class Tuft
    {
        public Vector3 Position;
        public string Item;
        public int Left;
        /// <summary>Kendi dugumu olan tutam (bos olabilir: cogu tutam bir MultiMesh ornegidir).</summary>
        public Node3D Visual;
        /// <summary>Tutamin turu (biomes.json decor kimligi) ve ilk verimi.</summary>
        public string Kind;
        public int Yield;
        /// <summary>Bicme vurusu basina alinan birim (biomes.json decor perHit).</summary>
        public int PerHit = 1;
        internal MultiMesh Mm;
        internal int Index;
        internal Transform3D Local;
    }

    readonly List<Tuft> _tufts = new();
    public IReadOnlyList<Tuft> Tufts => _tufts;

    void AddTufts(DecorDef def, Dictionary<int, (DecorChunkRef chunk, int index, Transform3D local)> chunks)
    {
        foreach (var (_, (chunk, index, local)) in chunks.OrderBy(kv => kv.Key))
        {
            _tufts.Add(new Tuft
            {
                Position = chunk.Origin + local.Origin, Item = def.Harvest, Left = def.Yield, Yield = def.Yield, PerHit = Mathf.Max(1, def.PerHit), Kind = def.Id,
                Mm = chunk.Mm, Index = index, Local = local,
            });
        }
    }

    /// <summary>Nisan noktasina en yakin dolu tutam (yoksa null).</summary>
    public Tuft NearestTuft(Vector3 aim, float within) =>
        _tufts.Where(t => t.Left > 0 && new Vector2(t.Position.X - aim.X, t.Position.Z - aim.Z).Length() < within)
            .OrderBy(t => t.Position.DistanceTo(aim)).FirstOrDefault();

    /// <summary>Tutamdan bir verim alir; tutam kuculur, bitince kaybolur (geri gelmez).</summary>
    public int TakeTuft(Tuft t, int n)
    {
        int got = Mathf.Min(n, t.Left);
        t.Left -= got;
        if (t.Mm != null)
        {
            float k = t.Left <= 0 ? 0f : 0.45f + 0.55f * t.Left / Mathf.Max(1, t.Yield);
            t.Mm.SetInstanceTransform(t.Index, new Transform3D(t.Local.Basis.Scaled(Vector3.One * k), t.Local.Origin));
        }
        if (t.Left <= 0 && t.Visual != null && IsInstanceValid(t.Visual)) t.Visual.QueueFree();
        return got;
    }

    /// <summary>Kazilacak dugumler: tas kayalari ussun cevresinde, kil yataklari gol kiyisinda, bakir damarlari ussun ~33 m bati-guneybatisinda (+X, -Z).</summary>
    void BuildResources()
    {
        // Kendi tohumu: dekor ve ot degisse de kayalarin birimleri ayni kalir.
        var rng = new RandomNumberGenerator { Seed = (ulong)(T.Seed + 23) };
        ulong seed = 1000;
        foreach (var node in Biome.Nodes)
        {
            var spots = node.Positions.Select(p => new Vector3(p[0], 0, p[1])).ToList();
            spots.AddRange(ShoreSpots(node));
            spots.AddRange(ScatterSpots(node, rng));
            foreach (var s in spots)
            {
                int units = node.Units.Count >= 2 ? rng.RandiRange(node.Units[0], node.Units[1]) : 1;
                float size = rng.RandfRange(node.Size[0], node.Size.Count > 1 ? node.Size[1] : node.Size[0]);
                var rock = new Rock(units, size, seed++, node.Item, node.Model, node.Tint) { Name = $"{node.Id}_{seed}", Renewable = true };
                AddChild(rock);
                rock.GlobalPosition = Ground(s) + Vector3.Down * node.Sink * size;
                _rocks.Add(rock);
            }
        }
        // Diger biyomlar (Sis Korusu: Demir, Recine, Guhercile, tas): kendi tohumu, biyomun derininde (dunya2).
        foreach (var (id, b) in OtherBiomes)
        {
            var brng = new RandomNumberGenerator { Seed = (ulong)(T.Seed + 23 + 1000 * (b.Seed + 1)) };
            foreach (var node in b.Nodes)
                foreach (var s in BiomeNodeSpots(node, id, brng))
                {
                    int units = node.Units.Count >= 2 ? brng.RandiRange(node.Units[0], node.Units[1]) : 1;
                    float size = brng.RandfRange(node.Size[0], node.Size.Count > 1 ? node.Size[1] : node.Size[0]);
                    var sw = NesneModels.Swap(node.Id, node.Model); // nesne akisi: dugumun kendi Tripo modeli (ton kalkar)
                    var rock = sw is { } nm ? new Rock(units, size * nm.ratio, seed++, node.Item, nm.path, "") { Name = $"{id}_{node.Id}_{seed}", Renewable = true }
                        : new Rock(units, size, seed++, node.Item, node.Model, node.Tint) { Name = $"{id}_{node.Id}_{seed}", Renewable = true };
                    AddChild(rock);
                    rock.GlobalPosition = Ground(s) + Vector3.Down * node.Sink * size;
                    _rocks.Add(rock);
                }
        }
    }

    /// <summary>Biyomun icinde (agirlik >= 0,7), golden, aciklik ve kesif noktalarindan, dik yamactan uzak dugum yerleri.</summary>
    IEnumerable<Vector3> BiomeNodeSpots(NodeDef node, string biome, RandomNumberGenerator rng)
    {
        var rc = BiomeRect(biome, 8f);
        int made = 0;
        for (int tries = 0; tries < node.ScatterCount * 120 && made < node.ScatterCount; tries++)
        {
            var p = new Vector3(rng.RandfRange(rc.Position.X, rc.End.X), 0, rng.RandfRange(rc.Position.Y, rc.End.Y));
            if (Map.Weight(biome, p.X, p.Z) < 0.7f || InClearing(p) || InPoiClear(p)) continue;
            float d = p.Length();
            if (node.ScatterDistance.Count >= 2 && (d < node.ScatterDistance[0] || d > node.ScatterDistance[1])) continue;
            if (ShoreDistance(p.X, p.Z) < node.LakeClear || SlopeAt(p.X, p.Z) > node.ScatterSlope) continue;
            made++;
            yield return p;
        }
    }

    /// <summary>Dunyaya serpilen ek dugumler: Ocak'a ScatterDistance araliginda, golden, aciklik ve dik yamactan uzak.</summary>
    IEnumerable<Vector3> ScatterSpots(NodeDef node, RandomNumberGenerator rng)
    {
        if (node.ScatterCount <= 0 || node.ScatterDistance.Count < 2) yield break;
        float half = (T.CoreSize > 0 ? T.CoreSize : Size) / 2f - 6f; // Cayir'in eski cekirdek siniri (yerlesim ayni kalir)
        int made = 0;
        for (int tries = 0; tries < node.ScatterCount * 40 && made < node.ScatterCount; tries++)
        {
            float a = rng.Randf() * Mathf.Tau, d = rng.RandfRange(node.ScatterDistance[0], node.ScatterDistance[1]);
            var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
            if (Mathf.Abs(p.X) > half || Mathf.Abs(p.Z) > half || InClearing(p)) continue; // Cayir: eski cekirdek siniri
            if (ShoreDistance(p.X, p.Z) < node.LakeClear || SlopeAt(p.X, p.Z) > node.ScatterSlope) continue;
            made++;
            yield return p;
        }
    }

    /// <summary>Kil yataklari: golun Ussa bakan kiyisina, kiyi cizgisinin hemen disina dizilir.</summary>
    IEnumerable<Vector3> ShoreSpots(NodeDef node)
    {
        if (node.ShoreCount <= 0 || !HasLake) yield break;
        float from = node.ShoreArc.Count > 0 ? node.ShoreArc[0] : 0f, to = node.ShoreArc.Count > 1 ? node.ShoreArc[1] : 360f;
        for (int i = 0; i < node.ShoreCount; i++)
        {
            float a = Mathf.DegToRad(Mathf.Lerp(from, to, node.ShoreCount == 1 ? 0.5f : i / (float)(node.ShoreCount - 1)));
            float r = ShoreRadius(a) + node.ShoreOffset;
            yield return new Vector3(Lake.Center[0] + Mathf.Cos(a) * r, 0, Lake.Center[1] + Mathf.Sin(a) * r);
        }
    }
}
