using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using QuickPalette.Core.Input;
using QuickPalette.Core.Localization;

namespace QuickPalette.App;

/// <summary>
/// Registers one system-wide hotkey on the palette window handle and raises Pressed on the UI thread.
/// A new gesture is registered under a second id before the old one is released, so a conflict leaves
/// the previous hotkey fully usable.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int HotkeyIdA = 0x5150;
    private const int HotkeyIdB = 0x5151;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private readonly IntPtr _hwnd;
    private readonly HwndSource _source;
    private int _activeId = HotkeyIdA;
    private bool _registered;

    public HotkeyService(Window window)
    {
        _hwnd = new WindowInteropHelper(window).EnsureHandle();
        _source = HwndSource.FromHwnd(_hwnd)
                  ?? throw new InvalidOperationException(L10n.T(
                      "Не вдалося отримати вікно для гарячої клавіші.",
                      "Could not get the window handle for the hotkey."));
        _source.AddHook(WndProc);
    }

    public HotkeyGesture? Current { get; private set; }

    public event Action? Pressed;

    public bool TryRegister(HotkeyGesture gesture, out string? error)
    {
        ArgumentNullException.ThrowIfNull(gesture);

        if (_registered && Current == gesture)
        {
            error = null;
            return true;
        }

        var candidateId = _registered
            ? (_activeId == HotkeyIdA ? HotkeyIdB : HotkeyIdA)
            : HotkeyIdA;
        var modifiers = (uint)gesture.Modifiers | ModNoRepeat;

        if (!RegisterHotKey(_hwnd, candidateId, modifiers, gesture.VirtualKey))
        {
            var code = Marshal.GetLastWin32Error();
            error = code == ErrorHotkeyAlreadyRegistered
                ? L10n.F("Комбінацію {0} уже використовує інша програма.",
                    "The combination {0} is already used by another application.", gesture.Format())
                : L10n.F("Не вдалося зареєструвати {0} (код {1}).",
                    "Could not register {0} (code {1}).", gesture.Format(), code);
            return false;
        }

        if (_registered)
        {
            UnregisterHotKey(_hwnd, _activeId);
        }

        _registered = true;
        _activeId = candidateId;
        Current = gesture;
        error = null;
        return true;
    }

    public void Unregister()
    {
        if (_registered)
        {
            UnregisterHotKey(_hwnd, _activeId);
            _registered = false;
            Current = null;
        }
    }

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && _registered && wParam.ToInt64() == _activeId)
        {
            Pressed?.Invoke();
            handled = true;
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
