using System.Diagnostics;
using Microsoft.Win32;
using QuickPalette.Core.Localization;

namespace QuickPalette.Core.Startup;

/// <summary>Adds or removes QuickPalette from the current user's Windows Run key (HKCU).</summary>
public sealed class StartupRegistration
{
    public const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "QuickPalette";
    private const string BackgroundArgument = "--background";

    private readonly string _executablePath;
    private readonly string _runKeyPath;

    public StartupRegistration(string? executablePath = null, string? runKeyPath = null)
    {
        _executablePath = string.IsNullOrWhiteSpace(executablePath)
            ? Environment.ProcessPath
              ?? Process.GetCurrentProcess().MainModule?.FileName
              ?? throw new InvalidOperationException(L10n.T(
                  "Не вдалося визначити шлях до QuickPalette.exe.",
                  "Could not determine the QuickPalette.exe path."))
            : executablePath;
        _runKeyPath = string.IsNullOrWhiteSpace(runKeyPath) ? DefaultRunKeyPath : runKeyPath;
    }

    public static string BuildCommand(string executablePath)
    {
        var clean = executablePath.Trim().Trim('"');
        return $"\"{clean}\" {BackgroundArgument}";
    }

    public bool IsEnabled => GetCommand() is not null;

    public string? GetCommand()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: false);
        return key?.GetValue(ValueName) as string;
    }

    public void Enable()
    {
        using var key = Registry.CurrentUser.CreateSubKey(_runKeyPath, writable: true)
                        ?? throw new InvalidOperationException(L10n.T(
                            "Не вдалося відкрити розділ автозапуску в реєстрі.",
                            "Could not open the autostart registry key."));
        key.SetValue(ValueName, BuildCommand(_executablePath), RegistryValueKind.String);
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
