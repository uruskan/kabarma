using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Dokulu bir modeli kabarabilir yapar: her yuzeyin StandardMaterial3D'si, ayni dokuyu kullanan
/// paylasilan swell_tex shader'ina cevrilir. Sonra tek cagriyla sisme, isima, parlama ve renk verilir.
/// Optimizasyon (PROGRESS.md): ayni kaynak malzemeyi tasiyan tum ornekler (ornegin KS 10'da 200 dusman)
/// tek ShaderMaterial paylasir; canli parametreler GeometryInstance3D instance uniform'u olarak yalniz
/// deger degistiginde yazilir.
/// Butun turler (Gidak, Zipzip, Pofuduk) ve kabarik ekin ayni shader'i kullanir (SANAT-SES §4).
/// </summary>
public sealed class Swellable
{
    static Shader _shader;
    static readonly Dictionary<(ulong srcId, int veinKey), ShaderMaterial> _shared = new();
    readonly List<ShaderMaterial> _mats = new();
    readonly List<GeometryInstance3D> _geos = new();
    public Node3D Root { get; }

    // Instance uniform onbellegi: yalniz deger degistiginde SetInstanceShaderParameter cagrilir.
    Vector4 _params;
    Vector4 _pushedParams = new(-1f, -1f, -1f, -1f);
    Vector2 _motion = new(0f, 0.03f);
    Vector2 _pushedMotion = new(-1f, -1f);
    Color _tint = Colors.White;
    Color _pushedTint = Colors.White;

    static ShaderMaterial SharedMaterial(Material src, float veinScale)
    {
        _shader ??= GD.Load<Shader>("res://shaders/swell_tex.gdshader");
        int vk = Mathf.RoundToInt(veinScale * 100f);
        var key = (src.GetInstanceId(), vk);
        if (_shared.TryGetValue(key, out var cached) && GodotObject.IsInstanceValid(cached))
            return cached;
        if (_shared.Count > 2048)
        {
            var dead = _shared.Where(kv => !GodotObject.IsInstanceValid(kv.Value)).Select(kv => kv.Key).ToList();
            foreach (var k in dead) _shared.Remove(k);
        }
        var sm = new ShaderMaterial { Shader = _shader };
        if (src is BaseMaterial3D b)
        {
            sm.SetShaderParameter("albedo_color", b.AlbedoColor);
            if (b.AlbedoTexture != null) { sm.SetShaderParameter("albedo_tex", b.AlbedoTexture); sm.SetShaderParameter("has_albedo_tex", true); }
            if (b.NormalEnabled && b.NormalTexture != null) { sm.SetShaderParameter("normal_tex", b.NormalTexture); sm.SetShaderParameter("has_normal_tex", true); }
            sm.SetShaderParameter("roughness_value", Mathf.Clamp(b.Roughness, 0.4f, 1f));
        }
        sm.SetShaderParameter("vein_scale", veinScale);
        _shared[key] = sm;
        return sm;
    }

    public Swellable(Node3D root, float veinScale = 3f)
    {
        Root = root;
        var seen = new HashSet<ShaderMaterial>();
        foreach (var mi in root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Append(root as MeshInstance3D).Where(m => m != null))
        {
            if (mi.Mesh == null) continue;
            bool bound = false;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var src = mi.GetActiveMaterial(i);
                if (src == null) continue;
                var sm = SharedMaterial(src, veinScale);
                if (seen.Add(sm)) _mats.Add(sm);
                mi.SetSurfaceOverrideMaterial(i, sm);
                bound = true;
            }
            if (bound) _geos.Add(mi);
        }
    }

    /// <summary>Tur ayarlariyla (creatures.json "swell"): sekans Swell/Tick ile yurur.</summary>
    public Swellable(Node3D root, SwellDef def) : this(root, def.VeinScale)
    {
        _def = def;
        Set(swell: 0f, glow: 0f, push: def.Push, wobble: def.Wobble);
    }

    /// <summary>
    /// Ornekli mesh (suru uyeleri, MultiMesh): yuzey malzemeleri mesh'in kendisinde paylasilan sisme shader'ina cevrilir;
    /// host (MultiMeshInstance3D) instance uniform'larini alir ve butun ornekler birlikte sisip isir.
    /// </summary>
    public Swellable(ArrayMesh mesh, GeometryInstance3D host, SwellDef def)
    {
        var seen = new HashSet<ShaderMaterial>();
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            var src = mesh.SurfaceGetMaterial(i);
            ShaderMaterial sm;
            if (src != null) sm = SharedMaterial(src, def.VeinScale);
            else
            {
                _shader ??= GD.Load<Shader>("res://shaders/swell_tex.gdshader");
                sm = new ShaderMaterial { Shader = _shader };
                sm.SetShaderParameter("vein_scale", def.VeinScale);
            }
            mesh.SurfaceSetMaterial(i, sm);
            if (seen.Add(sm)) _mats.Add(sm);
        }
        if (host != null) _geos.Add(host);
        _def = def;
        Set(swell: 0f, glow: 0f, push: def.Push, wobble: def.Wobble);
    }

    public Swellable(ArrayMesh mesh, SwellDef def) : this(mesh, null, def) { }

    public bool Valid => _mats.Count > 0;
    public int MaterialCount => _mats.Count;
    public static bool UsesShader(Material m) => m is ShaderMaterial sm && sm.Shader != null && sm.Shader.ResourcePath == "res://shaders/swell_tex.gdshader";

    void PushParams()
    {
        if (Mathf.Abs(_params.X - _pushedParams.X) < 1e-4f
            && Mathf.Abs(_params.Y - _pushedParams.Y) < 1e-4f
            && Mathf.Abs(_params.Z - _pushedParams.Z) < 1e-4f
            && Mathf.Abs(_params.W - _pushedParams.W) < 1e-4f)
            return;
        _pushedParams = _params;
        for (int i = 0; i < _geos.Count; i++)
        {
            var g = _geos[i];
            if (GodotObject.IsInstanceValid(g)) g.SetInstanceShaderParameter("swell_params", _params);
        }
    }

    void PushMotion()
    {
        if (Mathf.Abs(_motion.X - _pushedMotion.X) < 1e-4f
            && Mathf.Abs(_motion.Y - _pushedMotion.Y) < 1e-4f)
            return;
        _pushedMotion = _motion;
        for (int i = 0; i < _geos.Count; i++)
        {
            var g = _geos[i];
            if (GodotObject.IsInstanceValid(g)) g.SetInstanceShaderParameter("swell_motion", _motion);
        }
    }

    public void Set(float swell = -1, float glow = -1, float flash = -1, float push = -1, float wobble = -1)
    {
        if (swell >= 0) _params.X = swell;
        if (glow >= 0) _params.Y = glow;
        if (flash >= 0) _params.Z = flash;
        PushParams();
        if (push >= 0) _motion.X = push;
        if (wobble >= 0) _motion.Y = wobble;
        PushMotion();
    }

    public void Tint(Color c)
    {
        _tint = c;
        if (Mathf.Abs(_tint.R - _pushedTint.R) < 1e-3f
            && Mathf.Abs(_tint.G - _pushedTint.G) < 1e-3f
            && Mathf.Abs(_tint.B - _pushedTint.B) < 1e-3f
            && Mathf.Abs(_tint.A - _pushedTint.A) < 1e-3f)
            return;
        _pushedTint = _tint;
        for (int i = 0; i < _geos.Count; i++)
        {
            var g = _geos[i];
            if (GodotObject.IsInstanceValid(g)) g.SetInstanceShaderParameter("swell_tint", _tint);
        }
    }

    // ---------- Sisme sekansi (SANAT-SES §4: normal yonunde sisme, yay titremesi, damar isimasi) ----------

    readonly SwellDef _def;
    float _from, _target, _k = 1f, _amount, _jiggle;

    /// <summary>Sisme orani: 0 normal, 1 tam kabarmis (elastik gecis 1'i biraz asabilir).</summary>
    public float Amount => _amount;
    public bool SwollenTarget => _target > 0.5f;

    /// <summary>Kabar ya da son: elastik gecis baslar (Tick ilerletir).</summary>
    public void Swell(bool on)
    {
        float t = on ? 1f : 0f;
        if (Mathf.IsEqualApprox(t, _target) && _k > 0f) return;
        _from = _amount; _target = t; _k = 0f;
    }

    /// <summary>Gecissiz: dogan kabarmis dusman zaten kabarmistir.</summary>
    public void Snap(bool on) { _from = _target = _amount = on ? 1f : 0f; _k = 1f; Apply(); }

    /// <summary>Yuzey esnemesi (model birimi); en buyugu kalir, kendiliginden soner.</summary>
    public void Impulse(float amount) => _jiggle = Mathf.Max(_jiggle, amount);
    public void StepJiggle() => Impulse(_def?.StepJiggle ?? 0f);
    public void HitJiggle() => Impulse(_def?.HitJiggle ?? 0f);

    /// <summary>Sekansi ilerletir, shader'i yalniz degisim varken gunceller; govde olcegi icin orani dondurur.</summary>
    public float Tick(float dt)
    {
        if (_k >= 1f && _jiggle <= 1e-4f)
        {
            if (_jiggle != 0f) { _jiggle = 0f; Apply(); }
            return _amount;
        }
        if (_k < 1f)
        {
            float secs = Mathf.Max(0.05f, _def?.Seconds ?? 1f);
            _k = Mathf.Min(1f, _k + dt / secs);
            // Kabarirken hedefe asar ve geri yaylanir (ekinle ayni egri); sonerken yumusak iner.
            float e = _target > _from ? (_k >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * _k) * Mathf.Cos(_k * 10.5f)) : 1f - (1f - _k) * (1f - _k);
            _amount = Mathf.Lerp(_from, _target, e);
        }
        if (_jiggle > 1e-4f) _jiggle *= Mathf.Exp(-dt * 7f);
        else _jiggle = 0f;
        Apply();
        return _amount;
    }

    void Apply()
    {
        float s = Mathf.Clamp(_amount, 0f, 1f);
        float glow = _def?.Glow ?? 1f;
        _params.X = s;
        _params.Y = s * glow;
        _params.W = _jiggle * (0.35f + 0.65f * s);
        PushParams();
    }
}
