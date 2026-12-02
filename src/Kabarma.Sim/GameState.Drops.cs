namespace Kabarma.Sim;

public sealed class DropsSave
{
    public List<DroppedItem> Items { get; set; } = new();
}

public sealed partial class GameState
{
    DroppedItems? _drops;
    /// <summary>Yere atilmis esyalar (envanterden atma, dunyadan E ile toplama, kayit ve ortak oyun).</summary>
    public DroppedItems Drops => _drops ??= new DroppedItems();

    [SaveSection("world.drops", 1, Order = SaveOrder.State + 5, Covers = new[] { nameof(Drops) })]
    DropsSave DropsSection
    {
        get => new()
        {
            Items = Drops.All.OrderBy(d => d.Id).Select(d => new DroppedItem
            {
                Id = d.Id,
                ItemId = d.ItemId,
                Count = d.Count,
                Stars = d.Stars,
                X = d.X,
                Y = d.Y,
                Z = d.Z,
            }).ToList(),
        };
        set => Drops.Load(value?.Items, Ids);
    }
}
