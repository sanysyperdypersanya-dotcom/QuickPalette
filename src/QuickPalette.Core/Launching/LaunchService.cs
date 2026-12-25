using System.ComponentModel;
using System.Diagnostics;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Usage;

namespace QuickPalette.Core.Launching;

/// <summary>
/// Launches local items with ShellExecute/interpreter specs and opens web searches in the default
/// browser via URL only. Usage is recorded strictly after a successful launch.
/// </summary>
public sealed class LaunchService : ILauncher
{
    private readonly UsageData _usage;
    private readonly Action<LaunchSpec> _processStarter;
    private readonly Action<string> _urlOpener;
    private readonly Action<UsageData>? _usagePersister;
    private readonly Func<DateTimeOffset> _clock;

    public LaunchService(
        UsageData? usage = null,
        Action<LaunchSpec>? processStarter = null,
        Action<string>? urlOpener = null,
        Action<UsageData>? usagePersister = null,
        Func<DateTimeOffset>? clock = null)
    {
        _usage = usage ?? new UsageData();
        _processStarter = processStarter ?? StartProcess;
        _urlOpener = urlOpener ?? OpenDefaultBrowser;
        _usagePersister = usagePersister;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public LaunchResult Launch(CatalogItem item)
    {
        if (item is null)
        {
            return LaunchResult.Fail("Не вказано елемент для запуску.");
        }

        LaunchSpec spec;
        try
        {
            spec = LaunchSpecBuilder.Build(item);
        }
        catch (LaunchException ex)
        {
            return LaunchResult.Fail(ex.Message);
        }

        var validationError = ValidateBeforeLaunch(item, spec);
        if (validationError is not null)
        {
            return LaunchResult.Fail(validationError);
        }

        try
        {
            _processStarter(spec);
        }
        catch (Exception ex) when (IsLaunchFailure(ex))
        {
            var name = string.IsNullOrWhiteSpace(item.Name) ? item.Target : item.Name;
            return LaunchResult.Fail($"Не вдалося запустити «{name}»: {ex.Message}");
        }

        RecordUsage(item);
        return LaunchResult.Ok();
    }

    public LaunchResult OpenWebSearch(string query, WebSearchSettings settings)
    {
        if (settings is null)
        {
            return LaunchResult.Fail("Налаштування пошуку відсутні.");
        }

        if (!settings.Enabled)
        {
            return LaunchResult.Fail("Пошук в інтернеті вимкнено в налаштуваннях.");
        }

        string url;
        try
        {
            url = WebSearchUrlBuilder.Build(query, settings);
        }
        catch (LaunchException ex)
        {
            return LaunchResult.Fail(ex.Message);
        }

        try
        {
            _urlOpener(url);
        }
        catch (Exception ex) when (IsLaunchFailure(ex))
        {
            return LaunchResult.Fail($"Не вдалося відкрити браузер: {ex.Message}");
        }

        return LaunchResult.Ok();
    }

    private static string? ValidateBeforeLaunch(CatalogItem item, LaunchSpec spec)
    {
        if (!string.IsNullOrWhiteSpace(spec.WorkingDirectory) && !Directory.Exists(spec.WorkingDirectory))
        {
            return $"Робочу папку не знайдено: {spec.WorkingDirectory}";
        }

        var target = item.Target.Trim();
        switch (item.Kind)
        {
            case ItemKind.Folder:
                return Directory.Exists(target) ? null : $"Папку не знайдено: {target}";

            case ItemKind.Project:
                return Directory.Exists(target) ? null : $"Папку проєкту не знайдено: {target}";

            case ItemKind.Script:
                return File.Exists(target) ? null : $"Скрипт не знайдено: {target}";

            case ItemKind.File:
                return File.Exists(target) ? null : $"Файл не знайдено: {target}";

            case ItemKind.App:
                if (Path.IsPathRooted(target) && !File.Exists(target) && !Directory.Exists(target))
                {
                    return $"Програму не знайдено: {target}";
                }

                return null;

            default:
                return null;
        }
    }

    private void RecordUsage(CatalogItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            return;
        }

        try
        {
            _usage.RecordLaunch(item.Id, _clock());
        }
        catch (ArgumentException)
        {
            return;
        }

        try
        {
            _usagePersister?.Invoke(_usage);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A failed history write must not turn an already successful launch into an error.
        }
    }

    private static bool IsLaunchFailure(Exception ex) =>
        ex is Win32Exception
            or InvalidOperationException
            or IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException;

    private static void StartProcess(LaunchSpec spec)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = spec.FileName,
            Arguments = spec.Arguments,
            UseShellExecute = spec.UseShellExecute,
            CreateNoWindow = spec.CreateNoWindow,
        };

        if (!string.IsNullOrWhiteSpace(spec.WorkingDirectory))
        {
            startInfo.WorkingDirectory = spec.WorkingDirectory;
        }

        using var process = Process.Start(startInfo);
    }

    private static void OpenDefaultBrowser(string url)
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = url,
            UseShellExecute = true,
        });
    }
}
