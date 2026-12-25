using System.IO;
using Microsoft.Win32;
using QuickPalette.Core.Settings;
using AppThemeMode = QuickPalette.Core.Settings.ThemeMode;

namespace QuickPalette.App;

/// <summary>Swaps the merged theme dictionary on the running WPF application.</summary>
public sealed class ThemeService
{
    private const string LightDictionary = "Resources/Themes/Light.xaml";
    private const string DarkDictionary = "Resources/Themes/Dark.xaml";
    private readonly System.Windows.Application _application;
    private System.Windows.ResourceDictionary? _current;

    public ThemeService(System.Windows.Application application)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
    }

    public bool CurrentIsLight { get; private set; }

    public void Apply(AppThemeMode mode)
    {
        var light = IsLight(mode, SystemPrefersLight);
        var source = new Uri(light ? LightDictionary : DarkDictionary, UriKind.Relative);
        var dictionary = new System.Windows.ResourceDictionary { Source = source };

        if (_current is not null)
        {
            _application.Resources.MergedDictionaries.Remove(_current);
        }

        _application.Resources.MergedDictionaries.Add(dictionary);
        _current = dictionary;
        CurrentIsLight = light;
    }

    public static bool IsLight(AppThemeMode mode, Func<bool> systemIsLight)
    {
        ArgumentNullException.ThrowIfNull(systemIsLight);
        return mode switch
        {
            AppThemeMode.Light => true,
            AppThemeMode.Dark => false,
            _ => systemIsLight(),
        };
    }

    private static bool SystemPrefersLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                writable: false);
            if (key?.GetValue("AppsUseLightTheme") is int value)
            {
                return value != 0;
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            // Fall through to the light default.
        }

        return true;
    }
}
