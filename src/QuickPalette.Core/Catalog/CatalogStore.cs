using System.Text.Json;
using QuickPalette.Core.Localization;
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
                return Recover(L10n.T("файл порожній", "file is empty"));
            }

            if (document.Version != Catalog.CurrentVersion)
            {
                return Recover(L10n.F(
                    "непідтримувана версія {0}",
                    "unsupported version {0}",
                    document.Version));
            }

            document.Items ??= [];
            return new CatalogLoadResult(document, null);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return Recover(L10n.F("помилка читання: {0}", "read error: {0}", ex.Message));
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
            ? L10n.F(
                "Не вдалося прочитати {0} ({1}). Застосовано порожній каталог.",
                "Could not read {0} ({1}). An empty catalog was loaded.",
                Path.GetFileName(FilePath),
                reason)
            : L10n.F(
                "Файл {0} пошкоджено ({1}). Його перенесено в {2}, застосовано порожній каталог.",
                "File {0} is corrupted ({1}). It was moved to {2} and an empty catalog was loaded.",
                Path.GetFileName(FilePath),
                reason,
                Path.GetFileName(backup));
        return new CatalogLoadResult(new Catalog(), warning);
    }

    private static bool IsRecoverable(Exception ex) =>
        ex is JsonException or NotSupportedException or IOException or UnauthorizedAccessException;
}
