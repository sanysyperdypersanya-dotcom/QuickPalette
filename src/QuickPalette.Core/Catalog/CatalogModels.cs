namespace QuickPalette.Core.Catalog;

public enum ItemKind
{
    App,
    Project,
    Folder,
    Script,
    File,
}

public enum ProjectOpenerKind
{
    Explorer,
    VsCode,
    WindowsTerminal,
    Custom,
}

public sealed record ProjectOpener(
    ProjectOpenerKind Kind = ProjectOpenerKind.Explorer,
    string? CustomTemplate = null);

public sealed class CatalogItem
{
    public string Id { get; set; } = string.Empty;

    public ItemKind Kind { get; set; } = ItemKind.App;

    public string Name { get; set; } = string.Empty;

    public List<string> Aliases { get; set; } = [];

    public List<string> Keywords { get; set; } = [];

    public string Target { get; set; } = string.Empty;

    public string Arguments { get; set; } = string.Empty;

    public string? WorkingDirectory { get; set; }

    public ProjectOpener? Opener { get; set; }

    public bool RunInConsole { get; set; } = true;

    public string? Source { get; set; }

    public bool Enabled { get; set; } = true;

    public string? IconPath { get; set; }
}

public sealed class Catalog
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public List<CatalogItem> Items { get; set; } = [];
}

public sealed record CatalogLoadResult(Catalog Catalog, string? Warning);
