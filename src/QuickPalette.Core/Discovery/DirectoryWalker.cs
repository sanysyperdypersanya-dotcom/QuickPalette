namespace QuickPalette.Core.Discovery;

/// <summary>Depth-limited, reparse-safe directory walk shared by project and script scanners.</summary>
internal static class DirectoryWalker
{
    private const int MaxDepthLimit = 12;

    private static readonly HashSet<string> ExcludedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules",
        ".git",
        ".hg",
        ".svn",
        "bin",
        "obj",
        ".vs",
        ".idea",
        "packages",
        "vendor",
        "__pycache__",
        ".venv",
        "venv",
        "dist",
        "build",
        ".next",
        ".nuxt",
        "target",
    };

    public static IEnumerable<(string Path, int Depth)> Walk(string root, int maxDepth, CancellationToken cancellationToken)
    {
        root = Path.GetFullPath(root);
        if (!Directory.Exists(root))
        {
            yield break;
        }

        maxDepth = Math.Clamp(maxDepth, 0, MaxDepthLimit);
        var stack = new Stack<(string Path, int Depth)>();
        stack.Push((root, 0));

        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = stack.Pop();
            yield return current;

            if (current.Depth >= maxDepth)
            {
                continue;
            }

            string[] children;
            try
            {
                children = Directory.GetDirectories(current.Path);
            }
            catch (Exception ex) when (IsFileSystemFailure(ex))
            {
                continue;
            }

            foreach (var child in children)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var attributes = File.GetAttributes(child);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }
                }
                catch (Exception ex) when (IsFileSystemFailure(ex))
                {
                    continue;
                }

                var name = Path.GetFileName(child);
                if (ExcludedDirectories.Contains(name))
                {
                    continue;
                }

                stack.Push((child, current.Depth + 1));
            }
        }
    }

    public static string NormalizeKey(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        return full.ToLowerInvariant();
    }

    public static bool IsFileSystemFailure(Exception ex) =>
        ex is UnauthorizedAccessException
            or IOException
            or System.Security.SecurityException
            or NotSupportedException
            or ArgumentException;
}
