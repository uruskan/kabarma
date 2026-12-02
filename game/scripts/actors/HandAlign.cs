using Godot;

namespace Kabarma.Game;

/// <summary>
/// El kemiginin dunya yonunu hedefe ceviren ve elde nesne varken parmaklari kavrama cubugu etrafinda
/// buken iskelet degistiricisi. TwoBoneIK3D bilegi hedef noktaya goturur ama elin yonunu hedefe gore
/// cevirmez; tutulan nesnenin eli izlemesi icin el yonu de hedeften gelmeli (Player.Grip.cs).
/// Kol IK'sinin hemen ardindan calisir; parmak bukumu kavrama agirligina gore (GripCurl) uygulanir.
/// </summary>
public partial class HandAlign : SkeletonModifier3D
{
    public string BoneName = "RightHand";
    public bool IsLeft;
    /// <summary>El kemigi yerelinde tutamak ekseni (basparmaga dogru: sag elde +X, sol elde +Z).</summary>
    public Vector3 BarLocal = Vector3.Right;
    /// <summary>Elin istenen dunya yonu (dik birim eksenler).</summary>
    public Basis Target = Basis.Identity;
    public float Weight;
    /// <summary>0: acik el, 1: sap etrafinda kapali kavrama yumrugu.</summary>
    public float GripCurl;

    int _bone = -2;
    int[,] _fingers;
    int[] _thumb;
    float _curlSmoothed;

    static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Pinky" };
    static readonly float[] FingerDeg = { 46f, 58f, 40f };
    static readonly float[] ThumbDeg = { 34f, 32f, 24f };

    void CacheFingers(Skeleton3D s)
    {
        if (_fingers != null) return;
        string p = IsLeft ? "LeftHand" : "RightHand";
        _fingers = new int[4, 3];
        for (int f = 0; f < 4; f++)
            for (int j = 0; j < 3; j++)
                _fingers[f, j] = s.FindBone($"{p}{FingerNames[f]}{j + 1}");
        _thumb = new[] { s.FindBone($"{p}Thumb1"), s.FindBone($"{p}Thumb2"), s.FindBone($"{p}Thumb3") };
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var s = GetSkeleton();
        if (s == null) return;
        if (_bone == -2) _bone = s.FindBone(BoneName);
        if (_bone < 0) return;

        if (Weight > 1e-3f)
        {
            var cur = s.GetBoneGlobalPose(_bone).Basis.Orthonormalized();
            // Iskelet uzayinda istenen yon (iskeletin dunya olcegi ayiklanir).
            var want = s.GlobalBasis.Orthonormalized().Inverse() * Target;
            var q = cur.GetRotationQuaternion().Slerp(want.Orthonormalized().GetRotationQuaternion(), Mathf.Clamp(Weight, 0f, 1f));
            int p = s.GetBoneParent(_bone);
            var pg = p >= 0 ? s.GetBoneGlobalPose(p).Basis.Orthonormalized() : Basis.Identity;
            s.SetBonePoseRotation(_bone, (pg.Inverse() * new Basis(q)).GetRotationQuaternion());
        }

        float dt = Mathf.Max((float)delta, 1e-4f);
        _curlSmoothed = Mathf.MoveToward(_curlSmoothed, Mathf.Clamp(GripCurl, 0f, 1f), dt * 10f);
        if (_curlSmoothed <= 1e-3f) return;

        CacheFingers(s);
        // Kavrama cubugu eksenini iskelet uzayina cevir: parmaklar dogrudan tutamak etrafinda kapanir.
        var handBasis = s.GetBoneGlobalPose(_bone).Basis.Orthonormalized();
        // Sag elde +BarLocal (+X) etrafinda +aci parmaklari (+Y) avuca (+Z) buker; sol elde -BarLocal (-Z) -> avuca (+X).
        var curlAxis = (handBasis * (IsLeft ? -BarLocal : BarLocal)).Normalized();
        // Basparmak karsilamasi: sag elde -Y etrafinda +aci (+X -> +Z avuc), sol elde +Y etrafinda +aci (+Z -> +X avuc).
        var thumbAxis = (handBasis * (IsLeft ? Vector3.Up : Vector3.Down)).Normalized();
        for (int f = 0; f < 4; f++)
        {
            for (int j = 0; j < 3; j++)
            {
                int b = _fingers[f, j];
                if (b < 0) continue;
                float ang = Mathf.DegToRad(FingerDeg[j]) * _curlSmoothed;
                PlayerBody.RotateGlobal(s, b, new Quaternion(curlAxis, ang));
            }
        }
        for (int j = 0; j < 3; j++)
        {
            int b = _thumb[j];
            if (b < 0) continue;
            float ang = Mathf.DegToRad(ThumbDeg[j]) * _curlSmoothed;
            PlayerBody.RotateGlobal(s, b, new Quaternion(thumbAxis, ang));
        }
    }
}
