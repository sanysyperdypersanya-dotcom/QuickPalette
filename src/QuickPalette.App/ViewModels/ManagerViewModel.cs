using QuickPalette.Core;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Localization;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Startup;

namespace QuickPalette.App.ViewModels;

/// <summary>Top-level view model for the management window; composes catalog and settings pages.</summary>
public sealed class ManagerViewModel : ObservableObject
{
    private readonly Func<AppSettings, string?> _applySettings;
    private readonly Func<Task<int>> _rescanAsync;
    private readonly StartupRegistration _startup;
    private readonly Action<string> _openDirectory;

    private string? _statusMessage;
    private string? _errorMessage;
    private bool _autostartEnabled;

    public ManagerViewModel(
        Catalog catalog,
        AppSettings settings,
        Func<Catalog, string?> saveCatalog,
        Func<AppSettings, string?> applySettings,
        Func<Task<int>> rescanAsync,
        StartupRegistration startup,
        Action<string> openDirectory)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Catalog = new CatalogManagementViewModel(catalog, saveCatalog);
        Settings = new SettingsViewModel(settings);
        _applySettings = applySettings ?? throw new ArgumentNullException(nameof(applySettings));
        _rescanAsync = rescanAsync ?? throw new ArgumentNullException(nameof(rescanAsync));
        _startup = startup ?? throw new ArgumentNullException(nameof(startup));
        _openDirectory = openDirectory ?? throw new ArgumentNullException(nameof(openDirectory));
        _autostartEnabled = ReadAutostart();
    }

    public CatalogManagementViewModel Catalog { get; }

    public SettingsViewModel Settings { get; }

    public string DataDirectory => AppPaths.DataDirectory;

    public string LogDirectory => AppPaths.LogDirectory;

    public bool AutostartEnabled
    {
        get => _autostartEnabled;
        private set
        {
            if (SetProperty(ref _autostartEnabled, value))
            {
                OnPropertyChanged(nameof(AutostartStatus));
            }
        }
    }

    public string AutostartStatus => _autostartEnabled
        ? L10n.T("увімкнено", "enabled")
        : L10n.T("вимкнено", "disabled");

    public string? StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    public bool HasStatus => !string.IsNullOrWhiteSpace(_statusMessage);

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(_errorMessage);

    public bool SaveSettings()
    {
        ClearMessages();
        if (!Settings.TryCreateSettings(out var next, out var validationError))
        {
            ErrorMessage = validationError;
            return false;
        }

        string? applyError;
        try
        {
            applyError = _applySettings(next);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            applyError = L10n.F("Не вдалося застосувати налаштування: {0}", "Could not apply settings: {0}", ex.Message);
        }

        if (!string.IsNullOrWhiteSpace(applyError))
        {
            ErrorMessage = applyError;
            return false;
        }

        StatusMessage = L10n.T("Налаштування збережено.", "Settings saved.");
        return true;
    }

    public async Task<bool> SaveAndRescanAsync()
    {
        if (!SaveSettings())
        {
            return false;
        }

        ClearMessages();
        StatusMessage = L10n.T("Сканування…", "Scanning…");
        try
        {
            var count = await _rescanAsync();
            StatusMessage = L10n.F("Каталог оновлено. Елементів: {0}.", "Catalog updated. Items: {0}.", count);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = L10n.F("Не вдалося оновити каталог: {0}", "Could not refresh the catalog: {0}", ex.Message);
            return false;
        }
    }

    public bool SetAutostart(bool enabled)
    {
        ClearMessages();
        try
        {
            if (enabled)
            {
                _startup.Enable();
            }
            else
            {
                _startup.Disable();
            }

            AutostartEnabled = _startup.IsEnabled;
            StatusMessage = AutostartEnabled
                ? L10n.T("Автозапуск увімкнено.", "Autostart enabled.")
                : L10n.T("Автозапуск вимкнено.", "Autostart disabled.");
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            OnPropertyChanged(nameof(AutostartEnabled));
            OnPropertyChanged(nameof(AutostartStatus));
            ErrorMessage = L10n.F("Не вдалося змінити автозапуск: {0}", "Could not change autostart: {0}", ex.Message);
            return false;
        }
    }

    public void RefreshAutostart()
    {
        AutostartEnabled = ReadAutostart();
    }

    public void OpenDataFolder() => OpenDirectory(AppPaths.DataDirectory, L10n.T("даних", "data"));

    public void OpenLogFolder() => OpenDirectory(AppPaths.LogDirectory, L10n.T("журналів", "logs"));

    /// <summary>Re-raises localized labels after the UI language changes.</summary>
    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(AutostartStatus));
        Settings.RefreshLocalization();
        Catalog.RefreshLocalization();
    }

    public void ClearMessages()
    {
        StatusMessage = null;
        ErrorMessage = null;
    }

    private void OpenDirectory(string path, string label)
    {
        ClearMessages();
        try
        {
            _openDirectory(path);
            StatusMessage = L10n.F("Відкрито теку {0}.", "Opened the {0} folder.", label);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = L10n.F("Не вдалося відкрити теку {0}: {1}", "Could not open the {0} folder: {1}", label, ex.Message);
        }
    }

    private bool ReadAutostart()
    {
        try
        {
            return _startup.IsEnabled;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = L10n.F(
                "Не вдалося прочитати стан автозапуску: {0}",
                "Could not read autostart status: {0}",
                ex.Message);
            return false;
        }
    }
}
