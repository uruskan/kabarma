using System.Collections;
using System.Reflection;

namespace Kabarma.Sim;

/// <summary>
/// Veri metinlerinin yerellestirilmesi (TEKNIK 12; M6 dil). game/data/*.json icindeki gorunen metinler (ad, aciklama, baslik,
/// replik...) Turkce yazilir; Collect onlari kararli anahtarlarla toplar: <c>data.&lt;aile&gt;.&lt;yol&gt;.&lt;alan&gt;</c>
/// (listede ogenin Id'si, yoksa sirasi; sozlukte anahtari). Ceviriler game/locale/data_*.loc'ta. Apply bu alanlari secili dile
/// cevirir; ilk Apply Turkce asillari saklar, dil degisince asildan yeniden cevrilir. Ceviri yoksa Turkce kalir.
/// Godot katmani <see cref="GameData.Localize"/>'i kurar; Load her veri yuklemesinde kendisi cagirir. Sim testleri Turkce kosar.
/// </summary>
public static class DataLoc
{
    /// <summary>Gorunen metin alanlari (ozellik adi). Kimlik, model, renk, ses yolu gibi alanlar girmez.</summary>
    public static readonly HashSet<string> Fields = new(StringComparer.Ordinal)
    {
        "Name", "Text", "Description", "Desc", "Title", "Lines", "ChainText", "Goal", "OfferingName", "Hint", "Flavor", "Label", "Subtitle", "Summary",
    };

    /// <summary>Gorunen metni olmayan aileler (GameData ozellik adi): model, govde, ses, girdi, grafik, sunucu ayarlari.</summary>
    public static readonly HashSet<string> SkipFamilies = new(StringComparer.Ordinal)
    {
        "Assets", "AssetRegistry", "Bodies", "Audio", "Input", "Graphics", "Server", "Net", "Save", "Palette", "Tripo", "Steam",
    };

    public sealed record Entry(string Key, object Owner, PropertyInfo Prop, int Index, string Text);

    /// <summary>Verideki butun gorunen metinler, anahtarlariyla (Turkce, Apply'dan once cagrilmali ya da asillar kullanilir).</summary>
    public static List<Entry> Collect(GameData d)
    {
        var list = new List<Entry>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (var (prop, _) in GameData.Sources)
        {
            if (SkipFamilies.Contains(prop.Name)) continue;
            Walk(prop.GetValue(d), "data." + Lower(prop.Name), list, seen, 0);
        }
        return list;
    }

    static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    static bool Leaf(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal);

    /// <summary>Gorunen metin mi: harf var ve kimlige (kucuk harf, rakam, alt cizgi) benzemiyor.</summary>
    static bool HasLetter(string s)
    {
        bool letter = false, id = true;
        foreach (var c in s) { if (char.IsLetter(c)) letter = true; if (!(c is >= 'a' and <= 'z' || c is >= '0' and <= '9' || c == '_')) id = false; }
        return letter && !id;
    }

    static void Walk(object? o, string path, List<Entry> list, HashSet<object> seen, int depth)
    {
        if (o == null || depth > 12 || Leaf(o.GetType()) || !seen.Add(o)) return;
        if (o is IDictionary dict)
        {
            foreach (DictionaryEntry kv in dict) Walk(kv.Value, path + "." + kv.Key, list, seen, depth + 1);
            return;
        }
        if (o is IEnumerable seq)
        {
            int i = 0;
            foreach (var el in seq)
            {
                string? id = el?.GetType().GetProperty("Id", BindingFlags.Public | BindingFlags.Instance)?.GetValue(el) as string;
                Walk(el, path + "." + (string.IsNullOrEmpty(id) ? i.ToString() : id), list, seen, depth + 1);
                i++;
            }
            return;
        }
        foreach (var p in o.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (p.GetIndexParameters().Length > 0 || !p.CanRead || !p.CanWrite || p.SetMethod?.IsPublic != true) continue;
            var key = path + "." + Lower(p.Name);
            if (Fields.Contains(p.Name))
            {
                if (p.PropertyType == typeof(string))
                {
                    if (p.GetValue(o) is string s && HasLetter(s)) list.Add(new Entry(key, o, p, -1, s));
                    continue;
                }
                if (p.GetValue(o) is List<string> lines)
                {
                    for (int i = 0; i < lines.Count; i++) if (HasLetter(lines[i])) list.Add(new Entry(key + "." + i, o, p, i, lines[i]));
                    continue;
                }
            }
            if (Leaf(p.PropertyType)) continue;
            Walk(p.GetValue(o), key, list, seen, depth + 1);
        }
    }

    /// <summary>
    /// Metinleri cevirir: translate(anahtar) null ya da bos donerse Turkce asil kalir. Asillar GameData uzerinde saklanir; ayni veri
    /// dil degisince yeniden cevrilebilir.
    /// </summary>
    public static int Apply(GameData d, Func<string, string, string?> translate)
    {
        d.LocEntries ??= Collect(d);
        int n = 0;
        foreach (var e in d.LocEntries)
        {
            var t = translate(e.Key, e.Text);
            var text = string.IsNullOrEmpty(t) ? e.Text : t;
            if (e.Index < 0) e.Prop.SetValue(e.Owner, text);
            else if (e.Prop.GetValue(e.Owner) is List<string> l && e.Index < l.Count) l[e.Index] = text;
            if (!ReferenceEquals(text, e.Text)) n++;
        }
        return n;
    }
}

public sealed partial class GameData
{
    /// <summary>Godot katmani kurar (Loc): (anahtar, Turkce asil) secili dile cevirir; yoksa ya da tablo Turkcesi eskiyse null. Null iken veri Turkce kalir.</summary>
    public static Func<string, string, string?>? Localize { get; set; }

    /// <summary>Her Load sonunda (Godot: dil degisince yeniden cevirmek icin yuklenen veriyi izler).</summary>
    public static Action<GameData>? Loaded { get; set; }

    /// <summary>Turkce asillar (ilk DataLoc.Apply'da toplanir).</summary>
    internal List<DataLoc.Entry>? LocEntries { get; set; }
}
