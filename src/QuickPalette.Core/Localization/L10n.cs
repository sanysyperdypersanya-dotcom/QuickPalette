using System.Globalization;

namespace QuickPalette.Core.Localization;

public enum AppLanguage
{
    Ukrainian = 0,
    English = 1,
}

/// <summary>Process-wide UI language and inline translation helpers.</summary>
public static class L10n
{
    private static AppLanguage _currentLanguage = AppLanguage.Ukrainian;

    public static AppLanguage CurrentLanguage => _currentLanguage;

    public static event Action<AppLanguage>? LanguageChanged;

    public static void SetLanguage(AppLanguage language)
    {
        if (_currentLanguage == language)
        {
            return;
        }

        _currentLanguage = language;
        LanguageChanged?.Invoke(language);
    }

    public static bool IsEnglish => _currentLanguage == AppLanguage.English;

    public static string T(string ukrainian, string english) => IsEnglish ? english : ukrainian;

    public static string F(string ukrainianFormat, string englishFormat, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(ukrainianFormat, englishFormat), args);
}
