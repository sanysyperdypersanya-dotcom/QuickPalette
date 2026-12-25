using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;

namespace QuickPalette.Core.Discovery;

/// <summary>Enumerates Start Menu shortcuts and turns resolved links into App items.</summary>
public sealed class StartMenuScanner : IItemScanner
{
    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Startup",
        "Автозавантаження",
    };

    // Documentation (.pdf/.html/.txt/.chm), folders, and mis-resolved advertised-shortcut icons
    // are not applications; only launchable executable-like targets become palette rows.
    private static readonly HashSet<string> AllowedTargetExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe",
        ".com",
        ".bat",
        ".cmd",
        ".msc",
        ".cpl",
        ".appref-ms",
    };

    private readonly IReadOnlyList<string> _directories;
    private readonly IShortcutResolver _resolver;

    public StartMenuScanner()
        : this(DefaultDirectories(), new WshShortcutResolver())
    {
    }

    public StartMenuScanner(IEnumerable<string> directories, IShortcutResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(directories);
        ArgumentNullException.ThrowIfNull(resolver);

        _directories = directories
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        _resolver = resolver;
    }

    public string Source => CatalogSources.StartMenu;

    public IReadOnlyList<CatalogItem> Scan(CancellationToken cancellationToken = default)
    {
        var found = new Dictionary<string, CatalogItem>(StringComparer.Ordinal);

        foreach (var directory in _directories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(directory))
            {
                continue;
            }

            var stack = new Stack<string>();
            stack.Push(Path.GetFullPath(directory));

            while (stack.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var current = stack.Pop();

                string[] links;
                try
                {
                    links = Directory.GetFiles(current, "*.lnk", SearchOption.TopDirectoryOnly);
                }
                catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
                {
                    links = [];
                }

                foreach (var linkPath in links)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var name = Path.GetFileNameWithoutExtension(linkPath);
                    if (DiscoveryNoise.IsNoiseName(name))
                    {
                        continue;
                    }

                    ShortcutInfo? info;
                    try
                    {
                        info = _resolver.Resolve(linkPath);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        // A single broken shortcut must not abort the whole Start Menu scan.
                        continue;
                    }

                    if (info is null || string.IsNullOrWhiteSpace(info.TargetPath))
                    {
                        continue;
                    }

                    var target = info.TargetPath.Trim();
                    if (DiscoveryNoise.IsNoiseName(Path.GetFileNameWithoutExtension(target)))
                    {
                        continue;
                    }

                    if (!AllowedTargetExtensions.Contains(Path.GetExtension(target)))
                    {
                        continue;
                    }

                    var id = "app:startmenu:" + DirectoryWalker.NormalizeKey(linkPath);
                    if (found.ContainsKey(id))
                    {
                        continue;
                    }

                    found[id] = new CatalogItem
                    {
                        Id = id,
                        Kind = ItemKind.App,
                        Name = name,
                        Target = target,
                        Arguments = info.Arguments.Trim(),
                        WorkingDirectory = Clean(info.WorkingDirectory),
                        Source = Source,
                        Enabled = true,
                        RunInConsole = true,
                    };
                }

                try
                {
                    foreach (var child in Directory.GetDirectories(current, "*", SearchOption.TopDirectoryOnly))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var attributes = File.GetAttributes(child);
                        if ((attributes & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }

                        if (SkippedFolders.Contains(Path.GetFileName(child)))
                        {
                            continue;
                        }

                        stack.Push(child);
                    }
                }
                catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
                {
                    // Unreadable subfolders are skipped without aborting the scan.
                }
            }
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

    private static IReadOnlyList<string> DefaultDirectories() =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
    ];

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
