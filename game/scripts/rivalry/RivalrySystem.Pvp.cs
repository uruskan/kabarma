using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Cekisme kural 3 (GDD 22.2): oyuncu-oyuncu vurusu gercek hasar yolunda. Capa mermisi (Civi, Tirpan) uzak oyuncunun
/// govdesine degince <see cref="PvpSegmentHit"/>; istemcide "pvp_hit" istegi host'a gider. Host takimi, tapu ve gece/gunduz
/// kararini (RivalryRules.CanHitPlayer), menzili ve hasar sinirini dogrular; vurulan host ise yerel Player.Hurt, istemci ise
/// "rivalry_hurt" es bolumuyle (sira, toplam, kaynak) hasari kendi oyuncusuna uygular. Son vurustan pvpKillWindow sn icinde
/// bayilan oyuncu olduruldu sayilir: acik arazide cantasindan pvpLootStacks yigin katile gecer (OnPvpKill).
/// </summary>
public sealed partial class RivalrySystem
{
    readonly Dictionary<byte, (uint seq, float total, float x, float z, bool ff)> _pvpHurt = new();
    readonly Dictionary<byte, (byte killer, double t)> _pvpLast = new();
    bool _pvpHurtInit;
    float _pvpHurtApplied;
    /// <summary>Host: kabul edilen oyuncu vuruslari ve olumler (sinama).</summary>
    public int PvpHits { get; private set; }
    public int PvpKills { get; private set; }

    /// <summary>Esin kalici kimligi: host "p0", istemci "n:" + ad.</summary>
    string KeyOfPeer(byte peer)
    {
        var net = _d.Net;
        if (net == null) return HostKey;
        if (net.IsHost) return peer == net.LocalPeer ? HostKey : net.Actors.TryGetValue(peer, out var a) ? KeyOf(a) : "";
        if (peer == net.LocalPeer) return "n:" + net.LocalName;
        return peer == 0 ? HostKey : net.Avatars.TryGetValue(peer, out var av) ? "n:" + av.PlayerName : "";
    }

    /// <summary>Yerel oyuncunun kalici kimligi (tek oyuncu ve host "p0", istemci "n:" + kendi adi).</summary>
    public string LocalKey => _d.Net == null ? HostKey : KeyOfPeer(_d.Net.LocalPeer);

    /// <summary>Host'ta esin konumu (host'un kendisi: yerel oyuncu).</summary>
    Vector3? PeerPos(byte peer)
    {
        var net = _d.Net;
        if (net == null) return null;
        if (peer == net.LocalPeer) return net.Dedicated ? null : _d.Player.GlobalPosition;
        return net.Avatars.TryGetValue(peer, out var av) && av.HasFrame ? av.GlobalPosition : null;
    }

    Inventory BagOf(byte peer) => peer == _d.Net.LocalPeer ? _d.State.Backpack : _d.Net.Actors.TryGetValue(peer, out var a) ? a.Bag : null;
    bool PeerDown(byte peer) => peer == _d.Net.LocalPeer ? _d.Player.Down : _d.Net.Avatars.TryGetValue(peer, out var av) && av.Down;

    /// <summary>
    /// Mermi dogru parcasi bir uzak oyuncuya degdi mi. Degdiyse vurus host'a gider (ya da host'ta islenir) ve true doner
    /// (mermi biter). Cekisme kapali, PvP kapaliyken ya da takim arkadasina false (mermi gecer). skip: delici mermi bir kez vurur.
    /// </summary>
    // ------------------------------------------------------------------ dost atesi (GDD 16.1, 22.1; sahibin karari 1 Aralik 2026)

    bool _ffNet; bool? _ffForce;
    static readonly bool FfAutomated = OS.GetCmdlineUserArgs().Any(a => a.TrimStart('-').Split('=')[0] is "test" or "bot" or "shots" or "quit_after");
    static readonly bool FfArgOn = OS.GetCmdlineUserArgs().Any(a => a.TrimStart('-') == "ff=1");

    /// <summary>
    /// Dunyanin oyuncu-oyuncu dost atesi. Host: sinama zorlamasi, otomatik kosuda kapali (--ff=1 acar; bot ve coop kararli kalsin),
    /// adanmis sunucuda server.json friendlyFire, yoksa dunya ayari, yoksa net.json varsayilani (acik). Istemci: host'un "friendly_fire" bolumu.
    /// </summary>
    public bool FriendlyFireOn
    {
        get
        {
            if (_ffForce is bool f) return f;
            if (_d.NetClient) return _ffNet;
            if (FfAutomated) return FfArgOn;
            if (_d.Net?.Dedicated == true && _d.Data.Server.FriendlyFire is bool sv) return sv;
            return PlayerHitRules.FriendlyFireOn(_d.Data.Net.FriendlyFire, _d.State.Settings);
        }
    }

    FriendlyFireDef FF => _d.Data.Net.FriendlyFire;

    /// <summary>Oyuncu-oyuncu vurus karari ve hasar carpani (Sim: PlayerHitRules.Decide). Ortak oyunda herkes ayni takim.</summary>
    (RivalryVerdict v, float mult) DecideHit(float x, float z, string attackerTeam, string victimTeam) =>
        PlayerHitRules.Decide(FF, FriendlyFireOn, F, S, Night, x, z, attackerTeam, victimTeam);

    /// <summary>Oyuncu vurusu bu dunyada mumkun mu: Cekisme ya da dost atesi.</summary>
    bool PvpPossible => Enabled || FriendlyFireOn;

    public bool PvpSegmentHit(Vector3 from, Vector3 to, float radius, float dmg, HashSet<byte> skip = null)
    {
        if (!PvpPossible || _d.Net == null || dmg <= 0) return false;
        string myTeam = LocalTeam;
        foreach (var av in _d.Net.Avatars.Values)
        {
            if (!av.HasFrame || av.Down || (skip != null && skip.Contains(av.Peer))) continue;
            var c = av.GlobalPosition + Vector3.Up * 0.9f;
            if (SegDist(from, to, c) > radius + 0.5f) continue;
            string victimTeam = S.TeamOf(KeyOfPeer(av.Peer))?.Id ?? "";
            if (DecideHit(c.X, c.Z, myTeam, victimTeam).v != RivalryVerdict.Allowed) continue;
            skip?.Add(av.Peer);
            if (!Enabled || myTeam == victimTeam) _d.Hud?.Hint(Loc.T("ff.you_hit"), 1.5f); // dost atesi uyarisi (vuran)
            byte target = av.Peer;
            if (_d.Net.Forward("pvp_hit", w => { w.U8(target); w.F32(dmg); }) != true)
                HostPvpHit(_d.Net.LocalPeer, _d.Player.GlobalPosition, target, dmg);
            return true;
        }
        return false;
    }

    /// <summary>Host: bir oyuncu vurusunu dogrular ve uygular. Donen: karar (Allowed ise hasar islendi).</summary>
    public RivalryVerdict HostPvpHit(byte attacker, Vector3 attackerPos, byte victim, float dmg)
    {
        if (!PvpPossible || _d.Net == null || !_d.Net.IsHost) return RivalryVerdict.NotRivalry;
        if (attacker == victim || dmg <= 0 || dmg > F.PvpMaxDamage) return RivalryVerdict.PvpClosed;
        var vp = PeerPos(victim);
        if (vp == null || attackerPos.DistanceTo(vp.Value) > F.PvpReach || PeerDown(victim)) return RivalryVerdict.PvpClosed;
        string at = S.TeamOf(KeyOfPeer(attacker))?.Id ?? "", vt = S.TeamOf(KeyOfPeer(victim))?.Id ?? "";
        var (v, mult) = DecideHit(vp.Value.X, vp.Value.Z, at, vt);
        if (v != RivalryVerdict.Allowed) return v;
        bool ff = !Enabled || at == vt; // takim arkadasi: dost atesi
        dmg *= mult;
        // Itme kapaliysa kaynak vurulanin kendisi (Player.Hurt yatay itme vermez).
        var from = ff && !FF.Knockback ? vp.Value : attackerPos;
        PvpHits++;
        if (!ff) _pvpLast[victim] = (attacker, NetSync.Now); // oldurme yagmasi yalniz rakibe (kural 3)
        if (victim == _d.Net.LocalPeer) { _d.Player.Hurt(dmg, from); if (ff) _d.Hud?.Hint(Loc.T("ff.hit"), 1.5f); }
        else
        {
            var h = _pvpHurt.GetValueOrDefault(victim);
            _pvpHurt[victim] = (h.seq + 1, h.total + dmg, from.X, from.Z, ff);
            _d.Net.Flush();
        }
        GD.Print($"RIVALRY pvp hit {attacker}->{victim} dmg={dmg:0.#}{(ff ? " ff" : "")}");
        return v;
    }

    /// <summary>Host: vurulan oyuncu bayildi; katil acik arazide cantasindan yigin alir. Donen: tasinan yigin.</summary>
    public int ResolvePvpKill(byte victim)
    {
        if (!_pvpLast.Remove(victim, out var last) || _d.Net == null) return 0;
        var vb = BagOf(victim); var kb = BagOf(last.killer); var vp = PeerPos(victim);
        if (vb == null || kb == null || vp == null) return 0;
        PvpKills++;
        int n = OnPvpKill(vb, kb, vp.Value);
        GD.Print($"RIVALRY pvp kill {last.killer}->{victim} loot={n}");
        return n;
    }

    /// <summary>Host, Tick'ten: son vurustan pencere icinde bayilan oyuncuyu yagmala; eski kayitlari at.</summary>
    void TickPvp()
    {
        if (_d.Net == null || !_d.Net.IsHost || _pvpLast.Count == 0) return;
        double now = NetSync.Now;
        foreach (var (victim, last) in _pvpLast.ToList())
        {
            if (now - last.t > F.PvpKillWindow) _pvpLast.Remove(victim);
            else if (PeerDown(victim)) ResolvePvpKill(victim);
        }
    }

    void BindPvp(NetSync net)
    {
        net.Register("rivalry_hurt", true,
            (w, peer) => { var h = _pvpHurt.GetValueOrDefault((byte)peer); w.VarU(h.seq); w.F32(h.total); w.F32(h.x); w.F32(h.z); w.U8(h.ff ? (byte)1 : (byte)0); },
            r =>
            {
                uint seq = r.VarU(); float total = r.F32(), x = r.F32(), z = r.F32(); bool ff = r.U8() != 0;
                if (net.IsHost) return;
                _pvpHurt[net.LocalPeer] = (seq, total, x, z, ff); // istemci son aldigini yazar: ozet esit kalir
                if (!_pvpHurtInit) { _pvpHurtInit = true; _pvpHurtApplied = total; return; } // katilmadan onceki hasar sayilmaz
                if (total > _pvpHurtApplied + 0.01f)
                {
                    _d.Player.Hurt(total - _pvpHurtApplied, new Vector3(x, _d.Player.GlobalPosition.Y, z));
                    if (ff) _d.Hud?.Hint(Loc.T("ff.hit"), 1.5f);
                }
                _pvpHurtApplied = Mathf.Max(_pvpHurtApplied, total);
            });
        // Dost atesi dunya ayari host'tan (istemci mermisi takim arkadasina deger mi bilsin).
        net.Register("friendly_fire", false, (w, peer) => w.U8(FriendlyFireOn ? (byte)1 : (byte)0), r => { bool on = r.U8() != 0; if (!net.IsHost) _ffNet = on; });
        net.On("pvp_hit", (actor, r) =>
        {
            byte target = r.U8(); float dmg = r.F32();
            var at = actor.HasFrame ? new Vector3(actor.Last.X, actor.Last.Y, actor.Last.Z) : Vector3.Inf;
            if (HostPvpHit(actor.Peer, at, target, dmg) != RivalryVerdict.Allowed) actor.Rejected++;
        });
    }

    /// <summary>
    /// --test=coop: acik arazide kural 3. Tapular gecici olarak uzaga alinir; PvP kapaliyken vurus reddedilir, acikken rakip
    /// takimin botuna hasar gider (rivalry_hurt), takim arkadasina gitmez; oldurme yagmasi katile 3 yigin tasir (sinama sonunda
    /// geri konur). Donen: "ok ..." ya da "fail ...".
    /// </summary>
    string PvpProbe(List<NetActor> peers, List<string> teamB)
    {
        var foe = peers.FirstOrDefault(x => teamB.Contains(KeyOf(x)) && PeerPos(x.Peer) != null);
        var mate = peers.FirstOrDefault(x => !teamB.Contains(KeyOf(x)) && PeerPos(x.Peer) != null);
        if (foe == null) return "ok pvp=skipped";
        var saved = S.Teams.Select(t => (t, t.OcakX)).ToList();
        foreach (var t in S.Teams) t.OcakX += 20000f; // acik arazi
        bool pvp0 = S.OpenPvp;
        string fail = null;
        var host = _d.Net.LocalPeer; var hp = _d.Player.GlobalPosition;
        float before = _pvpHurt.GetValueOrDefault(foe.Peer).total;
        S.OpenPvp = false;
        if (HostPvpHit(host, hp, foe.Peer, 5f) != RivalryVerdict.PvpClosed) fail = "closed pvp allowed";
        S.OpenPvp = true;
        // Gercek mermi yolu: host'tan rakibin govdesine giden dogru parcasi (Civi'nin cagirdigi giris).
        int hits0 = PvpHits;
        var fc = PeerPos(foe.Peer).Value + Vector3.Up * 0.9f;
        var dir = ((fc - hp) with { Y = 0 }).Normalized();
        if (dir.LengthSquared() < 0.5f) dir = Vector3.Forward;
        if (fail == null && !PvpSegmentHit(fc - dir * 1.5f, fc + dir * 0.2f, 0.1f, 5f)) fail = "segment missed foe";
        if (fail == null && PvpHits != hits0 + 1) fail = "open pvp refused";
        if (fail == null && _pvpHurt.GetValueOrDefault(foe.Peer).total < before + 4.9f) fail = "hurt not queued";
        _ffForce = false;
        if (fail == null && mate != null && HostPvpHit(host, hp, mate.Peer, 5f) != RivalryVerdict.Friendly) fail = "teammate hit";
        // Dost atesi acik: takim arkadasina hasar x mult, oldurme yagmasi kaydi yok.
        string ffRes = "ff=skipped";
        if (fail == null && mate != null)
        {
            _ffForce = true;
            float m0 = _pvpHurt.GetValueOrDefault(mate.Peer).total; int h0 = PvpHits;
            var fv = HostPvpHit(host, hp, mate.Peer, 10f);
            float got = _pvpHurt.GetValueOrDefault(mate.Peer).total - m0;
            if (fv != RivalryVerdict.Allowed || PvpHits != h0 + 1) fail = $"ff refused verdict={fv}";
            else if (Mathf.Abs(got - 10f * FF.Mult) > 0.01f) fail = $"ff dmg={got:0.##} want={10f * FF.Mult:0.##}";
            else if (_pvpLast.ContainsKey(mate.Peer)) fail = "ff kill tracked";
            else if (!_pvpHurt.GetValueOrDefault(mate.Peer).ff) fail = "ff flag missing";
            ffRes = $"ff=x{FF.Mult:0.##}";
        }
        _ffForce = null;
        int loot = 0; List<(string id, int count, int stars)> victimBefore = null;
        if (fail == null)
        {
            victimBefore = foe.Bag.Stacks.Select(s => (s.id, s.count, s.stars)).ToList();
            var killerBefore = _d.State.Backpack.Stacks.Select(s => (s.id, s.count, s.stars)).ToList();
            loot = ResolvePvpKill(foe.Peer);
            if (victimBefore.Count > 0 && loot < 1) fail = $"kill loot={loot} (victim stacks {victimBefore.Count})"; // katilin cantasi doluysa daha az yigin tasinir
            // sinama artigi: iki cantayi eski haline getir
            RestoreBag(foe.Bag, victimBefore); RestoreBag(_d.State.Backpack, killerBefore);
        }
        foreach (var (t, x) in saved) t.OcakX = x;
        S.OpenPvp = pvp0;
        _d.Net.Flush();
        return fail != null ? "fail pvp " + fail : $"ok pvp=closed/allowed/friendly loot={loot} {ffRes}";
    }

    static float SegDist(Vector3 a, Vector3 b, Vector3 p)
    {
        var ab = b - a; float t = ab.LengthSquared() < 0.0001f ? 0f : Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0f, 1f);
        return (a + ab * t).DistanceTo(p);
    }

    static void RestoreBag(Inventory bag, List<(string id, int count, int stars)> stacks)
    {
        foreach (var s in bag.Stacks.ToList()) bag.Remove(s.id, s.count, s.stars);
        foreach (var s in stacks) bag.Add(s.id, s.count, s.stars);
    }
}
