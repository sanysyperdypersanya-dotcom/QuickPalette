using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Input;
using QuickPalette.Core.Localization;
using QuickPalette.Core.Settings;

namespace QuickPalette.App.ViewModels;

/// <summary>Sources + General tabs: edits a copy of AppSettings and validates before applying.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private string _hotkey;
    private ThemeMode _theme;
    private VisualStyle _style;
    private AppLanguage _language;
    private bool _scanStartMenu;
    private bool _webSearchEnabled;
    private string _webProvider;
    private string _webCustomTemplate;

    public SettingsViewModel(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _hotkey = settings.Hotkey;
        _theme = settings.Theme;
        _style = settings.Style;
        _language = settings.Language;
        _scanStartMenu = settings.ScanStartMenu;
        _webSearchEnabled = settings.WebSearch.Enabled;
        _webProvider = string.IsNullOrWhiteSpace(settings.WebSearch.Provider) ? "Google" : settings.WebSearch.Provider;
        _webCustomTemplate = settings.WebSearch.CustomTemplate ?? string.Empty;
        ScanRoots = new ObservableCollection<ScanRootViewModel>(
            (settings.ScanRoots ?? []).Select(root => new ScanRootViewModel
            {
                Path = root.Path,
                DepthText = root.Depth.ToString(CultureInfo.InvariantCulture),
                OpenerKind = root.Opener?.Kind ?? ProjectOpenerKind.Explorer,
                CustomTemplate = root.Opener?.CustomTemplate ?? string.Empty,
            }));
    }

    public ObservableCollection<ScanRootViewModel> ScanRoots { get; }

    public IReadOnlyList<OptionItem<ThemeMode>> ThemeOptions =>
    [
        new(ThemeMode.System, L10n.T("Системна", "System")),
        new(ThemeMode.Light, L10n.T("Світла", "Light")),
        new(ThemeMode.Dark, L10n.T("Темна", "Dark")),
        new(ThemeMode.Aqua, L10n.T("Аква — синьо-блакитна", "Aqua — blue-cyan")),
        new(ThemeMode.Sunset, L10n.T("Захід сонця — фіолетово-рожева", "Sunset — violet-rose")),
        new(ThemeMode.Forest, L10n.T("Ліс — смарагдова", "Forest — emerald")),
        new(ThemeMode.Rose, L10n.T("Троянда — рожева", "Rose — pink")),
        new(ThemeMode.Transparent, L10n.T("Прозорий", "Transparent")),
    ];

    public IReadOnlyList<OptionItem<VisualStyle>> StyleOptions =>
    [
        new(VisualStyle.Standard, L10n.T("Стандартний", "Standard")),
        new(VisualStyle.Glass, "Glass"),
    ];

    public IReadOnlyList<OptionItem<string>> WebProviderOptions =>
    [
        new("Google", "Google"),
        new("Bing", "Bing"),
        new("DuckDuckGo", "DuckDuckGo"),
        new("Custom", L10n.T("Власний шаблон", "Custom template")),
    ];

    public IReadOnlyList<OptionItem<AppLanguage>> LanguageOptions =>
    [
        new(AppLanguage.Ukrainian, "Українська"),
        new(AppLanguage.English, "English"),
    ];

    public string Hotkey
    {
        get => _hotkey;
        set => SetProperty(ref _hotkey, value ?? string.Empty);
    }

    public ThemeMode Theme
    {
        get => _theme;
        set => SetProperty(ref _theme, value);
    }

    public VisualStyle Style
    {
        get => _style;
        set => SetProperty(ref _style, value);
    }

    public AppLanguage Language
    {
        get => _language;
        set => SetProperty(ref _language, value);
    }

    public bool ScanStartMenu
    {
        get => _scanStartMenu;
        set => SetProperty(ref _scanStartMenu, value);
    }

    public bool WebSearchEnabled
    {
        get => _webSearchEnabled;
        set => SetProperty(ref _webSearchEnabled, value);
    }

    public string WebProvider
    {
        get => _webProvider;
        set
        {
            if (SetProperty(ref _webProvider, value ?? "Google"))
            {
                OnPropertyChanged(nameof(IsCustomWebProvider));
            }
        }
    }

    public string WebCustomTemplate
    {
        get => _webCustomTemplate;
        set => SetProperty(ref _webCustomTemplate, value ?? string.Empty);
    }

    public bool IsCustomWebProvider => string.Equals(_webProvider, "Custom", StringComparison.Ordinal);

    /// <summary>Re-raises localized choices after the UI language changes.</summary>
    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(ThemeOptions));
        OnPropertyChanged(nameof(StyleOptions));
        OnPropertyChanged(nameof(WebProviderOptions));
        OnPropertyChanged(nameof(LanguageOptions));
        foreach (var root in ScanRoots)
        {
            root.RefreshLocalization();
        }
    }

    public ScanRootViewModel AddScanRoot(string path = "")
    {
        var root = new ScanRootViewModel { Path = path };
        ScanRoots.Add(root);
        return root;
    }

    public bool TryCreateSettings(out AppSettings settings, out string error)
    {
        settings = new AppSettings();

        if (!HotkeyGesture.TryParse(Hotkey, out var gesture, out var hotkeyError))
        {
            error = hotkeyError ?? L10n.T("Некоректна гаряча комбінація.", "Invalid hotkey.");
            return false;
        }

        var roots = new List<ScanRoot>(ScanRoots.Count);
        for (var i = 0; i < ScanRoots.Count; i++)
        {
            var root = ScanRoots[i];
            var number = i + 1;
            var path = root.Path.Trim();
            var pathError = CatalogValidation.ValidateScanRootPath(path);
            if (pathError is not null)
            {
                error = L10n.F("Тека №{0}: {1}", "Folder #{0}: {1}", number, pathError);
                return false;
            }

            bool isExistingDirectory;
            try
            {
                isExistingDirectory = Path.IsPathFullyQualified(path) && Directory.Exists(path);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
            {
                isExistingDirectory = false;
            }

            if (!isExistingDirectory)
            {
                error = L10n.F("Тека №{0} не існує: {1}", "Folder #{0} does not exist: {1}", number, path);
                return false;
            }

            if (!int.TryParse(root.DepthText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var depth))
            {
                error = L10n.F(
                    "Тека №{0}: глибина має бути цілим числом.",
                    "Folder #{0}: depth must be an integer.",
                    number);
                return false;
            }

            var depthError = CatalogValidation.ValidateDepth(depth);
            if (depthError is not null)
            {
                error = L10n.F("Тека №{0}: {1}", "Folder #{0}: {1}", number, depthError);
                return false;
            }

            var opener = new ProjectOpener(
                root.OpenerKind,
                root.OpenerKind == ProjectOpenerKind.Custom ? root.CustomTemplate.Trim() : null);
            var openerError = CatalogValidation.ValidateOpener(opener);
            if (openerError is not null)
            {
                error = L10n.F("Тека №{0}: {1}", "Folder #{0}: {1}", number, openerError);
                return false;
            }

            roots.Add(new ScanRoot
            {
                Path = path,
                Depth = depth,
                Opener = opener,
            });
        }

        var provider = string.IsNullOrWhiteSpace(WebProvider) ? "Google" : WebProvider;
        string? customTemplate = null;
        if (string.Equals(provider, "Custom", StringComparison.Ordinal))
        {
            var templateError = WebSearchSettings.ValidateTemplate(WebCustomTemplate);
            if (templateError is not null)
            {
                error = templateError;
                return false;
            }

            customTemplate = WebCustomTemplate.Trim();
        }

        settings = new AppSettings
        {
            Version = AppSettings.CurrentVersion,
            Hotkey = gesture!.Format(),
            Theme = Theme,
            Style = Style,
            Language = Language,
            ScanStartMenu = ScanStartMenu,
            ScanRoots = roots,
            WebSearch = new WebSearchSettings
            {
                Enabled = WebSearchEnabled,
                Provider = provider,
                CustomTemplate = customTemplate,
            },
        };
        error = string.Empty;
        return true;
    }
}
