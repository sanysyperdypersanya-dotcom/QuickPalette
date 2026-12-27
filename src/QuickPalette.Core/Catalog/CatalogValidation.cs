using QuickPalette.Core.Launching;
using QuickPalette.Core.Localization;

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
        string.IsNullOrWhiteSpace(name) ? L10n.T("Вкажіть назву елемента.", "Enter an item name.") : null;

    public static string? ValidateTarget(ItemKind kind, string? target)
    {
        var value = target?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            return L10n.T("Вкажіть ціль елемента.", "Enter an item target.");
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
                            : L10n.T("Файл програми не знайдено.", "Application file not found.");
                    }

                    return ResolveOnPath(value) is not null
                        ? null
                        : L10n.T("Програму не знайдено. Вкажіть повний шлях або AppUserModelID.",
                            "Application not found. Enter a full path or AppUserModelID.");

                case ItemKind.Folder:
                    return Path.IsPathFullyQualified(value) && Directory.Exists(value)
                        ? null
                        : L10n.T("Папка не існує.", "Folder does not exist.");

                case ItemKind.Project:
                    return Path.IsPathFullyQualified(value) && Directory.Exists(value)
                        ? null
                        : L10n.T("Тека проєкту не існує.", "Project folder does not exist.");

                case ItemKind.Script:
                    return Path.IsPathFullyQualified(value) && File.Exists(value)
                        ? null
                        : L10n.T("Файл скрипту не знайдено.", "Script file not found.");

                case ItemKind.File:
                    return Path.IsPathFullyQualified(value) && File.Exists(value)
                        ? null
                        : L10n.T("Файл не знайдено.", "File not found.");

                default:
                    return L10n.T("Невідомий тип елемента.", "Unknown item type.");
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return L10n.F("Некоректний шлях: {0}", "Invalid path: {0}", ex.Message);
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
                : L10n.T("Робоча тека не існує.", "Working directory does not exist.");
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return L10n.F("Некоректна робоча тека: {0}", "Invalid working directory: {0}", ex.Message);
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
        string.IsNullOrWhiteSpace(path) ? L10n.T("Вкажіть теку для сканування.", "Choose a folder to scan.") : null;

    public static string? ValidateDepth(int depth) =>
        depth is < MinDepth or > MaxDepth
            ? L10n.F("Глибина має бути від {0} до {1}.", "Depth must be between {0} and {1}.", MinDepth, MaxDepth)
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
