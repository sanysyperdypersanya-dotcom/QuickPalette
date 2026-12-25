using QuickPalette.Core.Launching;
using QuickPalette.Core.Settings;

namespace QuickPalette.Tests;

public class WebSearchUrlTests
{
    [Theory]
    [InlineData("Google", "https://www.google.com/search?q=kimi%20k3")]
    [InlineData("Bing", "https://www.bing.com/search?q=kimi%20k3")]
    [InlineData("DuckDuckGo", "https://duckduckgo.com/?q=kimi%20k3")]
    public void Build_ProviderUrls_EncodeSpaces(string provider, string expected)
    {
        var settings = new WebSearchSettings { Enabled = true, Provider = provider };

        Assert.Equal(expected, WebSearchUrlBuilder.Build("  kimi k3  ", settings));
    }

    [Fact]
    public void Build_CustomTemplate_EncodesUtf8CyrillicAndSpecialCharacters()
    {
        var settings = new WebSearchSettings
        {
            Enabled = true,
            Provider = "Custom",
            CustomTemplate = "https://example.com/search?q={query}&lang=uk",
        };

        var url = WebSearchUrlBuilder.Build("привіт", settings);

        Assert.Equal(
            "https://example.com/search?q=%D0%BF%D1%80%D0%B8%D0%B2%D1%96%D1%82&lang=uk",
            url);
    }

    [Fact]
    public void Build_EncodesReservedCharactersAndKeepsTemplateIntact()
    {
        var settings = new WebSearchSettings
        {
            Enabled = true,
            Provider = "Custom",
            CustomTemplate = "https://example.com/find/{query}?a=1&b={query}#top",
        };

        var url = WebSearchUrlBuilder.Build("a b&c?d#e/+", settings);

        Assert.Equal(
            "https://example.com/find/a%20b%26c%3Fd%23e%2F%2B?a=1&b=a%20b%26c%3Fd%23e%2F%2B#top",
            url);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Build_EmptyQuery_ThrowsLaunchException(string? query)
    {
        var settings = new WebSearchSettings { Enabled = true, Provider = "Google" };

        Assert.Throws<LaunchException>(() => WebSearchUrlBuilder.Build(query!, settings));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://example.com/search?q={query}")]
    [InlineData("https://example.com/search")]
    [InlineData("javascript:alert({query})")]
    public void Build_CustomTemplateInvalid_ThrowsLaunchException(string? template)
    {
        var settings = new WebSearchSettings
        {
            Enabled = true,
            Provider = "Custom",
            CustomTemplate = template,
        };

        Assert.Throws<LaunchException>(() => WebSearchUrlBuilder.Build("test", settings));
    }

    [Fact]
    public void Build_UnknownProvider_ThrowsLaunchException()
    {
        var settings = new WebSearchSettings { Enabled = true, Provider = "AskJeeves" };

        Assert.Throws<LaunchException>(() => WebSearchUrlBuilder.Build("test", settings));
    }
}
