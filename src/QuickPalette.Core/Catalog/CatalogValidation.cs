using QuickPalette.Core.Launching;

namespace QuickPalette.Core.Catalog;

/// <summary>Parsing and formatting for the free-form alias/keyword fields in the editor.</summary>
public static class CatalogText
{
    private static readonly char[] Separators = [',', ';', '\r', '\n'];

    public static List<string> ParseList(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var values = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in text.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Length > 0 && seen.Add(part))
            {
                values.Add(part);
            }
        }

        return values;
    }

    public static string FormatList(IEnumerable<string>? values) =>
        values is null ? string.Empty : string.Join(", ", values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()));
}

/// <summary>Validation shared by the catalog editor, the sources page and the settings store.</summary>
public static class CatalogValidation
{
    public const int MinDepth = 0;
    public const int MaxDepth = 6;

    public static string? ValidateName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "Вкажіть назву елемента." : null;

    public static string? ValidateTarget(ItemKind kind, string? target)
    {
        var value = target?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            return "Вкажіть ціль елемента.";
        }

        try
        {
            switch (kind)
            {
                case ItemKind.App:
                    if (LaunchSpecBuilder.IsPackagedAppId(value)
                        || value.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
                    {
                        return null;
                    }

                    if (Path.IsPathFullyQualified(value))
                    {
                        return File.Exists(value) || Directory.Exists(value)
                            ? null
                            : "Файл програми не знайдено.";
                    }

                    return ResolveOnPath(value) is not null
                        ? null
                        : "Програму не знайдено. Вкажіть повний шлях або AppUserModelID.";

                case ItemKind.Folder:
                    return Path.IsPathFullyQualified(value) && Directory.Exists(value)
                        ? null
                        : "Папка не існує.";

                case ItemKind.Project:
                    return Path.IsPathFullyQualified(value) && Directory.Exists(value)
                        ? null
                        : "Тека проєкту не існує.";

                case ItemKind.Script:
                    return Path.IsPathFullyQualified(value) && File.Exists(value)
                        ? null
                        : "Файл скрипту не знайдено.";

                case ItemKind.File:
                    return Path.IsPathFullyQualified(value) && File.Exists(value)
                        ? null
                        : "Файл не знайдено.";

                default:
                    return "Невідомий тип елемента.";
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return $"Некоректний шлях: {ex.Message}";
        }
    }

    public static string? ValidateWorkingDirectory(string? workingDirectory)
    {
        var value = workingDirectory?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            return Path.IsPathFullyQualified(value) && Directory.Exists(value)
                ? null
                : "Робоча тека не існує.";
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return $"Некоректна робоча тека: {ex.Message}";
        }
    }

    public static string? ValidateOpener(ProjectOpener? opener)
    {
        if (opener is null)
        {
            return null;
        }

        return opener.Kind == ProjectOpenerKind.Custom
            ? LaunchSpecBuilder.ValidateTemplate(opener.CustomTemplate)
            : null;
    }

    public static string? ValidateScanRootPath(string? path) =>
        string.IsNullOrWhiteSpace(path) ? "Вкажіть теку для сканування." : null;

    public static string? ValidateDepth(int depth) =>
        depth is < MinDepth or > MaxDepth
            ? $"Глибина має бути від {MinDepth} до {MaxDepth}."
            : null;

    private static string? ResolveOnPath(string fileName)
    {
        if (fileName.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]) >= 0)
        {
            return null;
        }

        var pathVariable = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in pathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                var candidate = Path.Combine(directory, fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
            {
                // Ignore malformed PATH entries.
            }
        }

        return null;
    }
}
