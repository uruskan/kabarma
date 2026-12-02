using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Elde tutulan esya ile oyuncu arasindaki tek dikis (URETIM 6 M1 karari 23; kemer akisi). Player.Grip.cs'in ic mantigina
/// dokunmaz: Capa elde degilken sirta gecer (Grip'in kendi "sirtta" durumu, uyku pozuyla ayni yol) ve elde bir nesne
/// (Meshale, Insa Plani veya yerlestirilebilir kutu) varsa sag elin soketine oturur (son poz OnPoseReady'de guncellenir).
/// Meshale elde isik verir (placeables.json mesale.lightRange).
/// </summary>
public partial class Player
{
    bool _capaStowed;
    Node3D _handItem;
    string _handItemId;
    Transform3D _handItemGrip = Transform3D.Identity;
    OmniLight3D _handLight;

    /// <summary>Elde Capa yok (kemerde baska yuva secili): Capa sirtta.</summary>
    public bool CapaStowed => _capaStowed;

    /// <summary>Director her kare cagirir: elde tutulan esyanin kimligi (kemerin secili yuvasi; null: bos el).</summary>
    public void SetHeldItem(string id, PlaceableDef torch)
    {
        bool stow = id != PlanTools.Capa;
        if (stow) _capaOnBack = true;                 // uyku pozunun da kullandigi yol (Player.Grip.cs)
        else if (_capaStowed) _capaOnBack = false;    // Capa ele geri geldi
        _capaStowed = stow;

        bool isPlaceable = id != null && id != PlanTools.Capa && !_grips.Items.ContainsKey(id)
            && (GetParent() as Director)?.Data?.Tool?.Placeables?.Any(p => p.Id == id) == true;
        string show = id != null && id != PlanTools.Capa && (_grips.Items.ContainsKey(id) || isPlaceable) ? id : null;
        if (show != _handItemId) BuildHandItem(show);
        if (_handLight != null && torch != null) _handLight.OmniRange = torch.LightRange;
    }

    void BuildHandItem(string id)
    {
        _handItem?.QueueFree();
        _handItem = null; _handLight = null; _handItemId = id; _handItemGrip = Transform3D.Identity;
        if (id == null) return;
        _grips.Items.TryGetValue(id, out var def);
        _handItemGrip = def?.Right != null
            ? Frame(def.Right)
            : Frame(new[] { 0f, 0.08f, 0f }, new[] { 0f, 1f, 0f }, new[] { 0f, 0f, 1f }); // yerlestirilebilir kutu sap cercevesi
        _handItem = new Node3D { Name = "HandItem", TopLevel = true };
        var model = new Node3D
        {
            Position = def != null ? new Vector3(def.ModelPos[0], def.ModelPos[1], def.ModelPos[2]) : Vector3.Zero,
            RotationDegrees = def != null ? new Vector3(def.ModelRotDeg[0], def.ModelRotDeg[1], def.ModelRotDeg[2]) : Vector3.Zero,
        };
        _handItem.AddChild(model);
        if (def != null && !string.IsNullOrEmpty(def.Model) && ResourceLoader.Exists(def.Model) && ResourceLoader.Load<PackedScene>(def.Model) is PackedScene ps)
            model.AddChild(ps.Instantiate());
        else model.AddChild(HandPlaceholder(id));
        if (id == "mesale")
        {
            _handLight = new OmniLight3D { LightColor = new Color("FFB070"), LightEnergy = 1.6f, ShadowEnabled = false, Position = new Vector3(0, 0.38f, 0) };
            model.AddChild(_handLight);
        }
        Visual.AddChild(_handItem);
    }

    /// <summary>Modeli olmayan el esyasi icin kodla cizim: Meshale (sap ve alev), Insa Plani (rulo kagit), Yerlestirilebilir (kooperatif kurulum kutusu).</summary>
    static Node3D HandPlaceholder(string id)
    {
        var root = new Node3D();
        if (id == "mesale")
        {
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.018f, Height = 0.42f, RadialSegments = 8 }, Position = new Vector3(0, 0.14f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = Palette.Wood } });
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.032f, BottomRadius = 0.024f, Height = 0.06f, RadialSegments = 8 }, Position = new Vector3(0, 0.32f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = Palette.DarkGrey } });
            root.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.05f, Height = 0.12f, RadialSegments = 8, Rings = 4 }, Position = new Vector3(0, 0.39f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("FFB070"), EmissionEnabled = true, Emission = new Color("FF8A3D"), EmissionEnergyMultiplier = 3f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } });
        }
        else if (id == "insa_plani")
        {
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.030f, BottomRadius = 0.030f, Height = 0.34f, RadialSegments = 10 }, Position = new Vector3(0, 0.08f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("C9D9E4") } });
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.033f, BottomRadius = 0.033f, Height = 0.055f, RadialSegments = 10 }, Position = new Vector3(0, 0.08f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = Palette.CoopBlue } });
        }
        else
        {
            // Yerlestirilebilir esya (tezgah, sandik, kamp_atesi vb.): el tutamakli kucuk kooperatif kurulum paketi
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.18f, 0.14f, 0.14f) }, Position = new Vector3(0, -0.02f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = Palette.CoopBlue, Roughness = 0.7f } });
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.19f, 0.03f, 0.15f) }, Position = new Vector3(0, 0.02f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = Palette.Warning, Roughness = 0.6f } });
            root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.016f, BottomRadius = 0.016f, Height = 0.11f, RadialSegments = 8 }, Position = new Vector3(0, 0.08f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = Palette.DarkGrey, Roughness = 0.8f } });
        }
        return root;
    }
}
