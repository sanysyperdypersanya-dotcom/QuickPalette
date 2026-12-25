using QuickPalette.Core.Catalog;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Settings;

namespace QuickPalette.Core.Discovery;

/// <summary>Filters AppsFolder entries down to packaged AppUserModelID launches.</summary>
public sealed class PackagedAppScanner : IItemScanner
{
    private readonly IPackagedAppProvider _provider;

    public PackagedAppScanner()
        : this(new ShellAppsFolderProvider())
    {
    }

    public PackagedAppScanner(IPackagedAppProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    public string Source => CatalogSources.Packaged;

    public IReadOnlyList<CatalogItem> Scan(CancellationToken cancellationToken = default)
    {
        var apps = _provider.GetApps();
        var found = new Dictionary<string, CatalogItem>(StringComparer.Ordinal);

        foreach (var app in apps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (app is null)
            {
                continue;
            }

            var name = (app.Name ?? string.Empty).Trim();
            var aumid = (app.AppUserModelId ?? string.Empty).Trim();

            if (name.Length == 0 || !LaunchSpecBuilder.IsPackagedAppId(aumid))
            {
                continue;
            }

            if (DiscoveryNoise.IsNoiseName(name))
            {
                continue;
            }

            var id = "app:aumid:" + aumid.ToLowerInvariant();
            if (found.ContainsKey(id))
            {
                continue;
            }

            found[id] = new CatalogItem
            {
                Id = id,
                Kind = ItemKind.App,
                Name = name,
                Target = aumid,
                Arguments = string.Empty,
                Source = Source,
                Enabled = true,
                RunInConsole = true,
            };
        }

        return found.Values
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Target, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<IReadOnlyList<CatalogItem>> ScanAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        if (!settings.ScanStartMenu)
        {
            return Task.FromResult<IReadOnlyList<CatalogItem>>([]);
        }

        return Task.Run(() => Scan(cancellationToken), cancellationToken);
    }
}
