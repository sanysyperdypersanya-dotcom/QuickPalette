using System.Windows;
using QuickPalette.Core.Input;

namespace QuickPalette.App;

public partial class App : System.Windows.Application
{
    private SingleInstance? _singleInstance;
    private HotkeyService? _hotkey;
    private TrayService? _tray;
    private MainWindow? _window;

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
        _window = new MainWindow();
        _hotkey = new HotkeyService(_window);

        _hotkey.Pressed += TogglePalette;
        _singleInstance.ShowRequested += () => Dispatcher.BeginInvoke(ShowPalette);
        _tray.ShowRequested += () => Dispatcher.BeginInvoke(ShowPalette);
        _tray.ExitRequested += () => Dispatcher.BeginInvoke(new Action(Shutdown));

        if (!_hotkey.TryRegister(HotkeyGesture.Default, out var error))
        {
            _tray.ShowBalloon("QuickPalette", error ?? "Не вдалося зареєструвати гарячу клавішу.", System.Windows.Forms.ToolTipIcon.Warning);
        }

        var background = e.Args.Any(arg => string.Equals(arg, "--background", StringComparison.OrdinalIgnoreCase));
        if (!background)
        {
            ShowPalette();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotkey?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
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
