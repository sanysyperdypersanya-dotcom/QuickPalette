using System.Diagnostics;
using System.IO;
using System.Windows;
using QuickPalette.App.ViewModels;
using QuickPalette.Core;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;
using QuickPalette.Core.Input;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Search;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Startup;
using QuickPalette.Core.Usage;

namespace QuickPalette.App;

public partial class App : System.Windows.Application
{
    private SingleInstance? _singleInstance;
    private HotkeyService? _hotkey;
    private TrayService? _tray;
    private MainWindow? _window;
    private ThemeService? _theme;
    private StartupRegistration? _startup;

    private CatalogStore? _catalogStore;
    private SettingsStore? _settingsStore;
    private UsageStore? _usageStore;
    private Catalog? _catalog;
    private AppSettings? _settings;
    private UsageData? _usage;
    private PaletteViewModel? _viewModel;
    private CatalogRefreshService? _refreshService;
    private CancellationTokenSource? _refreshCts;

    private ManagerWindow? _managerWindow;
    private ManagerViewModel? _managerViewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            AppLog.Error("Необроблена помилка інтерфейсу", args.Exception);
            args.Handled = true;
            _tray?.ShowBalloon(
                "QuickPalette",
                "Сталася помилка. Подробиці в журналі app.log.",
                System.Windows.Forms.ToolTipIcon.Warning);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            AppLog.Error("Необроблена помилка", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLog.Error("Необроблена помилка фонового завдання", args.Exception);
            args.SetObserved();
        };

        _singleInstance = new SingleInstance("QuickPalette");
        if (!_singleInstance.IsFirstInstance)
        {
            Shutdown();
            return;
        }

        _tray = new TrayService();
        AppLog.Info("Старт QuickPalette");
        var warnings = new List<string>();

        _catalogStore = new CatalogStore();
        var catalogLoad = _catalogStore.Load();
        _catalog = BuiltinCatalog.EnsureDefaults(catalogLoad.Catalog);
        AddWarning(warnings, catalogLoad.Warning);

        _settingsStore = new SettingsStore();
        var settingsLoad = _settingsStore.Load();
        _settings = settingsLoad.Settings;
        AddWarning(warnings, settingsLoad.Warning);

        _usageStore = new UsageStore();
        var usageLoad = _usageStore.Load();
        _usage = usageLoad.Usage;
        AddWarning(warnings, usageLoad.Warning);

        _theme = new ThemeService(this);
        try
        {
            _theme.Apply(_settings.Theme);
        }
        catch (Exception ex)
        {
            warnings.Add($"Не вдалося застосувати тему: {ex.Message}");
        }

        _startup = new StartupRegistration();

        var launcher = new LaunchService(_usage, usagePersister: _usageStore.Save);
        _viewModel = new PaletteViewModel(
            new SearchEngine(),
            launcher,
            _catalog.Items,
            _usage,
            _settings);

        _window = new MainWindow(_viewModel);
        _hotkey = new HotkeyService(_window);

        _hotkey.Pressed += TogglePalette;
        _singleInstance.ShowRequested += () => Dispatcher.BeginInvoke(ShowPalette);
        _tray.ShowRequested += () => Dispatcher.BeginInvoke(ShowPalette);
        _tray.ExitRequested += () => Dispatcher.BeginInvoke(new Action(ExitApplication));
        _tray.RescanRequested += () => Dispatcher.BeginInvoke(new Action(() => _ = SafeRefreshCatalogAsync(announce: true)));
        _tray.ManageRequested += () => Dispatcher.BeginInvoke(new Action(OpenManager));
        _tray.AutostartToggleRequested += () => Dispatcher.BeginInvoke(new Action(ToggleAutostartFromTray));
        _window.SettingsRequested += OpenManager;
        _tray.EnableRescan();
        _tray.EnableManagement();
        UpdateTrayAutostart();
        _refreshService = CatalogRefreshService.CreateDefault(() => _catalog ?? new Catalog());

        var gesture = HotkeyGesture.Default;
        if (HotkeyGesture.TryParse(_settings.Hotkey, out var parsed, out var parseError))
        {
            gesture = parsed!;
        }
        else
        {
            warnings.Add($"Недійсна гаряча клавіша «{_settings.Hotkey}»: {parseError} Застосовано {gesture.Format()}.");
        }

        if (!_hotkey.TryRegister(gesture, out var hotkeyError))
        {
            warnings.Add(hotkeyError ?? "Не вдалося зареєструвати гарячу клавішу.");
        }

        foreach (var warning in warnings)
        {
            AppLog.Error("Попередження запуску: " + warning);
        }

        ShowWarnings(warnings);

        var background = e.Args.Any(arg =>
            string.Equals(arg, "--background", StringComparison.OrdinalIgnoreCase));
        var manage = e.Args.Any(arg =>
            string.Equals(arg, "--manage", StringComparison.OrdinalIgnoreCase));
        if (manage)
        {
            OpenManager();
        }
        else if (!background)
        {
            ShowPalette();
        }

        // Cache-first: the palette is already usable with catalog.json; discovery continues in the background.
        _ = SafeRefreshCatalogAsync(announce: false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLog.Info("Вихід QuickPalette");
        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
        if (_managerWindow is not null)
        {
            _managerWindow.Closed -= OnManagerClosed;
            _managerWindow.Close();
            _managerWindow = null;
            _managerViewModel = null;
        }

        _window?.AllowClose();
        _hotkey?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private static void AddWarning(List<string> warnings, string? warning)
    {
        if (!string.IsNullOrWhiteSpace(warning))
        {
            warnings.Add(warning);
        }
    }

    private void ShowWarnings(List<string> warnings)
    {
        if (warnings.Count == 0 || _tray is null)
        {
            return;
        }

        var text = warnings[0];
        if (warnings.Count > 1)
        {
            text += $" (ще попереджень: {warnings.Count - 1})";
        }

        if (text.Length > 250)
        {
            text = text[..247] + "…";
        }

        _tray.ShowBalloon("QuickPalette", text, System.Windows.Forms.ToolTipIcon.Warning);
    }

    // ---------- Management window ----------

    private void OpenManager()
    {
        if (_managerWindow is not null)
        {
            if (_managerWindow.WindowState == WindowState.Minimized)
            {
                _managerWindow.WindowState = WindowState.Normal;
            }

            _managerWindow.Activate();
            return;
        }

        if (_catalog is null || _settings is null || _startup is null)
        {
            return;
        }

        _window?.HidePalette();
        _managerViewModel = new ManagerViewModel(
            _catalog,
            _settings,
            SaveCatalogFromManager,
            ApplySettingsFromManager,
            RescanFromManagerAsync,
            _startup,
            OpenDirectory);
        var manager = new ManagerWindow(_managerViewModel);
        manager.Closed += OnManagerClosed;
        _managerWindow = manager;
        manager.Show();
        manager.Activate();
    }

    private void OnManagerClosed(object? sender, EventArgs e)
    {
        if (sender is ManagerWindow manager)
        {
            manager.Closed -= OnManagerClosed;
        }

        _managerWindow = null;
        _managerViewModel = null;
        UpdateTrayAutostart();
    }

    private string? SaveCatalogFromManager(Catalog catalog)
    {
        if (_catalogStore is null)
        {
            return "Сховище каталогу недоступне.";
        }

        try
        {
            _catalogStore.Save(catalog);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return $"Не вдалося зберегти каталог: {ex.Message}";
        }

        _catalog = catalog;
        if (_viewModel is not null && _usage is not null && _settings is not null)
        {
            _viewModel.UpdateData(_catalog.Items, _usage, _settings);
        }

        return null;
    }

    private string? ApplySettingsFromManager(AppSettings next)
    {
        if (_hotkey is null || _settingsStore is null)
        {
            return "Служби налаштувань недоступні.";
        }

        if (!HotkeyGesture.TryParse(next.Hotkey, out var gesture, out var parseError))
        {
            return parseError ?? "Некоректна гаряча комбінація.";
        }

        var previousGesture = _hotkey.Current;
        var hotkeyChanged = !Equals(previousGesture, gesture);
        if (hotkeyChanged && !_hotkey.TryRegister(gesture!, out var hotkeyError))
        {
            // The old hotkey is still registered because HotkeyService attempts the candidate first.
            return hotkeyError ?? "Не вдалося зареєструвати нову гарячу клавішу.";
        }

        try
        {
            _settingsStore.Save(next);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (hotkeyChanged)
            {
                if (previousGesture is null)
                {
                    _hotkey.Unregister();
                }
                else
                {
                    _hotkey.TryRegister(previousGesture, out _);
                }
            }

            return $"Не вдалося зберегти налаштування: {ex.Message}";
        }

        _settings = next;
        if (_viewModel is not null && _catalog is not null && _usage is not null)
        {
            _viewModel.UpdateData(_catalog.Items, _usage, next);
        }

        try
        {
            _theme?.Apply(next.Theme);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return $"Налаштування збережено, але тему не застосовано: {ex.Message}";
        }

        UpdateTrayAutostart();
        return null;
    }

    private async Task<int> RescanFromManagerAsync()
    {
        try
        {
            var count = await RefreshCatalogCoreAsync(announce: false);
            if (count < 0)
            {
                throw new InvalidOperationException("Сканування скасовано.");
            }

            return count;
        }
        catch (OperationCanceledException)
        {
            throw new InvalidOperationException("Сканування скасовано.");
        }
    }

    private static void OpenDirectory(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true,
        });
    }

    // ---------- Autostart ----------

    private void UpdateTrayAutostart()
    {
        if (_tray is null)
        {
            return;
        }

        try
        {
            _tray.EnableAutostart(true, _startup?.IsEnabled ?? false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _tray.EnableAutostart(false, false);
        }
    }

    private void ToggleAutostartFromTray()
    {
        if (_startup is null)
        {
            return;
        }

        try
        {
            var enable = !_startup.IsEnabled;
            if (enable)
            {
                _startup.Enable();
            }
            else
            {
                _startup.Disable();
            }

            _tray?.ShowBalloon(
                "QuickPalette",
                enable ? "Автозапуск увімкнено." : "Автозапуск вимкнено.",
                System.Windows.Forms.ToolTipIcon.Info);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _tray?.ShowBalloon(
                "QuickPalette",
                $"Не вдалося змінити автозапуск: {ex.Message}",
                System.Windows.Forms.ToolTipIcon.Warning);
        }

        _tray?.EnableAutostart(true, SafeAutostartEnabled());
        _managerViewModel?.RefreshAutostart();
    }

    private bool SafeAutostartEnabled()
    {
        try
        {
            return _startup?.IsEnabled ?? false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }
    }

    // ---------- Catalog refresh ----------

    private async Task SafeRefreshCatalogAsync(bool announce)
    {
        try
        {
            await RefreshCatalogCoreAsync(announce);
        }
        catch (OperationCanceledException)
        {
            // A newer refresh or exit superseded this run.
        }
        catch (Exception ex)
        {
            AppLog.Error("Не вдалося оновити каталог", ex);
            _tray?.ShowBalloon(
                "QuickPalette",
                $"Не вдалося оновити каталог: {ex.Message}",
                System.Windows.Forms.ToolTipIcon.Warning);
        }
    }

    private async Task<int> RefreshCatalogCoreAsync(bool announce)
    {
        if (_refreshService is null || _catalogStore is null)
        {
            return _catalog?.Items.Count ?? 0;
        }

        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
        var cts = new CancellationTokenSource();
        _refreshCts = cts;
        var token = cts.Token;

        var existing = _catalog ?? new Catalog();
        var settings = _settings ?? new AppSettings();
        var usage = _usage ?? new UsageData();

        var refreshed = await Task.Run(
            () => _refreshService.RefreshAsync(existing, settings, token),
            token);

        if (token.IsCancellationRequested)
        {
            return -1;
        }

        string? storageWarning = null;
        try
        {
            _catalogStore.Save(refreshed);
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            storageWarning = $"Не вдалося зберегти каталог: {ex.Message}";
        }

        if (token.IsCancellationRequested)
        {
            return -1;
        }

        _catalog = refreshed;
        _viewModel?.UpdateData(refreshed.Items, usage, settings);
        _managerViewModel?.Catalog.ReplaceCatalog(refreshed);

        if (announce)
        {
            _tray?.ShowBalloon(
                "QuickPalette",
                storageWarning ?? $"Каталог оновлено. Елементів: {refreshed.Items.Count}.",
                storageWarning is null
                    ? System.Windows.Forms.ToolTipIcon.Info
                    : System.Windows.Forms.ToolTipIcon.Warning);
        }
        else if (storageWarning is not null)
        {
            _tray?.ShowBalloon(
                "QuickPalette",
                storageWarning,
                System.Windows.Forms.ToolTipIcon.Warning);
        }

        return refreshed.Items.Count;
    }

    private static bool IsStorageFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or NotSupportedException;

    private void ExitApplication()
    {
        _window?.AllowClose();
        Shutdown();
    }

    private void TogglePalette()
    {
        if (_window is null)
        {
            return;
        }

        if (_window.IsVisible)
        {
            _window.HidePalette();
        }
        else
        {
            ShowPalette();
        }
    }

    private void ShowPalette() => _window?.ShowPalette();
}
