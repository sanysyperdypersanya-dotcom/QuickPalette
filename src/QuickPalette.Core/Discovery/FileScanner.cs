using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;

namespace QuickPalette.Core.Discovery;

/// <summary>Root folder and depth limit for indexing files.</summary>
public sealed record FileScanRoot(string Path, int Depth = 3);

/// <summary>
/// Indexes common image and document files under the user's folders (Documents, Desktop, Downloads,
/// Pictures, OneDrive equivalents) and any configured scan roots. Depth-limited, reparse-safe and capped.
/// </summary>
public sealed class FileScanner : IItemScanner
{
    public const int MaxItems = 2500;

    private const int CommonDepth = 3;
    private const int PicturesDepth = 4;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".svg", ".ico", ".heic", ".heif",
        ".doc", ".docx", ".docm", ".xls", ".xlsx", ".xlsm", ".ppt", ".pptx", ".pptm",
        ".pdf", ".txt", ".rtf", ".odt", ".ods", ".odp", ".csv", ".md", ".one", ".epub",
    };

    private static readonly HashSet<string> SkippedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "thumbs.db",
        "desktop.ini",
        ".ds_store",
    };

    private readonly Func<AppSettings, IEnumerable<FileScanRoot>> _rootsProvider;

    public FileScanner(Func<AppSettings, IEnumerable<FileScanRoot>>? rootsProvider = null)
    {
        _rootsProvider = rootsProvider ?? DefaultRoots;
    }

    public string Source => CatalogSources.File;

    public IReadOnlyList<CatalogItem> Scan(IEnumerable<FileScanRoot>? roots, CancellationToken cancellationToken = default)
    {
        var found = new Dictionary<string, CatalogItem>(StringComparer.OrdinalIgnoreCase);
        if (roots is null)
        {
            return [];
        }

        foreach (var root in roots)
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

            foreach (var (directory, _) in DirectoryWalker.Walk(rootPath, Math.Clamp(root.Depth, 0, 6), cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                string[] files;
                try
                {
                    files = Directory.GetFiles(directory, "*", SearchOption.TopDirectoryOnly);
                }
                catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
                {
                    continue;
                }

                foreach (var file in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (found.Count >= MaxItems)
                    {
                        return Sorted(found);
                    }

                    var extension = Path.GetExtension(file);
                    if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
                    {
                        continue;
                    }

                    var fileName = Path.GetFileName(file);
                    if (fileName.Length == 0
                        || fileName.StartsWith("~$", StringComparison.Ordinal)
                        || SkippedNames.Contains(fileName))
                    {
                        continue;
                    }

                    try
                    {
                        var attributes = File.GetAttributes(file);
                        if ((attributes & (FileAttributes.Directory | FileAttributes.Hidden | FileAttributes.System)) != 0)
                        {
                            continue;
                        }
                    }
                    catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
                    {
                        continue;
                    }

                    string fullPath;
                    try
                    {
                        fullPath = Path.GetFullPath(file);
                    }
                    catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
                    {
                        continue;
                    }

                    var id = "file:" + DirectoryWalker.NormalizeKey(fullPath);
                    if (found.ContainsKey(id))
                    {
                        continue;
                    }

                    found[id] = new CatalogItem
                    {
                        Id = id,
                        Kind = ItemKind.File,
                        Name = fileName,
                        Aliases = [],
                        Keywords = [extension.TrimStart('.').ToLowerInvariant()],
                        Target = fullPath,
                        Source = Source,
                        Enabled = true,
                        RunInConsole = true,
                    };
                }
            }
        }

        return Sorted(found);
    }

    public Task<IReadOnlyList<CatalogItem>> ScanAsync(AppSettings settings, CancellationToken cancellationToken) =>
        Task.Run(() => Scan(_rootsProvider(settings), cancellationToken), cancellationToken);

    private static IReadOnlyList<CatalogItem> Sorted(Dictionary<string, CatalogItem> found) =>
        found.Values
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Target, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static IEnumerable<FileScanRoot> DefaultRoots(AppSettings settings)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var roots = new List<FileScanRoot>();

        void TryAdd(string? path, int depth)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            string full;
            try
            {
                full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            }
            catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
            {
                return;
            }

            if (!Directory.Exists(full) || !seen.Add(full))
            {
                return;
            }

            roots.Add(new FileScanRoot(full, depth));
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        TryAdd(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), CommonDepth);
        TryAdd(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), CommonDepth);
        if (!string.IsNullOrWhiteSpace(home))
        {
            TryAdd(Path.Combine(home, "Downloads"), CommonDepth);
        }

        TryAdd(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), PicturesDepth);

        var oneDrive = Environment.GetEnvironmentVariable("OneDrive")
                       ?? Environment.GetEnvironmentVariable("OneDriveConsumer")
                       ?? Environment.GetEnvironmentVariable("OneDriveCommercial");
        if (!string.IsNullOrWhiteSpace(oneDrive))
        {
            TryAdd(Path.Combine(oneDrive, "Documents"), CommonDepth);
            TryAdd(Path.Combine(oneDrive, "Desktop"), CommonDepth);
            TryAdd(Path.Combine(oneDrive, "Pictures"), PicturesDepth);
        }

        foreach (var root in settings.ScanRoots ?? [])
        {
            if (root is not null)
            {
                TryAdd(root.Path, Math.Clamp(root.Depth, 0, 6));
            }
        }

        return roots;
    }
}
