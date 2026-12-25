using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Input;
using QuickPalette.Core.Settings;

namespace QuickPalette.App.ViewModels;

/// <summary>Sources + General tabs: edits a copy of AppSettings and validates before applying.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private string _hotkey;
    private ThemeMode _theme;
    private bool _scanStartMenu;
    private bool _webSearchEnabled;
    private string _webProvider;
    private string _webCustomTemplate;

    public SettingsViewModel(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _hotkey = settings.Hotkey;
        _theme = settings.Theme;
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

    public IReadOnlyList<OptionItem<ThemeMode>> ThemeOptions { get; } =
    [
        new(ThemeMode.System, "Системна"),
        new(ThemeMode.Light, "Світла"),
        new(ThemeMode.Dark, "Темна"),
        new(ThemeMode.Aqua, "Аква — синьо-блакитна"),
        new(ThemeMode.Sunset, "Захід сонця — фіолетово-рожева"),
        new(ThemeMode.Forest, "Ліс — смарагдова"),
        new(ThemeMode.Rose, "Троянда — рожева"),
    ];

    public IReadOnlyList<OptionItem<string>> WebProviderOptions { get; } =
    [
        new("Google", "Google"),
        new("Bing", "Bing"),
        new("DuckDuckGo", "DuckDuckGo"),
        new("Custom", "Власний шаблон"),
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
            error = hotkeyError ?? "Некоректна гаряча комбінація.";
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
                error = $"Тека №{number}: {pathError}";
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
                error = $"Тека №{number} не існує: {path}";
                return false;
            }

            if (!int.TryParse(root.DepthText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var depth))
            {
                error = $"Тека №{number}: глибина має бути цілим числом.";
                return false;
            }

            var depthError = CatalogValidation.ValidateDepth(depth);
            if (depthError is not null)
            {
                error = $"Тека №{number}: {depthError}";
                return false;
            }

            var opener = new ProjectOpener(
                root.OpenerKind,
                root.OpenerKind == ProjectOpenerKind.Custom ? root.CustomTemplate.Trim() : null);
            var openerError = CatalogValidation.ValidateOpener(opener);
            if (openerError is not null)
            {
                error = $"Тека №{number}: {openerError}";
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
