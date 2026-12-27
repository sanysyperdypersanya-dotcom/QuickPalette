using QuickPalette.Core.Catalog;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Localization;

namespace QuickPalette.Core.Launching;

/// <summary>Turns catalog items into concrete launch specs for apps, folders, projects and scripts.</summary>
public static class LaunchSpecBuilder
{
    private const string VsCodeTemplate = "code.cmd \"{path}\"";
    private const string WindowsTerminalTemplate = "wt.exe -d \"{path}\"";

    public static LaunchSpec Build(CatalogItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Kind switch
        {
            ItemKind.App => BuildApp(item),
            ItemKind.Folder => BuildFolder(item),
            ItemKind.Project => BuildProject(item),
            ItemKind.Script => ScriptCommandBuilder.Build(item.Target, item.Arguments, item.RunInConsole),
            ItemKind.File => BuildFile(item),
            _ => throw new LaunchException(L10n.T("Невідомий тип елемента каталогу.", "Unknown catalog item type.")),
        };
    }

    /// <summary>Validates a project opener command template. Returns null for a valid template.</summary>
    public static string? ValidateTemplate(string? template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return L10n.T("Шаблон запуску не може бути порожнім.", "Launch template cannot be empty.");
        }

        if (!template.Contains(CommandLine.PathPlaceholder, StringComparison.Ordinal))
        {
            return L10n.T("Шаблон запуску має містити {path}.", "Launch template must contain {path}.");
        }

        if (!CommandLine.HasBalancedQuotes(template))
        {
            return L10n.T("У шаблоні запуску непарні лапки.", "Launch template has unbalanced quotes.");
        }

        var trimmed = template.TrimStart();
        if (trimmed.StartsWith(CommandLine.PathPlaceholder, StringComparison.Ordinal)
            || trimmed.StartsWith($"\"{CommandLine.PathPlaceholder}", StringComparison.Ordinal))
        {
            return L10n.T("Шаблон має починатися з назви або шляху програми, а не з {path}.",
                "Template must start with an application name or path, not {path}.");
        }

        return null;
    }

    private static LaunchSpec BuildApp(CatalogItem item)
    {
        var target = item.Target.Trim();
        if (target.Length == 0)
        {
            throw new LaunchException(L10n.T("Не вказано шлях до програми або ідентифікатор застосунку.",
                "No application path or application ID specified."));
        }

        var workingDirectory = Clean(item.WorkingDirectory);

        if (IsShellTarget(target))
        {
            var shellTarget = target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                ? target
                : $"shell:AppsFolder\\{target}";
            return new LaunchSpec(
                "explorer.exe",
                CommandLine.Quote(shellTarget),
                workingDirectory,
                UseShellExecute: true);
        }

        if (workingDirectory is null && Path.IsPathRooted(target))
        {
            var directory = Path.GetDirectoryName(target);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                workingDirectory = directory;
            }
        }

        return new LaunchSpec(
            target,
            item.Arguments.Trim(),
            workingDirectory,
            UseShellExecute: true);
    }

    private static LaunchSpec BuildFolder(CatalogItem item)
    {
        var target = item.Target.Trim();
        if (target.Length == 0)
        {
            throw new LaunchException(L10n.T("Не вказано шлях до папки.", "No folder path specified."));
        }

        return new LaunchSpec(
            "explorer.exe",
            CommandLine.Quote(target),
            target,
            UseShellExecute: true);
    }

    private static LaunchSpec BuildFile(CatalogItem item)
    {
        var target = item.Target.Trim();
        if (target.Length == 0)
        {
            throw new LaunchException(L10n.T("Не вказано шлях до файлу.", "No file path specified."));
        }

        return new LaunchSpec(target, string.Empty, WorkingDirectory: null, UseShellExecute: true);
    }

    private static LaunchSpec BuildProject(CatalogItem item)
    {
        var target = item.Target.Trim();
        if (target.Length == 0)
        {
            throw new LaunchException(L10n.T("Не вказано шлях до проєкту.", "No project path specified."));
        }

        var opener = item.Opener ?? new ProjectOpener();
        return opener.Kind switch
        {
            ProjectOpenerKind.Explorer => new LaunchSpec(
                "explorer.exe",
                CommandLine.Quote(target),
                target,
                UseShellExecute: true),
            ProjectOpenerKind.VsCode => BuildCommandTemplate(VsCodeTemplate, target),
            ProjectOpenerKind.WindowsTerminal => BuildCommandTemplate(WindowsTerminalTemplate, target),
            ProjectOpenerKind.Custom => BuildCommandTemplate(opener.CustomTemplate, target),
            _ => throw new LaunchException(L10n.T("Невідомий спосіб відкриття проєкту.", "Unknown project opener.")),
        };
    }

    private static LaunchSpec BuildCommandTemplate(string? template, string path)
    {
        var validationError = ValidateTemplate(template);
        if (validationError is not null)
        {
            throw new LaunchException(validationError);
        }

        var expanded = CommandLine.ExpandTemplate(template!, path);

        var text = expanded.Trim();
        string fileName;
        string arguments;

        if (text.StartsWith('"'))
        {
            var closing = text.IndexOf('"', 1);
            if (closing < 0)
            {
                throw new LaunchException(L10n.T("У шаблоні запуску непарні лапки.", "Launch template has unbalanced quotes."));
            }

            fileName = text[1..closing].Trim();
            arguments = text[(closing + 1)..].Trim();
        }
        else
        {
            var split = text.IndexOfAny([' ', '\t']);
            if (split < 0)
            {
                fileName = text;
                arguments = string.Empty;
            }
            else
            {
                fileName = text[..split];
                arguments = text[(split + 1)..].Trim();
            }
        }

        if (fileName.Length == 0)
        {
            throw new LaunchException(L10n.T("Шаблон запуску не містить назви програми.",
                "Launch template does not contain an application name."));
        }

        return new LaunchSpec(fileName, arguments, path, UseShellExecute: true);
    }

    /// <summary>True for a packaged-application AppUserModelID such as Name_hash!AppId.</summary>
    public static bool IsPackagedAppId(string? target) =>
        !string.IsNullOrWhiteSpace(target)
        && target.Contains('!')
        && !Path.IsPathRooted(target)
        && !target.Contains('\\')
        && !target.Contains('/');

    private static bool IsShellTarget(string target) =>
        target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
        || IsPackagedAppId(target);

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
