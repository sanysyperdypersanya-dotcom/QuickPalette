using QuickPalette.Core.Input;

namespace QuickPalette.Tests;

public class HotkeyGestureTests
{
    [Fact]
    public void Parse_DefaultGesture_ReturnsCanonicalValues()
    {
        var gesture = HotkeyGesture.Parse("Ctrl+Alt+Space");

        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, gesture.Modifiers);
        Assert.Equal(0x20u, gesture.VirtualKey);
        Assert.Equal("Ctrl+Alt+Space", gesture.Format());
    }

    [Theory]
    [InlineData("ctrl+shift+q", "Ctrl+Shift+Q")]
    [InlineData("Control + Alt + F12", "Ctrl+Alt+F12")]
    [InlineData("win+shift+1", "Shift+Win+1")]
    [InlineData("Shift+Win+Enter", "Shift+Win+Enter")]
    [InlineData("alt+Ctrl+Ctrl+Escape", "Ctrl+Alt+Esc")]
    [InlineData("Ctrl+Alt+PageDown", "Ctrl+Alt+PageDown")]
    [InlineData("Ctrl+Alt+Помилка", null)]
    public void Parse_NormalizesModifiersAndKeyNames(string input, string? expected)
    {
        var ok = HotkeyGesture.TryParse(input, out var gesture, out _);

        Assert.Equal(expected is not null, ok);
        if (expected is not null)
        {
            Assert.Equal(expected, gesture!.Format());
            Assert.True(HotkeyGesture.TryParse(gesture.Format(), out var roundTrip, out _));
            Assert.Equal(gesture, roundTrip);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Space")]
    [InlineData("A")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+Ctrl")]
    [InlineData("Ctrl+Space+Alt")]
    [InlineData("Ctrl+UnknownKey")]
    [InlineData("Ctrl+Alt+F25")]
    public void TryParse_InvalidGesture_ReturnsFalseWithReason(string input)
    {
        var ok = HotkeyGesture.TryParse(input, out var gesture, out var error);

        Assert.False(ok);
        Assert.Null(gesture);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData("Ctrl+Shift+Z", 0x5A, HotkeyModifiers.Control | HotkeyModifiers.Shift)]
    [InlineData("Alt+Tab", 0x09, HotkeyModifiers.Alt)]
    [InlineData("Win+D", 0x44, HotkeyModifiers.Windows)]
    [InlineData("Ctrl+Alt+Left", 0x25, HotkeyModifiers.Control | HotkeyModifiers.Alt)]
    public void Parse_MapsVirtualKeys(string input, uint expectedKey, HotkeyModifiers expectedModifiers)
    {
        var gesture = HotkeyGesture.Parse(input);

        Assert.Equal(expectedKey, gesture.VirtualKey);
        Assert.Equal(expectedModifiers, gesture.Modifiers);
    }

    [Fact]
    public void WithModifiers_ReplacesModifierSet_PreservingKey()
    {
        var gesture = HotkeyGesture.Parse("Ctrl+Alt+Space");

        var changed = gesture.WithModifiers(HotkeyModifiers.Control | HotkeyModifiers.Shift);

        Assert.Equal("Ctrl+Shift+Space", changed.Format());
        Assert.Equal(0x20u, changed.VirtualKey);
    }
}
