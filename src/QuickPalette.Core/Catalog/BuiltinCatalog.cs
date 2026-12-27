using QuickPalette.Core.Localization;

namespace QuickPalette.Core.Catalog;

/// <summary>Built-in entries that are always available even with an empty catalog.</summary>
public static class BuiltinCatalog
{
    public const string ExplorerId = "builtin:explorer";

    public const string ExplorerSource = "builtin";

    /// <summary>Adds the built-in File Explorer item unless an item with its id already exists.</summary>
    public static Catalog EnsureDefaults(Catalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        catalog.Items ??= [];

        if (catalog.Items.Any(item => item is not null
                                      && string.Equals(item.Id, ExplorerId, StringComparison.OrdinalIgnoreCase)))
        {
            return catalog;
        }

        catalog.Items.Add(new CatalogItem
        {
            Id = ExplorerId,
            Kind = ItemKind.App,
            Name = L10n.T("Провідник", "File Explorer"),
            Aliases = ["explorer", "файли", "папки", "files", "folder", "file explorer", "провідник"],
            Keywords = ["windows", "explorer", "провідник", "файли", "files"],
            Target = "shell:MyComputerFolder",
            Source = ExplorerSource,
            Enabled = true,
            RunInConsole = true,
        });

        return catalog;
    }
}
