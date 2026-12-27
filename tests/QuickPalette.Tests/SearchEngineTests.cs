using System.Diagnostics;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Search;
using QuickPalette.Core.Usage;

namespace QuickPalette.Tests;

public class SearchEngineTests
{
    private static readonly SearchEngine Engine = new();
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Search_OrdersByTier_ExactPrefixInitialsSubstringSubsequence()
    {
        var items = new[]
        {
            Item("subseq", "Zaxlxpx"),
            Item("substring", "Xalphabet"),
            Item("initials", "A Large Project"),
            Item("prefix", "Alpha"),
            Item("exact", "Alp"),
        };

        var results = Engine.Search(items, "alp", new UsageData(), 9, Now);

        Assert.Equal(["exact", "prefix", "initials", "substring", "subseq"], results.Select(r => r.Item.Id));
        Assert.Equal(
            [SearchTier.Exact, SearchTier.Prefix, SearchTier.Initials, SearchTier.Substring, SearchTier.Subsequence],
            results.Select(r => r.Tier));
    }

    [Fact]
    public void Search_ExactAlias_BeatsNamePrefix()
    {
        var items = new[]
        {
            Item("print", "Print"),
            Item("project", "Project One", aliases: ["pr"]),
        };

        var results = Engine.Search(items, "pr", new UsageData(), 9, Now);

        Assert.Equal("project", results[0].Item.Id);
        Assert.Equal(SearchTier.Exact, results[0].Tier);
    }

    [Fact]
    public void Search_Initials_MatchWordsAndReturnHighlightIndices()
    {
        var items = new[] { Item("vsc", "Visual Studio Code") };

        var result = Assert.Single(Engine.Search(items, "vsc", new UsageData(), 9, Now));

        Assert.Equal(SearchTier.Initials, result.Tier);
        Assert.Equal([0, 7, 14], result.MatchedIndices);
    }

    [Fact]
    public void Search_WordStartInsideField_IsInitialsTier_BehindPrefix()
    {
        var items = new[]
        {
            Item("middle", "Visual Studio Code"),
            Item("prefix", "Studio One"),
        };

        var results = Engine.Search(items, "studio", new UsageData(), 9, Now);

        Assert.Equal("prefix", results[0].Item.Id);
        Assert.Equal(SearchTier.Prefix, results[0].Tier);
        Assert.Equal("middle", results[1].Item.Id);
        Assert.Equal(SearchTier.Initials, results[1].Tier);
        Assert.Equal([7, 8, 9, 10, 11, 12], results[1].MatchedIndices);
    }

    [Fact]
    public void Search_SubstringInsideWord_IsSubstringTier()
    {
        var result = Assert.Single(Engine.Search(
            [Item("deploy", "MyDeployTool")], "depl", new UsageData(), 9, Now));

        Assert.Equal(SearchTier.Substring, result.Tier);
        Assert.Equal([2, 3, 4, 5], result.MatchedIndices);
    }

    [Fact]
    public void Search_ScatteredCharacters_AreSubsequenceTierWithIndices()
    {
        var result = Assert.Single(Engine.Search(
            [Item("project", "Project")], "prj", new UsageData(), 9, Now));

        Assert.Equal(SearchTier.Subsequence, result.Tier);
        Assert.Equal([0, 1, 3], result.MatchedIndices);
    }

    [Fact]
    public void Search_MultipleTokens_MustAllMatchAcrossNameAndKeywords()
    {
        var items = new[]
        {
            Item("deploy", "Project Alpha", keywords: ["deploy"]),
            Item("other", "Project Beta", keywords: ["deploy"]),
        };

        var match = Assert.Single(Engine.Search(items, "alp dep", new UsageData(), 9, Now));
        Assert.Equal("deploy", match.Item.Id);

        var miss = Engine.Search(items, "alp zzz", new UsageData(), 9, Now);
        Assert.Empty(miss);
    }

    [Fact]
    public void Search_Cyrillic_IsCaseInsensitive()
    {
        var items = new[] { Item("alpha", "Проєкт Альфа") };

        var upper = Assert.Single(Engine.Search(items, "АЛЬ", new UsageData(), 9, Now));
        var prefix = Assert.Single(Engine.Search(items, "ПРОЄ", new UsageData(), 9, Now));

        Assert.Equal("alpha", upper.Item.Id);
        Assert.Equal(SearchTier.Initials, upper.Tier);
        Assert.Equal(SearchTier.Prefix, prefix.Tier);
    }

    [Fact]
    public void Search_UsageBoost_NeverPromotesWeakerTierAboveStrongerTier()
    {
        var usage = new UsageData();
        for (var i = 0; i < 1000; i++)
        {
            usage.RecordLaunch("weak", Now.AddMinutes(-i));
        }

        var items = new[]
        {
            Item("weak", "Zaxlxpx"),
            Item("strong", "Alpha"),
        };

        var results = Engine.Search(items, "alp", usage, 9, Now);

        Assert.Equal("strong", results[0].Item.Id);
        Assert.Equal(SearchTier.Prefix, results[0].Tier);
        Assert.Equal("weak", results[1].Item.Id);
        Assert.Equal(SearchTier.Subsequence, results[1].Tier);
    }

    [Fact]
    public void Search_UsageBoost_BreaksTiesInsideSameTier()
    {
        var usage = new UsageData();
        usage.RecordLaunch("used", Now.AddHours(-1));
        var items = new[]
        {
            Item("fresh", "Alpha"),
            Item("used", "Alpine"),
        };

        var results = Engine.Search(items, "al", usage, 9, Now);

        Assert.Equal("used", results[0].Item.Id);
        Assert.Equal("fresh", results[1].Item.Id);
        Assert.Equal(results[0].Tier, results[1].Tier);
    }

    [Fact]
    public void Search_Recency_BreaksEqualCountTieInsideSameTier()
    {
        var usage = new UsageData();
        usage.RecordLaunch("recent", Now.AddHours(-1));
        usage.RecordLaunch("old", Now.AddDays(-30));
        var items = new[]
        {
            Item("old", "Alpha"),
            Item("recent", "Alpine"),
        };

        var results = Engine.Search(items, "al", usage, 9, Now);

        Assert.Equal("recent", results[0].Item.Id);
    }

    [Fact]
    public void Search_EmptyQuery_ReturnsUsedThenRecentThenAlphabetical()
    {
        var usage = new UsageData();
        usage.RecordLaunch("beta", Now.AddDays(-10));
        usage.RecordLaunch("beta", Now.AddDays(-9));
        usage.RecordLaunch("gamma", Now.AddDays(-1));
        var items = new[]
        {
            Item("alpha", "Alpha"),
            Item("beta", "Beta"),
            Item("gamma", "Gamma"),
            Item("delta", "Delta"),
        };

        var results = Engine.Search(items, "   ", usage, 9, Now);

        Assert.Equal(["beta", "gamma", "alpha", "delta"], results.Select(r => r.Item.Id));
        Assert.All(results, r => Assert.Equal(SearchTier.Recent, r.Tier));
    }

    [Fact]
    public void Search_EmptyQuery_RespectsLimit()
    {
        var usage = new UsageData();
        usage.RecordLaunch("beta", Now.AddDays(-9));
        usage.RecordLaunch("beta", Now.AddDays(-10));
        usage.RecordLaunch("gamma", Now.AddDays(-1));
        var items = new[]
        {
            Item("alpha", "Alpha"),
            Item("beta", "Beta"),
            Item("gamma", "Gamma"),
            Item("delta", "Delta"),
        };

        var results = Engine.Search(items, "", usage, 2, Now);

        Assert.Equal(["beta", "gamma"], results.Select(r => r.Item.Id));
    }

    [Fact]
    public void Search_ExcludesDisabledItemsAndHonorsLimit()
    {
        var items = Enumerable.Range(0, 12)
            .Select(i => Item($"item-{i:00}", $"Item {i:00}"))
            .Append(Item("off", "Item disabled", enabled: false))
            .ToArray();

        var results = Engine.Search(items, "item", new UsageData(), 9, Now);

        Assert.Equal(9, results.Count);
        Assert.DoesNotContain(results, r => r.Item.Id == "off");
    }

    [Fact]
    public void Search_NoMatches_ReturnsEmpty()
    {
        Assert.Empty(Engine.Search([Item("alpha", "Alpha")], "zzz", new UsageData(), 9, Now));
    }

    [Fact]
    public void Search_LatinTypedOnUkrainianLayout_FindsCyrillicItem()
    {
        var items = new[] { Item("explorer", "Провідник") };

        var result = Assert.Single(Engine.Search(items, "ghjdslybr", new UsageData(), 9, Now));

        Assert.Equal("explorer", result.Item.Id);
        Assert.Equal(SearchTier.Exact, result.Tier);
    }

    [Fact]
    public void Search_CyrillicTypedOnLatinLayout_FindsLatinItem()
    {
        var items = new[] { Item("code", "Code") };

        var result = Assert.Single(Engine.Search(items, "сщву", new UsageData(), 9, Now));

        Assert.Equal("code", result.Item.Id);
        Assert.Equal(SearchTier.Exact, result.Tier);
    }

    [Fact]
    public void Search_LayoutFallback_DoesNotOverrideStrongDirectMatch()
    {
        var items = new[]
        {
            Item("direct", "Code"),
            Item("layout", "Сщву"),
        };

        var results = Engine.Search(items, "code", new UsageData(), 9, Now);

        Assert.Equal("direct", results[0].Item.Id);
        Assert.Equal(SearchTier.Exact, results[0].Tier);
    }

    [Theory]
    [InlineData("providnyk", "explorer")]
    [InlineData("proekt", "project")]
    [InlineData("zakhid", "west")]
    public void Search_Transliteration_FindsCyrillicItem(string query, string expectedId)
    {
        var items = new[]
        {
            Item("explorer", "Провідник"),
            Item("project", "Проєкт"),
            Item("west", "Захід"),
        };

        var result = Assert.Single(Engine.Search(items, query, new UsageData(), 9, Now));

        Assert.Equal(expectedId, result.Item.Id);
        Assert.Equal(SearchTier.Exact, result.Tier);
    }

    [Fact]
    public void Search_Typo_FindsCyrillicItem_WhenNoOtherMatch()
    {
        var items = new[] { Item("explorer", "Провідник") };

        var result = Assert.Single(Engine.Search(items, "провітник", new UsageData(), 9, Now));

        Assert.Equal("explorer", result.Item.Id);
        Assert.Equal(SearchTier.Typo, result.Tier);
    }

    [Fact]
    public void Search_Typo_FindsLatinItem_WhenNoOtherMatch()
    {
        var items = new[] { Item("code", "Code") };

        var result = Assert.Single(Engine.Search(items, "cpde", new UsageData(), 9, Now));

        Assert.Equal("code", result.Item.Id);
        Assert.Equal(SearchTier.Typo, result.Tier);
    }

    [Fact]
    public void Search_File_MatchesParentFolderName()
    {
        var items = new[]
        {
            new CatalogItem
            {
                Id = "report",
                Kind = ItemKind.File,
                Name = "Звіт Q4.docx",
                Target = @"C:\Users\Me\Documents\Робота\Звіт Q4.docx",
            },
        };

        var result = Assert.Single(Engine.Search(items, "робота", new UsageData(), 9, Now));

        Assert.Equal("report", result.Item.Id);
        Assert.Equal(SearchTier.Exact, result.Tier);
    }

    [Fact]
    public void Search_FiveThousandItems_IsFastAfterWarmup()
    {
        var items = Enumerable.Range(0, 5000)
            .Select(i => Item($"i-{i}", $"Program {i} Service {i % 7}", aliases: [$"p{i}"], keywords: ["service"]))
            .ToArray();
        var usage = new UsageData();
        var stopwatch = new Stopwatch();

        _ = Engine.Search(items, "pr 4", usage, 9, Now);
        stopwatch.Start();
        var results = Engine.Search(items, "pr 4", usage, 9, Now);
        stopwatch.Stop();

        Assert.NotEmpty(results);
        Assert.True(stopwatch.ElapsedMilliseconds < 150, $"Search took {stopwatch.ElapsedMilliseconds} ms (Debug threshold 150 ms).");
    }

    private static CatalogItem Item(
        string id,
        string name,
        string[]? aliases = null,
        string[]? keywords = null,
        bool enabled = true) =>
        new()
        {
            Id = id,
            Name = name,
            Kind = ItemKind.App,
            Aliases = aliases?.ToList() ?? [],
            Keywords = keywords?.ToList() ?? [],
            Target = name,
            Enabled = enabled,
        };
}
