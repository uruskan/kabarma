using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Muzik durum makinesinin tam hali (ses akisi, 1 Aralik 2026; SANAT-SES §10.2, ses.json "music2"):
/// - Gunduz durumu: safaktan sonra music2.dawn; tapu icindeyse music2.base (art arda tekrar etmez); yoksa biyom ve
///   saate gore music2.day / music2.night; dosyasi yoksa M1'in cayir parcasi.
/// - Dovus durumu (Fight): Ata dovusu (music2.ata[ata]), Mudur/Holding baskini (special.holding_baskin), Azman
///   (special.azman), Kucuk Kabarma (special.kucuk_kabarma). Dosyasi olmayan durum M1 kuralina duser.
/// - Kabarma setleri: M1 seti + music2.kabarmaSets icindeki 3 katmanli hazir setler (art arda ayni set calmaz).
/// - Gecis sesleri (stinger): music2.stingers[anahtar] (safak, ata, is_emri, seviye, alaca, basamak).
/// - Ortam: gunduz ortami biyoma gore "ortam_{biyom}_gunduz|gece" (dosyasi yoksa audio.json ambience.day).
/// </summary>
public partial class MusicDirector
{
    string _fightKey, _fightPlaying, _ambKey, _lastDayFile, _ambWeatherId;
    Func<string> _dayKey, _fightOverride, _weatherKey;
    Func<bool> _inBase, _insideOyuk, _nearLake;
    bool _dawnPending;
    AudioStreamPlayer _fight, _sting, _ambWeather, _ambNightExtra;

    MusicStatesDef M2 => _a.Music2;

    /// <summary>Sinama: su an etkin dovus muzigi ve ortam kimlikleri.</summary>
    public string ActiveFightKey => _fightPlaying;
    public string ActiveAmbienceId => _ambDayId;
    public string ActiveWeatherId => _ambWeatherId;

    /// <summary>Sinama: harici dovus muzigi kaynagi (Director olmadan State.Fight sinamak icin).</summary>
    public void SetFightSource(Func<string> source) => _fightOverride = source;

    static bool Has(MusicTrackDef t) => t != null && !string.IsNullOrEmpty(t.File) && ResourceLoader.Exists(t.File);

    /// <summary>Dovus muzigi anahtari (dosyasi varsa): "ata:&lt;kimlik&gt;", "special:holding_baskin", "special:azman", "special:kucuk_kabarma"; yoksa null.</summary>
    string FightKey(Director d)
    {
        var ata = d.State.Atalar?.Active?.AtaId;
        bool azman = d.State.Azman?.Active?.Count > 0;
        var hs = d.State.Holding?.State;
        bool mudur = hs?.Mudur is { Defeated: false };
        var pos = d.Player?.GlobalPosition ?? Vector3.Zero;
        float campR = (d.Data.Holding?.Camp?.PerdeRadius ?? 26f) + 25f;
        bool raid = AudioMix.HoldingRaidActive(hs, pos.X, pos.Z, campR, d.Holding?.AnyProvoked == true);
        var n = d.Night;
        bool small = n != null && n.Phase != NightPhase.Dawn && n.Kind == KabarmaKind.Small;
        return AudioMix.ResolveFightKey(ata, azman, mudur, raid, small, key => Has(Track(key)));
    }

    MusicTrackDef Track(string key)
    {
        if (key == null) return null;
        int i = key.IndexOf(':');
        if (i < 0) return null;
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
        _fight.Stream = Sfx.Load(t.File, t.Loop);
        if (_fight.Stream == null) return;
        _fight.VolumeDb = Silent;
        _fight.Play();
        Fade(_fight, t.VolumeDb, fade);
    }

    void TickFight()
    {
        if (_fightKey != _fightPlaying && _fightKey != null) StartFight(_a.Music.CrossfadeSeconds); // Ata -> Holding/Azman gibi
    }

    void StopFight(float fade)
    {
        if (_fight != null && _fight.Playing) Fade(_fight, Silent, fade, stop: true);
        _fightPlaying = null;
    }

    /// <summary>Gunduz parcasi: safaktan sonra safak parcasi, tapudaysa us temasi (tekrarsiz), yoksa biyom ve saate gore, yoksa cayir parcasi.</summary>
    void PickDayTrack()
    {
        MusicTrackDef t = null;
        if (_dawnPending && Has(M2.Dawn)) t = M2.Dawn;
        _dawnPending = false;
        if (t == null && _inBase?.Invoke() == true && Has(M2.Base) && _lastDayFile != M2.Base.File) t = M2.Base;
        if (t == null) { var k = Track(_dayKey?.Invoke()); if (Has(k)) t = k; }
        var music = _a.Music;
        if (t != null) { _day.Stream = Sfx.Load(t.File, false); _dayDb = t.VolumeDb; _lastDayFile = t.File; }
        else { _day.Stream = Sfx.Load(music.Day.File, false); _dayDb = music.Day.VolumeDb; _lastDayFile = music.Day.File; }
    }

    /// <summary>Calinabilir 3-katmanli Kabarma setleri: M1 seti + ses.json music2.kabarmaSets icindeki dosyalari hazir olanlar.</summary>
    List<KabarmaSetDef> CollectKabarmaSets()
    {
        var k = _a.Music.Kabarma;
        var sets = new List<KabarmaSetDef>
        {
            new() { Id = string.IsNullOrEmpty(k.Id) ? "kabarma" : k.Id, Bpm = k.Bpm, BeatsPerBar = k.BeatsPerBar, Layers = k.Layers, Placeholder = k.Placeholder }
        };
        if (M2?.KabarmaSets != null)
            foreach (var s in M2.KabarmaSets)
                if (s.Layers.Count == _layers.Count && s.Layers.All(l => !string.IsNullOrEmpty(l.File) && ResourceLoader.Exists(l.File)))
                    sets.Add(s);
        return sets;
    }

    /// <summary>Kabarma baslarken set secer (SANAT-SES §10.2: ayni parca art arda calmaz) ve katman akislarini yukler.</summary>
    void PickKabarmaSet()
    {
        var sets = CollectKabarmaSets();
        if (sets.Count == 0) return;
        int roll = sets.Count > 1 ? (int)(GD.Randi() % (uint)(sets.Count - 1)) : 0;
        int idx = AudioMix.PickVariant(sets.Count, _lastKabarmaSet, roll);
        _lastKabarmaSet = idx;
        var set = sets[idx];
        ActiveKabarmaSet = set.Id;
        _activeLayerDefs = set.Layers;
        _barSeconds = _barSecondsOverride >= 0 ? _barSecondsOverride : AudioMix.BarSeconds(set.Bpm, set.BeatsPerBar);
        for (int i = 0; i < _layers.Count && i < set.Layers.Count; i++)
        {
            var l = set.Layers[i];
            _layers[i].Stream = Sfx.Load(l.File, true) ?? Sfx.Load(l.M0, true);
        }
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

    /// <summary>Ortam donguleri: Oyuk icinde oyuk_ortam, gol kiyisinda ortam_gol_kiyisi, biyom gunduz/gece ve hava katmani (hava_*).</summary>
    void TickAmbience()
    {
        bool oyuk = _insideOyuk?.Invoke() ?? false;
        if ((Current == State.Day || oyuk) && _dayKey != null)
        {
            var key = _dayKey();
            bool lake = _nearLake?.Invoke() ?? false;
            string comp = $"{key}|{oyuk}|{lake}";
            if (key != null && comp != _ambKey)
            {
                _ambKey = comp;
                int i = key.IndexOf(':');
                string biome = i >= 0 ? key[(i + 1)..] : "";
                bool night = i >= 0 && key[..i] == "gece";
                string want = AudioMix.PrimaryAmbienceFor(biome, night, oyuk, lake, Sfx.Playable, _a.Ambience.Day);
                if (want != _ambDayId)
                {
                    var old = _ambDay;
                    _ambDayId = want;
                    _ambDay = Sfx.LoopPlayer(want, this);
                    if (old != null && old.Playing) Fade(old, Silent, _a.Ambience.FadeSeconds, stop: true);
                    if (old != null) GetTree().CreateTimer(_a.Ambience.FadeSeconds + 0.2f, true, false, true).Timeout += () => { if (IsInstanceValid(old)) old.QueueFree(); };
                    Ambient(_ambDay, true, _a.Ambience.FadeSeconds);
                }
            }
        }
        // Hava ve Ata afet ortam katmani (hava_sis, hava_kar, hava_tipi, hava_kum_firtinasi, hava_ruzgarli, hava_maya_yagmuru)
        if (_weatherKey != null)
        {
            string wantW = _weatherKey();
            if (wantW != null && !Sfx.Playable(wantW)) wantW = null;
            if (wantW != _ambWeatherId)
            {
                var oldW = _ambWeather;
                _ambWeatherId = wantW;
                if (oldW != null && oldW.Playing) Fade(oldW, Silent, _a.Ambience.FadeSeconds, stop: true);
                if (oldW != null) GetTree().CreateTimer(_a.Ambience.FadeSeconds + 0.2f, true, false, true).Timeout += () => { if (IsInstanceValid(oldW)) oldW.QueueFree(); };
                _ambWeather = wantW != null ? Sfx.LoopPlayer(wantW, this) : null;
                if (_ambWeather != null) Ambient(_ambWeather, true, _a.Ambience.FadeSeconds);
            }
        }
    }

    /// <summary>Kabarma gecesi ek ortam katmani ("gece_ortam" dosyasi geldiyse gokyuzu_dalga ile birlikte).</summary>
    void SyncNightExtraAmbience(bool on, float fade)
    {
        if (on && Sfx.Playable("gece_ortam"))
        {
            _ambNightExtra ??= Sfx.LoopPlayer("gece_ortam", this);
            var def = Sfx.Find("gece_ortam");
            if (_ambNightExtra.Stream != null)
            {
                if (!_ambNightExtra.Playing) { _ambNightExtra.VolumeDb = Silent; _ambNightExtra.Play(); }
                Fade(_ambNightExtra, def?.VolumeDb ?? -12f, fade);
            }
        }
        else if (_ambNightExtra != null && _ambNightExtra.Playing)
            Fade(_ambNightExtra, Silent, fade, stop: true);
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
