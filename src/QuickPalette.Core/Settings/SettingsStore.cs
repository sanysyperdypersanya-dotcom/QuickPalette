using System.Text.Json;
using QuickPalette.Core.Localization;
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
                return Recover(L10n.T("файл порожній", "file is empty"));
            }

            if (settings.Version != AppSettings.CurrentVersion)
            {
                return Recover(L10n.F(
                    "непідтримувана версія {0}",
                    "unsupported version {0}",
                    settings.Version));
            }

            settings.ScanRoots ??= [];
            settings.WebSearch ??= new WebSearchSettings();
            return new SettingsLoadResult(settings, null);
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return Recover(L10n.F("помилка читання: {0}", "read error: {0}", ex.Message));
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
            ? L10n.F(
                "Не вдалося прочитати {0} ({1}). Застосовано налаштування за замовчуванням.",
                "Could not read {0} ({1}). Default settings were loaded.",
                Path.GetFileName(FilePath),
                reason)
            : L10n.F(
                "Файл {0} пошкоджено ({1}). Його перенесено в {2}, застосовано налаштування за замовчуванням.",
                "File {0} is corrupted ({1}). It was moved to {2} and default settings were loaded.",
                Path.GetFileName(FilePath),
                reason,
                Path.GetFileName(backup));
        return new SettingsLoadResult(new AppSettings(), warning);
    }

    private static bool IsRecoverable(Exception ex) =>
        ex is JsonException or NotSupportedException or IOException or UnauthorizedAccessException;
}
