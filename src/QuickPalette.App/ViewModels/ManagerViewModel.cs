using QuickPalette.Core;
using QuickPalette.Core.Catalog;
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

    public string AutostartStatus => _autostartEnabled ? "увімкнено" : "вимкнено";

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
            applyError = $"Не вдалося застосувати налаштування: {ex.Message}";
        }

        if (!string.IsNullOrWhiteSpace(applyError))
        {
            ErrorMessage = applyError;
            return false;
        }

        StatusMessage = "Налаштування збережено.";
        return true;
    }

    public async Task<bool> SaveAndRescanAsync()
    {
        if (!SaveSettings())
        {
            return false;
        }

        ClearMessages();
        StatusMessage = "Сканування…";
        try
        {
            var count = await _rescanAsync();
            StatusMessage = $"Каталог оновлено. Елементів: {count}.";
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = $"Не вдалося оновити каталог: {ex.Message}";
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
            StatusMessage = AutostartEnabled ? "Автозапуск увімкнено." : "Автозапуск вимкнено.";
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            OnPropertyChanged(nameof(AutostartEnabled));
            OnPropertyChanged(nameof(AutostartStatus));
            ErrorMessage = $"Не вдалося змінити автозапуск: {ex.Message}";
            return false;
        }
    }

    public void RefreshAutostart()
    {
        AutostartEnabled = ReadAutostart();
    }

    public void OpenDataFolder() => OpenDirectory(AppPaths.DataDirectory, "даних");

    public void OpenLogFolder() => OpenDirectory(AppPaths.LogDirectory, "журналів");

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
            StatusMessage = $"Відкрито теку {label}.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = $"Не вдалося відкрити теку {label}: {ex.Message}";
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
            ErrorMessage = $"Не вдалося прочитати стан автозапуску: {ex.Message}";
            return false;
        }
    }
}
