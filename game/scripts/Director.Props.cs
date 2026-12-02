using Godot;
using Kabarma.Sim;

namespace Kabarma.Game;

/// <summary>
/// Director, kalan yerlestirilebilirler (M4 kale; ICERIK §10.2): hizmet parcalarinin E davranisi. Borsa Tahtasi, Katalog
/// Terminali ve Tohum Carki rampa panelindeki terminalleri (Director.EconomyMarket.cs) kendi yanindan acar; Is Emri Panosu
/// Defter'in is emirleri sayfasini; Harita Masasi harita sayfasini; Gardirop ve Tablo gibi parcalarin isi sonraki akislarda
/// (dolap: kozmetik) ve simdilik bilgi satiri verir. Depo (slots), yatak (spawn) ve isik (lightRange) zaten veriden.
/// </summary>
public partial class Director
{
    /// <summary>E ile ozel arayuz veya etkilesim acan hizmet parcalari (sus esyasi sandik/istasyon E'sini calmasin).</summary>
    public static bool IsServiceProp(string id) => id is "borsa_tahtasi" or "katalog_terminali" or "tohum_carki"
        or "is_emri_panosu" or "harita_masasi" or "gardirop" or "radyo" or "saat";

    /// <summary>E: menzildeki Furniture bir hizmet parcasiysa kendi arayuzunu acar. Isledi ise true.</summary>
    public bool InteractProp(Furniture f)
    {
        switch (f.Def.Id)
        {
            case "borsa_tahtasi": OpenBorsaMenu(); return true;
            case "katalog_terminali": OpenCatalogMenu(); return true;
            case "tohum_carki": OpenWheelMenu(); return true;
            case "is_emri_panosu": Hud.OpenInventory(1); return true; // Defter: is emirleri
            case "harita_masasi": if (MapPanel != null && !MapPanel.Open) MapPanel.Toggle(); return true;
            case "gardirop": OpenWardrobe(); return true;
            case "radyo":
                int st = Sfx.ToggleRadio(f);
                Hud.Hint(st > 0 ? $"{Loc.T("dir.hint_radio")} · #{st}" : Loc.T("power.off"), 1.8f);
                return true;
            case "saat": Hud.Hint(Loc.T("dir.hint_clock", State.Calendar.Day), 1.8f); return true;
        }
        return false;
    }
}
