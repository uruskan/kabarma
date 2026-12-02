using System.Collections.Generic;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Oyuncunun kodla animasyon katmani (SANAT-SES §3.1 "Kodla"): klibin ustune, ayni karede, sirayla:
///  1. kalkis harmani (ragdoll pozundan kalkis klibine),
///  2. kosarken one egilme ve donuste yana yatma,
///  3. bas ve govdenin bakis yonune donmesi (aci omurgaya paylastirilir; kalani LookAtModifier3D),
///  4. geri tepme (omurga geriye seker),
///  5. yurume ustune katmanlar: el arabasi itme (push_cart) ve suda yurume (wade),
///  6. ayaklarin zemine oturmasi: ayak altindan isin, kalca inisi ve bacak IK hedefleri (TwoBoneIK3D sonra cozer).
/// Canta bilerek oynatilmaz (sahip, 18 Kasim: "canta sirta sabit dursun"): Backpack kemigine burada hic yazilmaz;
/// canta merge_player.py'de govdeden ayrilmis, derisiz, kati bir mesh'tir (Backpack_Mesh); Godot onu iskelette
/// BoneAttachment3D ile Backpack kemigine (gogus Spine02'nin cocugu) baglar. Hicbir klipte bicim degistirmez.
/// Godot her karede degistirilmemis pozu geri yukler; buradaki donusler birikmez.
/// Girdiler PlayerRig.Update'ten gelir (fizik karesi), uygulama iskeletin guncelleme karesinde.
/// </summary>
public partial class PlayerBody : SkeletonModifier3D
{
    public PlayerRigDef Def = new();

    // --- Girdiler (PlayerRig doldurur) ---
    public float Speed, LookYaw, LookPitch, Recoil, YawRate;
    public Vector3 AccelModel;            // govde ivmesi, model uzayinda
    public bool Sprint, OnFloor, FootIkWanted;
    public float PushTarget, WadeTarget;
    public float FloorY;
    public Rid Exclude;
    public TwoBoneIK3D LegIk;
    public Node3D[] FootTargets = new Node3D[2], KneePoles = new Node3D[2];

    float _push, _wade, _foot, _pelvis, _lean, _bank, _lookYaw, _lookPitch, _yawRateSmooth;
    int _hips = -1, _bag = -1;
    int[] _spine = new int[0];
    readonly int[] _feet = { -1, -1 }, _knees = { -1, -1 };
    readonly Dictionary<string, int> _idx = new();

    // Kalkis harmani
    Quaternion[] _snap;
    Vector3 _snapHips;
    float _snapT = -1f, _snapDur = 0.4f;

    static readonly (string bone, Vector3 dir)[] PushPose =
    {
        ("Spine02", new Vector3(0, 1, 0.35f)), ("Spine01", new Vector3(0, 1, 0.35f)),
        ("RightArm", new Vector3(-0.12f, -0.5f, 0.85f)), ("RightForeArm", new Vector3(0, -0.2f, 1)),
        ("LeftArm", new Vector3(0.12f, -0.5f, 0.85f)), ("LeftForeArm", new Vector3(0, -0.2f, 1)),
    };
    static readonly (string bone, Vector3 dir)[] WadePose =
    {
        ("Spine01", new Vector3(0, 1, 0.12f)),
        ("LeftArm", new Vector3(0.85f, -0.15f, 0.25f)), ("LeftForeArm", new Vector3(0.75f, 0.25f, 0.45f)),
        ("RightArm", new Vector3(-0.85f, -0.15f, 0.25f)), ("RightForeArm", new Vector3(-0.75f, 0.25f, 0.45f)),
    };

    int Bone(string n) => _idx.TryGetValue(n, out var i) ? i : -1;

    void Cache(Skeleton3D s)
    {
        if (_idx.Count > 0) return;
        for (int b = 0; b < s.GetBoneCount(); b++) _idx[s.GetBoneName(b)] = b;
        _hips = Bone("Hips"); _bag = Bone("Backpack");
        _spine = new[] { Bone("Spine02"), Bone("Spine01"), Bone("Spine") };
        _feet[0] = Bone("LeftFoot"); _feet[1] = Bone("RightFoot");
        _knees[0] = Bone("LeftLeg"); _knees[1] = Bone("RightLeg");
    }

    /// <summary>Ragdoll'un son pozundan (yerel donusler, kalca) kalkis klibine harmanlamayi baslatir.</summary>
    public void BlendFrom(Quaternion[] localRots, Vector3 hipsPos, float seconds)
    {
        _snap = localRots; _snapHips = hipsPos; _snapT = 0f; _snapDur = Mathf.Max(0.05f, seconds);
    }

    public bool HasBag => _bag >= 0;

    public override void _ProcessModificationWithDelta(double delta)
    {
        var s = GetSkeleton();
        if (s == null) return;
        Cache(s);
        float dt = Mathf.Max((float)delta, 1e-4f);

        // 1. Kalkis harmani
        if (_snap != null && _snapT >= 0f && _snapT < _snapDur)
        {
            float w = Mathf.SmoothStep(0f, 1f, _snapT / _snapDur);
            for (int b = 0; b < Mathf.Min(_snap.Length, s.GetBoneCount()); b++)
                s.SetBonePoseRotation(b, _snap[b].Slerp(s.GetBonePoseRotation(b), w));
            if (_hips >= 0) s.SetBonePosePosition(_hips, _snapHips.Lerp(s.GetBonePosePosition(_hips), w));
            _snapT += dt;
        }

        // 2. Egilme ve yana yatma (kosu/depar sirasinda kambur ve ani sarsintiyi onlemek icin yumusatilmis/sinirli)
        float maxSprintLean = Mathf.Min(Def.LeanSprintDeg, 9f);
        float leanDeg = Sprint ? maxSprintLean : Speed > 4.2f ? Mathf.Min(Def.LeanRunDeg, 5f) : Speed / 4.2f * 2.5f;
        leanDeg += Mathf.Clamp(AccelModel.Z * Def.LeanAccelDeg, -3.5f, 3.5f);
        leanDeg = Mathf.Clamp(leanDeg, -4f, maxSprintLean + 2f);
        _lean = Mathf.Lerp(_lean, OnFloor ? leanDeg : 0f, Mathf.Min(1f, dt * 6f));
        _yawRateSmooth = Mathf.Lerp(_yawRateSmooth, Mathf.Clamp(YawRate, -5f, 5f), Mathf.Min(1f, dt * 8f));
        float maxBank = Mathf.Min(Def.BankMaxDeg, 5f);
        float bank = Mathf.Clamp(-_yawRateSmooth * Speed * Def.BankGain * 0.55f, -maxBank, maxBank);
        _bank = Mathf.Lerp(_bank, OnFloor ? bank : 0f, Mathf.Min(1f, dt * 6f));
        if (_hips >= 0 && Mathf.Abs(_bank) > 0.01f) RotateGlobal(s, _hips, new Quaternion(new Vector3(0, 0, 1), Mathf.DegToRad(_bank)));
        if (_spine.Length > 0 && _spine[0] >= 0 && Mathf.Abs(_lean) > 0.01f) RotateGlobal(s, _spine[0], new Quaternion(Vector3.Right, Mathf.DegToRad(_lean)));

        // 3. Govde donusu: yumusatilmis yatay/dikey bakis omurgaya paylastirilir (ani +/-180 sicramasi yok).
        float targetYaw = Mathf.Clamp(LookYaw, -Mathf.DegToRad(Def.TwistMaxDeg), Mathf.DegToRad(Def.TwistMaxDeg));
        float targetPitch = Mathf.Clamp(LookPitch, -0.7f, 0.7f);
        _lookYaw = Mathf.Lerp(_lookYaw, targetYaw, Mathf.Min(1f, dt * 8f));
        _lookPitch = Mathf.Lerp(_lookPitch, targetPitch, Mathf.Min(1f, dt * 8f));
        for (int i = 0; i < _spine.Length; i++)
        {
            if (_spine[i] < 0) continue;
            float share = i < Def.TwistShare.Count ? Def.TwistShare[i] : 0f;
            var q = new Quaternion(Vector3.Up, _lookYaw * share);
            if (i == _spine.Length - 1) q = new Quaternion(Vector3.Right, -_lookPitch * Def.PitchShare) * q;
            RotateGlobal(s, _spine[i], q);
        }

        // 4. Geri tepme: ust govde geriye seker.
        if (Mathf.Abs(Recoil) > 1e-3f && _spine.Length > 2 && _spine[2] >= 0)
            RotateGlobal(s, _spine[2], new Quaternion(Vector3.Right, -Recoil * Mathf.DegToRad(Def.RecoilSpineDeg)));

        // 5. Katmanlar
        _push = Mathf.MoveToward(_push, PushTarget * Def.PushWeight, dt * 4f);
        _wade = Mathf.MoveToward(_wade, WadeTarget * Def.WadeWeight, dt * 3f);
        if (_push > 0.001f) foreach (var (b, d) in PushPose) OverrideDir(s, Bone(b), d, _push);
        if (_wade > 0.001f) foreach (var (b, d) in WadePose) OverrideDir(s, Bone(b), d, _wade);

        // 6. Ayak IK'si
        FootIk(s, dt);
    }

    /// <summary>Kemigi model uzayindaki q donusuyle, kendi eklemi etrafinda cevirir.</summary>
    public static void RotateGlobal(Skeleton3D s, int b, Quaternion q)
    {
        if (b < 0) return;
        var g = s.GetBoneGlobalPose(b).Basis;
        int p = s.GetBoneParent(b);
        var pg = p >= 0 ? s.GetBoneGlobalPose(p).Basis : Basis.Identity;
        var local = pg.Orthonormalized().Inverse() * (new Basis(q) * g.Orthonormalized());
        s.SetBonePoseRotation(b, local.GetRotationQuaternion());
    }

    /// <summary>Kemigin yonunu model uzayinda istenen yone, w agirligiyla ceker.</summary>
    static void OverrideDir(Skeleton3D s, int b, Vector3 want, float w)
    {
        if (b < 0) return;
        var cur = (s.GetBoneGlobalPose(b).Basis.Orthonormalized() * PlayerPoses.LocalDir(s, b)).Normalized();
        var arc = PlayerPoses.Arc(cur, want.Normalized());
        RotateGlobal(s, b, Quaternion.Identity.Slerp(arc, Mathf.Clamp(w, 0f, 1f)));
    }

    void FootIk(Skeleton3D s, float dt)
    {
        // Ayak IK'si bekleme ve yavas adimda tam calisir; kosu/deparda (Speed > 1.2..2.6 m/s) yumusakca kapanir ki
        // TwoBoneIK3D dizleri kilitlemesin veya kosu adimiyla savasmasin.
        float speedFade = Mathf.Clamp((2.6f - Speed) / 1.4f, 0f, 1f);
        float wantFoot = (FootIkWanted && OnFloor) ? speedFade : 0f;
        _foot = Mathf.MoveToward(_foot, wantFoot, dt * Def.FootBlend);
        if (LegIk != null) LegIk.Influence = _foot;
        if (_foot <= 0.001f || _feet[0] < 0 || _feet[1] < 0 || !IsInsideTree())
        {
            _pelvis = Mathf.Lerp(_pelvis, 0f, Mathf.Min(1f, dt * Def.FootBlend));
            return;
        }
        var xf = s.GlobalTransform;
        var space = s.GetWorld3D().DirectSpaceState;
        var dy = new float[2];
        var footW = new Vector3[2];
        for (int i = 0; i < 2; i++)
        {
            footW[i] = xf * s.GetBoneGlobalPose(_feet[i]).Origin;
            var q = PhysicsRayQueryParameters3D.Create(footW[i] + Vector3.Up * Def.FootRayUp, footW[i] + Vector3.Down * Def.FootRayDown, 1u);
            q.Exclude = new Godot.Collections.Array<Rid> { Exclude };
            var hit = space.IntersectRay(q);
            dy[i] = hit.Count > 0 ? Mathf.Clamp(((Vector3)hit["position"]).Y - FloorY, -Def.FootMaxDrop, Def.FootMaxRise) : 0f;
        }
        float drop = Mathf.Min(0f, Mathf.Min(dy[0], dy[1]));
        _pelvis = Mathf.Lerp(_pelvis, drop, Mathf.Min(1f, dt * Def.FootBlend));
        if (_hips >= 0 && Mathf.Abs(_pelvis) > 1e-4f)
        {
            var off = xf.Basis.Inverse() * new Vector3(0, _pelvis * _foot, 0);
            s.SetBonePosePosition(_hips, s.GetBonePosePosition(_hips) + off);
        }
        var fwd = xf.Basis.Orthonormalized() * new Vector3(0, 0, 1);
        for (int i = 0; i < 2; i++)
        {
            if (FootTargets[i] == null) continue;
            FootTargets[i].GlobalPosition = footW[i] + new Vector3(0, dy[i], 0);
            FootTargets[i].GlobalBasis = (xf.Basis * s.GetBoneGlobalPose(_feet[i]).Basis).Orthonormalized();
            if (KneePoles[i] != null) KneePoles[i].GlobalPosition = xf * s.GetBoneGlobalPose(_knees[i]).Origin + fwd * 0.6f;
        }
    }
}
