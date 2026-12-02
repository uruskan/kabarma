using System;
using System.Globalization;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Dunyaya yere atilmis esya dugumu (envanterden surukle-birak / AT dugmesi / X-Del).
/// Zemin ustunde sandik/paket govdesi + yukarida donen esya ikonu + okunur etiket; E ile hemen, 2 sn sonra
/// uzerinden yuruyerek de toplanir.
/// </summary>
public partial class DroppedItemNode : Node3D
{
    public ulong DropId { get; private set; }
    public string ItemId { get; private set; } = "";
    public int Count { get; private set; }
    public int Stars { get; private set; } = Inventory.BaseStars;
    /// <summary>Yere dustukten bu yana gecen sure (sn); yuruyerek toplama beklemesi icin.</summary>
    public float Age { get; private set; }

    Node3D _floatPivot;
    Label3D _label;
    float _phase;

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
        // Zemin ustunde kucuk tahta paket / bohca govdesi (yerde durur, her acidan secilir).
        var kit = new MeshKit();
        kit.Pillow(new Vector3(0.40f, 0.25f, 0.40f), MeshKit.At(new Vector3(0, 0.125f, 0), Vector3.Zero, Vector3.One), Palette.Wood, 0.22f);
        kit.Pillow(new Vector3(0.42f, 0.06f, 0.42f), MeshKit.At(new Vector3(0, 0.125f, 0), Vector3.Zero, Vector3.One), tone.Darkened(0.12f), 0.18f);
        kit.Pillow(new Vector3(0.11f, 0.265f, 0.42f), MeshKit.At(new Vector3(0, 0.128f, 0), Vector3.Zero, Vector3.One), Palette.Rock, 0.15f);
        AddChild(kit.Instance());

        // Yerde hafif sicak halka pariltisi (otlarda ve aksam kolay gorulsun).
        var ring = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.40f, BottomRadius = 0.40f, Height = 0.015f, RadialSegments = 20 },
            Position = new Vector3(0, 0.012f, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(tone.R * 0.7f + 0.3f, tone.G * 0.7f + 0.3f, tone.B * 0.6f + 0.2f, 0.36f),
            },
        };
        AddChild(ring);

        var glow = new OmniLight3D
        {
            Position = new Vector3(0, 0.45f, 0),
            LightColor = new Color(1f, 0.9f, 0.68f),
            LightEnergy = 0.45f,
            OmniRange = 1.8f,
            ShadowEnabled = false,
        };
        AddChild(glow);

        _floatPivot = new Node3D { Position = new Vector3(0, 0.62f, 0) };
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
            _floatPivot.Position = new Vector3(0, 0.62f + Mathf.Sin(_phase * 2.4f) * 0.055f, 0);
    }
}
