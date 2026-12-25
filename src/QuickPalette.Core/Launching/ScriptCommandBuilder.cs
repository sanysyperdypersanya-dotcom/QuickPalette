using QuickPalette.Core.Launching;

namespace QuickPalette.Core.Launching;

/// <summary>Builds interpreter command lines for supported script types, visible or hidden.</summary>
public static class ScriptCommandBuilder
{
    public static LaunchSpec Build(string scriptPath, string? arguments, bool runInConsole)
    {
        var path = (scriptPath ?? string.Empty).Trim();
        if (path.Length == 0)
        {
            throw new LaunchException("Не вказано шлях до скрипту.");
        }

        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension.Length == 0)
        {
            throw new LaunchException("Скрипт має мати розширення .ps1, .cmd, .bat, .py або .js.");
        }

        if (extension is not (".ps1" or ".cmd" or ".bat" or ".py" or ".js"))
        {
            throw new LaunchException(
                $"Непідтримуваний тип скрипту «{extension}». Підтримуються .ps1, .cmd, .bat, .py, .js.");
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
                throw new LaunchException($"Непідтримуваний тип скрипту «{extension}».");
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
