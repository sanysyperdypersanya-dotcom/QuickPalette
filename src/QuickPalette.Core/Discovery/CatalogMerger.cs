using QuickPalette.Core.Catalog;
using CatalogModel = QuickPalette.Core.Catalog.Catalog;

namespace QuickPalette.Core.Discovery;

/// <summary>
/// Combines fresh discovery with the cached catalog: manual entries and user-disabled flags survive,
/// stale items from successful scanners are removed, and items of failed scanners are kept intact.
/// </summary>
public static class CatalogMerger
{
    public static CatalogModel Merge(
        CatalogModel existing,
        IEnumerable<CatalogItem>? discovered,
        IReadOnlySet<string>? failedSources = null)
    {
        ArgumentNullException.ThrowIfNull(existing);
        existing.Items ??= [];
        failedSources ??= new HashSet<string>(StringComparer.Ordinal);

        var output = new List<CatalogItem>();
        var existingDiscovered = new Dictionary<string, CatalogItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in existing.Items)
        {
            if (item is null)
            {
                continue;
            }

            if (CatalogSources.IsDiscovered(item.Source))
            {
                existingDiscovered.TryAdd(item.Id, item);
            }
            else
            {
                output.Add(item);
            }
        }

        var emittedDiscoveredIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in discovered ?? [])
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Id) || !emittedDiscoveredIds.Add(item.Id))
            {
                continue;
            }

            if (existingDiscovered.TryGetValue(item.Id, out var old))
            {
                item.Enabled = old.Enabled;
            }

            output.Add(item);
        }

        foreach (var old in existingDiscovered.Values)
        {
            if (emittedDiscoveredIds.Contains(old.Id))
            {
                continue;
            }

            if (old.Source is not null && failedSources.Contains(old.Source))
            {
                output.Add(old);
                emittedDiscoveredIds.Add(old.Id);
            }
        }

        return new CatalogModel
        {
            Version = CatalogModel.CurrentVersion,
            Items = output,
        };
    }
}
