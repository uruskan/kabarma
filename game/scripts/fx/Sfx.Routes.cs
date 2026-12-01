using System.Collections.Generic;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Tam ses listesinin oyuna baglanmasi (ses akisi, 1 Aralik 2026), baska akislarin dosyalarina dokunmadan:
/// - Cagri noktasi (ses.json "routes"): M2-M5 sistemleri yedek adlarla ("place", "hit", "pickup", "levelup") calar.
///   Sfx.Play cagiranin dosyasini ve uyesini (CallerFilePath/CallerMemberName) bilir; yonlendirme adaylardan dosyasi
///   olan ilkini calar, hicbiri yoksa asil ses calar (dosyalar parca parca gelir, oyun hep sesli kalir).
/// - Efekt sesi (ses.json "vfx"): Vfx.Play kimligine bagli ses (kule atisi, tuzak, guc, durum, Capa basligi).
///   Ayni yerde hem Sfx hem Vfx calan kod icin "@vfx": efekt sesi bu karede yakinda caldiysa yedek susar.
/// </summary>
public static partial class Sfx
{
    abstract record RouteResult
    {
        public sealed record Use(string Id) : RouteResult;
        public sealed record SilentR : RouteResult;
        public sealed record DeferredR : RouteResult;
        public static readonly RouteResult Silent = new SilentR();
        public static readonly RouteResult Deferred = new DeferredR();
    }

    const string VfxMark = "@vfx";
    const float VfxNear = 3f;
    const double VfxMinGap = 0.07; // ayni efekt sesi saniyede ~14'ten sik calmaz (surekli atis basliklari)

    static readonly Dictionary<string, string> FileNames = new();
    static readonly List<(ulong Frame, Vector3 At)> VfxPlayed = new();
    static readonly Dictionary<string, double> VfxLast = new();

    /// <summary>Sesin calinabilir dosyasi var mi (varyasyon ya da M0).</summary>
    public static bool Playable(string id)
    {
        var s = Find(id);
        if (s == null) return false;
        if (Variants(s).Count > 0) return true;
        var m0 = _a.M0File(s);
        return m0 != "" && ResourceLoader.Exists(m0);
    }

    static RouteResult Route(string name, string caller, string member, Vector3? at)
    {
        if (!FileNames.TryGetValue(caller, out var file))
            FileNames[caller] = file = System.IO.Path.GetFileName(caller.Replace('\\', '/'));
        var cands = _a.RouteFor(file, member, name);
        if (cands == null) return new RouteResult.Use(name);
        foreach (var c in cands)
        {
            if (c == "-") return RouteResult.Silent;
            if (c == VfxMark) return at != null ? RouteResult.Deferred : new RouteResult.Use(name);
            if (Playable(c)) return new RouteResult.Use(c);
        }
        return new RouteResult.Use(name);
    }

    /// <summary>"@vfx": karenin sonunda bak; bu karede yakinda efekt sesi caldiysa sus, yoksa asil sesi cal.</summary>
    static void DeferVfx(string name, Vector3? at, float db, float pitch)
    {
        ulong frame = Engine.GetProcessFrames();
        Callable.From(() =>
        {
            if (_root == null || Muted || !GodotObject.IsInstanceValid(_root) || !_root.IsInsideTree()) return;
            if (at is Vector3 p)
                foreach (var (f, q) in VfxPlayed)
                    if (f == frame && q.DistanceTo(p) <= VfxNear) return;
            PlayResolved(name, at, db, pitch);
        }).CallDeferred();
    }

    /// <summary>Vfx.Play'den: efektin sesi (ses.json "vfx"; dosyasi yoksa sessiz).</summary>
    public static void FromVfx(string vfxId, Vector3 pos)
    {
        if (_a == null || _root == null || Muted || !_root.IsInsideTree()) return;
        if (!_a.Vfx.TryGetValue(vfxId, out var id) || !Playable(id)) return;
        double now = Time.GetTicksMsec() / 1000.0;
        if (VfxLast.TryGetValue(id, out var last) && now - last < VfxMinGap) return;
        ulong frame = Engine.GetProcessFrames();
        VfxPlayed.RemoveAll(x => x.Frame + 2 < frame);
        // Genel yedek efekt (power.default): ayni karede yakinda ozel ses caldiysa ikilenmesin.
        if (vfxId.Contains(".default") && VfxPlayed.Exists(x => x.Frame == frame && x.At.DistanceTo(pos) <= VfxNear)) return;
        VfxPlayed.Add((frame, pos));
        VfxLast[id] = now;
        PlayResolved(id, pos, 0f, 1f);
    }

    /// <summary>Kimligi olan ses dosyasi varsa calar (olay sesleri; yoksa sessiz, uyari yok).</summary>
    public static bool PlayIf(string id, Vector3? at = null, float db = 0f, float pitch = 1f)
    {
        if (_a == null || !Playable(id)) return false;
        PlayResolved(id, at, db, pitch);
        return true;
    }
}
