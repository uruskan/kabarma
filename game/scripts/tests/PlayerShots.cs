using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Pencereli Godot gorsel denetim cekimleri (--test=playershots):
///   - Oyuncu: on/yan/arka-yakin canta (kozmetik suslu), sirtta Capa, Kazma/Bicme/Sulama nisan tutusu,
///     kemer esyalari (mesale, insa_plani, yerlestirilebilir kutu), kosu/depar coklu kare, yana kosu,
///     kameraya kosu (omurga sicrama testi), pet egilme (canta kilit testi).
///   - Canlilar, Bosslar, Muhafizlar ve Holding NPC'leri: gercek oyun yukleyicisi ve isigi altinda
///     zemin temasi, yon, olcek ve materyal denetimi.
/// Cikti: progress/polish/player_visuals/*.png (--resolution 1024x768).
/// </summary>
public partial class PlayerShots : Node
{
    static readonly Vector3 Site = new(-400f, 220f, 400f);
    Director _d;
    Player P => _d.Player;
    Camera3D _cam;
    Vector3 _off = new(0f, 1.0f, 2.9f);
    float _lookY = 0.85f;
    bool _freeCam;
    string _dir;
    int _n;

    public override void _Ready() => CallDeferred(nameof(Begin));

    async void Begin()
    {
        try { await Run(); }
        catch (Exception e) { GD.Print("PLAYERSHOTS FAIL " + e); }
        GD.Print($"PLAYERSHOTS RESULT shots={_n}");
        GetTree().Quit(_n >= 18 ? 0 : 1);
    }

    async Task Physics(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
    Task Seconds(float s) => Physics(Mathf.CeilToInt(s * Engine.PhysicsTicksPerSecond));

    public override void _Process(double delta)
    {
        if (_cam == null || _d?.Player == null || _freeCam) return;
        var vis = P.Visual.GlobalTransform;
        var basis = vis.Basis.Orthonormalized();
        _cam.GlobalPosition = P.GlobalPosition + basis * _off;
        _cam.LookAt(P.GlobalPosition + Vector3.Up * _lookY, Vector3.Up);
        if (!_cam.Current) _cam.MakeCurrent();
    }

    async Task Shot(string name, float wait = 0.15f)
    {
        if (wait > 0f) await Seconds(wait);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        img.SavePng($"{_dir}/{name}.png");
        _n++;
        GD.Print($"PLAYERSHOTS {name}");
    }

    async Task Run()
    {
        while ((_d = GetParent().GetNodeOrNull<Director>("Director")) == null || _d.Player == null || _d.Capa == null) await Physics(1);
        while (!(_d.Pod?.IntroDone ?? true)) await Physics(1);
        await Physics(10);
        _dir = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../progress/polish/player_visuals";
        DirAccess.MakeDirRecursiveAbsolute(_dir);
        if (_d.Hud != null) _d.Hud.Visible = false;

        // Duz gorunur zemin (golge ve ayak temasi kontrolu icin)
        var floor = new StaticBody3D { Name = "ShotFloor" };
        floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(140, 1, 140) } });
        floor.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(140, 1, 140) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("8F8776"), Roughness = 0.92f },
        });
        AddChild(floor);
        floor.GlobalPosition = Site + Vector3.Down * 0.5f;

        var sun = new DirectionalLight3D { RotationDegrees = new Vector3(-48, 35, 0), LightEnergy = 1.25f, ShadowEnabled = true };
        AddChild(sun);
        var fill = new DirectionalLight3D { RotationDegrees = new Vector3(-25, -145, 0), LightEnergy = 0.45f, ShadowEnabled = false };
        AddChild(fill);
        _cam = new Camera3D { Fov = 38f, Far = 250f };
        AddChild(_cam);
        _cam.MakeCurrent();

        void ResetPlayer()
        {
            P.MoveOverride = null;
            P.AimOverride = null;
            P.Facing = false;
            P.GlobalPosition = Site + Vector3.Up * 0.02f;
            P.Velocity = Vector3.Zero;
            P.Yaw.Rotation = Vector3.Zero;
            P.Pitch.Rotation = Vector3.Zero;
            P.Visual.Rotation = Vector3.Zero;
        }

        // Canta kozmetigi tak ki kozmetik susun de yeni cevrilmis cantaya tam oturdugu gorulsun
        if (P.Skeleton != null)
            CosmeticView.Apply(P.Skeleton, new Dictionary<string, string> { ["canta"] = "canta_fener" }, _d.Data, P.Visor, P.CapaNode);

        ResetPlayer();
        _d.State.Belt.Select(0); // Capa
        _d.Capa.Select(Capa.Head.Kazma);
        await Seconds(0.8f);
        var fwd = (P.Visual.GlobalBasis.Z with { Y = 0 }).Normalized();

        // 1-4: Oyuncu on / yan / arka canta yakin / sirtta Capa
        _lookY = 0.85f;
        _off = new Vector3(0.35f, 1.0f, 2.7f);
        await Shot("01_player_front");
        _off = new Vector3(-2.7f, 0.95f, 0.25f);
        await Shot("02_player_side");
        _off = new Vector3(-0.75f, 1.05f, -1.65f);
        _lookY = 0.88f;
        await Shot("03_backpack_closeup");
        _d.State.Belt.Select(_d.Data.Tool.BeltStart.Count + 2); // bos yuva -> Capa sirtta
        await Seconds(0.5f);
        _off = new Vector3(-1.55f, 1.0f, -1.65f);
        await Shot("04_backpack_capa_stowed");

        // 5-7: Capa nisan tutusu (Kazma yakin el + Bicme omuz ustu + Sulama)
        _d.State.Belt.Select(0);
        await Seconds(0.4f);
        var ft = _d.Controls.Bindings("fire", InputDevice.Kbm)[0];
        foreach (var (head, sname, camOff, ly) in new[]
        {
            (Capa.Head.Kazma,  "05_grip_capa_kazma_closeup", new Vector3(-1.15f, 1.08f, 1.25f), 0.95f),
            (Capa.Head.Bicme,  "06_grip_capa_bicme_shoulder", new Vector3(-0.85f, 1.38f, -1.55f), 1.05f),
            (Capa.Head.Sulama, "07_grip_capa_sulama_front34", new Vector3(-1.45f, 1.08f, 1.55f), 0.92f),
        })
        {
            ResetPlayer();
            _d.Capa.Select(head);
            P.AimOverride = Site + fwd * 12f + Vector3.Up * 1.15f;
            _off = camOff; _lookY = ly;
            Input.ParseInputEvent(Controls.DeviceEvent(ft, InputDevice.Kbm, true));
            await Seconds(0.55f);
            await Shot(sname, 0f);
            Input.ParseInputEvent(Controls.DeviceEvent(ft, InputDevice.Kbm, false));
            await Seconds(0.25f);
        }

        // 8-10: Kemer esyalari (mesale, insa_plani, yerlestirilebilir kutu)
        var torchDef = _d.Data.Tool.Placeables.FirstOrDefault(p => p.Id == "mesale");
        foreach (var (itemId, sname, camOff) in new[]
        {
            ("mesale",     "08_grip_mesale",     new Vector3(-1.55f, 1.15f, 1.55f)),
            ("insa_plani", "09_grip_insa_plani", new Vector3(-1.45f, 1.05f, 1.55f)),
            ("tezgah",     "10_grip_placeable",  new Vector3(-1.45f, 1.05f, 1.55f)),
        })
        {
            ResetPlayer();
            _d.State.Backpack.Add(itemId, 1);
            _d.State.Belt.Assign(4, itemId);
            _d.State.Belt.Select(4);
            P.SetHeldItem(itemId, torchDef);
            _off = camOff; _lookY = 0.92f;
            await Seconds(0.55f);
            await Shot(sname, 0f);
        }

        // 11-16: Kosu / Depar coklu kare + Yana kosu (run_l) + Kameraya kosu (omurga testi) + Pet (canta testi)
        _d.State.Belt.Select(0);
        _d.Capa.Select(Capa.Head.Kazma);
        ResetPlayer();
        _lookY = 0.85f;
        _off = new Vector3(-2.65f, 0.98f, 0.35f);
        P.MoveOverride = fwd; // WalkSpeed=5 -> run
        await Seconds(0.75f); await Shot("11_run_frame1", 0f);
        await Seconds(0.22f); await Shot("12_run_frame2", 0f);
        P.MoveOverride = fwd * 1.5f; // sprint
        await Seconds(0.75f); await Shot("13_sprint_frame1", 0f);
        await Seconds(0.20f); await Shot("14_sprint_frame2", 0f);

        // Aim + strafe left (run_l)
        ResetPlayer();
        P.AimOverride = Site + fwd * 14f + Vector3.Up * 1.1f;
        P.MoveOverride = new Vector3(1f, 0f, 0f); // +X = sol
        _off = new Vector3(-1.65f, 1.05f, 2.35f);
        await Seconds(0.75f); await Shot("15_strafe_aim_left", 0f);

        // Kameraya dogru kosu (S tusu senaryosu: look.Z < 0 iken omurga/boyun 110 deg sicramamali!)
        ResetPlayer();
        P.Yaw.Rotation = Vector3.Zero; // kamera +Z'ye bakiyor
        P.MoveOverride = -fwd;         // oyuncu -Z'ye (kameraya) kosuyor
        _off = new Vector3(0.45f, 1.05f, 2.65f); // oyuncunun yeni onunden bakis
        await Seconds(0.85f); await Shot("16_run_toward_camera", 0f);

        // Pet animasyonu: canta egilen sirta kilitli mi? (bos el: yuva 5)
        ResetPlayer();
        _d.State.Belt.Select(5);
        P.SetHeldItem(null, torchDef);
        await Seconds(0.35f);
        P.PlayAction("pet", 3.0f);
        _off = new Vector3(-2.15f, 0.85f, 0.2f);
        _lookY = 0.65f;
        await Seconds(1.4f); await Shot("17_pet_backpack_check", 0f);

        // 18-21: Canlilar, Wave A muhafizlar/bosslar ve Holding NPC'leri oyun ici gercek isik altinda!
        ResetPlayer();
        P.Visible = false;
        _freeCam = true;
        var stage = new Node3D { Name = "AuditStage" };
        AddChild(stage);

        async Task Lineup(string shotName, (string label, Node3D node, float width)[] items, float camDist, float camH, float lookH)
        {
            foreach (Node ch in stage.GetChildren()) ch.QueueFree();
            await Physics(2);
            float totalW = items.Sum(x => x.width) + Math.Max(0, items.Length - 1) * 0.45f;
            float x = -totalW * 0.5f;
            foreach (var (lbl, node, w) in items)
            {
                if (node == null) { x += w + 0.45f; continue; }
                stage.AddChild(node);
                node.GlobalPosition = Site + new Vector3(x + w * 0.5f, 0f, 0f);
                var tag = new Label3D
                {
                    Text = lbl, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                    FontSize = 36, OutlineSize = 10, PixelSize = 0.0055f,
                    Position = new Vector3(0, 2.35f, 0),
                };
                node.AddChild(tag);
                x += w + 0.45f;
            }
            _cam.GlobalPosition = Site + new Vector3(0f, camH, camDist);
            _cam.LookAt(Site + new Vector3(0f, lookH, 0f), Vector3.Up);
            await Seconds(0.45f);
            await Shot(shotName, 0f);
        }

        Node3D MakeCreature(string id)
        {
            var def = _d.Data.Creatures.Creatures.FirstOrDefault(c => c.Id == id);
            if (def == null) return CreatureModels.Fit(id, 1.3f, 0f);
            var root = new Node3D { Name = "Cr_" + id };
            var rig = CreatureRig.Load(def, _d.Poses, root);
            if (rig == null)
            {
                var fit = CreatureModels.Fit(id, def.Rig?.Height ?? 1.3f, def.Rig?.Yaw ?? 0f);
                if (fit != null) root.AddChild(fit);
            }
            else if (def.Rig?.Height > 0.05f)
            {
                var b = CreatureModels.Bounds(rig.Model);
                if (b.Size.Y > 0.05f)
                {
                    float s = def.Rig.Height / b.Size.Y;
                    rig.Model.Scale = Vector3.One * s;
                    rig.Model.Position = new Vector3(0f, -b.Position.Y * s, 0f);
                }
                rig.Play("idle");
            }
            return root;
        }

        Node3D MakeHoldingAnimated(string id, float h)
        {
            var holder = new Node3D { Name = "Hold_" + id };
            if (!CreatureModels.Has(id)) return holder;
            var model = GD.Load<PackedScene>(CreatureModels.PathFor(id)).Instantiate<Node3D>();
            var dst = model.FindChildren("*", "AnimationPlayer", true, false).OfType<AnimationPlayer>().FirstOrDefault();
            if (dst == null || !dst.HasAnimation("idle"))
            {
                var pScene = GD.Load<PackedScene>("res://assets/models/player/player.glb").Instantiate<Node3D>();
                var srcAnim = pScene.FindChildren("*", "AnimationPlayer", true, false).OfType<AnimationPlayer>().FirstOrDefault();
                if (dst == null) { dst = new AnimationPlayer { Name = "AnimationPlayer" }; model.AddChild(dst); }
                if (srcAnim != null)
                    foreach (var ln in srcAnim.GetAnimationLibraryList())
                        dst.AddAnimationLibrary(ln, (AnimationLibrary)srcAnim.GetAnimationLibrary(ln).Duplicate(true));
                pScene.Free();
            }
            holder.AddChild(model);
            var b = CreatureModels.Bounds(model);
            if (b.Size.Y > 0.2f) { float s = h / b.Size.Y; model.Scale = Vector3.One * s; model.Position = new Vector3(0, -b.Position.Y * s, 0); }
            if (dst.HasAnimation("idle")) dst.Play("idle");
            return holder;
        }

        // 18. M1 Baslangic canlilari (4'u tam kadrajda)
        await Lineup("18_creatures_m1_starters", new[]
        {
            ("gidak",   MakeCreature("gidak"),   1.0f),
            ("pofuduk", MakeCreature("pofuduk"), 1.3f),
            ("zipzip",  MakeCreature("zipzip"),  1.1f),
            ("homur",   MakeCreature("homur"),   1.5f),
        }, camDist: 8.6f, camH: 2.0f, lookH: 0.75f);

        // 19. H3.1 & yeni yabani canlilar (6'si tam kadrajda)
        await Lineup("19_creatures_wild_mix", new[]
        {
            ("sinsi",   MakeCreature("sinsi"),   1.3f),
            ("lesci",   MakeCreature("lesci"),   1.1f),
            ("vicik",   MakeCreature("vicik"),   1.1f),
            ("kizgin",  MakeCreature("kizgin"),  1.4f),
            ("bozuk",   MakeCreature("bozuk"),   1.3f),
            ("tosun",   MakeCreature("tosun"),   1.6f),
        }, camDist: 13.0f, camH: 2.6f, lookH: 0.85f);

        // 20. Wave A Oyuk muhafizlari ve Azmanlar (7'si tam kadrajda, yuzleri kameraya!)
        await Lineup("20_creatures_waveA_guardians", new[]
        {
            ("kostebek_bey", CreatureModels.Fit("kostebek_bey", 1.6f, 0f), 1.5f),
            ("camur_devi",   CreatureModels.Fit("camur_devi",   2.0f, 0f), 1.8f),
            ("azman_kiskac", CreatureModels.Fit("azman_kiskac", 1.5f, 0f), 1.6f),
            ("kuvars_akrebi",CreatureModels.Fit("kuvars_akrebi",1.3f, 0f), 1.4f),
            ("yarasa",       CreatureModels.Fit("yarasa",       0.9f, 0f), 1.1f),
            ("ana_yarasa",   CreatureModels.Fit("ana_yarasa",   1.4f, 0f), 1.5f),
            ("buz_aynasi",   CreatureModels.Fit("buz_aynasi",   1.7f, 0f), 1.3f),
        }, camDist: 16.5f, camH: 3.1f, lookH: 0.95f);

        // 21. Ata Bosslar + Gercek animasyonlu Holding NPC'leri (HoldingUnitActor yoluyla!)
        await Lineup("21_creatures_ata_and_holding", new[]
        {
            ("ana_maya",         CreatureModels.Fit("ana_maya",         1.9f, 0f),   1.7f),
            ("boynuzlu_dede",    CreatureModels.Fit("boynuzlu_dede",    2.0f, -90f), 1.8f),
            ("buz_tosunu",       CreatureModels.Fit("buz_tosunu",       1.9f, 0f),   1.8f),
            ("holding_isci",     MakeHoldingAnimated("holding_isci",    1.6f),       1.1f),
            ("holding_bekci",    MakeHoldingAnimated("holding_bekci",   1.6f),       1.1f),
            ("holding_ustabasi", MakeHoldingAnimated("holding_ustabasi",1.85f),      1.2f),
            ("holding_mudur",    MakeHoldingAnimated("holding_mudur",   1.65f),      1.1f),
        }, camDist: 16.0f, camH: 3.1f, lookH: 1.05f);
    }
}
