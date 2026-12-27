using System.Text.Json.Serialization;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Localization;

namespace QuickPalette.Core.Settings;

public enum ThemeMode
{
    System,
    Light,
    Dark,
    Aqua,
    Sunset,
    Forest,
    Rose,
    Transparent,
}

[JsonConverter(typeof(VisualStyleJsonConverter))]
public enum VisualStyle
{
    Standard,
    Glass,
}

public sealed class AppSettings
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public string Hotkey { get; set; } = "Ctrl+Alt+Space";

    public ThemeMode Theme { get; set; } = ThemeMode.Transparent;

    public VisualStyle Style { get; set; } = VisualStyle.Glass;

    public AppLanguage Language { get; set; } = AppLanguage.Ukrainian;

    public bool ScanStartMenu { get; set; } = true;

    public List<ScanRoot> ScanRoots { get; set; } = [];

    public WebSearchSettings WebSearch { get; set; } = new();
}

public sealed class ScanRoot
{
    public string Path { get; set; } = string.Empty;

    public int Depth { get; set; } = 3;

    public ProjectOpener Opener { get; set; } = new();
}

public sealed class WebSearchSettings
{
    public bool Enabled { get; set; }

    public string Provider { get; set; } = "Google";

    public string? CustomTemplate { get; set; }

    /// <summary>Returns null when the template is a valid https URL containing the literal {query} placeholder.</summary>
    public static string? ValidateTemplate(string? template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return L10n.T("Шаблон пошуку не може бути порожнім.", "Search template cannot be empty.");
        }

        if (!template.Contains("{query}", StringComparison.Ordinal))
        {
            return L10n.T("Шаблон має містити {query}.", "Template must contain {query}.");
        }

        var probe = template.Replace("{query}", "test", StringComparison.Ordinal);
        if (!Uri.TryCreate(probe, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return L10n.T("Шаблон має бути абсолютною https-адресою.", "Template must be an absolute https URL.");
        }

        return null;
    }
}
