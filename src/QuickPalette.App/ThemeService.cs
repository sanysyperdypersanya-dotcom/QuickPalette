using System.IO;
using Microsoft.Win32;
using QuickPalette.Core.Settings;
using AppThemeMode = QuickPalette.Core.Settings.ThemeMode;

namespace QuickPalette.App;

/// <summary>Swaps the merged theme dictionary on the running WPF application.</summary>
public sealed class ThemeService
{
    public const string LightDictionary = "Resources/Themes/Light.xaml";
    public const string DarkDictionary = "Resources/Themes/Dark.xaml";
    public const string AquaDictionary = "Resources/Themes/Aqua.xaml";
    public const string SunsetDictionary = "Resources/Themes/Sunset.xaml";
    public const string ForestDictionary = "Resources/Themes/Forest.xaml";
    public const string RoseDictionary = "Resources/Themes/Rose.xaml";
    public const string TransparentDictionary = "Resources/Themes/Transparent.xaml";
    public const string StandardStyleDictionary = "Resources/Styles/Standard.xaml";
    public const string AppleStyleDictionary = "Resources/Styles/Apple.xaml";

    private readonly System.Windows.Application _application;
    private System.Windows.ResourceDictionary? _currentTheme;
    private System.Windows.ResourceDictionary? _currentStyle;

    public ThemeService(System.Windows.Application application)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
    }

    public bool CurrentIsLight { get; private set; }

    /// <summary>Applies the independent color theme and structural style dictionaries.</summary>
    public void Apply(AppThemeMode mode, VisualStyle style)
    {
        ApplyTheme(mode);
        ApplyStyle(style);
    }

    public void ApplyTheme(AppThemeMode mode)
    {
        var path = GetDictionaryPath(mode, SystemPrefersLight);
        var source = new Uri(path, UriKind.Relative);
        var dictionary = new System.Windows.ResourceDictionary { Source = source };

        if (_currentTheme is not null)
        {
            _application.Resources.MergedDictionaries.Remove(_currentTheme);
        }

        _application.Resources.MergedDictionaries.Add(dictionary);
        _currentTheme = dictionary;
        CurrentIsLight = string.Equals(path, LightDictionary, StringComparison.Ordinal);
    }

    public void ApplyStyle(VisualStyle style)
    {
        var path = GetStyleDictionaryPath(style);
        var source = new Uri(path, UriKind.Relative);
        var dictionary = new System.Windows.ResourceDictionary { Source = source };

        if (_currentStyle is not null)
        {
            _application.Resources.MergedDictionaries.Remove(_currentStyle);
        }

        _application.Resources.MergedDictionaries.Add(dictionary);
        _currentStyle = dictionary;
    }

    public static string GetStyleDictionaryPath(VisualStyle style) =>
        style == VisualStyle.Apple ? AppleStyleDictionary : StandardStyleDictionary;

    /// <summary>Maps a theme mode to its resource dictionary; System picks Light or Dark from Windows.</summary>
    public static string GetDictionaryPath(AppThemeMode mode, Func<bool> systemIsLight)
    {
        ArgumentNullException.ThrowIfNull(systemIsLight);
        return mode switch
        {
            AppThemeMode.Light => LightDictionary,
            AppThemeMode.Dark => DarkDictionary,
            AppThemeMode.Aqua => AquaDictionary,
            AppThemeMode.Sunset => SunsetDictionary,
            AppThemeMode.Forest => ForestDictionary,
            AppThemeMode.Rose => RoseDictionary,
            AppThemeMode.Transparent => TransparentDictionary,
            _ => systemIsLight() ? LightDictionary : DarkDictionary,
        };
    }

    public static bool IsLight(AppThemeMode mode, Func<bool> systemIsLight)
    {
        ArgumentNullException.ThrowIfNull(systemIsLight);
        return mode switch
        {
            AppThemeMode.Light => true,
            AppThemeMode.Dark or AppThemeMode.Aqua or AppThemeMode.Sunset or AppThemeMode.Forest or AppThemeMode.Rose
                or AppThemeMode.Transparent => false,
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
