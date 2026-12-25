using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;
using CatalogModel = QuickPalette.Core.Catalog.Catalog;

namespace QuickPalette.Core.Discovery;

/// <summary>Runs all scanners and merges their results into the existing catalog. Failures are non-fatal per scanner.</summary>
public sealed class CatalogRefreshService
{
    private readonly IReadOnlyList<IItemScanner> _scanners;
    private readonly Func<CatalogModel>? _existingProvider;

    public CatalogRefreshService(IEnumerable<IItemScanner> scanners, Func<CatalogModel>? existingProvider = null)
    {
        ArgumentNullException.ThrowIfNull(scanners);
        _scanners = scanners.ToList();
        _existingProvider = existingProvider;
    }

    public Task<CatalogModel> RefreshAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var existing = _existingProvider?.Invoke() ?? new CatalogModel();
        return RefreshAsync(existing, settings, cancellationToken);
    }

    public async Task<CatalogModel> RefreshAsync(CatalogModel existing, AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(settings);

        var tasks = _scanners.Select(scanner => ScanSafeAsync(scanner, settings, cancellationToken)).ToArray();
        var outcomes = await Task.WhenAll(tasks).ConfigureAwait(false);

        var discovered = new List<CatalogItem>();
        var failedSources = new HashSet<string>(StringComparer.Ordinal);

        foreach (var outcome in outcomes)
        {
            if (outcome.Failed)
            {
                failedSources.Add(outcome.Source);
            }
            else
            {
                discovered.AddRange(outcome.Items);
            }
        }

        return CatalogMerger.Merge(existing, discovered, failedSources);
    }

    public static CatalogRefreshService CreateDefault(Func<CatalogModel>? existingProvider = null) =>
        new(
            [
                new ProjectScanner(),
                new ScriptScanner(),
                new FileScanner(),
                new StartMenuScanner(),
                new PackagedAppScanner(),
            ],
            existingProvider);

    private static async Task<ScanOutcome> ScanSafeAsync(
        IItemScanner scanner,
        AppSettings settings,
        CancellationToken cancellationToken)
    {
        try
        {
            var items = await scanner.ScanAsync(settings, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return new ScanOutcome(scanner.Source, items ?? [], Failed: false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // The scanner's old items are preserved by CatalogMerger instead of being treated as deleted.
            return new ScanOutcome(scanner.Source, [], Failed: true);
        }
    }

    private sealed record ScanOutcome(string Source, IReadOnlyList<CatalogItem> Items, bool Failed);
}
