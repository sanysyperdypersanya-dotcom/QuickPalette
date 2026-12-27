using System.IO;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Localization;
using QuickPalette.Core.Settings;
using QuickPalette.Tests.TestSupport;

namespace QuickPalette.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void Load_MissingFile_ReturnsSafeDefaults()
    {
        using var dir = new TempDirectory();
        var store = new SettingsStore(dir.Path);

        var result = store.Load();

        Assert.Null(result.Warning);
        Assert.Equal("Ctrl+Alt+Space", result.Settings.Hotkey);
        Assert.Equal(ThemeMode.Transparent, result.Settings.Theme);
        Assert.Equal(AppLanguage.Ukrainian, result.Settings.Language);
        Assert.Equal(VisualStyle.Glass, result.Settings.Style);
        Assert.True(result.Settings.ScanStartMenu);
        Assert.Empty(result.Settings.ScanRoots);
        Assert.False(result.Settings.WebSearch.Enabled);
        Assert.Equal("Google", result.Settings.WebSearch.Provider);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsAllSettings()
    {
        using var dir = new TempDirectory();
        var store = new SettingsStore(dir.Path);
        var settings = new AppSettings
        {
            Hotkey = "Ctrl+Shift+Space",
            Theme = ThemeMode.Transparent,
            Style = VisualStyle.Glass,
            Language = AppLanguage.English,
            ScanStartMenu = false,
            ScanRoots =
            [
                new ScanRoot
                {
                    Path = @"D:\Code",
                    Depth = 2,
                    Opener = new ProjectOpener(ProjectOpenerKind.Custom, "code \"{path}\""),
                },
            ],
            WebSearch = new WebSearchSettings
            {
                Enabled = true,
                Provider = "Custom",
                CustomTemplate = "https://example.com/search?q={query}",
            },
        };
        store.Save(settings);

        var loaded = store.Load().Settings;

        Assert.Equal("Ctrl+Shift+Space", loaded.Hotkey);
        Assert.Equal(ThemeMode.Transparent, loaded.Theme);
        Assert.Equal(VisualStyle.Glass, loaded.Style);
        Assert.Equal(AppLanguage.English, loaded.Language);
        Assert.False(loaded.ScanStartMenu);
        var root = Assert.Single(loaded.ScanRoots);
        Assert.Equal(@"D:\Code", root.Path);
        Assert.Equal(2, root.Depth);
        Assert.Equal(ProjectOpenerKind.Custom, root.Opener.Kind);
        Assert.Equal("code \"{path}\"", root.Opener.CustomTemplate);
        Assert.True(loaded.WebSearch.Enabled);
        Assert.Equal("Custom", loaded.WebSearch.Provider);
        Assert.Equal("https://example.com/search?q={query}", loaded.WebSearch.CustomTemplate);
    }

    [Fact]
    public void Load_LegacyAppleStyle_MigratesToGlass_AndSaveWritesGlass()
    {
        using var dir = new TempDirectory();
        var store = new SettingsStore(dir.Path);
        File.WriteAllText(store.FilePath, """{"version":1,"style":"Apple"}""");

        var result = store.Load();

        Assert.Null(result.Warning);
        Assert.Equal(VisualStyle.Glass, result.Settings.Style);

        store.Save(result.Settings);
        var json = File.ReadAllText(store.FilePath);
        Assert.Contains("\"Glass\"", json);
        Assert.DoesNotContain("\"Apple\"", json);
    }

    [Fact]
    public void Load_CorruptJson_BacksUpFileAndReturnsDefaultsWithWarning()
    {
        using var dir = new TempDirectory();
        var path = dir.File("settings.json");
        File.WriteAllText(path, "not json");
        var store = new SettingsStore(dir.Path);

        var result = store.Load();

        Assert.NotNull(result.Warning);
        Assert.Equal("Ctrl+Alt+Space", result.Settings.Hotkey);
        Assert.False(result.Settings.WebSearch.Enabled);
        Assert.True(File.Exists(dir.File("settings.json.corrupt")));
    }

    [Fact]
    public void Save_LeavesNoTemporaryFiles()
    {
        using var dir = new TempDirectory();
        var store = new SettingsStore(dir.Path);

        store.Save(new AppSettings());

        Assert.Equal(["settings.json"], Directory.GetFiles(dir.Path).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("https://duckduckgo.com/?q={query}")]
    [InlineData("https://www.google.com/search?q={query}&hl=uk")]
    [InlineData("https://example.com/search/{query}?lang=uk")]
    public void ValidateTemplate_ValidHttpsWithPlaceholder_ReturnsNull(string template)
    {
        Assert.Null(WebSearchSettings.ValidateTemplate(template));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://example.com/?q={query}")]
    [InlineData("ftp://example.com/?q={query}")]
    [InlineData("javascript:alert({query})")]
    [InlineData("https://example.com/search")]
    [InlineData("https://example.com/search?q={QUERY}")]
    [InlineData("not a url {query}")]
    public void ValidateTemplate_InvalidTemplate_ReturnsReason(string? template)
    {
        Assert.False(string.IsNullOrWhiteSpace(WebSearchSettings.ValidateTemplate(template)));
    }
}
