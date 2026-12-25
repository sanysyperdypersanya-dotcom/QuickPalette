using System.IO;
using System.Windows;
using QuickPalette.App.ViewModels;
using QuickPalette.Core.Catalog;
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
    }

    protected override void OnExit(ExitEventArgs e)
    {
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
