using System.Text.Json;
using Kabarma.Sim;
using Xunit;

namespace Kabarma.Sim.Tests;

/// <summary>
/// Gercek kemer yuvalari, konumlu canta, surukle-birak (tasima / birlestirme / yer degistirme),
/// Shift+tik hizli aktarim (kemer ve Sandik), eski kayit gocu ve dunyaya yere atma / toplama sinamalari.
/// </summary>
public class InventoryBeltDropTests
{
    static GameData Data() => TestData.Load();
    static SaveRegistry Registry(GameState s) => new SaveRegistry().AddRange(s.SaveSections());

    [Fact]
    public void Belt_holds_real_item_stacks_without_duplicating_in_backpack()
    {
        var s = new GameState(Data());
        // Baslangictaki Ocak (elde tutulabilir) kemer yuvasindadir, cantada kopyasi yoktur.
        int ocakBelt = s.Belt.SlotOf("ocak");
        Assert.True(ocakBelt >= 2);
        Assert.Equal(("ocak", 1, Inventory.BaseStars), s.Belt.StackAt(ocakBelt));
        Assert.Equal(1, s.Backpack.Count("ocak"));
        for (int i = 0; i < s.Backpack.Slots; i++)
            Assert.NotEqual("ocak", s.Backpack.SlotAt(i)?.id);

        // Odun cantaya girer; surukleyip kemer yuvasina koyunca cantadaki yuva bosalir, toplam adet sabit kalir.
        s.Backpack.Add("wood", 12);
        int woodBefore = s.Backpack.Count("wood");
        int bagSlot = Enumerable.Range(0, s.Backpack.Slots).First(i => s.Backpack.SlotAt(i)?.id == "wood");
        Assert.True(s.Belt.MoveSlot(false, bagSlot, true, 5));
        Assert.Null(s.Backpack.SlotAt(bagSlot));
        Assert.Equal("wood", s.Belt.StackAt(5)?.id);
        Assert.Equal(woodBefore, s.Backpack.Count("wood"));

        // Kemerdeki odun uretim/tuketimde eksiksiz kullanilir.
        Assert.True(s.Backpack.Remove("wood", woodBefore));
        Assert.Equal(0, s.Backpack.Count("wood"));
        Assert.Null(s.Belt.StackAt(5));
    }

    [Fact]
    public void Drag_move_swap_and_merge_preserve_slot_indices_and_stars()
    {
        var s = new GameState(Data());
        int woodBase = s.Backpack.Count("wood");
        if (woodBase > 0) s.Backpack.Remove("wood", woodBase);

        s.Backpack.Add("wood", 30);
        int src = Enumerable.Range(0, s.Backpack.Slots).First(i => s.Backpack.SlotAt(i)?.id == "wood");
        int dst = s.Backpack.Slots - 1;
        // Canta icinde bos yuvaya surukle: konum korunur.
        Assert.True(s.Belt.MoveSlot(false, src, false, dst));
        Assert.Null(s.Backpack.SlotAt(src));
        Assert.Equal(("wood", 30, 1), s.Backpack.SlotAt(dst));

        // Baska yuvaya ek yigin olustur (kemere at, cantaya yeni ekle), sonra ayni kimlik+yildiz birlestir (50 siniri).
        Assert.True(s.Belt.MoveSlot(false, dst, true, 6));
        s.Backpack.Add("wood", 35); // 20'si kemerdeki 30'a birlesip 50 olur, 15'i cantaya gider!
        Assert.Equal(65, s.Backpack.Count("wood"));
        Assert.Equal(("wood", 50, 1), s.Belt.StackAt(6));

        // Baska kalite (★3 salgam) ile ★1 salgam birlesmez, yer degistirir.
        s.Backpack.Add("turnip", 4, 1);
        s.Backpack.Add("turnip", 3, 3);
        int t1 = Enumerable.Range(0, s.Backpack.Slots).First(i => s.Backpack.SlotAt(i) is { id: "turnip", stars: 1 });
        int t3 = Enumerable.Range(0, s.Backpack.Slots).First(i => s.Backpack.SlotAt(i) is { id: "turnip", stars: 3 });
        Assert.True(s.Belt.MoveSlot(false, t1, false, t3));
        Assert.Equal(("turnip", 3, 3), s.Backpack.SlotAt(t1));
        Assert.Equal(("turnip", 4, 1), s.Backpack.SlotAt(t3));
    }

    [Fact]
    public void Shift_click_quick_moves_between_bag_belt_and_chest()
    {
        var d = Data();
        var s = new GameState(d);
        s.Backpack.Add("stone", 18);
        int stoneBag = Enumerable.Range(0, s.Backpack.Slots).First(i => s.Backpack.SlotAt(i)?.id == "stone");
        // Canta -> Kemer
        Assert.True(s.Belt.QuickMove(false, stoneBag));
        Assert.Null(s.Backpack.SlotAt(stoneBag));
        int stoneBelt = s.Belt.SlotOf("stone");
        Assert.True(stoneBelt >= 0);
        Assert.Equal(18, s.Belt.StackAt(stoneBelt)?.count);

        // Kemer -> Canta
        Assert.True(s.Belt.QuickMove(true, stoneBelt));
        Assert.Null(s.Belt.StackAt(stoneBelt));
        Assert.Equal(18, s.Backpack.Count("stone"));

        // Canta -> Sandik
        var chest = new Inventory(20, d.Tool.StackOf);
        int bagIdx = Enumerable.Range(0, s.Backpack.Slots).First(i => s.Backpack.SlotAt(i)?.id == "stone");
        int moved = s.Belt.QuickMoveTo(false, bagIdx, chest);
        Assert.Equal(18, moved);
        Assert.Equal(0, s.Backpack.Count("stone"));
        Assert.Equal(18, chest.Count("stone"));

        // Alet Sandiga gitmez, kemerden cikmaz.
        Assert.Equal(0, s.Belt.QuickMoveTo(true, 0, chest));
        Assert.False(s.Belt.QuickMove(true, 0));
        Assert.False(s.Belt.MoveSlot(true, 0, false, 0));
        Assert.Equal("capa", s.Belt.At(0));
    }

    [Fact]
    public void Drop_item_protects_tools_spawns_world_drop_pickups_and_saves_cleanly()
    {
        var d = Data();
        var a = new GameState(d);
        // Kalici aletler (capa, insa_plani) yere atilamaz.
        Assert.Equal(DropResult.ProtectedTool, a.Drops.TryDropFromSlot(a.Backpack, a.Belt, true, 0, false, a.Ids, 1, 0, 2, out var blocked));
        Assert.Null(blocked);
        Assert.Equal(DropResult.ProtectedTool, a.Drops.TryDropFromSlot(a.Backpack, a.Belt, true, 1, false, a.Ids, 1, 0, 2, out _));
        Assert.Empty(a.Drops.All);

        // Normal yigindan once 1 adet (Shift+X), sonra kalanini yere at.
        a.Backpack.Add("stone", 10);
        int stoneSlot = Enumerable.Range(0, a.Backpack.Slots).First(i => a.Backpack.SlotAt(i)?.id == "stone");
        Assert.Equal(DropResult.Ok, a.Drops.TryDropFromSlot(a.Backpack, a.Belt, false, stoneSlot, true, a.Ids, 3f, 0.5f, -4f, out var one));
        Assert.NotNull(one);
        Assert.Equal(1, one!.Count);
        Assert.Equal(9, a.Backpack.Count("stone"));

        Assert.Equal(DropResult.Ok, a.Drops.TryDropFromSlot(a.Backpack, a.Belt, false, stoneSlot, false, a.Ids, 3.5f, 0.5f, -4f, out var rest));
        Assert.NotNull(rest);
        Assert.Equal(9, rest!.Count);
        Assert.Equal(0, a.Backpack.Count("stone"));
        Assert.Equal(2, a.Drops.All.Count);

        // Kayit gidis-donus: yere atilan esyalar bayt-esit korunur ve sessiz yuklenir.
        var g = Registry(a).Capture(SaveScope.World, a.Manifest("drop"));
        var b = new GameState(d);
        int dropEvents = 0;
        b.Drops.Changed += () => dropEvents++;
        Registry(b).Restore(SaveCodec.Decode(SaveCodec.Encode(g)));
        Assert.Equal(0, dropEvents);
        Assert.Equal(2, b.Drops.All.Count);
        var g2 = Registry(b).Capture(SaveScope.World, b.Manifest("drop"));
        Assert.Equal(g.Sections["world.drops"].Data, g2.Sections["world.drops"].Data);

        // Yerden geri toplama (TryPickup): adet tam doner, yerdeki dugum temizlenir.
        int got1 = b.Drops.TryPickup(one.Id, b.Backpack);
        int got2 = b.Drops.TryPickup(rest.Id, b.Backpack);
        Assert.Equal(1, got1);
        Assert.Equal(9, got2);
        Assert.Equal(10, b.Backpack.Count("stone"));
        Assert.Empty(b.Drops.All);
    }

    [Fact]
    public void Legacy_save_without_belt_stacks_migrates_without_item_loss_or_duplication()
    {
        var d = Data();
        var s = new GameState(d);
        var g = Registry(s).Capture(SaveScope.World, s.Manifest("legacy"));

        // Eski surum PackSave: BeltStacks == null, Slot == -1, kemerdeki esyalar Backpack listesinde duruyordu.
        var legacyPacks = new PacksSave
        {
            Players = new()
            {
                new PackSave
                {
                    Player = GameState.LocalPlayer,
                    Backpack = new()
                    {
                        new StackSave { Id = "ocak", Count = 1, Stars = 1 },
                        new StackSave { Id = "mesale", Count = 3, Stars = 1 },
                        new StackSave { Id = "wood", Count = 25, Stars = 1 },
                        new StackSave { Id = "turnip", Count = 4, Stars = 3 },
                    },
                    Belt = new() { "capa", "insa_plani", "ocak", "mesale", null, null, null, null },
                    BeltStacks = null, // eski kayit!
                    BeltSelected = 3,
                    TankLiters = 5f,
                },
            },
        };
        g.Sections["player.pack"] = new SaveBlob
        {
            Version = 1,
            Data = JsonSerializer.SerializeToUtf8Bytes(legacyPacks, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
        };

        var loaded = new GameState(d);
        Registry(loaded).Restore(g);

        Assert.Equal("capa", loaded.Belt.At(0));
        Assert.Equal("insa_plani", loaded.Belt.At(1));
        Assert.Equal(("ocak", 1, 1), loaded.Belt.StackAt(2));
        Assert.Equal(("mesale", 3, 1), loaded.Belt.StackAt(3));
        Assert.Equal(3, loaded.Belt.Selected);
        Assert.Equal("mesale", loaded.Belt.Held);
        // Ciftleme veya kayip yok!
        Assert.Equal(1, loaded.Backpack.Count("ocak"));
        Assert.Equal(3, loaded.Backpack.Count("mesale"));
        Assert.Equal(25, loaded.Backpack.Count("wood"));
        Assert.Equal(4, loaded.Backpack.Count("turnip", 3));
        // Yeni kayitla tekrar kaydedilince bayt-esit gidis-donus.
        var fresh = Registry(loaded).Capture(SaveScope.World, loaded.Manifest("migrated"));
        var again = new GameState(d);
        Registry(again).Restore(fresh);
        var fresh2 = Registry(again).Capture(SaveScope.World, again.Manifest("migrated"));
        Assert.Equal(fresh.Sections["player.pack"].Data, fresh2.Sections["player.pack"].Data);
    }
}
