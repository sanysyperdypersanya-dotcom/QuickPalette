using QuickPalette.Core.Catalog;
using QuickPalette.Core.Localization;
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
            "Custom" => L10n.T("власний пошук", "custom search"),
            _ => settings.Provider,
        };

        return new PaletteRow
        {
            WebQuery = query,
            Title = L10n.F("Знайти в інтернеті: «{0}»", "Search the web: “{0}”", query),
            Subtitle = L10n.F("{0} · браузер за замовчуванням", "{0} · default browser", provider),
            KindLabel = L10n.T("інтернет", "web"),
            Glyph = "\uE774",
        };
    }

    private static string KindLabelFor(ItemKind kind) => kind switch
    {
        ItemKind.App => L10n.T("програма", "app"),
        ItemKind.Project => L10n.T("проєкт", "project"),
        ItemKind.Folder => L10n.T("папка", "folder"),
        ItemKind.Script => L10n.T("скрипт", "script"),
        ItemKind.File => L10n.T("файл", "file"),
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
