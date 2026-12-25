using System.Text.Json;
using QuickPalette.Core.Storage;

namespace QuickPalette.Core.Catalog;

/// <summary>Loads and atomically writes catalog.json; corrupt or future-version files are quarantined.</summary>
public sealed class CatalogStore
{
    public CatalogStore(string? directory = null)
    {
        var dataDirectory = directory ?? AppPaths.DataDirectory;
        FilePath = Path.Combine(dataDirectory, "catalog.json");
    }

    public string FilePath { get; }

    public CatalogLoadResult Load()
    {
        if (!File.Exists(FilePath))
        {
            return new CatalogLoadResult(new Catalog(), null);
        }

        try
        {
            var document = AtomicJsonFile.Read<Catalog>(FilePath);
            if (document is null)
            {
                return Recover("файл порожній");
            }

            if (document.Version != Catalog.CurrentVersion)
            {
                return Recover($"непідтримувана версія {document.Version}");
            }

            document.Items ??= [];
            return new CatalogLoadResult(document, null);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return Recover($"помилка читання: {ex.Message}");
        }
    }

    public void Save(Catalog catalog)
    {
        catalog.Version = Catalog.CurrentVersion;
        catalog.Items ??= [];
        AtomicJsonFile.Write(FilePath, catalog);
    }

    private CatalogLoadResult Recover(string reason)
    {
        var backup = AtomicJsonFile.TryQuarantine(FilePath);
        var warning = backup is null
            ? $"Не вдалося прочитати {Path.GetFileName(FilePath)} ({reason}). Застосовано порожній каталог."
            : $"Файл {Path.GetFileName(FilePath)} пошкоджено ({reason}). Його перенесено в {Path.GetFileName(backup)}, застосовано порожній каталог.";
        return new CatalogLoadResult(new Catalog(), warning);
    }

    private static bool IsRecoverable(Exception ex) =>
        ex is JsonException or NotSupportedException or IOException or UnauthorizedAccessException;
}
