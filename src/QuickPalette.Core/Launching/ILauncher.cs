using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;

namespace QuickPalette.Core.Launching;

public sealed record LaunchResult(bool Success, string? Error = null)
{
    public static LaunchResult Ok() => new(true);

    public static LaunchResult Fail(string error) => new(false, error);
}

/// <summary>Launch operations used by the palette. Implemented by LaunchService.</summary>
public interface ILauncher
{
    LaunchResult Launch(CatalogItem item);

    LaunchResult OpenWebSearch(string query, WebSearchSettings settings);
}
