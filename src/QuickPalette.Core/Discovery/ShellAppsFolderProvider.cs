using System.Collections;
using System.Runtime.InteropServices;

namespace QuickPalette.Core.Discovery;

/// <summary>Enumerates shell:AppsFolder via Shell.Application COM and returns raw entries for filtering.</summary>
public sealed class ShellAppsFolderProvider : IPackagedAppProvider
{
    public IReadOnlyList<PackagedAppInfo> GetApps()
    {
        var shellType = Type.GetTypeFromProgID("Shell.Application")
                        ?? throw new InvalidOperationException("COM-об'єкт Shell.Application недоступний.");
        object? shell = null;
        object? folder = null;
        object? items = null;

        try
        {
            shell = Activator.CreateInstance(shellType)
                    ?? throw new InvalidOperationException("Не вдалося створити Shell.Application.");
            dynamic shellObject = shell;
            folder = shellObject.NameSpace("shell:AppsFolder");
            if (folder is null)
            {
                throw new InvalidOperationException("Не вдалося відкрити shell:AppsFolder.");
            }

            dynamic folderObject = folder;
            items = folderObject.Items();
            if (items is null)
            {
                return [];
            }

            var result = new List<PackagedAppInfo>();
            foreach (dynamic item in (IEnumerable)items)
            {
                try
                {
                    string? name = item.Name as string;
                    string? path = item.Path as string;
                    if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(path))
                    {
                        result.Add(new PackagedAppInfo(name, path));
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Some shell items throw while their properties are read; skip just that item.
                }
            }

            return result;
        }
        finally
        {
            Release(items);
            Release(folder);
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
