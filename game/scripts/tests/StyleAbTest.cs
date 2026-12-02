using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// 4'lu gorsel stil + FPS kiyaslama testi (--test=style_ab).
/// Varsayilan oyun gorunumune HIC dokunmaz; yalniz bu test kosulurken ayni canli 3D sahnede 4 secenegi
/// (1. Mevcut PBR, 2. Yumusak Stilize Ramp + Sadece Depth Outline, 3. Hafif Painterly Kuwahara r=2 + Ince Depth Outline,
/// 4. Hafif Doku Yumusatma — post-process yok) tek tek olcer, 1600x900 PNG ve metrics.json yazar.
/// </summary>
public partial class StyleAbTest : Node
{
    Director _d;
    bool _window;
    string _dir;
    Camera3D _cam;
    MeshInstance3D _postQuad;

    sealed class SurfaceSnapshot
    {
        public MeshInstance3D Mesh;
        public Material MatOverride;
        public Material[] SurfaceOverrides;
    }

    sealed class ModeMetric
    {
        public int Index { get; set; }
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public string Image { get; set; } = "";
        public double Fps { get; set; }
        public double AvgMs { get; set; }
        public double P95Ms { get; set; }
        public double DeltaMs { get; set; }
        public int Samples { get; set; }
    }

    readonly List<SurfaceSnapshot> _snapshots = new();
    Shader _rampShader, _softTexShader, _outlineShader, _kuwaharaShader;

    public override void _Ready() { _window = DisplayServer.GetName() != "headless"; CallDeferred(nameof(Begin)); }

    async void Begin()
    {
        int code = 0;
        try { await Run(); }
        catch (Exception e) { code = 1; GD.PrintErr("STYLE_AB ERROR: " + e); }
        GetTree().Quit(code);
    }

    async Task ProcessFrames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    async Task Run()
    {
        while ((_d = GetParent().GetNodeOrNull<Director>("Director")) == null || _d.Player == null || _d.Hud == null)
            await ProcessFrames(2);
        while (!(_d.Pod?.IntroDone ?? true))
            await ProcessFrames(4);
        await ProcessFrames(12);

        _dir = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../progress/polish/style_ab";
        DirAccess.MakeDirRecursiveAbsolute(_dir);

        // Gercek GPU/FPS farkini gormek icin VSync yalnizca bu olcum suresince kapatilir.
        if (_window) DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);

        // Shader kaynaklarini yukle
        _rampShader = ResourceLoader.Load<Shader>("res://shaders/style_ab_ramp_mat.gdshader");
        _softTexShader = ResourceLoader.Load<Shader>("res://shaders/style_ab_soft_tex.gdshader");
        _outlineShader = ResourceLoader.Load<Shader>("res://shaders/style_ab_depth_outline.gdshader");
        _kuwaharaShader = ResourceLoader.Load<Shader>("res://shaders/style_ab_kuwahara.gdshader");

        // Sahne kurulumu: acik cayirda oyuncu + canlilar + makineler + kayalar + agaclar + gokyuzu
        var center = _d.World.Ground(Director.PodPos + new Vector3(-6f, 0, 12f));
        _d.Player.GlobalPosition = _d.World.Ground(center + new Vector3(-1.35f, 0, 1.35f)) + Vector3.Up * 0.05f;
        _d.Player.Velocity = Vector3.Zero;
        _d.Player.MoveOverride = Vector3.Zero;
        _d.Player.Yaw.Rotation = new Vector3(0, Mathf.DegToRad(32f), 0);
        _d.Player.Pitch.Rotation = Vector3.Zero;
        _d.SelectBelt(0); // Capa elde
        if (_d.Hud.SubtitleBox != null) _d.Hud.SubtitleBox.Visible = false;

        // Istasyonlar & makineler (yeni Tripo modelleri dahil)
        PlaceableDef Def(string id) => _d.Data.Tool.Placeables.FirstOrDefault(p => p.Id == id);
        var placed = new List<Node3D>();
        void PutStation(string id, Vector3 off, float yawDeg)
        {
            var def = Def(id);
            if (def == null) return;
            var pos = _d.World.Ground(center + off);
            if (def.Station != null) placed.Add(_d.PlaceStation(def, pos, Mathf.DegToRad(yawDeg)));
            else placed.Add(_d.PlaceFurniture(def, pos, Mathf.DegToRad(yawDeg)));
        }

        PutStation("tezgah", new Vector3(-2.6f, 0, -1.6f), 25f);
        PutStation("tas_firin", new Vector3(-0.2f, 0, -2.5f), -10f);
        PutStation("kimya_tezgahi", new Vector3(2.5f, 0, -1.5f), -35f);
        PutStation("sandik", new Vector3(3.1f, 0, 0.7f), -50f);
        PutStation("mesale", new Vector3(-3.3f, 0, 0.4f), 0f);
        if (Def("ruzgar_gulu") is { } windDef)
        {
            var wpos = _d.World.Ground(center + new Vector3(4.6f, 0, -4.4f));
            _d.PlacePower(windDef, wpos, Mathf.DegToRad(-25f));
        }

        // Canlilar: Pofuduk, Gidak, Zipzip (ayni pozda dursun ki 4 goruntu birebir ayni olsun)
        if (_d.Pofuduk != null)
        {
            _d.Pofuduk.GlobalPosition = _d.World.Ground(center + new Vector3(1.1f, 0, 1.55f));
            _d.Pofuduk.Rotation = new Vector3(0, Mathf.DegToRad(-38f), 0);
            _d.Pofuduk.ProcessMode = ProcessModeEnum.Disabled;
        }
        if (_d.Gidak != null)
        {
            _d.Gidak.Visible = true;
            _d.Gidak.GlobalPosition = _d.World.Ground(center + new Vector3(-0.15f, 0, 2.35f));
            _d.Gidak.Rotation = new Vector3(0, Mathf.DegToRad(22f), 0);
            _d.Gidak.ProcessMode = ProcessModeEnum.Disabled;
        }
        var zipDef = _d.Data.Creature("zipzip");
        if (zipDef != null)
        {
            var zip = new Zipzip(zipDef, _d, 1f, 1f, swollen: false) { Display = true };
            _d.AddChild(zip);
            zip.GlobalPosition = _d.World.Ground(center + new Vector3(2.25f, 0, 2.0f));
            zip.Rotation = new Vector3(0, Mathf.DegToRad(-24f), 0);
        }

        // Sabit kahraman kamera: yakin-orta 3/4 aci (oyuncu, canlilar, makineler, cayir, kayalar, agaclar, gokyuzu)
        _cam = new Camera3D { Name = "StyleAbCam", Fov = 46f, Far = 2000f };
        _d.AddChild(_cam);
        _cam.GlobalPosition = center + new Vector3(0.4f, 2.35f, 6.4f);
        _cam.LookAt(center + new Vector3(0.15f, 1.15f, -0.4f));
        _cam.MakeCurrent();

        // 3D dunya uzerinde (HUD/CanvasLayer'dan ONCE) calisan tam ekran post-process dortgeni
        _postQuad = new MeshInstance3D
        {
            Name = "StyleAbPost",
            Mesh = new QuadMesh { Size = new Vector2(2f, 2f), FlipFaces = true },
            ExtraCullMargin = 16384f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            IgnoreOcclusionCulling = true,
            Visible = false,
            Position = new Vector3(0, 0, -1f),
        };
        _cam.AddChild(_postQuad);

        await ProcessFrames(15);
        SnapshotSceneMeshes();

        var metrics = new List<ModeMetric>();

        // 1. Mevcut PBR (Taban)
        RestoreOriginals();
        _postQuad.Visible = false;
        metrics.Add(await MeasureAndShot(1, "pbr", "1. Mevcut PBR (Taban)", "01_pbr.png"));

        // 2. Yumusak Stilize Ramp + Sadece Depth Outline
        // RenderPriority = -128: saydam 3D nesneler (mesale alevi, Label3D, cam) post-process ustune temiz cizilir.
        ApplyMaterialShader(_rampShader);
        _postQuad.MaterialOverride = new ShaderMaterial { Shader = _outlineShader, RenderPriority = -128 };
        _postQuad.Visible = true;
        metrics.Add(await MeasureAndShot(2, "stylized_ramp", "2. Yumuşak Stilize Ramp + Depth Outline", "02_stylized_ramp.png"));

        // 3. Hafif Painterly Kuwahara (r=2) + Ince Depth Outline (yalniz 3D dunya, HUD'a dokunmaz)
        RestoreOriginals();
        _postQuad.MaterialOverride = new ShaderMaterial { Shader = _kuwaharaShader, RenderPriority = -128 };
        _postQuad.Visible = true;
        metrics.Add(await MeasureAndShot(3, "painterly_kuwahara", "3. Hafif Painterly Kuwahara (r=2) + Depth Outline", "03_painterly_kuwahara.png"));

        // 4. Hafif Doku Yumusatma (Post-Process Yok)
        _postQuad.Visible = false;
        ApplyMaterialShader(_softTexShader);
        metrics.Add(await MeasureAndShot(4, "soft_tex", "4. Hafif Doku Yumuşatma (Post-Process Yok)", "04_soft_tex.png"));

        // Her seyi temiz geri yukle
        RestoreOriginals();
        _postQuad.Visible = false;

        double baseMs = metrics[0].AvgMs;
        foreach (var m in metrics) m.DeltaMs = Math.Round(m.AvgMs - baseMs, 2);

        string json = JsonSerializer.Serialize(new
        {
            gpu = RenderingServer.GetVideoAdapterName(),
            resolution = _window ? $"{GetViewport().GetVisibleRect().Size.X:0}x{GetViewport().GetVisibleRect().Size.Y:0}" : "headless",
            modes = metrics,
        }, new JsonSerializerOptions { WriteIndented = true });
        System.IO.File.WriteAllText($"{_dir}/metrics.json", json);

        foreach (var m in metrics)
            GD.Print(string.Format(CultureInfo.InvariantCulture,
                "STYLE_AB mode={0} fps={1:0.0} avg_ms={2:0.00} p95_ms={3:0.00} delta_ms={4:+0.00;-0.00;0.00} img={5}",
                m.Id, m.Fps, m.AvgMs, m.P95Ms, m.DeltaMs, m.Image));

        GD.Print($"RESULT ok style_ab modes={metrics.Count} window={_window}");
    }

    async Task<ModeMetric> MeasureAndShot(int index, string id, string label, string file)
    {
        const int warmup = 35;
        const int sampleCount = 120;
        await ProcessFrames(warmup);

        var times = new double[sampleCount];
        long prev = Stopwatch.GetTimestamp();
        double toMs = 1000.0 / Stopwatch.Frequency;
        for (int i = 0; i < sampleCount; i++)
        {
            // Zamanli radyo altyazisi 4 kare arasinda asimetri yapmasin
            if (_d.Hud?.SubtitleBox != null && _d.Hud.SubtitleBox.Visible)
                _d.Hud.SubtitleBox.Visible = false;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            long now = Stopwatch.GetTimestamp();
            times[i] = (now - prev) * toMs;
            prev = now;
        }

        if (_d.Hud?.SubtitleBox != null) _d.Hud.SubtitleBox.Visible = false;
        if (_window)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng($"{_dir}/{file}");
        }

        Array.Sort(times);
        double avgMs = times.Average();
        double p95Ms = times[(int)Math.Min(sampleCount - 1, Math.Floor(sampleCount * 0.95))];
        double fps = avgMs > 0.001 ? 1000.0 / avgMs : 0.0;

        return new ModeMetric
        {
            Index = index,
            Id = id,
            Label = label,
            Image = file,
            Fps = Math.Round(fps, 1),
            AvgMs = Math.Round(avgMs, 2),
            P95Ms = Math.Round(p95Ms, 2),
            Samples = sampleCount,
        };
    }

    void SnapshotSceneMeshes()
    {
        _snapshots.Clear();
        foreach (var mi in _d.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            if (mi == _postQuad || mi.Mesh == null) continue;
            int sc = mi.Mesh.GetSurfaceCount();
            if (sc <= 0) continue;
            var surfs = new Material[sc];
            for (int s = 0; s < sc; s++) surfs[s] = mi.GetSurfaceOverrideMaterial(s);
            _snapshots.Add(new SurfaceSnapshot
            {
                Mesh = mi,
                MatOverride = mi.MaterialOverride,
                SurfaceOverrides = surfs,
            });
        }
    }

    void RestoreOriginals()
    {
        foreach (var sn in _snapshots)
        {
            if (!IsInstanceValid(sn.Mesh)) continue;
            sn.Mesh.MaterialOverride = sn.MatOverride;
            for (int s = 0; s < sn.SurfaceOverrides.Length; s++)
                sn.Mesh.SetSurfaceOverrideMaterial(s, sn.SurfaceOverrides[s]);
        }
    }

    void ApplyMaterialShader(Shader targetShader)
    {
        RestoreOriginals();
        var cache = new Dictionary<ulong, Material>();
        foreach (var sn in _snapshots)
        {
            var mi = sn.Mesh;
            if (!IsInstanceValid(mi) || mi.Mesh == null) continue;
            if (sn.MatOverride != null)
            {
                var conv = ConvertMaterial(sn.MatOverride, targetShader, cache);
                if (conv != null) mi.MaterialOverride = conv;
                continue;
            }
            for (int s = 0; s < sn.SurfaceOverrides.Length; s++)
            {
                var active = sn.SurfaceOverrides[s] ?? mi.Mesh.SurfaceGetMaterial(s);
                if (active == null) continue;
                var conv = ConvertMaterial(active, targetShader, cache);
                if (conv != null) mi.SetSurfaceOverrideMaterial(s, conv);
            }
        }
    }

    static Material ConvertMaterial(Material src, Shader targetShader, Dictionary<ulong, Material> cache)
    {
        ulong key = src.GetInstanceId();
        if (cache.TryGetValue(key, out var hit)) return hit;

        ShaderMaterial dst = null;
        if (src is StandardMaterial3D sm)
        {
            if (sm.Transparency != BaseMaterial3D.TransparencyEnum.Disabled || sm.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded)
                return null;
            dst = new ShaderMaterial { Shader = targetShader };
            dst.SetShaderParameter("albedo_color", sm.AlbedoColor);
            if (sm.AlbedoTexture != null) { dst.SetShaderParameter("albedo_tex", sm.AlbedoTexture); dst.SetShaderParameter("has_albedo_tex", true); }
            if (sm.NormalEnabled && sm.NormalTexture != null) { dst.SetShaderParameter("normal_tex", sm.NormalTexture); dst.SetShaderParameter("has_normal_tex", true); }
            dst.SetShaderParameter("roughness_value", sm.Roughness);
            dst.SetShaderParameter("metallic_value", sm.Metallic);
            dst.SetShaderParameter("use_vertex_color", sm.VertexColorUseAsAlbedo);
            dst.SetShaderParameter("vertex_linear", sm.VertexColorIsSrgb == false);
        }
        else if (src is OrmMaterial3D orm)
        {
            if (orm.Transparency != BaseMaterial3D.TransparencyEnum.Disabled || orm.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded)
                return null;
            dst = new ShaderMaterial { Shader = targetShader };
            dst.SetShaderParameter("albedo_color", orm.AlbedoColor);
            if (orm.AlbedoTexture != null) { dst.SetShaderParameter("albedo_tex", orm.AlbedoTexture); dst.SetShaderParameter("has_albedo_tex", true); }
            if (orm.NormalEnabled && orm.NormalTexture != null) { dst.SetShaderParameter("normal_tex", orm.NormalTexture); dst.SetShaderParameter("has_normal_tex", true); }
            dst.SetShaderParameter("roughness_value", 0.78f);
            dst.SetShaderParameter("metallic_value", 0.0f);
            dst.SetShaderParameter("use_vertex_color", orm.VertexColorUseAsAlbedo);
            dst.SetShaderParameter("vertex_linear", orm.VertexColorIsSrgb == false);
        }
        else if (src is ShaderMaterial sh && sh.Shader != null)
        {
            string path = sh.Shader.ResourcePath ?? "";
            if (path.EndsWith("swell_tex.gdshader", StringComparison.OrdinalIgnoreCase))
            {
                dst = new ShaderMaterial { Shader = targetShader };
                dst.SetShaderParameter("albedo_color", sh.GetShaderParameter("albedo_color"));
                var hasA = sh.GetShaderParameter("has_albedo_tex").AsBool();
                if (hasA) { dst.SetShaderParameter("albedo_tex", sh.GetShaderParameter("albedo_tex")); dst.SetShaderParameter("has_albedo_tex", true); }
                var hasN = sh.GetShaderParameter("has_normal_tex").AsBool();
                if (hasN) { dst.SetShaderParameter("normal_tex", sh.GetShaderParameter("normal_tex")); dst.SetShaderParameter("has_normal_tex", true); }
                dst.SetShaderParameter("roughness_value", sh.GetShaderParameter("roughness_value"));
            }
            else if (path.EndsWith("toon_vc.gdshader", StringComparison.OrdinalIgnoreCase))
            {
                dst = new ShaderMaterial { Shader = targetShader };
                dst.SetShaderParameter("albedo_color", sh.GetShaderParameter("tint"));
                dst.SetShaderParameter("use_vertex_color", true);
                dst.SetShaderParameter("vertex_linear", sh.GetShaderParameter("vertex_linear"));
                dst.SetShaderParameter("roughness_value", 0.85f);
            }
        }

        if (dst != null) cache[key] = dst;
        return dst;
    }
}
