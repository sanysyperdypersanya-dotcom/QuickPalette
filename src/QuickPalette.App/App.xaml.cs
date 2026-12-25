using System.IO;
using System.Windows;
using QuickPalette.App.ViewModels;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;
using QuickPalette.Core.Input;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Search;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Usage;

namespace QuickPalette.App;

public partial class App : System.Windows.Application
{
    private SingleInstance? _singleInstance;
    private HotkeyService? _hotkey;
    private TrayService? _tray;
    private MainWindow? _window;

    private CatalogStore? _catalogStore;
    private SettingsStore? _settingsStore;
    private UsageStore? _usageStore;
    private Catalog? _catalog;
    private AppSettings? _settings;
    private UsageData? _usage;
    private PaletteViewModel? _viewModel;
    private CatalogRefreshService? _refreshService;
    private CancellationTokenSource? _refreshCts;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new SingleInstance("QuickPalette");
        if (!_singleInstance.IsFirstInstance)
        {
            Shutdown();
            return;
        }

        _tray = new TrayService();
        var warnings = new List<string>();

        _catalogStore = new CatalogStore();
        var catalogLoad = _catalogStore.Load();
        _catalog = catalogLoad.Catalog;
        AddWarning(warnings, catalogLoad.Warning);

        _settingsStore = new SettingsStore();
        var settingsLoad = _settingsStore.Load();
        _settings = settingsLoad.Settings;
        AddWarning(warnings, settingsLoad.Warning);

        _usageStore = new UsageStore();
        var usageLoad = _usageStore.Load();
        _usage = usageLoad.Usage;
        AddWarning(warnings, usageLoad.Warning);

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
        _tray.RescanRequested += () => Dispatcher.BeginInvoke(new Action(() => _ = RefreshCatalogAsync(announce: true)));
        _tray.EnableRescan();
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

        ShowWarnings(warnings);

        var background = e.Args.Any(arg =>
            string.Equals(arg, "--background", StringComparison.OrdinalIgnoreCase));
        if (!background)
        {
            ShowPalette();
        }

        // Cache-first: the palette is already usable with catalog.json; discovery continues in the background.
        _ = RefreshCatalogAsync(announce: false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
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

    private async Task RefreshCatalogAsync(bool announce)
    {
        if (_refreshService is null || _catalogStore is null)
        {
            return;
        }

        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
        var cts = new CancellationTokenSource();
        _refreshCts = cts;
        var token = cts.Token;

        var existing = _catalog ?? new Catalog();
        var settings = _settings ?? new AppSettings();
        var usage = _usage ?? new UsageData();

        try
        {
            var refreshed = await Task.Run(
                () => _refreshService.RefreshAsync(existing, settings, token),
                token);

            if (token.IsCancellationRequested)
            {
                return;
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
                return;
            }

            _catalog = refreshed;
            _viewModel?.UpdateData(refreshed.Items, usage, settings);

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
        }
        catch (OperationCanceledException)
        {
            // A newer refresh or application exit superseded this run.
        }
        catch (Exception ex)
        {
            _tray?.ShowBalloon(
                "QuickPalette",
                $"Не вдалося оновити каталог: {ex.Message}",
                System.Windows.Forms.ToolTipIcon.Warning);
        }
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
