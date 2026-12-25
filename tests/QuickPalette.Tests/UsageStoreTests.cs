using System.IO;
using QuickPalette.Core.Usage;
using QuickPalette.Tests.TestSupport;

namespace QuickPalette.Tests;

public class UsageStoreTests
{
    [Fact]
    public void Load_MissingFile_ReturnsEmptyUsage()
    {
        using var dir = new TempDirectory();
        var store = new UsageStore(dir.Path);

        var result = store.Load();

        Assert.Null(result.Warning);
        Assert.Empty(result.Usage.Items);
    }

    [Fact]
    public void RecordLaunch_IncrementsCountAndUpdatesLastUsed()
    {
        var usage = new UsageData();
        var first = new DateTimeOffset(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
        var second = first.AddMinutes(5);

        usage.RecordLaunch("item-1", first);
        usage.RecordLaunch("item-1", second);
        usage.RecordLaunch("item-2", first);

        var entry = usage.Get("item-1");
        Assert.NotNull(entry);
        Assert.Equal(2, entry.Count);
        Assert.Equal(second, entry.LastUsedUtc);
        Assert.Equal(1, usage.Get("item-2")!.Count);
        Assert.Null(usage.Get("missing"));
    }

    [Fact]
    public void SaveAndLoad_RoundTripsUsage()
    {
        using var dir = new TempDirectory();
        var store = new UsageStore(dir.Path);
        var usage = new UsageData();
        var when = new DateTimeOffset(2026, 12, 26, 12, 30, 0, TimeSpan.Zero);
        usage.RecordLaunch("manual:1", when);
        store.Save(usage);

        var loaded = store.Load().Usage;

        Assert.Null(store.Load().Warning);
        Assert.Equal(1, loaded.Get("manual:1")!.Count);
        Assert.Equal(when, loaded.Get("manual:1")!.LastUsedUtc);
    }

    [Fact]
    public void Load_CorruptJson_BacksUpFileAndReturnsEmptyUsageWithWarning()
    {
        using var dir = new TempDirectory();
        File.WriteAllText(dir.File("usage.json"), "[broken");
        var store = new UsageStore(dir.Path);

        var result = store.Load();

        Assert.Empty(result.Usage.Items);
        Assert.NotNull(result.Warning);
        Assert.True(File.Exists(dir.File("usage.json.corrupt")));
    }

    [Fact]
    public void Save_LeavesNoTemporaryFiles()
    {
        using var dir = new TempDirectory();
        var store = new UsageStore(dir.Path);

        store.Save(new UsageData());

        Assert.Equal(["usage.json"], Directory.GetFiles(dir.Path).Select(Path.GetFileName));
    }
}
