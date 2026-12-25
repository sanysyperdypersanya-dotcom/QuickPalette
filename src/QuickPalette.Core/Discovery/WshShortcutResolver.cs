using System.Runtime.InteropServices;

namespace QuickPalette.Core.Discovery;

/// <summary>Resolves .lnk metadata through the built-in WScript.Shell COM object.</summary>
public sealed class WshShortcutResolver : IShortcutResolver
{
    public ShortcutInfo? Resolve(string shortcutPath)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell")
                   ?? throw new InvalidOperationException("COM-об'єкт WScript.Shell недоступний.");

        object? shell = null;
        object? shortcut = null;
        try
        {
            shell = Activator.CreateInstance(type)
                    ?? throw new InvalidOperationException("Не вдалося створити WScript.Shell.");

            dynamic wsh = shell;
            shortcut = wsh.CreateShortcut(shortcutPath);
            dynamic link = shortcut;

            string target = (string)(link.TargetPath ?? string.Empty);
            if (string.IsNullOrWhiteSpace(target))
            {
                return null;
            }

            string arguments = (string)(link.Arguments ?? string.Empty);
            string workingDirectory = (string)(link.WorkingDirectory ?? string.Empty);
            return new ShortcutInfo(target, arguments, workingDirectory);
        }
        finally
        {
            Release(shortcut);
            Release(shell);
        }
    }

    private static void Release(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.FinalReleaseComObject(comObject);
        }
    }
}
