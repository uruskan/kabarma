using System.Collections.Generic;
using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Us radyosu oynaticisi (SANAT-SES §10.2: 6 kisa calgisal parca, ses.json music2.radio).
/// Radyo dugumune konumlu AudioStreamPlayer3D baglar; her etkilesimde sonraki istasyona gecer, son istasyondan sonra
/// kapatir. Radyo parcalari henuz uretilmediyse us temasina ya da cayir parcasina yumusakca duser.
/// </summary>
public static partial class Sfx
{
    const string RadioNodeName = "BaseRadioAudio";
    const string RadioMetaIdx = "radio_idx";

    /// <summary>Mevcut calinabilir radyo parcalari (music2.radio, yoksa us_temasi / cayir_gunduz yedegi).</summary>
    public static List<(string File, float Db)> RadioPlaylist()
    {
        var list = new List<(string, float)>();
        if (_a == null) return list;
        if (_a.Music2?.Radio != null)
            foreach (var t in _a.Music2.Radio)
                if (!string.IsNullOrEmpty(t.File) && ResourceLoader.Exists(t.File)) list.Add((t.File, t.VolumeDb));
        if (list.Count == 0 && _a.Music2?.Base is { } b && !string.IsNullOrEmpty(b.File) && ResourceLoader.Exists(b.File))
            list.Add((b.File, b.VolumeDb));
        if (list.Count == 0 && !string.IsNullOrEmpty(_a.Music.Day.File) && ResourceLoader.Exists(_a.Music.Day.File))
            list.Add((_a.Music.Day.File, _a.Music.Day.VolumeDb));
        return list;
    }

    /// <summary>
    /// Radyo dugumunu bir sonraki istasyona alir ya da kapatir.
    /// Donen: acik istasyon numarasi (1..N) ya da 0 (kapali).
    /// </summary>
    public static int ToggleRadio(Node3D radio)
    {
        if (radio == null || !IsInstanceValid(radio) || _a == null) return 0;
        PlayIf("telsiz_mandali", radio.GlobalPosition, -6f);
        var pl = radio.GetNodeOrNull<AudioStreamPlayer3D>(RadioNodeName);
        int cur = radio.HasMeta(RadioMetaIdx) ? (int)radio.GetMeta(RadioMetaIdx) : 0;
        var tracks = RadioPlaylist();
        if (tracks.Count == 0 || cur >= tracks.Count)
        {
            radio.SetMeta(RadioMetaIdx, 0);
            if (pl != null && pl.Playing) pl.Stop();
            return 0;
        }
        int next = cur + 1;
        var (file, db) = tracks[next - 1];
        if (pl == null)
        {
            var sp = _a.Spatial;
            pl = new AudioStreamPlayer3D
            {
                Name = RadioNodeName, Bus = BusOr(_a.Music.Bus), UnitSize = sp.UnitSize, MaxDistance = 24f,
                AttenuationFilterCutoffHz = sp.LowPassHz, AttenuationFilterDb = sp.LowPassDb,
            };
            radio.AddChild(pl);
        }
        pl.Stream = Load(file, true);
        pl.VolumeDb = db - 2f;
        radio.SetMeta(RadioMetaIdx, next);
        if (!Muted && pl.Stream != null) pl.Play();
        return next;
    }
}
