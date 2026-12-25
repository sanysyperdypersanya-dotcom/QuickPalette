using QuickPalette.Core.Launching;

namespace QuickPalette.Tests;

public class CommandLineTests
{
    [Theory]
    [InlineData("", "\"\"")]
    [InlineData("alpha", "alpha")]
    [InlineData(@"C:\Projects\Alpha", @"C:\Projects\Alpha")]
    [InlineData(@"C:\Folder\", @"C:\Folder\")]
    [InlineData(@"C:\My Projects\Alpha", "\"C:\\My Projects\\Alpha\"")]
    [InlineData("Проєкт Альфа", "\"Проєкт Альфа\"")]
    [InlineData("two\tparts", "\"two\tparts\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData("C:\\My Folder\\", "\"C:\\My Folder\\\\\"")]
    public void Quote_ProducesWindowsCompatibleArgument(string input, string expected)
    {
        Assert.Equal(expected, CommandLine.Quote(input));
    }

    [Fact]
    public void Quote_EscapesBackslashesBeforeEmbeddedQuote()
    {
        var input = "a\\\"b";

        Assert.Equal("\"a\\\\\\\"b\"", CommandLine.Quote(input));
    }

    [Fact]
    public void Quote_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => CommandLine.Quote(null!));
    }

    [Theory]
    [InlineData("code \"{path}\"", @"D:\My Projects\Alpha", "code \"D:\\My Projects\\Alpha\"")]
    [InlineData("wt.exe -d \"{path}\"", @"D:\My Projects\Alpha", "wt.exe -d \"D:\\My Projects\\Alpha\"")]
    [InlineData("myapp {path} --new", @"D:\My Projects\Alpha", "myapp \"D:\\My Projects\\Alpha\" --new")]
    [InlineData("myapp --dir=\"{path}\"", @"D:\My Projects\Alpha", "myapp --dir=\"D:\\My Projects\\Alpha\"")]
    [InlineData("myapp {path} {path}", @"D:\Alpha", "myapp D:\\Alpha D:\\Alpha")]
    [InlineData("myapp \"{path}\"", @"C:\My Folder\", "myapp \"C:\\My Folder\\\\\"")]
    public void ExpandTemplate_QuotesPlaceholderAccordingToContext(string template, string path, string expected)
    {
        Assert.Equal(expected, CommandLine.ExpandTemplate(template, path));
    }
}
