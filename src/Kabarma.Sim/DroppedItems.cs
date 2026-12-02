namespace Kabarma.Sim;

/// <summary>Dunyaya yere atilmis esya yigini (TEKNIK 9.1: duz, serilestirilebilir, kalici kimlikli).</summary>
public sealed class DroppedItem
{
    public ulong Id { get; set; }
    public string ItemId { get; set; } = "";
    public int Count { get; set; }
    public int Stars { get; set; } = Inventory.BaseStars;
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
}

public enum DropResult { Ok, Empty, ProtectedTool }

/// <summary>
/// Dunyaya yere atilan esyalar (Sim kurali): yere birakma (alet korumali), yerden alma (kismi alma destekli),
/// kayit / ortak oyun esitlemesi icin duz liste.
/// </summary>
public sealed class DroppedItems
{
    readonly List<DroppedItem> _items = new();
    public IReadOnlyList<DroppedItem> All => _items;
    public event Action? Changed;

    public DroppedItem? Find(ulong id) => _items.FirstOrDefault(x => x.Id == id);

    public DroppedItem Spawn(EntityIds ids, string itemId, int count, int stars, float x, float y, float z)
    {
        var d = new DroppedItem
        {
            Id = ids.New(),
            ItemId = itemId,
            Count = Math.Max(1, count),
            Stars = Math.Max(Inventory.BaseStars, stars),
            X = x,
            Y = y,
            Z = z,
        };
        _items.Add(d);
        Changed?.Invoke();
        return d;
    }

    /// <summary>
    /// Envanter ya da kemer yuvasindan yere atar. Kalici aletleri (Capa, Insa Plani) korur.
    /// single == true ise yalniz 1 adet, false ise butun yigin atilir.
    /// </summary>
    public DropResult TryDropFromSlot(Inventory backpack, Belt belt, bool fromBelt, int slot, bool single,
        EntityIds ids, float x, float y, float z, out DroppedItem? spawned)
    {
        spawned = null;
        var cell = fromBelt ? belt.StackAt(slot) : backpack.SlotAt(slot);
        if (cell is not { } c || c.count <= 0) return DropResult.Empty;
        if (belt.IsTool(c.id)) return DropResult.ProtectedTool;
        int want = single ? 1 : c.count;
        if (!belt.TakeFromSlot(fromBelt, slot, want, out var taken)) return DropResult.Empty;
        spawned = Spawn(ids, taken.id, taken.count, taken.stars, x, y, z);
        return DropResult.Ok;
    }

    /// <summary>Yerdeki esyayi oyuncunun cantasina/kemerine alir (yer yetmezse kismi alir). Donen: alinan adet.</summary>
    public int TryPickup(ulong id, Inventory target)
    {
        var item = Find(id);
        if (item == null) return 0;
        int got = target.Add(item.ItemId, item.Count, item.Stars);
        if (got <= 0) return 0;
        item.Count -= got;
        if (item.Count <= 0) _items.Remove(item);
        Changed?.Invoke();
        return got;
    }

    /// <summary>Kayit ya da ortak oyun bolumunden sessiz yukleme (Changed yaymaz).</summary>
    public void Load(IEnumerable<DroppedItem>? items, EntityIds? ids = null)
    {
        _items.Clear();
        if (items == null) return;
        foreach (var d in items)
        {
            if (string.IsNullOrEmpty(d.ItemId) || d.Count <= 0) continue;
            ids?.Seen(d.Id);
            _items.Add(new DroppedItem
            {
                Id = d.Id,
                ItemId = d.ItemId,
                Count = d.Count,
                Stars = Math.Max(Inventory.BaseStars, d.Stars),
                X = d.X,
                Y = d.Y,
                Z = d.Z,
            });
        }
    }
}
