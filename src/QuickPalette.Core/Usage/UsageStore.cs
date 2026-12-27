using System.Text.Json;
using QuickPalette.Core.Localization;
using QuickPalette.Core.Storage;

namespace QuickPalette.Core.Usage;

/// <summary>Loads and atomically writes usage.json, falling back to empty usage on corrupt input.</summary>
public sealed class UsageStore
{
    public UsageStore(string? directory = null)
    {
        var dataDirectory = directory ?? AppPaths.DataDirectory;
        FilePath = Path.Combine(dataDirectory, "usage.json");
    }

    public string FilePath { get; }

    public UsageLoadResult Load()
    {
        if (!File.Exists(FilePath))
        {
            return new UsageLoadResult(new UsageData(), null);
        }

        try
        {
            var usage = AtomicJsonFile.Read<UsageData>(FilePath);
            if (usage is null)
            {
                return Recover(L10n.T("файл порожній", "file is empty"));
            }

            if (usage.Version != UsageData.CurrentVersion)
            {
                return Recover(L10n.F(
                    "непідтримувана версія {0}",
                    "unsupported version {0}",
                    usage.Version));
            }

            usage.Items ??= new Dictionary<string, UsageEntry>(StringComparer.Ordinal);
            return new UsageLoadResult(usage, null);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return Recover(L10n.F("помилка читання: {0}", "read error: {0}", ex.Message));
        }
    }

    public void Save(UsageData usage)
    {
        usage.Version = UsageData.CurrentVersion;
        usage.Items ??= new Dictionary<string, UsageEntry>(StringComparer.Ordinal);
        AtomicJsonFile.Write(FilePath, usage);
    }

    private UsageLoadResult Recover(string reason)
    {
        var backup = AtomicJsonFile.TryQuarantine(FilePath);
        var warning = backup is null
            ? L10n.F(
                "Не вдалося прочитати {0} ({1}). Історію запусків скинуто.",
                "Could not read {0} ({1}). Launch history was reset.",
                Path.GetFileName(FilePath),
                reason)
            : L10n.F(
                "Файл {0} пошкоджено ({1}). Його перенесено в {2}, історію запусків скинуто.",
                "File {0} is corrupted ({1}). It was moved to {2} and launch history was reset.",
                Path.GetFileName(FilePath),
                reason,
                Path.GetFileName(backup));
        return new UsageLoadResult(new UsageData(), warning);
    }

    private static bool IsRecoverable(Exception ex) =>
        ex is JsonException or NotSupportedException or IOException or UnauthorizedAccessException;
}
