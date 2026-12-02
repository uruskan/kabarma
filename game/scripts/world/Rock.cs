using Godot;

namespace Kabarma.Game;

/// <summary>
/// Kazilabilir dugum: Kazma isiniyla kemirilir, her birim cantaya emilir (PLAN 1.4, 0:30).
/// Tas kayasi (altin kaya modeli), bakir damari (bakir modeli) ya da kil yatagi (kil_yatagi modeli, Blender betiginden; URETIM 6 M1).
/// </summary>
public partial class Rock : Node3D
{
    public int Stones { get; private set; }
    /// <summary>Kazinca cantaya giren esya: "stone", "clay", "copper_ore" (URETIM 6 M1 kapsami, Kazma).</summary>
    public string Item { get; }
    /// <summary>Model dosyasindan mi kuruldu (yoksa koddan yedek kaya).</summary>
    public bool FromModel { get; }
    /// <summary>Dunya maden/kil/tas dugumu mu (bitince silinmez, gizlenir ve mineralRespawnDays sonra geri cikar).</summary>
    public bool Renewable { get; set; }
    public int MaxStones => _max;
    readonly int _max;
    readonly float _size;
    float _wear;
    Node3D _mesh;
    CollisionShape3D _col;
    ShaderMaterial _mat;
    float _flash;

    /// <param name="model">Model yolu (biomes.json "nodes"); bos ya da yoksa koddan kurulur.</param>
    public Rock(int stones, float size, ulong seed, string item = "stone", string model = null, string tint = "")
    {
        Stones = _max = stones;
        _size = size;
        Item = item;
        var r = new RandomNumberGenerator { Seed = seed };
        if (model == null && item == "stone") model = "res://assets/models/kaya/kaya.glb";
        var loaded = string.IsNullOrEmpty(model) ? null : Assets.Load(model);
        if (loaded != null)
        {
            FromModel = true;
            if (!string.IsNullOrEmpty(tint)) World.TintNode(loaded, new Color(tint)); // yer tutucu: ayni kaya baska cevher tonu (biomes.json nodes.tint)
            _mesh = new Node3D();
            loaded.Scale = Vector3.One * size;
            loaded.Rotation = new Vector3(0, r.Randf() * Mathf.Tau, 0);
            _mesh.AddChild(loaded);
            AddChild(_mesh);
        }
        else
        {
            _mat = MeshKit.NewLiveMaterial();
            _mesh = CodeRock(item, size, r).Instance(_mat);  // model yoksa yedek: koddan kaya
            AddChild(_mesh);
        }
        var body = new StaticBody3D();
        float radius = item == "clay" ? 0.7f * size : 0.85f * size;
        _col = new CollisionShape3D { Shape = new SphereShape3D { Radius = radius }, Position = new Vector3(0, item == "clay" ? 0.15f * size : 0.6f * size, 0) };
        body.AddChild(_col);
        AddChild(body);
        AddToGroup("rocks");
    }

    static MeshKit CodeRock(string item, float size, RandomNumberGenerator r)
    {
        var kit = new MeshKit();
        var (body0, body1, vein) = item switch
        {
            "copper_ore" => (Palette.Rock, Palette.RockDark, Palette.Accent),
            _ => (Palette.Rock, Palette.RockDark, Palette.Warning.Lerp(Palette.Rock, 0.4f)),
        };
        kit.Pillow(new Vector3(1.8f, 1.3f, 1.5f) * size, MeshKit.At(new Vector3(0, 0.55f * size, 0), new Vector3(0, r.Randf() * 3f, 0.1f)), body0, 0.5f, 10, 6);
        kit.Pillow(new Vector3(1.0f, 0.9f, 1.0f) * size, MeshKit.At(new Vector3(0.7f * size, 0.35f * size, 0.4f * size), new Vector3(0.2f, r.Randf() * 3f, 0)), body1, 0.5f, 8, 5);
        kit.Pillow(new Vector3(0.45f, 0.35f, 0.4f) * size, MeshKit.At(new Vector3(-0.3f * size, 1.15f * size, 0.1f)), vein, 0.5f, 8, 4);
        return kit;
    }

    public Vector3 Center => GlobalPosition + new Vector3(0, (Item == "clay" ? 0.25f : 0.6f) * _size, 0);
    public float Radius => (Item == "clay" ? 1.1f : 1.0f) * _size;

    /// <returns>Bu karede kopan birim sayisi.</returns>
    public int Mine(float amount)
    {
        if (Stones <= 0) return 0;
        _wear += amount;
        _flash = 0.6f;
        int got = 0;
        while (_wear >= 1f && Stones > 0) { _wear -= 1f; Stones--; got++; }
        float k = 0.45f + 0.55f * Stones / (float)_max;
        _mesh.Scale = Vector3.One * k;
        return got;
    }

    /// <summary>Kayit/yeniden cikma/ag esitlemesi: birimi, gorunurlugu ve carpismayi tek yerde gunceller.</summary>
    public void Restore(int stones, float wear = 0f)
    {
        Stones = Mathf.Clamp(stones, 0, _max);
        _wear = wear;
        _flash = 0f;
        bool alive = Stones > 0;
        if (_mesh != null)
        {
            _mesh.Visible = alive;
            _mesh.Position = Vector3.Zero;
            if (alive) _mesh.Scale = Vector3.One * (0.45f + 0.55f * Stones / (float)Mathf.Max(1, _max));
        }
        if (_col != null) _col.SetDeferred(CollisionShape3D.PropertyName.Disabled, !alive);
    }

    public override void _Process(double delta)
    {
        if (_flash > 0) { _flash = Mathf.Max(0, _flash - (float)delta * 3f); _mat?.SetShaderParameter("flash", _flash * 0.4f); }
        if (Stones <= 0 && _flash <= 0)
        {
            if (Renewable)
            {
                if (_mesh != null && _mesh.Visible) { _mesh.Visible = false; _mesh.Position = Vector3.Zero; }
                if (_col != null && !_col.Disabled) _col.Disabled = true;
            }
            else QueueFree();
        }
        // titreme
        if (_flash > 0 && _mesh != null && _mesh.Visible) _mesh.Position = new Vector3(Mathf.Sin(Time.GetTicksMsec() * 0.09f), 0, Mathf.Cos(Time.GetTicksMsec() * 0.11f)) * 0.04f * _flash;
    }
}
