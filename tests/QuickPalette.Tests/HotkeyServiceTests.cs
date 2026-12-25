using System.Runtime.ExceptionServices;
using System.Windows;
using QuickPalette.App;
using QuickPalette.Core.Input;

namespace QuickPalette.Tests;

public class HotkeyServiceTests
{
    [Fact]
    public void Conflict_KeepsPreviousGestureRegistered_AndAllowsLaterSwitch()
    {
        RunSta(() =>
        {
            var hostA = NewHiddenWindow();
            var hostB = NewHiddenWindow();
            using var hotkeyA = new HotkeyService(hostA);
            using var hotkeyB = new HotkeyService(hostB);

            var first = HotkeyGesture.Parse("Ctrl+Alt+Shift+F11");
            var taken = HotkeyGesture.Parse("Ctrl+Alt+Shift+F12");
            var free = HotkeyGesture.Parse("Ctrl+Alt+Shift+F10");

            Assert.True(hotkeyB.TryRegister(taken, out var setupError), setupError);
            Assert.True(hotkeyA.TryRegister(first, out var firstError), firstError);
            Assert.Equal(first, hotkeyA.Current);

            // Candidate is owned by another window: registration must fail and leave the old hotkey in place.
            Assert.False(hotkeyA.TryRegister(taken, out var conflictError));
            Assert.False(string.IsNullOrWhiteSpace(conflictError));
            Assert.Equal(first, hotkeyA.Current);

            using var probe = new HotkeyService(NewHiddenWindow());
            Assert.False(probe.TryRegister(first, out _)); // old hotkey is still held by hostA
            Assert.True(probe.TryRegister(free, out var probeError), probeError); // unrelated chord is free
            probe.Unregister();

            Assert.True(hotkeyA.TryRegister(free, out var switchError), switchError);
            Assert.Equal(free, hotkeyA.Current);
            Assert.True(probe.TryRegister(first, out var releasedError), releasedError); // old chord released
            Assert.Equal(first, probe.Current);

            hotkeyB.Unregister();
            Assert.True(hotkeyA.TryRegister(taken, out var afterReleaseError), afterReleaseError);
            Assert.Equal(taken, hotkeyA.Current);
        });
    }

    [Fact]
    public void SameGesture_IsIdempotent()
    {
        RunSta(() =>
        {
            using var hotkey = new HotkeyService(NewHiddenWindow());
            var gesture = HotkeyGesture.Parse("Ctrl+Alt+Shift+F9");

            Assert.True(hotkey.TryRegister(gesture, out var firstError), firstError);
            Assert.True(hotkey.TryRegister(gesture, out var secondError), secondError);
            Assert.Equal(gesture, hotkey.Current);
        });
    }

    private static Window NewHiddenWindow() => new()
    {
        Width = 40,
        Height = 40,
        WindowStyle = WindowStyle.None,
        ShowInTaskbar = false,
        ShowActivated = false,
    };

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
