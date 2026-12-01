using System;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Muzik durum makinesinin tam hali (ses akisi, 1 Aralik 2026; SANAT-SES §10.2, ses.json "music2"):
/// - Gunduz durumu: parca baslarken oyuncunun biyomuna ve saatine gore secilir (music2.day / music2.night,
///   anahtar biyom kimligi); dosyasi yoksa M1'in cayir parcasi. Safaktan sonra ilk parca music2.dawn.
/// - Dovus durumu (Fight): Ata dovusu (music2.ata[ata]), Azman (special.azman), Kucuk Kabarma (special.kucuk_kabarma).
///   Dosyasi olmayan dovus M1 kuralina duser (gece: Kabarma katmanlari, gunduz: gunduz parcasi).
/// - Gecis sesleri (stinger): music2.stingers[anahtar] (safak, ata, is_emri, seviye, alaca).
/// - Ortam: gunduz ortami biyoma gore "ortam_{biyom}_gunduz|gece" (dosyasi yoksa audio.json ambience.day).
/// </summary>
public partial class MusicDirector
{
    string _fightKey, _fightPlaying, _ambKey;
    Func<string> _dayKey;
    bool _dawnPending;
    AudioStreamPlayer _fight, _sting;

    MusicStatesDef M2 => _a.Music2;

    static bool Has(MusicTrackDef t) => t != null && !string.IsNullOrEmpty(t.File) && ResourceLoader.Exists(t.File);

    /// <summary>Dovus muzigi anahtari (dosyasi varsa): "ata:&lt;kimlik&gt;", "special:azman", "special:kucuk_kabarma"; yoksa null.</summary>
    string FightKey(Director d)
    {
        var ata = d.State.Atalar?.Active?.AtaId;
        if (!string.IsNullOrEmpty(ata) && M2.Ata.TryGetValue(ata, out var t) && Has(t)) return "ata:" + ata;
        if (d.State.Azman?.Active?.Count > 0 && M2.Special.TryGetValue("azman", out var az) && Has(az)) return "special:azman";
        var n = d.Night;
        if (n != null && n.Phase != NightPhase.Dawn && n.Kind == KabarmaKind.Small && M2.Special.TryGetValue("kucuk_kabarma", out var k) && Has(k))
            return "special:kucuk_kabarma";
        return null;
    }

    MusicTrackDef Track(string key)
    {
        if (key == null) return null;
        int i = key.IndexOf(':');
        string kind = key[..i], id = key[(i + 1)..];
        var map = kind switch { "ata" => M2.Ata, "special" => M2.Special, "gunduz" => M2.Day, "gece" => M2.Night, _ => null };
        return map != null && map.TryGetValue(id, out var t) ? t : null;
    }

    void EnsurePlayers()
    {
        if (_fight != null) return;
        string bus = Sfx.BusOr(_a.Music.Bus);
        _fight = new AudioStreamPlayer { Name = "Fight", Bus = bus, VolumeDb = Silent };
        _sting = new AudioStreamPlayer { Name = "Stinger", Bus = bus };
        AddChild(_fight);
        AddChild(_sting);
    }

    void StartFight(float fade)
    {
        EnsurePlayers();
        var t = Track(_fightKey);
        if (t == null) return;
        _fightPlaying = _fightKey;
        _fight.Stream = Sfx.Load(t.File, true);
        _fight.VolumeDb = Silent;
        _fight.Play();
        Fade(_fight, t.VolumeDb, fade);
    }

    void TickFight()
    {
        if (_fightKey != _fightPlaying && _fightKey != null) StartFight(_a.Music.CrossfadeSeconds); // Ata -> Azman gibi
    }

    void StopFight(float fade)
    {
        if (_fight != null && _fight.Playing) Fade(_fight, Silent, fade, stop: true);
        _fightPlaying = null;
    }

    /// <summary>Gunduz parcasi: safaktan sonra safak parcasi, yoksa biyom ve saate gore, yoksa cayir parcasi.</summary>
    void PickDayTrack()
    {
        MusicTrackDef t = null;
        if (_dawnPending && Has(M2.Dawn)) t = M2.Dawn;
        _dawnPending = false;
        if (t == null) { var k = Track(_dayKey?.Invoke()); if (Has(k)) t = k; }
        var music = _a.Music;
        if (t != null) { _day.Stream = Sfx.Load(t.File, false); _dayDb = t.VolumeDb; }
        else { _day.Stream = Sfx.Load(music.Day.File, false); _dayDb = music.Day.VolumeDb; }
    }

    float _dayDb;

    /// <summary>Kisa gecis sesi (stinger); dosyasi yoksa sessiz.</summary>
    public void Stinger(string key)
    {
        if (Sfx.Muted || !M2.Stingers.TryGetValue(key, out var t) || !Has(t)) return;
        EnsurePlayers();
        _sting.Stream = Sfx.Load(t.File, false);
        _sting.VolumeDb = t.VolumeDb;
        _sting.Play();
    }

    /// <summary>Gunduz ortami biyoma gore: "ortam_{biyom}_{gunduz|gece}" calinabiliyorsa o, yoksa audio.json ambience.day.</summary>
    void TickAmbience()
    {
        if (Current != State.Day || _dayKey == null) return;
        var key = _dayKey();
        if (key == null || key == _ambKey) return;
        _ambKey = key;
        int i = key.IndexOf(':');
        string id = $"ortam_{key[(i + 1)..]}_{key[..i]}";
        string want = Sfx.Playable(id) ? id : _a.Ambience.Day;
        if (want == _ambDayId) return;
        var old = _ambDay;
        _ambDayId = want;
        _ambDay = Sfx.LoopPlayer(want, this);
        if (old != null && old.Playing) Fade(old, Silent, _a.Ambience.FadeSeconds, stop: true);
        if (old != null) GetTree().CreateTimer(_a.Ambience.FadeSeconds + 0.2f, true, false, true).Timeout += () => { if (IsInstanceValid(old)) old.QueueFree(); };
        Ambient(_ambDay, true, _a.Ambience.FadeSeconds);
    }

    string _ambDayId;

    /// <summary>Ana menu muzigi (Director yokken): dosyasi varsa dongude calan oynatici, yoksa null. Otomatik kosularda sessiz.</summary>
    public static AudioStreamPlayer MenuPlayer(AudioFile a)
    {
        var t = a?.Music2?.Menu;
        if (Sfx.Muted || !Has(t)) return null;
        var p = new AudioStreamPlayer { Name = "MenuMusic", Stream = Sfx.Load(t.File, true), VolumeDb = t.VolumeDb, Bus = Sfx.BusOr(a.Music.Bus), Autoplay = true };
        return p;
    }
}
