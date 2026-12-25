using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;

namespace QuickPalette.Core.Discovery;

/// <summary>Finds folders with common project markers under configured scan roots.</summary>
public sealed class ProjectScanner : IItemScanner
{
    private static readonly string[] DirectoryMarkers = [".git", ".hg", ".svn"];

    private static readonly string[] FileNames =
    [
        "package.json",
        "pyproject.toml",
        "Cargo.toml",
        "go.mod",
        "pom.xml",
        "build.gradle",
        "build.gradle.kts",
        "composer.json",
        "Gemfile",
        "mix.exs",
        "CMakeLists.txt",
    ];

    private static readonly string[] FilePatterns = ["*.sln", "*.slnx", "*.csproj", "*.fsproj", "*.vbproj"];

    public string Source => CatalogSources.Project;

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
                if (!HasProjectMarker(directory))
                {
                    continue;
                }

                var fullPath = Path.GetFullPath(directory);
                var id = "project:" + DirectoryWalker.NormalizeKey(fullPath);
                if (found.ContainsKey(id))
                {
                    continue;
                }

                var name = new DirectoryInfo(fullPath).Name;
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = fullPath;
                }

                found[id] = new CatalogItem
                {
                    Id = id,
                    Kind = ItemKind.Project,
                    Name = name,
                    Target = fullPath,
                    Opener = root.Opener,
                    Source = Source,
                    Enabled = true,
                    RunInConsole = true,
                };
            }
        }

        return found.Values
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Target, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<IReadOnlyList<CatalogItem>> ScanAsync(AppSettings settings, CancellationToken cancellationToken) =>
        Task.Run(() => Scan(settings.ScanRoots, cancellationToken), cancellationToken);

    private static bool HasProjectMarker(string directory)
    {
        foreach (var marker in DirectoryMarkers)
        {
            try
            {
                if (Directory.Exists(Path.Combine(directory, marker)))
                {
                    return true;
                }
            }
            catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
            {
                // Ignore malformed marker paths and continue checking.
            }
        }

        foreach (var fileName in FileNames)
        {
            try
            {
                if (File.Exists(Path.Combine(directory, fileName)))
                {
                    return true;
                }
            }
            catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
            {
                // Ignore malformed marker paths and continue checking.
            }
        }

        foreach (var pattern in FilePatterns)
        {
            try
            {
                using var enumerator = Directory.EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly).GetEnumerator();
                if (enumerator.MoveNext())
                {
                    return true;
                }
            }
            catch (Exception ex) when (DirectoryWalker.IsFileSystemFailure(ex))
            {
                // Ignore inaccessible directories and continue checking.
            }
        }

        return false;
    }
}
