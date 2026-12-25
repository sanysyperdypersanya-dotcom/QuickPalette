using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;

namespace QuickPalette.App.ViewModels;

/// <summary>One line in the palette: either a local catalog item or the opt-in web-search action.</summary>
public sealed class PaletteRow
{
    public CatalogItem? Item { get; private init; }

    public string? WebQuery { get; private init; }

    public string Title { get; private init; } = string.Empty;

    public string Subtitle { get; private init; } = string.Empty;

    public string KindLabel { get; private init; } = string.Empty;

    public string Glyph { get; private init; } = string.Empty;

    public IReadOnlyList<int> MatchedIndices { get; private init; } = [];

    public bool IsWeb => WebQuery is not null;

    public static PaletteRow FromResult(SearchResultView result)
    {
        var item = result.Item;
        return new PaletteRow
        {
            Item = item,
            Title = item.Name,
            Subtitle = string.IsNullOrWhiteSpace(item.Target) ? item.Arguments : item.Target,
            KindLabel = KindLabelFor(item.Kind),
            Glyph = GlyphFor(item.Kind),
            MatchedIndices = result.MatchedIndices,
        };
    }

    public static PaletteRow ForWeb(string query, WebSearchSettings settings)
    {
        var provider = settings.Provider switch
        {
            "Google" => "Google",
            "Bing" => "Bing",
            "DuckDuckGo" => "DuckDuckGo",
            "Custom" => "власний пошук",
            _ => settings.Provider,
        };

        return new PaletteRow
        {
            WebQuery = query,
            Title = $"Знайти в інтернеті: «{query}»",
            Subtitle = $"{provider} · браузер за замовчуванням",
            KindLabel = "інтернет",
            Glyph = "\uE774",
        };
    }

    private static string KindLabelFor(ItemKind kind) => kind switch
    {
        ItemKind.App => "програма",
        ItemKind.Project => "проєкт",
        ItemKind.Folder => "папка",
        ItemKind.Script => "скрипт",
        ItemKind.File => "файл",
        _ => string.Empty,
    };

    private static string GlyphFor(ItemKind kind) => kind switch
    {
        ItemKind.App => "\uE71D",
        ItemKind.Project => "\uE8B7",
        ItemKind.Folder => "\uE8B7",
        ItemKind.Script => "\uE756",
        ItemKind.File => "\uE7C3",
        _ => "\uE8B7",
    };
}

/// <summary>Search result shape consumed by the view model; mirrors Core SearchResult without exposing its record to XAML.</summary>
public sealed record SearchResultView(CatalogItem Item, IReadOnlyList<int> MatchedIndices);
