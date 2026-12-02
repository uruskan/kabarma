namespace Kabarma.Sim;

/// <summary>Tohumlu, belirlenimci rastgele sayi (xorshift). Ayni tohum ayni oyunu verir.</summary>
public sealed class Rng
{
    ulong _s;
    public Rng(ulong seed)
    {
        // SplitMix64 karistirma: kucuk tohumlar (1, 42, 4417) ilk NextU64() cektiginde ust bitleri sifir birakmaz.
        ulong z = seed + 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        _s = z == 0 ? 0x9E3779B97F4A7C15UL : z;
    }
    /// <summary>Ic durum (kayit, TEKNIK 9.1): ayni durum ayni diziyi surdurur.</summary>
    public ulong State { get => _s; set => _s = value == 0 ? 0x9E3779B97F4A7C15UL : value; }
    public ulong NextU64() { _s ^= _s << 13; _s ^= _s >> 7; _s ^= _s << 17; return _s; }
    public float NextFloat() => (NextU64() >> 40) / (float)(1UL << 24);
    public int Range(int minInclusive, int maxExclusive) =>
        minInclusive + (int)(NextU64() % (ulong)Math.Max(1, maxExclusive - minInclusive));
    public float Range(float min, float max) => min + NextFloat() * (max - min);
    public bool Chance(float p) => NextFloat() < p;
}

/// <summary>
/// Esya yuvalari: sirt cantasi, Sandik, El Arabasi, kargo kasasi. Sabit yuva sayisi, esya basina yigin siniri
/// (GDD 5: kaynak 50, ara urun 20, yemek 10; ToolFile.StackOf).
/// Her yuva kaliteyi (★1-3, GDD 8 hasat, GDD 13 fiyat) tasir: yalniz ayni kimlik ve ayni ★ ust uste biner.
/// Kalitesi olmayan esya ★1'dir. Count ve Remove butun kaliteleri kapsar; harcama once dusuk ★'dan.
/// </summary>
public sealed partial class Inventory
{
    /// <summary>Kalitesi belirtilmeyen esya (kaynak, ara urun, yemek): ★1.</summary>
    public const int BaseStars = 1;

    readonly (string id, int count, int stars)?[] _cells;
    readonly Func<string, int> _stackOf;
    internal Belt? LinkedBelt { get; set; }
    public int Slots { get; }
    /// <summary>Canta + bagli kemer (alet disi) toplam yuva sigasi.</summary>
    public int TotalSlots => Slots + (LinkedBelt?.ItemCapacity ?? 0);
    /// <summary>Varsayilan (kaynak) yigin boyu.</summary>
    public int StackSize { get; }
    public event Action<string, int>? Changed;

    public Inventory(int slots, int stackSize) : this(slots, _ => stackSize) { StackSize = stackSize; }

    public Inventory(int slots, Func<string, int> stackOf)
    {
        Slots = slots;
        _cells = new (string id, int count, int stars)?[slots];
        _stackOf = stackOf;
        StackSize = stackOf("");
    }

    public int StackOf(string id) => Math.Max(1, _stackOf(id));

    /// <summary>Cantanin i. yuvasindaki yigin (konumlu; bos ise null). Kemer yuvalari Belt.StackAt ile okunur.</summary>
    public (string id, int count, int stars)? SlotAt(int index) => index >= 0 && index < Slots ? _cells[index] : null;

    internal void SetSlotDirect(int index, (string id, int count, int stars)? cell)
    {
        if (index >= 0 && index < Slots) _cells[index] = cell;
    }

    internal void NotifyChanged(string id) => Changed?.Invoke(id, Count(id));

    /// <summary>Yalnizca cantanin kendi dolu yuvalari (kayit icin konumla).</summary>
    public IEnumerable<(int slot, string id, int count, int stars)> OwnStacksWithSlots()
    {
        for (int i = 0; i < Slots; i++)
            if (_cells[i] is { } c) yield return (i, c.id, c.count, c.stars);
    }

    /// <summary>Yuvalar (kimlik, adet); bagli kemerdeki alet disi esyalari da kapsar. Kalite icin <see cref="Stacks"/>.</summary>
    public IReadOnlyList<(string id, int count)> Contents => Stacks.Select(s => (s.id, s.count)).ToList();

    /// <summary>Yuvalar kaliteyle (kimlik, adet, ★); bagli kemerdeki alet disi yiginlari da kapsar.</summary>
    public IReadOnlyList<(string id, int count, int stars)> Stacks
    {
        get
        {
            var list = new List<(string id, int count, int stars)>(Slots + Belt.Slots);
            for (int i = 0; i < Slots; i++)
                if (_cells[i] is { } c) list.Add(c);
            if (LinkedBelt != null) LinkedBelt.AppendItemStacks(list);
            return list;
        }
    }

    /// <summary>Cantanin kendi dolu yuva sayisi (0..Slots).</summary>
    public int UsedSlots
    {
        get
        {
            int n = 0;
            for (int i = 0; i < Slots; i++) if (_cells[i].HasValue) n++;
            return n;
        }
    }

    public bool IsEmpty => UsedSlots == 0 && (LinkedBelt == null || !LinkedBelt.HasNonToolItems);

    static int Norm(int stars) => Math.Max(BaseStars, stars);

    /// <summary>Kayittan yuvalari aynen (sira dahil) yerine koyar; olay yaymaz (TEKNIK 9.1 sessiz yukleme).</summary>
    public void Load(IEnumerable<(string id, int count, int stars)> stacks)
    {
        Array.Clear(_cells);
        int i = 0;
        foreach (var (id, count, stars) in stacks)
            if (!string.IsNullOrEmpty(id) && count > 0 && i < Slots) _cells[i++] = (id, count, Norm(stars));
    }

    /// <summary>Kayittan konumlu yuvalari yerine koyar; slot &lt; 0 olan eski kayitlar sirayla yerlesir. Olay yaymaz.</summary>
    public void LoadSlotted(IEnumerable<(int slot, string id, int count, int stars)> stacks)
    {
        Array.Clear(_cells);
        var unslotted = new List<(string id, int count, int stars)>();
        foreach (var (slot, id, count, stars) in stacks)
        {
            if (string.IsNullOrEmpty(id) || count <= 0) continue;
            if (slot >= 0 && slot < Slots && !_cells[slot].HasValue) _cells[slot] = (id, count, Norm(stars));
            else unslotted.Add((id, count, Norm(stars)));
        }
        int next = 0;
        foreach (var s in unslotted)
        {
            while (next < Slots && _cells[next].HasValue) next++;
            if (next >= Slots) break;
            _cells[next++] = s;
        }
    }

    /// <summary>Butun kaliteler (canta + bagli kemerdeki alet disi esyalar).</summary>
    public int Count(string id)
    {
        int sum = 0;
        for (int i = 0; i < Slots; i++)
            if (_cells[i] is { } c && c.id == id) sum += c.count;
        if (LinkedBelt != null) sum += LinkedBelt.CountItem(id);
        return sum;
    }

    /// <summary>Yalniz bu kalite (canta + bagli kemer).</summary>
    public int Count(string id, int stars)
    {
        stars = Norm(stars);
        int sum = 0;
        for (int i = 0; i < Slots; i++)
            if (_cells[i] is { } c && c.id == id && c.stars == stars) sum += c.count;
        if (LinkedBelt != null) sum += LinkedBelt.CountItem(id, stars);
        return sum;
    }

    /// <summary>Bu esyadan ve bu kaliteden kac tane daha sigar (bos yuvalar ve ayni ★'li yarim yiginlar).</summary>
    public int Room(string id, int stars = BaseStars)
    {
        int stack = StackOf(id);
        stars = Norm(stars);
        int room = 0;
        for (int i = 0; i < Slots; i++)
        {
            if (_cells[i] is not { } c) room += stack;
            else if (c.id == id && c.stars == stars) room += stack - Math.Min(stack, c.count);
        }
        if (LinkedBelt != null) room += LinkedBelt.RoomFor(id, stars, stack);
        return room;
    }

    /// <returns>Gercekten eklenen adet; canta dolarsa artan kismi disarida kalir.</returns>
    public int Add(string id, int amount) => Add(id, amount, BaseStars);

    /// <summary>Kaliteyle ekler (hasat ★1-3): yalniz ayni kimlik ve ayni ★'li yigina biner.</summary>
    /// <returns>Gercekten eklenen adet.</returns>
    public int Add(string id, int amount, int stars)
    {
        if (amount <= 0 || string.IsNullOrEmpty(id)) return 0;
        stars = Norm(stars);
        int left = amount;
        int stack = StackOf(id);
        bool auto = LinkedBelt != null && LinkedBelt.IsAuto(id);
        if (auto)
        {
            left = LinkedBelt!.MergeExisting(id, left, stars, stack);
            left = MergeOwnExisting(id, left, stars, stack);
            left = LinkedBelt.FillEmpty(id, left, stars, stack);
            left = FillOwnEmpty(id, left, stars, stack);
        }
        else
        {
            left = MergeOwnExisting(id, left, stars, stack);
            if (LinkedBelt != null && left > 0) left = LinkedBelt.MergeExisting(id, left, stars, stack);
            left = FillOwnEmpty(id, left, stars, stack);
        }
        int added = amount - left;
        if (added > 0) Changed?.Invoke(id, Count(id));
        return added;
    }

    internal int MergeOwnExisting(string id, int left, int stars, int stack)
    {
        for (int i = 0; i < Slots && left > 0; i++)
        {
            if (_cells[i] is not { } c || c.id != id || c.stars != stars || c.count >= stack) continue;
            int put = Math.Min(left, stack - c.count);
            _cells[i] = (id, c.count + put, stars);
            left -= put;
        }
        return left;
    }

    internal int FillOwnEmpty(string id, int left, int stars, int stack)
    {
        for (int i = 0; i < Slots && left > 0; i++)
        {
            if (_cells[i].HasValue) continue;
            int put = Math.Min(left, stack);
            _cells[i] = (id, put, stars);
            left -= put;
        }
        return left;
    }

    /// <summary>Butun kalitelerden dusurur, once dusuk ★ (tarif ve yakit iyi mali sonra harcar).</summary>
    public bool Remove(string id, int amount)
    {
        if (amount <= 0) return true;
        if (Count(id) < amount) return false;
        TakeLowFirst(id, amount);
        Changed?.Invoke(id, Count(id));
        return true;
    }

    /// <summary>Yalniz bu kaliteden dusurur.</summary>
    public bool Remove(string id, int amount, int stars)
    {
        if (amount <= 0) return true;
        stars = Norm(stars);
        if (Count(id, stars) < amount) return false;
        int left = TakeOwn(id, amount, stars);
        if (left > 0 && LinkedBelt != null) LinkedBelt.TakeItem(id, left, stars);
        Changed?.Invoke(id, Count(id));
        return true;
    }

    int TakeOwn(string id, int left, int stars)
    {
        for (int i = Slots - 1; i >= 0 && left > 0; i--)
        {
            if (_cells[i] is not { } c || c.id != id || c.stars != stars) continue;
            int take = Math.Min(left, c.count);
            left -= take;
            _cells[i] = c.count - take == 0 ? null : (id, c.count - take, stars);
        }
        return left;
    }

    /// <summary>Dusuk ★'dan baslayarak alir (once cantadan, eksigi bagli kemerden; yeterli oldugu denetlenmis olmali).</summary>
    void TakeLowFirst(string id, int amount)
    {
        int left = amount;
        var starLevels = Stacks.Where(s => s.id == id).Select(s => s.stars).Distinct().OrderBy(x => x).ToList();
        foreach (int stars in starLevels)
        {
            left = TakeOwn(id, left, stars);
            if (left > 0 && LinkedBelt != null) left = LinkedBelt.TakeItem(id, left, stars);
            if (left <= 0) break;
        }
    }

    /// <summary>
    /// Bu esyadan en fazla <paramref name="amount"/> adedi baska bir yuva kumesine tasir (Sandik, araba, kasa), kaliteyi koruyarak;
    /// once dusuk ★. Hedefte yer yoksa o kalite atlanir.
    /// </summary>
    /// <returns>Tasinan adet (hedefte yer kadar).</returns>
    public int MoveTo(Inventory to, string id, int amount)
    {
        int moved = 0;
        var starLevels = Stacks.Where(s => s.id == id).Select(s => s.stars).Distinct().OrderBy(x => x).ToList();
        foreach (int stars in starLevels)
        {
            int n = Math.Min(Math.Min(amount - moved, Count(id, stars)), to.Room(id, stars));
            if (n <= 0) continue;
            Remove(id, n, stars);
            to.Add(id, n, stars);
            moved += n;
            if (moved >= amount) break;
        }
        return moved;
    }
}

/// <summary>
/// Kemer (GDD 4, 5): 8 gercek esya yuvasi. Secili yuvadaki esya eldedir; bos yuva secilirse eller bostur.
/// Aletler (Capa, Insa Plani) kemerde yasayan kalici aletlerdir (cantaya gitmez, yere atilmaz).
/// Diger yuvalar gercek esya yiginlari tutar (Minecraft/Rust gibi): canta ile kemer arasinda surukle-birak, yer degistirme,
/// yigin birlestirme ve Shift+tik hizli aktarim desteklenir; Backpack.Count / Add / Remove kemerle birlesiktir.
/// </summary>
public sealed class Belt
{
    public const int Slots = 8;
    readonly (string id, int count, int stars)?[] _cells = new (string, int, int)?[Slots];
    readonly Inventory _inv;
    readonly HashSet<string> _tools = new();
    readonly Func<string, bool> _auto;

    public IReadOnlyList<string?> Ids => _cells.Select(c => c?.id).ToArray();
    /// <summary>Secili yuva (0..7); -1: hicbiri (eller bos).</summary>
    public int Selected { get; private set; } = -1;
    /// <summary>Elde tutulan esya: secili yuvanin kimligi; yuva bossa null.</summary>
    public string? Held => Selected >= 0 ? _cells[Selected]?.id : null;
    /// <summary>Elde tutulan yiginin adedi (aletlerde 1, bosta 0).</summary>
    public int HeldCount => Selected >= 0 && _cells[Selected] is { } c ? c.count : 0;
    /// <summary>Secim degisti: (eski yuva, yeni yuva).</summary>
    public event Action<int, int>? SelectionChanged;

    /// <param name="tools">Cantaya girmeyen, yere atilmayan kalici aletler (craft.json beltTools).</param>
    /// <param name="start">Baslangic dizilisi (craft.json beltStart); ilk yuva secili baslar.</param>
    /// <param name="autoBelt">Toplaninca kendiliginden kemere giren esya turu (ToolFile.IsHoldable); null: hepsi.</param>
    public Belt(Inventory inv, IEnumerable<string>? tools = null, IEnumerable<string>? start = null, Func<string, bool>? autoBelt = null)
    {
        _inv = inv;
        foreach (var t in tools ?? Array.Empty<string>()) _tools.Add(t);
        _auto = autoBelt ?? (_ => true);
        int k = 0;
        foreach (var id in start ?? Array.Empty<string>()) if (k < Slots && !string.IsNullOrEmpty(id)) _cells[k++] = (id, 1, Inventory.BaseStars);
        if (k > 0) Selected = 0;
        // Baslangic cantasinda zaten bulunan elde tutulabilir esyalari (Ocak vb.) kemere tasi (ciftleme yok).
        for (int i = 0; i < inv.Slots; i++)
        {
            if (inv.SlotAt(i) is not { } c || !IsAuto(c.id)) continue;
            int free = FirstEmptySlot();
            if (free < 0) break;
            _cells[free] = c;
            inv.SetSlotDirect(i, null);
        }
        inv.LinkedBelt = this;
    }

    public bool IsTool(string id) => _tools.Contains(id);
    internal bool IsAuto(string id) => !IsTool(id) && _auto(id);

    internal int ItemCapacity
    {
        get
        {
            int n = 0;
            for (int i = 0; i < Slots; i++) if (_cells[i] is not { } c || !IsTool(c.id)) n++;
            return n;
        }
    }

    internal bool HasNonToolItems
    {
        get
        {
            for (int i = 0; i < Slots; i++) if (_cells[i] is { } c && !IsTool(c.id)) return true;
            return false;
        }
    }

    internal void AppendItemStacks(List<(string id, int count, int stars)> dest)
    {
        for (int i = 0; i < Slots; i++)
            if (_cells[i] is { } c && !IsTool(c.id)) dest.Add(c);
    }

    internal int CountItem(string id)
    {
        if (IsTool(id)) return 0;
        int sum = 0;
        for (int i = 0; i < Slots; i++)
            if (_cells[i] is { } c && c.id == id) sum += c.count;
        return sum;
    }

    internal int CountItem(string id, int stars)
    {
        if (IsTool(id)) return 0;
        int sum = 0;
        for (int i = 0; i < Slots; i++)
            if (_cells[i] is { } c && c.id == id && c.stars == stars) sum += c.count;
        return sum;
    }

    internal int RoomFor(string id, int stars, int stack)
    {
        if (IsTool(id)) return 0;
        bool auto = IsAuto(id);
        int room = 0;
        for (int i = 0; i < Slots; i++)
        {
            if (_cells[i] is not { } c) { if (auto) room += stack; }
            else if (c.id == id && c.stars == stars) room += stack - Math.Min(stack, c.count);
        }
        return room;
    }

    internal int MergeExisting(string id, int left, int stars, int stack)
    {
        if (IsTool(id)) return left;
        for (int i = 0; i < Slots && left > 0; i++)
        {
            if (_cells[i] is not { } c || c.id != id || c.stars != stars || c.count >= stack) continue;
            int put = Math.Min(left, stack - c.count);
            _cells[i] = (id, c.count + put, stars);
            left -= put;
        }
        return left;
    }

    internal int FillEmpty(string id, int left, int stars, int stack)
    {
        if (IsTool(id)) return left;
        for (int i = 0; i < Slots && left > 0; i++)
        {
            if (_cells[i].HasValue) continue;
            int put = Math.Min(left, stack);
            _cells[i] = (id, put, stars);
            left -= put;
        }
        return left;
    }

    internal int TakeItem(string id, int left, int stars)
    {
        if (IsTool(id)) return left;
        for (int i = Slots - 1; i >= 0 && left > 0; i--)
        {
            if (_cells[i] is not { } c || c.id != id || c.stars != stars) continue;
            int take = Math.Min(left, c.count);
            left -= take;
            _cells[i] = c.count - take == 0 ? null : (id, c.count - take, stars);
        }
        return left;
    }

    int FirstEmptySlot()
    {
        for (int i = 0; i < Slots; i++) if (!_cells[i].HasValue) return i;
        return -1;
    }

    /// <summary>Kemerin i. yuvasindaki tam yigin (bos ise null; aletlerde adet=1).</summary>
    public (string id, int count, int stars)? StackAt(int slot) => slot >= 0 && slot < Slots ? _cells[slot] : null;

    /// <summary>Kayit icin kemerdeki dolu yuvalar (aletler dahil).</summary>
    public IEnumerable<(int slot, string id, int count, int stars)> StacksWithSlots()
    {
        for (int i = 0; i < Slots; i++)
            if (_cells[i] is { } c) yield return (i, c.id, c.count, c.stars);
    }

    /// <summary>Yeni kayit formatindan kemer yiginlarini sessizce yukler (SelectionChanged yaymaz).</summary>
    public void LoadStacks(IEnumerable<(int slot, string id, int count, int stars)> stacks, int selected)
    {
        Array.Clear(_cells);
        foreach (var (slot, id, count, stars) in stacks)
            if (slot >= 0 && slot < Slots && !string.IsNullOrEmpty(id) && count > 0)
                _cells[slot] = (id, IsTool(id) ? 1 : count, Math.Max(Inventory.BaseStars, stars));
        Selected = selected >= -1 && selected < Slots ? selected : -1;
    }

    /// <summary>
    /// Eski kayit (yalnizca kimlik listesi) gocu: aletler kemere konur, diger kimlikler cantadan kemer yuvasina sessizce
    /// tasinir (esya kaybi ya da ciftleme yok). SelectionChanged yaymaz.
    /// </summary>
    public void Load(IReadOnlyList<string?> ids, int selected)
    {
        Array.Clear(_cells);
        for (int i = 0; i < Slots; i++)
        {
            var id = i < ids.Count && !string.IsNullOrEmpty(ids[i]) ? ids[i] : null;
            if (id == null) continue;
            if (IsTool(id)) { _cells[i] = (id, 1, Inventory.BaseStars); continue; }
            for (int b = 0; b < _inv.Slots; b++)
            {
                if (_inv.SlotAt(b) is { } c && c.id == id)
                {
                    _cells[i] = c;
                    _inv.SetSlotDirect(b, null);
                    break;
                }
            }
        }
        Selected = selected >= -1 && selected < Slots ? selected : -1;
    }

    public bool Contains(string id) => SlotOf(id) >= 0;

    /// <summary>Yuva sec (1-8, tekerlek). Ayni yuvaya yeniden basmak secimi korur.</summary>
    public void Select(int slot)
    {
        if (slot < -1 || slot >= Slots || slot == Selected) return;
        int was = Selected;
        Selected = slot;
        SelectionChanged?.Invoke(was, slot);
    }

    /// <summary>Tekerlek: bir sonraki (+1) ya da onceki (-1) yuva; uclarda doner. Bos yuvalar da secilir (eller bos).</summary>
    public void Scroll(int dir)
    {
        if (dir == 0) return;
        int from = Selected < 0 ? (dir > 0 ? -1 : 0) : Selected;
        Select(((from + Math.Sign(dir)) % Slots + Slots) % Slots);
    }

    /// <summary>Esyanin kemerdeki ilk yuvasi; yoksa -1.</summary>
    public int SlotOf(string id)
    {
        for (int i = 0; i < Slots; i++) if (_cells[i]?.id == id) return i;
        return -1;
    }

    public string? At(int slot) => slot >= 0 && slot < Slots ? _cells[slot]?.id : null;

    (string id, int count, int stars)? ReadCell(bool belt, int index) => belt ? StackAt(index) : _inv.SlotAt(index);

    void WriteCell(bool belt, int index, (string id, int count, int stars)? cell)
    {
        if (belt) { if (index >= 0 && index < Slots) _cells[index] = cell; }
        else _inv.SetSlotDirect(index, cell);
    }

    /// <summary>
    /// Surukle-birak: canta &lt;-&gt; kemer, canta ici, kemer ici tasima / yigin birlestirme / yer degistirme.
    /// Kalici aletler (Capa, Insa Plani) kemer icinde yer degistirebilir ama cantaya gitmez.
    /// Toplam adet degismedigi icin Backpack.Changed yaymaz.
    /// </summary>
    public bool MoveSlot(bool fromBelt, int fromIdx, bool toBelt, int toIdx)
    {
        if (fromBelt == toBelt && fromIdx == toIdx) return false;
        if (fromBelt && (fromIdx < 0 || fromIdx >= Slots)) return false;
        if (!fromBelt && (fromIdx < 0 || fromIdx >= _inv.Slots)) return false;
        if (toBelt && (toIdx < 0 || toIdx >= Slots)) return false;
        if (!toBelt && (toIdx < 0 || toIdx >= _inv.Slots)) return false;

        var src = ReadCell(fromBelt, fromIdx);
        if (src is not { } s) return false;
        var dst = ReadCell(toBelt, toIdx);

        // Kalici alet kemerden cantaya cikamaz.
        if (IsTool(s.id) && !toBelt) return false;

        // Cantadan aletin oldugu kemer yuvasina birakilirsa aleti ilk bos kemer yuvasina kaydir.
        if (!fromBelt && toBelt && dst is { } dt && IsTool(dt.id))
        {
            int free = FirstEmptySlot();
            if (free < 0) return false;
            _cells[free] = dt;
            _cells[toIdx] = s;
            _inv.SetSlotDirect(fromIdx, null);
            return true;
        }

        // Hedefte ayni kimlik ve ayni yildiz varsa (ve ikisi de alet degilse) yigin birlestir.
        if (dst is { } d && !IsTool(s.id) && !IsTool(d.id) && d.id == s.id && d.stars == s.stars)
        {
            int stack = _inv.StackOf(s.id);
            if (d.count < stack)
            {
                int put = Math.Min(s.count, stack - d.count);
                WriteCell(toBelt, toIdx, (d.id, d.count + put, d.stars));
                WriteCell(fromBelt, fromIdx, s.count - put > 0 ? (s.id, s.count - put, s.stars) : null);
                return true;
            }
        }

        // Yer degistirme / bos yuvaya tasima
        WriteCell(toBelt, toIdx, s);
        WriteCell(fromBelt, fromIdx, dst);
        return true;
    }

    /// <summary>Shift+tik: kemerden cantaya ya da cantadan kemere hizli aktarim (aletler kemerde kalir).</summary>
    public bool QuickMove(bool fromBelt, int index)
    {
        var src = ReadCell(fromBelt, index);
        if (src is not { } s || IsTool(s.id)) return false;
        int stack = _inv.StackOf(s.id);
        int left = s.count;
        if (fromBelt)
        {
            left = _inv.MergeOwnExisting(s.id, left, s.stars, stack);
            left = _inv.FillOwnEmpty(s.id, left, s.stars, stack);
        }
        else
        {
            left = MergeExisting(s.id, left, s.stars, stack);
            left = FillEmpty(s.id, left, s.stars, stack);
        }
        if (left == s.count) return false;
        WriteCell(fromBelt, index, left > 0 ? (s.id, left, s.stars) : null);
        return true;
    }

    /// <summary>Shift+tik (Sandik / El Arabasi acikken): yuvadaki yigini hedef depoya aktarir.</summary>
    public int QuickMoveTo(bool fromBelt, int index, Inventory target)
    {
        var src = ReadCell(fromBelt, index);
        if (src is not { } s || IsTool(s.id)) return 0;
        int room = target.Room(s.id, s.stars);
        int move = Math.Min(s.count, room);
        if (move <= 0) return 0;
        int added = target.Add(s.id, move, s.stars);
        if (added <= 0) return 0;
        WriteCell(fromBelt, index, s.count - added > 0 ? (s.id, s.count - added, s.stars) : null);
        _inv.NotifyChanged(s.id);
        return added;
    }

    /// <summary>Belirli yuvadan (kemer ya da canta) adet duser (yere atma, yemek yeme). Aletler reddedilir.</summary>
    public bool TakeFromSlot(bool fromBelt, int index, int amount, out (string id, int count, int stars) taken)
    {
        taken = default;
        var src = ReadCell(fromBelt, index);
        if (src is not { } s || IsTool(s.id) || amount <= 0) return false;
        int take = Math.Min(s.count, amount);
        WriteCell(fromBelt, index, s.count - take > 0 ? (s.id, s.count - take, s.stars) : null);
        taken = (s.id, take, s.stars);
        _inv.NotifyChanged(s.id);
        return true;
    }

    /// <summary>Kemerdeyse cantaya cikarir (alet cikmaz), cantadaysa kemere tasir.</summary>
    public bool Toggle(string id)
    {
        if (IsTool(id)) return true;
        int slot = SlotOf(id);
        if (slot >= 0) { QuickMove(true, slot); return Contains(id); }
        for (int i = 0; i < _inv.Slots; i++)
            if (_inv.SlotAt(i)?.id == id) { QuickMove(false, i); return Contains(id); }
        return false;
    }

    /// <summary>Esyayi belirli kemer yuvasina tasir (null: o kemer yuvasindaki alet disi esyayi cantaya alir).</summary>
    public void Assign(int slot, string? id)
    {
        if (slot < 0 || slot >= Slots) return;
        if (id == null) { QuickMove(true, slot); return; }
        int was = SlotOf(id);
        if (was >= 0) { MoveSlot(true, was, true, slot); return; }
        for (int i = 0; i < _inv.Slots; i++)
            if (_inv.SlotAt(i)?.id == id) { MoveSlot(false, i, true, slot); return; }
    }
}
