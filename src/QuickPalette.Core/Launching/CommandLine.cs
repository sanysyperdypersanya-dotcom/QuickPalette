using System.Text;

namespace QuickPalette.Core.Launching;

/// <summary>Windows command-line quoting plus quote-aware expansion of command templates.</summary>
public static class CommandLine
{
    public const string PathPlaceholder = "{path}";

    /// <summary>Quotes one argument using the CommandLineToArgvW / CRT conventions.</summary>
    public static string Quote(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length == 0)
        {
            return "\"\"";
        }

        if (!NeedsQuotes(value))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length + 8);
        builder.Append('"');

        var backslashes = 0;
        foreach (var c in value)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            if (c == '"')
            {
                builder.Append('\\', backslashes * 2 + 1);
                builder.Append('"');
                backslashes = 0;
                continue;
            }

            if (backslashes > 0)
            {
                builder.Append('\\', backslashes);
                backslashes = 0;
            }

            builder.Append(c);
        }

        // Backslashes at the end of a quoted value would otherwise escape the closing quote.
        builder.Append('\\', backslashes * 2);
        builder.Append('"');
        return builder.ToString();
    }

    /// <summary>
    /// Escapes a value inserted inside an existing pair of quotes. Backslashes before quotes and
    /// before the closing quote are doubled; literal quotes are escaped with a backslash.
    /// </summary>
    public static string EscapeQuotedContent(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var builder = new StringBuilder(value.Length + 8);
        var backslashes = 0;

        foreach (var c in value)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            if (c == '"')
            {
                builder.Append('\\', backslashes * 2 + 1);
                builder.Append('"');
                backslashes = 0;
                continue;
            }

            if (backslashes > 0)
            {
                builder.Append('\\', backslashes);
                backslashes = 0;
            }

            builder.Append(c);
        }

        builder.Append('\\', backslashes * 2);
        return builder.ToString();
    }

    /// <summary>
    /// Replaces every {path} placeholder. Outside quotes the value is quoted as a full argument;
    /// inside already-present quotes only its content is escaped, so code "{path}" works naturally.
    /// </summary>
    public static string ExpandTemplate(string template, string path)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(path);

        var builder = new StringBuilder(template.Length + path.Length + 8);
        var inQuotes = false;

        for (var i = 0; i < template.Length;)
        {
            if (MatchesPlaceholder(template, i))
            {
                builder.Append(inQuotes ? EscapeQuotedContent(path) : Quote(path));
                i += PathPlaceholder.Length;
                continue;
            }

            var c = template[i++];
            builder.Append(c);

            if (c == '"' && !IsEscaped(template, i - 1))
            {
                inQuotes = !inQuotes;
            }
        }

        return builder.ToString();
    }

    internal static bool HasBalancedQuotes(string template)
    {
        var inQuotes = false;
        for (var i = 0; i < template.Length; i++)
        {
            var c = template[i];
            if (c == '\\')
            {
                i++;
                continue;
            }

            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
        }

        return !inQuotes;
    }

    private static bool MatchesPlaceholder(string template, int index) =>
        index + PathPlaceholder.Length <= template.Length
        && string.CompareOrdinal(template, index, PathPlaceholder, 0, PathPlaceholder.Length) == 0;

    private static bool IsEscaped(string value, int index)
    {
        var backslashes = 0;
        for (var i = index - 1; i >= 0 && value[i] == '\\'; i--)
        {
            backslashes++;
        }

        return backslashes % 2 == 1;
    }

    private static bool NeedsQuotes(string value)
    {
        foreach (var c in value)
        {
            if (char.IsWhiteSpace(c) || c == '"')
            {
                return true;
            }
        }

        return false;
    }
}
