using QuickPalette.Core.Launching;
using QuickPalette.Core.Settings;

namespace QuickPalette.Core.Launching;

/// <summary>Builds a browser search URL from settings only; the launcher never performs HTTP itself.</summary>
public static class WebSearchUrlBuilder
{
    private const string GoogleTemplate = "https://www.google.com/search?q={query}";
    private const string BingTemplate = "https://www.bing.com/search?q={query}";
    private const string DuckDuckGoTemplate = "https://duckduckgo.com/?q={query}";

    public static string Build(string? query, WebSearchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var text = (query ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            throw new LaunchException("Порожній пошуковий запит.");
        }

        var provider = (settings.Provider ?? string.Empty).Trim();
        string template;
        switch (provider.ToLowerInvariant())
        {
            case "google":
                template = GoogleTemplate;
                break;
            case "bing":
                template = BingTemplate;
                break;
            case "duckduckgo":
                template = DuckDuckGoTemplate;
                break;
            case "custom":
                template = settings.CustomTemplate ?? string.Empty;
                var validationError = WebSearchSettings.ValidateTemplate(template);
                if (validationError is not null)
                {
                    throw new LaunchException(validationError);
                }

                break;
            default:
                throw new LaunchException($"Невідомий постачальник пошуку: {settings.Provider}.");
        }

        return template.Replace("{query}", Uri.EscapeDataString(text), StringComparison.Ordinal);
    }
}
