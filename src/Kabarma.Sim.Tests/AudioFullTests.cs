using Kabarma.Sim;
using Xunit;

namespace Kabarma.Sim.Tests;

/// <summary>Tam ses listesi (ses.json, ses akisi 1 Aralik 2026): yonlendirmeler, efekt sesleri, yaratik rolleri, muzik durumlari.</summary>
public class AudioFullTests
{
    static GameData D => TestData.Load();

    [Fact]
    public void Full_list_does_not_shadow_M1_sounds_and_ids_are_unique()
    {
        var a = D.Audio;
        Assert.True(a.Full.Count >= 500, $"tam liste {a.Full.Count}");
        Assert.Equal(a.Full.Count, a.Full.Select(s => s.Id).Distinct().Count());
        var m1 = a.Sounds.Select(s => s.Id).Concat(a.Sounds.Where(s => s.M0 != null).Select(s => s.M0!)).ToHashSet();
        Assert.Empty(a.Full.Where(s => m1.Contains(s.Id)).Select(s => s.Id));
        Assert.All(a.Full, s => Assert.True(s.Variants >= 3 && !string.IsNullOrEmpty(s.Bus), s.Id));
    }

    [Fact]
    public void Every_route_vfx_and_surface_target_is_a_known_sound()
    {
        var a = D.Audio;
        foreach (var (key, cands) in a.Routes)
        {
            Assert.Equal(3, key.Split(':').Length);
            Assert.NotEmpty(cands);
            foreach (var c in cands)
                Assert.True(c == "@vfx" || c == "-" || a.Find(c) != null, $"{key} -> {c}");
        }
        foreach (var (fx, id) in a.Vfx) Assert.True(a.Find(id) != null, $"vfx {fx} -> {id}");
        foreach (var (b, id) in a.Surfaces) Assert.True(a.Find(id) != null, $"zemin {b} -> {id}");
        Assert.Contains("ui_red", a.RouteFor("Hud.Menu.cs", "ActivateMenu", "hit")!);
        Assert.Contains("ui_tik", a.RouteFor("Hud.Craft.cs", "CraftPress", "place")!);
        Assert.Null(a.RouteFor("Hud.Craft.cs", "CraftPress", "levelup"));
    }

    [Fact]
    public void Every_creature_Ata_and_Azman_has_its_sounds()
    {
        var d = D;
        var a = d.Audio;
        foreach (var c in d.Creatures.Creatures)
            foreach (var role in a.Wild.Values.Distinct())
                Assert.True(a.Find($"{c.Id}_{role}") != null || (c.Id == "zipzip" && role == "aci"), $"{c.Id}_{role}");
        foreach (var ata in d.Atalar.Atalar)
            foreach (var r in new[] { "evre", "yenilgi" }) Assert.NotNull(a.Find($"{ata.Id}_{r}"));
        foreach (var az in d.Azman.Azmanlar) Assert.NotNull(a.Find($"{az.Id}_yenilgi"));
    }

    [Fact]
    public void Music_states_cover_every_biome_and_Ata()
    {
        var d = D;
        var m = d.Audio.Music2;
        foreach (var b in d.Biomes.Biomes.Keys)
        {
            Assert.True(m.Day.ContainsKey(b), $"gunduz {b}");
            Assert.True(m.Night.ContainsKey(b), $"gece {b}");
        }
        foreach (var ata in d.Atalar.Atalar) Assert.True(m.Ata.ContainsKey(ata.Id), ata.Id);
        Assert.NotNull(m.Menu);
        Assert.NotNull(m.Dawn);
        Assert.NotNull(m.Base);
        Assert.True(m.Special.ContainsKey("holding_baskin"), "holding_baskin eksik");
        Assert.Equal(2, m.KabarmaSets.Count);
        Assert.All(m.KabarmaSets, ks =>
        {
            Assert.Equal(3, ks.Layers.Count);
            Assert.True(ks.Bpm > 0 && ks.BeatsPerBar > 0, ks.Id);
            Assert.All(ks.Layers, l => Assert.StartsWith("res://assets/audio/music/", l.File));
        });
        Assert.All(m.Day.Values.Concat(m.Night.Values).Concat(m.Ata.Values), t => Assert.StartsWith("res://assets/audio/music/", t.File));
    }

    [Fact]
    public void Holding_raid_music_hook_and_fight_priority_work()
    {
        var h = new HoldingState();
        var camp = new HoldingCamp { Id = 1, X = 100, Z = 100 };
        h.Camps.Add(camp);
        Assert.False(AudioMix.HoldingRaidActive(h, 0, 0, 50f));
        Assert.False(AudioMix.HoldingRaidActive(null, 0, 0, 50f));

        // Onlarin baskini: canli raid birimi varsa etkin; olunce biter.
        var raider = new HoldingUnit { Id = 1, Kind = "bekci", Job = "raid", Alive = true };
        camp.Units.Add(raider);
        Assert.True(AudioMix.HoldingRaidActive(h, 0, 0, 50f));
        raider.Alive = false;
        Assert.False(AudioMix.HoldingRaidActive(h, 0, 0, 50f));

        // Senin baskinin: gece Perde inikken (NightOpen) saldirilan kampa yakinken etkin, uzakta degil.
        h.NightOpen = true;
        camp.RaidedTonight = true;
        Assert.True(AudioMix.HoldingRaidActive(h, 110, 100, 50f));
        Assert.False(AudioMix.HoldingRaidActive(h, 0, 0, 50f));
        h.NightOpen = false;
        Assert.False(AudioMix.HoldingRaidActive(h, 110, 100, 50f));

        // Kiskirtma (gunduz kervan pususu / kamp catismasi)
        Assert.True(AudioMix.HoldingRaidActive(h, 0, 0, 50f, provoked: true));

        // Mudur dovusu
        h.Mudur = new MudurFight { CampId = 1, Defeated = false };
        Assert.True(AudioMix.HoldingRaidActive(h, 0, 0, 50f));
        h.Mudur.Defeated = true;
        Assert.False(AudioMix.HoldingRaidActive(h, 0, 0, 50f));

        // Oncelik: Ata > Mudur > Azman > Holding baskini > Kucuk Kabarma; dosyasi olmayan alttakine duser.
        bool All(string _) => true;
        Assert.Equal("ata:koca_pofuduk", AudioMix.ResolveFightKey("koca_pofuduk", true, true, true, true, All));
        Assert.Equal("special:holding_baskin", AudioMix.ResolveFightKey(null, true, true, true, true, All));
        Assert.Equal("special:azman", AudioMix.ResolveFightKey(null, true, false, true, true, All));
        Assert.Equal("special:holding_baskin", AudioMix.ResolveFightKey(null, false, false, true, true, All));
        Assert.Equal("special:kucuk_kabarma", AudioMix.ResolveFightKey(null, false, false, false, true, All));
        Assert.Null(AudioMix.ResolveFightKey(null, false, false, false, false, All));
        // Dosyasi olmayan holding_baskin sessizce Kucuk Kabarma'ya / M1'e duser.
        Assert.Equal("special:kucuk_kabarma", AudioMix.ResolveFightKey(null, false, false, true, true, k => k != "special:holding_baskin"));
        Assert.Null(AudioMix.ResolveFightKey(null, false, false, true, false, _ => false));
    }

    [Fact]
    public void Voice_keys_resolve_in_locale_table_and_voice_lang_maps_to_tr_or_en()
    {
        var a = D.Audio;
        Assert.True(a.VoiceKeys.Count >= 22, $"yalniz {a.VoiceKeys.Count} ses anahtari");
        var locDir = Path.Combine(AppContext.BaseDirectory, "locale");
        var t = new LocTable();
        foreach (var f in Directory.GetFiles(locDir, "*.loc").OrderBy(x => x))
            if (Path.GetFileName(f) != "languages.loc") t.AddCsv(File.ReadAllText(f), Path.GetFileName(f));
        foreach (var (locKey, voiceId) in a.VoiceKeys)
        {
            Assert.True(t.Has(locKey), $"voiceKeys: {locKey} ceviri tablosunda yok");
            Assert.Matches("^[a-z0-9_]+$", voiceId);
        }
        Assert.Equal("tr", AudioMix.VoiceLang("tr"));
        Assert.Equal("en", AudioMix.VoiceLang("en"));
        Assert.Equal("en", AudioMix.VoiceLang("de"));
        Assert.Equal("en", AudioMix.VoiceLang("ja"));
        Assert.Equal("tr", AudioMix.VoiceLang("", "tr"));
    }

    [Fact]
    public void Weather_cavern_lake_vehicle_and_radio_rules_work()
    {
        var m = D.Audio.Music2;
        Assert.Equal(6, m.Radio.Count);
        Assert.All(m.Radio, t => Assert.StartsWith("res://assets/audio/music/radyo_", t.File));

        // Hava ve Ata afet ortam katmani
        Assert.Null(AudioMix.WeatherAmbienceFor("ayaz_yaylasi", insideOyuk: true, "buz_tosunu", 2));
        Assert.Equal("hava_tipi", AudioMix.WeatherAmbienceFor("ayaz_yaylasi", false, "buz_tosunu", 1));
        Assert.Equal("hava_kum_firtinasi", AudioMix.WeatherAmbienceFor("kizil_kanyon", false, "ciyan_pasa", 1));
        Assert.Equal("hava_sis", AudioMix.WeatherAmbienceFor("sis_korusu", false, "boynuzlu_dede", 0));
        Assert.Equal("hava_kar", AudioMix.WeatherAmbienceFor("ayaz_yaylasi", false, null, -1));
        Assert.Equal("hava_ruzgarli", AudioMix.WeatherAmbienceFor("kizil_kanyon", false, null, -1));
        Assert.Equal("hava_maya_yagmuru", AudioMix.WeatherAmbienceFor("gobek", false, null, -1));
        Assert.Null(AudioMix.WeatherAmbienceFor("altin_cayir", false, null, -1));

        // Birincil ortam: Oyuk > gol kiyisi > biyom gunduz/gece > yedek
        Assert.Equal("oyuk_ortam", AudioMix.PrimaryAmbienceFor("altin_cayir", false, true, true, _ => true, "ortam_cayir_gunduz"));
        Assert.Equal("ortam_gol_kiyisi", AudioMix.PrimaryAmbienceFor("altin_cayir", false, false, true, _ => true, "ortam_cayir_gunduz"));
        Assert.Equal("ortam_sis_korusu_gece", AudioMix.PrimaryAmbienceFor("sis_korusu", true, false, false, _ => true, "ortam_cayir_gunduz"));
        Assert.Equal("ortam_cayir_gunduz", AudioMix.PrimaryAmbienceFor("sis_korusu", false, false, false, _ => false, "ortam_cayir_gunduz"));

        // Arac motoru: dururken rolanti, hizlaninca surus; dosyasi yoksa sessiz.
        var (idIdle, pIdle, _) = AudioMix.VehicleEngine("traktor", 0.05f, _ => true);
        var (idDrive, pDrive, _) = AudioMix.VehicleEngine("traktor", 0.9f, _ => true);
        Assert.Equal("traktor_rolanti", idIdle);
        Assert.Equal("traktor_surus", idDrive);
        Assert.True(pDrive > pIdle);
        Assert.Null(AudioMix.VehicleEngine("traktor", 0.5f, _ => false).SoundId);
    }
}
