using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;

namespace QuickPalette.Core.Discovery;

/// <summary>A scanner participating in a catalog refresh. The Source names the items it owns.</summary>
public interface IItemScanner
{
    string Source { get; }

    Task<IReadOnlyList<CatalogItem>> ScanAsync(AppSettings settings, CancellationToken cancellationToken);
}

public sealed record ShortcutInfo(string TargetPath, string Arguments = "", string WorkingDirectory = "");

/// <summary>Resolves a Windows .lnk file; the production implementation uses WScript.Shell COM.</summary>
public interface IShortcutResolver
{
    ShortcutInfo? Resolve(string shortcutPath);
}

public sealed record PackagedAppInfo(string Name, string AppUserModelId);

/// <summary>Enumerates applications visible in shell:AppsFolder; the production implementation uses Shell.Application COM.</summary>
public interface IPackagedAppProvider
{
    IReadOnlyList<PackagedAppInfo> GetApps();
}
