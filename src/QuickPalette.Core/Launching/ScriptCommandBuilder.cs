using QuickPalette.Core.Launching;
using QuickPalette.Core.Localization;

namespace QuickPalette.Core.Launching;

/// <summary>Builds interpreter command lines for supported script types, visible or hidden.</summary>
public static class ScriptCommandBuilder
{
    public static LaunchSpec Build(string scriptPath, string? arguments, bool runInConsole)
    {
        var path = (scriptPath ?? string.Empty).Trim();
        if (path.Length == 0)
        {
            throw new LaunchException(L10n.T("Не вказано шлях до скрипту.", "No script path specified."));
        }

        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension.Length == 0)
        {
            throw new LaunchException(L10n.T(
                "Скрипт має мати розширення .ps1, .cmd, .bat, .py або .js.",
                "Script must have a .ps1, .cmd, .bat, .py, or .js extension."));
        }

        if (extension is not (".ps1" or ".cmd" or ".bat" or ".py" or ".js"))
        {
            throw new LaunchException(L10n.F(
                "Непідтримуваний тип скрипту «{0}». Підтримуються .ps1, .cmd, .bat, .py, .js.",
                "Unsupported script type “{0}”. Supported: .ps1, .cmd, .bat, .py, .js.",
                extension));
        }

        var workingDirectory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(workingDirectory))
        {
            workingDirectory = null;
        }

        var extra = (arguments ?? string.Empty).Trim();
        var hidden = !runInConsole;
        var quotedPath = CommandLine.Quote(path);

        string fileName;
        string builtArguments;

        switch (extension)
        {
            case ".ps1":
                fileName = "powershell.exe";
                var hiddenSwitch = hidden ? " -WindowStyle Hidden" : string.Empty;
                builtArguments = Join(
                    $"-NoLogo -NoProfile -ExecutionPolicy Bypass{hiddenSwitch} -File {quotedPath}",
                    extra);
                break;

            case ".cmd":
            case ".bat":
                fileName = "cmd.exe";
                var extraPart = extra.Length > 0 ? $" {extra}" : string.Empty;
                builtArguments = $"/d /s /c \"\"{path}\"{extraPart}\"";
                break;

            case ".py":
                fileName = "python.exe";
                builtArguments = Join(quotedPath, extra);
                break;

            case ".js":
                fileName = "node.exe";
                builtArguments = Join(quotedPath, extra);
                break;

            default:
                throw new LaunchException(L10n.F(
                    "Непідтримуваний тип скрипту «{0}».",
                    "Unsupported script type “{0}”.",
                    extension));
        }

        return new LaunchSpec(
            fileName,
            builtArguments,
            workingDirectory,
            UseShellExecute: false,
            CreateNoWindow: hidden);
    }

    private static string Join(string first, string second) =>
        second.Length == 0 ? first : $"{first} {second}";
}
