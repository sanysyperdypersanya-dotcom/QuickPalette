using System.Text.Json;
using QuickPalette.Core.Storage;

namespace QuickPalette.Core.Settings;

public sealed record SettingsLoadResult(AppSettings Settings, string? Warning);

/// <summary>Loads and atomically writes settings.json, falling back to defaults on corrupt input.</summary>
public sealed class SettingsStore
{
    public SettingsStore(string? directory = null)
    {
        var dataDirectory = directory ?? AppPaths.DataDirectory;
        FilePath = Path.Combine(dataDirectory, "settings.json");
    }

    public string FilePath { get; }

    public SettingsLoadResult Load()
    {
        if (!File.Exists(FilePath))
        {
            return new SettingsLoadResult(new AppSettings(), null);
        }

        try
        {
            var settings = AtomicJsonFile.Read<AppSettings>(FilePath);
            if (settings is null)
            {
                return Recover("файл порожній");
            }

            if (settings.Version != AppSettings.CurrentVersion)
            {
                return Recover($"непідтримувана версія {settings.Version}");
            }

            settings.ScanRoots ??= [];
            settings.WebSearch ??= new WebSearchSettings();
            return new SettingsLoadResult(settings, null);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return Recover($"помилка читання: {ex.Message}");
        }
    }

    public void Save(AppSettings settings)
    {
        settings.Version = AppSettings.CurrentVersion;
        settings.ScanRoots ??= [];
        settings.WebSearch ??= new WebSearchSettings();
        AtomicJsonFile.Write(FilePath, settings);
    }

    private SettingsLoadResult Recover(string reason)
    {
        var backup = AtomicJsonFile.TryQuarantine(FilePath);
        var warning = backup is null
            ? $"Не вдалося прочитати {Path.GetFileName(FilePath)} ({reason}). Застосовано налаштування за замовчуванням."
            : $"Файл {Path.GetFileName(FilePath)} пошкоджено ({reason}). Його перенесено в {Path.GetFileName(backup)}, застосовано налаштування за замовчуванням.";
        return new SettingsLoadResult(new AppSettings(), warning);
    }

    private static bool IsRecoverable(Exception ex) =>
        ex is JsonException or NotSupportedException or IOException or UnauthorizedAccessException;
}
