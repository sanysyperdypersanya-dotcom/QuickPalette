using QuickPalette.Core.Localization;

namespace QuickPalette.Core.Input;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8,
}

/// <summary>A validated global hotkey combination with canonical formatting.</summary>
public sealed record HotkeyGesture(HotkeyModifiers Modifiers, uint VirtualKey, string KeyName)
{
    public const string DefaultText = "Ctrl+Alt+Space";

    private static readonly Dictionary<string, string> KeyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Escape"] = "Esc",
        ["Del"] = "Delete",
        ["Ins"] = "Insert",
        ["PgUp"] = "PageUp",
        ["PgDn"] = "PageDown",
        ["Return"] = "Enter",
    };

    private static readonly Dictionary<string, uint> Keys;
    private static readonly Dictionary<uint, string> CanonicalKeyNames;

    static HotkeyGesture()
    {
        (Keys, CanonicalKeyNames) = BuildKeyTables();
    }

    public static HotkeyGesture Default => Parse(DefaultText);

    /// <summary>Creates a gesture from captured keyboard input (for example WPF KeyInterop.VirtualKeyFromKey).</summary>
    public static bool TryFromVirtualKey(
        HotkeyModifiers modifiers,
        uint virtualKey,
        out HotkeyGesture? gesture,
        out string? error)
    {
        gesture = null;

        if (modifiers == HotkeyModifiers.None)
        {
            error = L10n.T("Потрібен щонайменше один модифікатор: Ctrl, Alt, Shift або Win.",
                "At least one modifier is required: Ctrl, Alt, Shift, or Win.");
            return false;
        }

        if (!CanonicalKeyNames.TryGetValue(virtualKey, out var canonical))
        {
            error = L10n.T("Цю клавішу не можна використати в гарячій комбінації.",
                "This key cannot be used in a hotkey.");
            return false;
        }

        gesture = new HotkeyGesture(modifiers, virtualKey, canonical);
        error = null;
        return true;
    }

    public static HotkeyGesture Parse(string text) =>
        TryParse(text, out var gesture, out var error) ? gesture! : throw new FormatException(error);

    public static bool TryParse(string? text, out HotkeyGesture? gesture, out string? error)
    {
        gesture = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            error = L10n.T("Комбінація не може бути порожньою.", "Hotkey cannot be empty.");
            return false;
        }

        var tokens = text.Split('+', StringSplitOptions.TrimEntries);
        if (tokens.Any(string.IsNullOrEmpty))
        {
            error = L10n.T("Порожній елемент у комбінації.", "Empty part in the hotkey.");
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        var keyToken = string.Empty;

        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            if (TryParseModifier(token, out var modifier))
            {
                if (i == tokens.Length - 1)
                {
                    error = L10n.T("Потрібна основна клавіша після модифікаторів.",
                        "A main key is required after the modifiers.");
                    return false;
                }

                modifiers |= modifier;
                continue;
            }

            if (i != tokens.Length - 1)
            {
                error = L10n.F("Невідомий модифікатор: {0}.", "Unknown modifier: {0}.", token);
                return false;
            }

            keyToken = token;
        }

        if (modifiers == HotkeyModifiers.None)
        {
            error = L10n.T("Потрібен щонайменше один модифікатор: Ctrl, Alt, Shift або Win.",
                "At least one modifier is required: Ctrl, Alt, Shift, or Win.");
            return false;
        }

        if (!TryNormalizeKey(keyToken, out var canonical, out var virtualKey))
        {
            error = L10n.F("Невідома клавіша: {0}.", "Unknown key: {0}.", keyToken);
            return false;
        }

        gesture = new HotkeyGesture(modifiers, virtualKey, canonical);
        error = null;
        return true;
    }

    public HotkeyGesture WithModifiers(HotkeyModifiers modifiers) => this with { Modifiers = modifiers };

    public string Format()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Windows)) parts.Add("Win");
        parts.Add(KeyName);
        return string.Join('+', parts);
    }

    public override string ToString() => Format();

    private static bool TryParseModifier(string token, out HotkeyModifiers modifier)
    {
        switch (token.ToLowerInvariant())
        {
            case "ctrl":
            case "control":
                modifier = HotkeyModifiers.Control;
                return true;
            case "alt":
                modifier = HotkeyModifiers.Alt;
                return true;
            case "shift":
                modifier = HotkeyModifiers.Shift;
                return true;
            case "win":
            case "windows":
                modifier = HotkeyModifiers.Windows;
                return true;
            default:
                modifier = HotkeyModifiers.None;
                return false;
        }
    }

    private static bool TryNormalizeKey(string token, out string canonical, out uint virtualKey)
    {
        if (KeyAliases.TryGetValue(token, out var alias))
        {
            token = alias;
        }

        if (Keys.TryGetValue(token, out virtualKey))
        {
            canonical = CanonicalKeyNames[virtualKey];
            return true;
        }

        canonical = string.Empty;
        virtualKey = 0;
        return false;
    }

    private static (Dictionary<string, uint> Keys, Dictionary<uint, string> Canonical) BuildKeyTables()
    {
        var keys = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        var canonical = new Dictionary<uint, string>();

        for (var c = 'A'; c <= 'Z'; c++)
        {
            var name = c.ToString();
            keys[name] = c;
            canonical[c] = name;
        }

        for (var c = '0'; c <= '9'; c++)
        {
            var name = c.ToString();
            keys[name] = c;
            canonical[c] = name;
        }

        for (uint i = 1; i <= 24; i++)
        {
            var name = $"F{i}";
            keys[name] = 0x70 + i - 1;
            canonical[0x70 + i - 1] = name;
        }

        Add("Space", 0x20, keys, canonical);
        Add("Enter", 0x0D, keys, canonical);
        Add("Tab", 0x09, keys, canonical);
        Add("Esc", 0x1B, keys, canonical);
        Add("Backspace", 0x08, keys, canonical);
        Add("Delete", 0x2E, keys, canonical);
        Add("Insert", 0x2D, keys, canonical);
        Add("Home", 0x24, keys, canonical);
        Add("End", 0x23, keys, canonical);
        Add("PageUp", 0x21, keys, canonical);
        Add("PageDown", 0x22, keys, canonical);
        Add("Left", 0x25, keys, canonical);
        Add("Up", 0x26, keys, canonical);
        Add("Right", 0x27, keys, canonical);
        Add("Down", 0x28, keys, canonical);

        return (keys, canonical);
    }

    private static void Add(string name, uint vk, Dictionary<string, uint> keys, Dictionary<uint, string> canonical)
    {
        keys[name] = vk;
        canonical[vk] = name;
    }
}
