using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;

namespace QuickPalette.Core.Discovery;

/// <summary>Finds supported script files under configured scan roots; visible console is the default.</summary>
public sealed class ScriptScanner : IItemScanner
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ps1",
        ".cmd",
        ".bat",
        ".py",
        ".js",
    };

    public string Source => CatalogSources.Script;

    public IReadOnlyList<CatalogItem> Scan(IEnumerable<ScanRoot>? roots, CancellationToken cancellationToken = default)
    {
        var found = new Dictionary<string, CatalogItem>(StringComparer.Ordinal);

        foreach (var root in roots ?? [])
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (root is null || string.IsNullOrWhiteSpace(root.Path))
            {
                continue;
            }

            string rootPath;
            try
            {
                rootPath = Path.GetFullPath(root.Path);
            }
            catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
            {
                continue;
            }

            if (!Directory.Exists(rootPath))
            {
                continue;
            }

            foreach (var (directory, _) in DirectoryWalker.Walk(rootPath, root.Depth, cancellationToken))
            {
                List<string> files;
                try
                {
                    files = Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly).ToList();
                }
                catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
                {
                    continue;
                }

                foreach (var file in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!SupportedExtensions.Contains(Path.GetExtension(file)))
                    {
                        continue;
                    }

                    var fullPath = Path.GetFullPath(file);
                    var id = "script:" + DirectoryWalker.NormalizeKey(fullPath);
                    if (found.ContainsKey(id))
                    {
                        continue;
                    }

                    found[id] = new CatalogItem
                    {
                        Id = id,
                        Kind = ItemKind.Script,
                        Name = Path.GetFileNameWithoutExtension(fullPath),
                        Target = fullPath,
                        Arguments = string.Empty,
                        Source = Source,
                        Enabled = true,
                        RunInConsole = true,
                    };
                }
            }
        }

        return found.Values
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Target, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<IReadOnlyList<CatalogItem>> ScanAsync(AppSettings settings, CancellationToken cancellationToken) =>
        Task.Run(() => Scan(settings.ScanRoots, cancellationToken), cancellationToken);
}
