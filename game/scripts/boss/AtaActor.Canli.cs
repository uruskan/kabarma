using Godot;

namespace Kabarma.Game;

/// <summary>
/// canli akisi: koddan kurulan Ata govdesini ve parcalarini Tripo modeliyle degistiren yardimcilar. Oyun geometrisi degismez:
/// model, yerine gectigi kod govdesinin kutusuna oturur; carpisma, zayif nokta dugumleri ve konumlari ayni kalir.
/// Model dosyasi yoksa kod govdesi aynen kalir (testler ve eski kayitlar icin yedek).
/// </summary>
public abstract partial class AtaActor
{
    /// <summary>Tripo govdesinin iskeleti ve klipleri (atalar.json rig); yoksa null.</summary>
    protected CreatureRig CanliRig { get; private set; }

    /// <summary>Kod govdesini (henuz agaca eklenmemis) Tripo govdesiyle degistirir: boy kod govdesininki, taban ve merkez ayni.</summary>
    protected Node3D CanliBody(Node3D code)
    {
        if (Def.Rig == null) return code;
        var holder = new Node3D { Name = "Govde" };
        var rig = CreatureModels.LoadRig("ata_" + Def.Id, Def.Rig, null, D.Poses, holder);
        if (rig == null) { holder.Free(); return code; }
        CanliRig = rig;
        FitInto(holder, CreatureModels.Bounds(code), byHeight: true);
        code.Free();
        rig.Play("idle", 0f);
        return holder;
    }

    /// <summary>Iskeletsiz parca (boynuz, kese, buzul, bogum): kod parcasinin kutusuna oturan Tripo modeli; yoksa kod parcasi.</summary>
    protected static Node3D CanliPart(string id, Node3D code)
    {
        var m = CreatureModels.FitBox(id, CreatureModels.Bounds(code));
        if (m == null) return code;
        m.Position = code.Position; m.Rotation = code.Rotation; m.Scale = code.Scale; m.Name = code.Name;
        code.Free();
        return m;
    }

    /// <summary>Tripo govdesinde rol kemiginin dinlenme konumu, govdenin ebeveyni uzayinda (boynuz, goz gibi kod parcalarini yerlestirmek icin).</summary>
    protected Vector3? CanliBonePos(string role, Node3D space)
    {
        if (CanliRig?.Skeleton == null || Def.Rig == null || !Def.Rig.Bones.TryGetValue(role, out var bn)) return null;
        int i = CanliRig.Skeleton.FindBone(bn);
        if (i < 0) return null;
        return PoseLibrary.RelTo(CanliRig.Skeleton, space) * CanliRig.Skeleton.GetBoneGlobalRest(i).Origin;
    }

    /// <summary>Yuruyus/bekleme klibi (kod sallanmasi yerine).</summary>
    protected bool CanliAnim(bool moving, float speed = 1f)
    {
        if (CanliRig == null) return false;
        CanliRig.Play(moving ? "walk" : "idle", 0.2f, moving ? Mathf.Clamp(speed, 0.6f, 2.5f) : 1f);
        return true;
    }

    static void FitInto(Node3D holder, Aabb target, bool byHeight)
    {
        var b = CreatureModels.Bounds(holder);
        float s;
        if (byHeight) s = b.Size.Y > 0.001f ? target.Size.Y / b.Size.Y : 1f;
        else
        {
            float big = Mathf.Max(b.Size.X, Mathf.Max(b.Size.Y, b.Size.Z));
            s = big > 0.001f ? Mathf.Max(target.Size.X, Mathf.Max(target.Size.Y, target.Size.Z)) / big : 1f;
        }
        holder.Scale = Vector3.One * s;
        var c = b.GetCenter(); var tc = target.GetCenter();
        holder.Position = new Vector3(tc.X - c.X * s, target.Position.Y - b.Position.Y * s, tc.Z - c.Z * s);
    }
}
