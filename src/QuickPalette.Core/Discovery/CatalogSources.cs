namespace QuickPalette.Core.Discovery;

/// <summary>Source markers stored in CatalogItem.Source. Items with a scan: prefix are managed by discovery.</summary>
public static class CatalogSources
{
    public const string Project = "scan:project";
    public const string Script = "scan:script";
    public const string StartMenu = "scan:startmenu";
    public const string Packaged = "scan:packaged";
    public const string File = "scan:file";
    public const string Manual = "manual";

    public static bool IsDiscovered(string? source) =>
        source is not null && source.StartsWith("scan:", StringComparison.Ordinal);
}
