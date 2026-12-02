using System;
using System.Globalization;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Dunyaya yere atilmis esya dugumu (envanterden surukle-birak / AT dugmesi / X-Del).
/// Zemin ustunde kategoriye uygun gercek 3B esya modeli (esya_kereste, esya_cevher, esya_kulce, esya_cuval,
/// esya_sise, esya_kristal, esya_lif, esya_organik; bilinmeyenlerde paket yedegi) + yukarida ikon ve etiket;
/// E ile hemen, 2 sn sonra uzerinden yuruyerek de toplanir.
/// </summary>
public partial class DroppedItemNode : Node3D
{
    public ulong DropId { get; private set; }
    public string ItemId { get; private set; } = "";
    public int Count { get; private set; }
    public int Stars { get; private set; } = Inventory.BaseStars;
    /// <summary>Yere dustukten bu yana gecen sure (sn); yuruyerek toplama beklemesi icin.</summary>
    public float Age { get; private set; }
    /// <summary>Gercek 3B esya_*.glb modeli yuklendiyse true (bilinmeyenlerde tahta paket yedegine duser).</summary>
    public bool Uses3DModel { get; private set; }
    /// <summary>Yuklenen 3B esya ailesi (ornegin esya_kereste) veya yedekte bos.</summary>
    public string ModelFamily { get; private set; } = "";

    Node3D _floatPivot;
    Label3D _label;
    float _phase;
    float _floatBaseY = 0.62f;

    /// <summary>
    /// Yere atilan esya kimligi icin uygun esya_* ailesini secer; bilinmeyen / yapi / arac kimliklerinde
    /// null donerek tahta paket yedegine dusulmesini saglar.
    /// </summary>
    public static string ResolveModelFamily(string item)
    {
        if (string.IsNullOrEmpty(item)) return null;
        string s = item.ToLowerInvariant();
        var parts = s.Split('_');
        bool Word(params string[] keys) { foreach (var p in parts) foreach (var k in keys) if (p == k) return true; return false; }
        bool Has(params string[] keys) { foreach (var k in keys) if (s.Contains(k, StringComparison.Ordinal)) return true; return false; }

        // Makine / istasyon / yapi kimlikleri yere atildiginda kurulum paketi olarak gorunur.
        if (Has("_firin", "_ocagi", "_carki", "_tezgahi", "_istasyonu", "_makinesi", "_sensoru",
                "_kutusu", "_kolu", "_kulesi", "_odasi", "_hangari", "_reaktoru", "_diregi",
                "_lambasi", "_paneli", "_tanki", "_kapisi", "_temel", "_duvar", "_cati"))
            return null;

        // Bilinen kaynak/malzeme aileleri (NesneModelsItems.FamilyOf ile birebir uyumlu)
        string fam = NesneModelsItems.FamilyOf(s);
        if (fam != "esya_organik") return fam;

        // esya_organik yalniz gercek organik urun / ekin / yemek / hayvansal esyalar icin kullanilir;
        // bilinmeyen kimlikler veya yerlestirilebilir makineler tahta paket yedegine duser.
        if (Has("turnip", "salgam", "tomato", "domates", "pumpkin", "kabak", "corn", "misir", "chili", "biber",
                "garlic", "sarimsak", "mushroom", "mantar", "berry", "bogurtlen", "watermelon", "karpuz",
                "grape", "uzum", "pear", "incir", "hazelnut", "findik", "sunflower", "aycicegi", "lily", "zambak",
                "bean", "fasulye", "beet", "pancar", "flower", "cicek", "egg", "yumurta", "meat", "cheese", "peynir",
                "bread", "ekmek", "soup", "corba", "pie", "borek", "stew", "yahni", "salad", "salata", "maya", "leaven",
                "dough", "hamur", "kozde_", "kizarmis_", "firin_", "puf_", "tost", "kebap", "pilav", "lokma",
                "recel", "tursu", "meyve", "sebze", "polen", "yaprak", "saman")
            || Word("tea", "cay", "et", "kek", "kok", "ot", "hay"))
            return "esya_organik";
        return null;
    }

    public void Init(DroppedItem data)
    {
        DropId = data.Id;
        ItemId = data.ItemId;
        Count = data.Count;
        Stars = data.Stars;
        Name = $"Drop_{data.Id}";
        _phase = (data.Id % 31) * 0.21f;
        AddToGroup("dropped_items");
    }

    public override void _Ready()
    {
        BuildVisual();
        UpdateLabel();
    }

    void BuildVisual()
    {
        var tone = UiTheme.ItemTone(ItemId);
        Uses3DModel = false;
        ModelFamily = "";
        float topY = 0.28f;

        // Kategoriye uygun gercek 3B esya_*.glb modeli (NesneModelsItems); bilinmeyenlerde veya model yoksa tahta paket yedegi.
        string family = ResolveModelFamily(ItemId);
        if (family != null && NesneModelsItems.Look(ItemId, tone.Lerp(Colors.White, 0.55f), 0.48f) is { } look)
        {
            var aabb = look.mesh.GetAabb();
            var mi = new MeshInstance3D
            {
                Name = "ItemModel",
                Mesh = look.mesh,
                MaterialOverride = look.mat,
                Position = new Vector3(0, -aabb.Position.Y + 0.005f, 0),
                Rotation = new Vector3(0, (DropId % 11) * 0.57f, 0),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };
            AddChild(mi);
            Uses3DModel = true;
            ModelFamily = family;
            topY = Mathf.Clamp(aabb.Size.Y, 0.18f, 0.52f);
        }
        else
        {
            // Yedek: zemin ustunde kucuk tahta paket / bohca govdesi (yerde durur, her acidan secilir).
            var kit = new MeshKit();
            kit.Pillow(new Vector3(0.40f, 0.25f, 0.40f), MeshKit.At(new Vector3(0, 0.125f, 0), Vector3.Zero, Vector3.One), Palette.Wood, 0.22f);
            kit.Pillow(new Vector3(0.42f, 0.06f, 0.42f), MeshKit.At(new Vector3(0, 0.125f, 0), Vector3.Zero, Vector3.One), tone.Darkened(0.12f), 0.18f);
            kit.Pillow(new Vector3(0.11f, 0.265f, 0.42f), MeshKit.At(new Vector3(0, 0.128f, 0), Vector3.Zero, Vector3.One), Palette.Rock, 0.15f);
            AddChild(kit.Instance());
        }

        // Yerde hafif sicak halka pariltisi (otlarda ve aksam kolay gorulsun).
        var ring = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 0.015f, RadialSegments = 20 },
            Position = new Vector3(0, 0.010f, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(tone.R * 0.7f + 0.3f, tone.G * 0.7f + 0.3f, tone.B * 0.6f + 0.2f, 0.34f),
            },
        };
        AddChild(ring);

        var glow = new OmniLight3D
        {
            Position = new Vector3(0, topY + 0.22f, 0),
            LightColor = new Color(1f, 0.9f, 0.68f),
            LightEnergy = 0.45f,
            OmniRange = 1.8f,
            ShadowEnabled = false,
        };
        AddChild(glow);

        _floatBaseY = topY + 0.34f;
        _floatPivot = new Node3D { Position = new Vector3(0, _floatBaseY, 0) };
        AddChild(_floatPivot);

        var tex = ItemIcons.Find(ItemId);
        if (tex != null)
        {
            float px = 0.42f / Math.Max(1, Math.Max(tex.GetWidth(), tex.GetHeight()));
            var sp = new Sprite3D
            {
                Texture = tex,
                PixelSize = px,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                Shaded = false,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
            };
            _floatPivot.AddChild(sp);
        }
        else
        {
            var badge = new MeshKit();
            badge.Pillow(new Vector3(0.24f, 0.24f, 0.24f), MeshKit.At(Vector3.Zero, new Vector3(0.6f, 0.7f, 0), Vector3.One), tone, 0.3f);
            _floatPivot.AddChild(badge.Instance());
        }

        _label = new Label3D
        {
            Position = new Vector3(0, 0.34f, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26,
            OutlineSize = 8,
            PixelSize = 0.0045f,
            Modulate = new Color(0.98f, 0.96f, 0.90f),
            OutlineModulate = new Color(0.06f, 0.07f, 0.08f, 0.92f),
            NoDepthTest = false,
        };
        _floatPivot.AddChild(_label);
    }

    public void Sync(DroppedItem data)
    {
        Count = data.Count;
        Stars = data.Stars;
        GlobalPosition = new Vector3(data.X, data.Y, data.Z);
        UpdateLabel();
    }

    public string DisplayTitle()
    {
        string name = ItemNames.Of(ItemId);
        if (Count > 1) name += " ×" + Count.ToString(CultureInfo.InvariantCulture);
        if (Stars > Inventory.BaseStars) name += " " + new string('★', Stars);
        return name;
    }

    void UpdateLabel()
    {
        if (_label != null) _label.Text = DisplayTitle();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Age += dt;
        _phase += dt;
        if (_floatPivot != null)
            _floatPivot.Position = new Vector3(0, _floatBaseY + Mathf.Sin(_phase * 2.4f) * 0.055f, 0);
    }
}
