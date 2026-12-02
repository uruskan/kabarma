using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Dunya: zemin katmanlari (gorsel-dunya). Arazi malzemesi bes dosenebilir PBR katmani karistirir (terrain.gdshader):
/// cimen (taban), toprak (patika, aciklik), kum (gol kiyisi), tarla (surulmus), kaya (egim). Dokular
/// pipeline/gen_terrain_textures.py ile koddan uretilir (assets/textures/terrain/).
/// Denetim dokusu (dunya XZ, ControlRes^2, RGBA8): R toprak/patika, G kiyi kumu, B surulmus tarla, A ot sikligi
/// (CPU'da bir kez: patika, kum, tarla, aciklik, dik egim, su, ciplak leke; yapi ve tarla dusurur). Ot shader'i
/// kose basina az doku okusun diye butun "ot olur mu" burada.
/// Yukseklik dokusu (Rf, 301^2) ot alaninin (GrassField) koklerini araziye oturtur.
/// </summary>
public partial class World
{
    /// <summary>Denetim dokusu cozunurlugu: 300 m dunyada 512, 640 m dunyada 1024 (~0,6 m/doku hucresi).</summary>
    public int ControlRes { get; private set; } = 512;
    public ImageTexture ControlTex { get; private set; }
    public ImageTexture HeightTex { get; private set; }
    public NoiseTexture2D MacroNoise { get; private set; }
    byte[] _ctl;
    Image _ctlImg;

    static readonly string[] LayerNames = { "cimen", "toprak", "kaya", "kum", "tarla" };
    static Texture2DArray _albedoArr, _nrmArr;

    /// <summary>Katman dokularini bir kez yukler (sinamalarda birden cok World kurulur).</summary>
    static void LoadLayers()
    {
        if (_albedoArr != null) return;
        _albedoArr = LoadArray("albedo");
        _nrmArr = LoadArray("nrm");
    }

    static Texture2DArray LoadArray(string kind)
    {
        var imgs = new Godot.Collections.Array<Image>();
        int size = 0;
        foreach (var n in LayerNames)
        {
            var tex = GD.Load<Texture2D>($"res://assets/textures/terrain/{n}_{kind}.png");
            var img = tex.GetImage();
            if (img.IsCompressed()) img.Decompress();
            if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
            size = Mathf.Max(size, img.GetWidth());
            imgs.Add(img);
        }
        // Katmanlar farkli boyda olabilir (uzak/az gorunen katmanlar 1K); dizi tek boy ister.
        foreach (var img in imgs)
        {
            if (img.GetWidth() != size) { img.ClearMipmaps(); img.Resize(size, size, Image.Interpolation.Cubic); }
            if (!img.HasMipmaps()) img.GenerateMipmaps();
        }
        var arr = new Texture2DArray();
        arr.CreateFromImages(imgs);
        return arr;
    }

    /// <summary>Dunya noktasindan denetim dokusu hucresi.</summary>
    (int x, int z) CtlCell(float wx, float wz) =>
        (Mathf.Clamp((int)((wx - Origin.X) / Size * ControlRes), 0, ControlRes - 1),
         Mathf.Clamp((int)((wz - Origin.Y) / Size * ControlRes), 0, ControlRes - 1));

    Vector2 CtlWorld(int x, int z) => new((x + 0.5f) / ControlRes * Size + Origin.X, (z + 0.5f) / ControlRes * Size + Origin.Y);

    void BuildGroundLayers()
    {
        LoadLayers();
        ControlRes = Size > 1200 ? 2048 : Size > 400 ? 1024 : 512;
        MacroNoise = new NoiseTexture2D
        {
            Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true,
            Noise = new FastNoiseLite { Seed = T.Seed + 77, Frequency = 0.008f, FractalOctaves = 5, NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex },
        };

        // Yukseklik: 301 x 301 Rf, ot koklerini araziye oturtur.
        int n = Cells + 1;
        var hf = new float[n * n];
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
            hf[z * n + x] = _h[x, z];
        var hb = new byte[hf.Length * 4];
        Buffer.BlockCopy(hf, 0, hb, 0, hb.Length);
        HeightTex = ImageTexture.CreateFromImage(Image.CreateFromData(n, n, false, Image.Format.Rf, hb));

        // Denetim dokusu (paralel: ana is parcaciginda gurultu kopyalari, her dilim ayri satirlari yazar).
        int res = ControlRes;
        _ctl = new byte[res * res * 4];
        var paths = Biomes.World.Paths;
        float pw = Biomes.World.PathWidth;
        float pathReach = PathsReach(paths) + pw * 2f + 1f;
        float pathReachSq = pathReach * pathReach;
        var segs = new List<(float ax, float az, float abx, float abz, float invLenSq)>();
        foreach (var line in paths)
            for (int k = 0; k + 1 < line.Count; k++)
            {
                float ax = line[k][0], az = line[k][1], abx = line[k + 1][0] - ax, abz = line[k + 1][1] - az;
                segs.Add((ax, az, abx, abz, 1f / Mathf.Max(abx * abx + abz * abz, 1e-4f)));
            }
        var segArr = segs.ToArray();
        var clearArr = Biomes.World.Clearings.Where(c => c.Count >= 3)
            .Select(c => (cx: c[0], cz: c[1], r: c[2], r15Sq: (c[2] * 1.5f) * (c[2] * 1.5f))).ToArray();
        var othersArr = OtherBiomes.Select(b => (oi: Array.IndexOf(Map.Order.ToArray(), b.id), gd: b.def.Terrain.GrassDensity)).ToArray();
        float ox = Origin.X, oz = Origin.Y, size = Size;
        int cells = Cells;
        float baseClear = Biome.Grass.BaseClear;
        float baseClearMaxSq = baseClear > 0 ? (baseClear * 1.15f) * (baseClear * 1.15f) : 0f;
        bool hasLake = HasLake;
        float lakeX = hasLake ? Lake.Center[0] : 0f, lakeZ = hasLake ? Lake.Center[1] : 0f;
        float lakeRad = hasLake ? Lake.Radius : 0f, lakeShoreNoise = hasLake ? Lake.ShoreNoise : 0f;
        float lakeSandMaxSq = hasLake ? (lakeRad + lakeShoreNoise + 5f) * (lakeRad + lakeShoreNoise + 5f) : 0f;
        float waterLevel = WaterLevel;
        int orderCount = Map.Order.Count;

        int threads = Math.Clamp(System.Environment.ProcessorCount, 1, 16);
        var wEdge = new FastNoiseLite[threads];
        var wWear = new FastNoiseLite[threads];
        var wBare = new FastNoiseLite[threads];
        var wShore = new FastNoiseLite[threads];
        for (int th = 0; th < threads; th++)
        {
            wEdge[th] = new FastNoiseLite { Seed = T.Seed + 43, Frequency = 0.18f, FractalOctaves = 2 };
            wWear[th] = new FastNoiseLite { Seed = T.Seed + 44, Frequency = 0.05f, FractalOctaves = 3 };
            wBare[th] = new FastNoiseLite { Seed = T.Seed + 45, Frequency = 0.045f, FractalOctaves = 3 };
            wShore[th] = new FastNoiseLite { Seed = T.Seed + 2, Frequency = 0.08f, NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin };
            wEdge[th].GetNoise2D(0f, 0f); wWear[th].GetNoise2D(0f, 0f); wBare[th].GetNoise2D(0f, 0f); wShore[th].GetNoise2D(0f, 0f);
        }
        float SampleH(float wx, float wz)
        {
            float fx = Mathf.Clamp(wx - ox, 0f, cells - 0.001f);
            float fz = Mathf.Clamp(wz - oz, 0f, cells - 0.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            float a0 = _h[ix, iz] + (_h[ix + 1, iz] - _h[ix, iz]) * tx;
            float b0 = _h[ix, iz + 1] + (_h[ix + 1, iz + 1] - _h[ix, iz + 1]) * tx;
            return a0 + (b0 - a0) * tz;
        }
        try
        {
            System.Threading.Tasks.Parallel.For(0, threads, th =>
            {
                int z0 = th * res / threads;
                int z1 = (th + 1) * res / threads;
                var edge = wEdge[th];
                var wear = wWear[th];
                var bare = wBare[th];
                var shore = wShore[th];
                var wsBuf = new float[orderCount];
                float invResSize = size / res;
                for (int z = z0; z < z1; z++)
                {
                    float wz = (z + 0.5f) * invResSize + oz;
                    int rowBase = z * res;
                    for (int x = 0; x < res; x++)
                    {
                        float wx = (x + 0.5f) * invResSize + ox;
                        float r = 0f, g = 0f, a = 0f;
                        float wLenSq = wx * wx + wz * wz;
                        // Patikalar: kenari gurultuyle titreyen toprak seridi, ortasi daha cignenmis.
                        if (wLenSq <= pathReachSq && segArr.Length > 0)
                        {
                            float bestSq = 1e18f;
                            for (int k = 0; k < segArr.Length; k++)
                            {
                                var s = segArr[k];
                                float t = Mathf.Clamp(((wx - s.ax) * s.abx + (wz - s.az) * s.abz) * s.invLenSq, 0f, 1f);
                                float ex = s.ax + s.abx * t - wx, ez = s.az + s.abz * t - wz;
                                float dSq = ex * ex + ez * ez;
                                if (dSq < bestSq) bestSq = dSq;
                            }
                            if (bestSq < (pw * 2f) * (pw * 2f))
                            {
                                float dp = Mathf.Sqrt(bestSq);
                                float half = pw * 0.5f * (0.75f + 0.5f * (edge.GetNoise2D(wx, wz) * 0.5f + 0.5f));
                                r = Mathf.Max(r, (1f - Mathf.SmoothStep(half * 0.6f, half + 0.6f, dp)) * (0.75f + 0.25f * wear.GetNoise2D(wx, wz)));
                            }
                        }
                        // Aciklik: ussun ve kapsulun cevresi; ortasi cignenmis toprak, kenara dogru seyrek ot.
                        for (int k = 0; k < clearArr.Length; k++)
                        {
                            var c = clearArr[k];
                            float dx = wx - c.cx, dz = wz - c.cz;
                            float dSq = dx * dx + dz * dz;
                            if (dSq > c.r15Sq) continue;
                            float d = Mathf.Sqrt(dSq);
                            float n0 = edge.GetNoise2D(wx * 0.6f, wz * 0.6f) * 0.5f + 0.5f;
                            a = Mathf.Max(a, 1f - Mathf.SmoothStep(c.r * 0.75f, c.r * (1.05f + 0.35f * n0), d));
                            r = Mathf.Max(r, (1f - Mathf.SmoothStep(c.r * 0.2f, c.r * (0.8f + 0.4f * n0), d)) * (0.45f + 0.35f * (wear.GetNoise2D(wx, wz) * 0.5f + 0.5f)));
                        }
                        if (baseClear > 0 && wLenSq < baseClearMaxSq)
                            a = Mathf.Max(a, 1f - Mathf.SmoothStep(baseClear * 0.8f, baseClear * 1.15f, Mathf.Sqrt(wLenSq)));
                        // Gol kiyisi: suyun icinde ve kiyidan ~2-3 m'ye kadar kum (uzakta atlanir).
                        if (hasLake)
                        {
                            float ldx = wx - lakeX, ldz = wz - lakeZ;
                            float ldSq = ldx * ldx + ldz * ldz;
                            if (ldSq <= lakeSandMaxSq)
                            {
                                float ang = Mathf.Atan2(ldz, ldx);
                                float sRad = lakeRad + lakeShoreNoise * shore.GetNoise2D(Mathf.Cos(ang) * 12f, Mathf.Sin(ang) * 12f);
                                float sd = Mathf.Sqrt(ldSq) - sRad;
                                float reach = 2.2f + 1.4f * (edge.GetNoise2D(wx * 0.7f, wz * 0.7f) * 0.5f + 0.5f);
                                g = 1f - Mathf.SmoothStep(0.2f, reach, sd);
                            }
                        }
                        // Ot sikligi (GrassField shader'i yalniz bunu okur): patika, kum, aciklik, dik egim, su, ciplak lekeler.
                        float sdx = SampleH(wx + 0.5f, wz) - SampleH(wx - 0.5f, wz);
                        float sdz = SampleH(wx, wz + 0.5f) - SampleH(wx, wz - 0.5f);
                        float slope = Mathf.RadToDeg(Mathf.Atan(Mathf.Sqrt(sdx * sdx + sdz * sdz)));
                        float dens = (1f - Mathf.Clamp(r, 0f, 1f)) * (1f - Mathf.Clamp(g, 0f, 1f)) * (1f - Mathf.Clamp(a, 0f, 1f));
                        dens *= 1f - Mathf.SmoothStep(24f, 34f, slope + bare.GetNoise2D(wx * 3f, wz * 3f) * 4f);
                        if (hasLake) dens *= Mathf.SmoothStep(waterLevel + 0.05f, waterLevel + 0.3f, SampleH(wx, wz));
                        dens *= Mathf.SmoothStep(-0.55f, -0.2f, bare.GetNoise2D(wx, wz));
                        // Biyom: orman tabaninda ot seyrek (biomes.json terrain.grassDensity, dunya2).
                        Map.Weights(wx, wz, wsBuf);
                        for (int k = 0; k < othersArr.Length; k++) { float ow = wsBuf[othersArr[k].oi]; if (ow > 0f) dens *= Mathf.Lerp(1f, othersArr[k].gd, ow); }
                        int i = (rowBase + x) * 4;
                        _ctl[i] = (byte)(Mathf.Clamp(r, 0f, 1f) * 255);
                        _ctl[i + 1] = (byte)(Mathf.Clamp(g, 0f, 1f) * 255);
                        _ctl[i + 2] = 0;
                        _ctl[i + 3] = (byte)(Mathf.Clamp(dens, 0f, 1f) * 255);
                    }
                }
            });
        }
        finally
        {
            for (int th = 0; th < threads; th++) { wEdge[th].Dispose(); wWear[th].Dispose(); wBare[th].Dispose(); wShore[th].Dispose(); }
        }
        _ctlImg = Image.CreateFromData(res, res, false, Image.Format.Rgba8, _ctl);
        ControlTex = ImageTexture.CreateFromImage(_ctlImg);
    }

    static float PathsReach(List<List<List<float>>> paths)
    {
        float r = 0;
        foreach (var line in paths) foreach (var p in line) r = Mathf.Max(r, new Vector2(p[0], p[1]).Length());
        return r;
    }

    /// <summary>Surulmus tarla: zeminde tarla katmani, ot kalkar (FarmView her surulen kare icin cagirir).</summary>
    public void MarkSoil(Vector3 center, float half) => PaintCtl(center, half, 2, square: true);

    /// <summary>Yapi ya da yerlestirilen esya: altindaki ot kalkar.</summary>
    public void ClearGrass(Vector3 center, float radius) => PaintCtl(center, radius, -1, square: false);

    /// <summary>channel 0..2: katmani artirir ve otu kaldirir; -1: yalniz otu kaldirir (A = ot sikligi).</summary>
    void PaintCtl(Vector3 c, float half, int channel, bool square)
    {
        if (_ctl == null) return;
        float texel = Size / ControlRes;
        var (x0, z0) = CtlCell(c.X - half - texel, c.Z - half - texel);
        var (x1, z1) = CtlCell(c.X + half + texel, c.Z + half + texel);
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            var w = CtlWorld(x, z);
            float d = square ? Mathf.Max(Mathf.Abs(w.X - c.X), Mathf.Abs(w.Y - c.Z)) : new Vector2(w.X - c.X, w.Y - c.Z).Length();
            float v = 1f - Mathf.SmoothStep(half - texel * 0.5f, half + texel * 0.5f, d);
            int i = (z * ControlRes + x) * 4;
            if (channel >= 0) _ctl[i + channel] = (byte)Mathf.Max(_ctl[i + channel], (int)(v * 255));
            _ctl[i + 3] = (byte)Mathf.Min(_ctl[i + 3], (int)((1f - v) * 255));
        }
        _ctlImg.SetData(ControlRes, ControlRes, false, Image.Format.Rgba8, _ctl);
        ControlTex.Update(_ctlImg);
    }

    /// <summary>Palet rengini dokunun ortalama rengine boler: carpan olarak zeminin tonunu biyoma uydurur (parlaklik korunur).</summary>
    static Vector3 TintFor(Color palette, Color textureMean, float amount)
    {
        var p = palette.SrgbToLinear(); var m = textureMean.SrgbToLinear();
        var v = new Vector3(p.R / Mathf.Max(m.R, 1e-3f), p.G / Mathf.Max(m.G, 1e-3f), p.B / Mathf.Max(m.B, 1e-3f));
        float lum = v.X * 0.2126f + v.Y * 0.7152f + v.Z * 0.0722f;
        v /= Mathf.Max(lum, 1e-3f);
        return Vector3.One.Lerp(v, amount);
    }

    /// <summary>Cimen dokusunun ortalama sRGB rengi (gen_terrain_textures.py ciktisi "TEX cimen mean_srgb").</summary>
    static readonly Color CimenMean = new(0.42f, 0.40f, 0.20f);

    ShaderMaterial TerrainMaterial()
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain.gdshader") };
        m.SetShaderParameter("layers_albedo", _albedoArr);
        m.SetShaderParameter("layers_nrm", _nrmArr);
        m.SetShaderParameter("control", ControlTex);
        m.SetShaderParameter("macro_noise", MacroNoise);
        m.SetShaderParameter("world_size", Size);
        m.SetShaderParameter("world_center", Center);
        m.SetShaderParameter("water_level", WaterLevel);
        m.SetShaderParameter("detail", Preset.TerrainDetail);
        m.SetShaderParameter("tint_lush", TintFor(Pal("plant", Palette.Plant), CimenMean, 0.45f));
        m.SetShaderParameter("tint_dry", TintFor(Pal("ground", Palette.Ground).Lerp(new Color(0.78f, 0.72f, 0.5f), 0.35f), CimenMean, 0.4f));
        m.SetShaderParameter("maya_a", Palette.MayaTeal);
        m.SetShaderParameter("maya_b", Palette.MayaViolet);
        SetBiomeUniforms(m, grass: false); // World.Biomes.cs: Koru zemini (dunya2)
        return m;
    }
}
