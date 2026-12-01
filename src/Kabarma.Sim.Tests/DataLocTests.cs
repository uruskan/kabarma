using Kabarma.Sim;
using Xunit;

namespace Kabarma.Sim.Tests;

/// <summary>M6 dil: veri metinleri (DataLoc) kararli ve tekil anahtarlarla toplanir; Apply cevirir ve Turkceye geri doner.</summary>
public class DataLocTests
{
    [Fact]
    public void Collected_keys_are_unique_and_dump_on_request()
    {
        var d = TestData.Load();
        var entries = DataLoc.Collect(d);
        Assert.True(entries.Count > 300, $"yalniz {entries.Count} veri metni");
        var dup = entries.GroupBy(e => e.Key).Where(g => g.Count() > 1).Select(g => g.Key).Take(10).ToList();
        Assert.True(dup.Count == 0, "yinelenen: " + string.Join(", ", dup));
        var dump = Environment.GetEnvironmentVariable("KABARMA_DUMP_DATALOC");
        if (!string.IsNullOrEmpty(dump))
            File.WriteAllLines(dump, new[] { "key,tr" }.Concat(entries.Select(e => LocTable.CsvField(e.Key) + "," + LocTable.CsvField(e.Text))));
    }

    [Fact]
    public void Apply_translates_and_switches_back_to_turkish()
    {
        var d = TestData.Load();
        var first = DataLoc.Collect(d)[0];
        Assert.True(DataLoc.Apply(d, k => k == first.Key ? "XX" : null) == 1);
        Assert.Equal("XX", first.Index < 0 ? first.Prop.GetValue(first.Owner) : ((List<string>)first.Prop.GetValue(first.Owner)!)[first.Index]);
        DataLoc.Apply(d, _ => null);
        Assert.Equal(first.Text, first.Index < 0 ? first.Prop.GetValue(first.Owner) : ((List<string>)first.Prop.GetValue(first.Owner)!)[first.Index]);
    }
}
