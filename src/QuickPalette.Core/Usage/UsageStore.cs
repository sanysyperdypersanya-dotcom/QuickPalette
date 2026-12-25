using System.Text.Json;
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
                return Recover("файл порожній");
            }

            if (usage.Version != UsageData.CurrentVersion)
            {
                return Recover($"непідтримувана версія {usage.Version}");
            }

            usage.Items ??= new Dictionary<string, UsageEntry>(StringComparer.Ordinal);
            return new UsageLoadResult(usage, null);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return Recover($"помилка читання: {ex.Message}");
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
            ? $"Не вдалося прочитати {Path.GetFileName(FilePath)} ({reason}). Історію запусків скинуто."
            : $"Файл {Path.GetFileName(FilePath)} пошкоджено ({reason}). Його перенесено в {Path.GetFileName(backup)}, історію запусків скинуто.";
        return new UsageLoadResult(new UsageData(), warning);
    }

    private static bool IsRecoverable(Exception ex) =>
        ex is JsonException or NotSupportedException or IOException or UnauthorizedAccessException;
}
