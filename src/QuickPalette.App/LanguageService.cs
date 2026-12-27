using QuickPalette.Core.Localization;

namespace QuickPalette.App;

/// <summary>Swaps the merged WPF string dictionary and updates the process-wide UI language.</summary>
public sealed class LanguageService
{
    public const string UkrainianDictionary = "Resources/Lang/Uk.xaml";
    public const string EnglishDictionary = "Resources/Lang/En.xaml";

    private readonly System.Windows.Application _application;
    private System.Windows.ResourceDictionary? _current;

    public LanguageService(System.Windows.Application application)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
    }

    public void Apply(AppLanguage language)
    {
        var path = GetDictionaryPath(language);
        var dictionary = new System.Windows.ResourceDictionary
        {
            Source = new Uri(path, UriKind.Relative),
        };

        if (_current is not null)
        {
            _application.Resources.MergedDictionaries.Remove(_current);
        }

        _application.Resources.MergedDictionaries.Add(dictionary);
        _current = dictionary;
        L10n.SetLanguage(language);
    }

    public static string GetDictionaryPath(AppLanguage language) =>
        language == AppLanguage.English ? EnglishDictionary : UkrainianDictionary;
}
