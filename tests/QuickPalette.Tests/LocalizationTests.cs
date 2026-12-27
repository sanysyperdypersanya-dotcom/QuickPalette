using System.IO;
using Microsoft.Win32;
using QuickPalette.App.ViewModels;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;
using QuickPalette.Core.Input;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Localization;
using QuickPalette.Core.Search;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Startup;
using QuickPalette.Core.Usage;
using QuickPalette.Tests.TestSupport;

namespace QuickPalette.Tests;

public class LocalizationTests
{
    [Fact]
    public void EnglishSwitch_LocalizesValidationAndPalette()
    {
        var original = L10n.CurrentLanguage;
        try
        {
            L10n.SetLanguage(AppLanguage.Ukrainian);
            Assert.Equal("Вкажіть назву елемента.", CatalogValidation.ValidateName(" "));

            L10n.SetLanguage(AppLanguage.English);
            Assert.Equal("Enter an item name.", CatalogValidation.ValidateName(" "));
            Assert.Equal("Enter an item target.", CatalogValidation.ValidateTarget(ItemKind.App, " "));

            var emptyPalette = new PaletteViewModel(
                new SearchEngine(), new NoopLauncher(), [], new UsageData(), new AppSettings());
            Assert.Contains("Catalog is empty", emptyPalette.EmptyMessage);

            var item = new CatalogItem
            {
                Id = "p",
                Kind = ItemKind.Project,
                Name = "Alpha",
                Target = @"C:\Work\alpha",
            };
            var palette = new PaletteViewModel(
                new SearchEngine(), new NoopLauncher(), [item], new UsageData(), new AppSettings());
            Assert.Equal("project", palette.Results[0].KindLabel);
            palette.Query = "zzz";
            Assert.Contains("Nothing found", palette.EmptyMessage);
        }
        finally
        {
            L10n.SetLanguage(original);
        }
    }

    [Fact]
    public void EnglishSwitch_LocalizesManagementViewModelsAndCoreErrors()
    {
        var original = L10n.CurrentLanguage;
        var subkey = @"Software\QuickPalette\Tests\Localization" + Guid.NewGuid().ToString("N");
        try
        {
            L10n.SetLanguage(AppLanguage.English);

            var settingsVm = new SettingsViewModel(new AppSettings());
            Assert.Contains(settingsVm.ThemeOptions, o => o.Value == ThemeMode.Aqua && o.Label == "Aqua — blue-cyan");
            Assert.Contains(settingsVm.WebProviderOptions, o => o.Value == "Custom" && o.Label == "Custom template");
            Assert.Contains(settingsVm.LanguageOptions, o => o.Value == AppLanguage.English && o.Label == "English");
            settingsVm.Language = AppLanguage.English;
            Assert.True(settingsVm.TryCreateSettings(out var built, out var error), error);
            Assert.Equal(AppLanguage.English, built.Language);

            var catalog = new Catalog
            {
                Items =
                [
                    new CatalogItem
                    {
                        Id = "manual:1",
                        Kind = ItemKind.File,
                        Name = "Report",
                        Target = @"C:\Report.docx",
                        Source = CatalogSources.File,
                    },
                ],
            };
            var catalogVm = new CatalogManagementViewModel(catalog, _ => null);
            Assert.Equal("File", catalogVm.KindOptions.Single(o => o.Value == ItemKind.File).Label);
            Assert.Equal("Custom command", catalogVm.OpenerOptions.Single(o => o.Value == ProjectOpenerKind.Custom).Label);
            Assert.Equal("File", catalogVm.Items[0].KindLabel);
            Assert.Equal("scanned", catalogVm.Items[0].SourceLabel);
            catalogVm.NewItem();
            catalogVm.Name = "Calc";
            Assert.False(catalogVm.Save());
            Assert.Equal("Enter an item target.", catalogVm.ErrorMessage);
            Assert.Equal("New item (manual)", catalogVm.SourceText);

            using var registryScope = new RegistryCleanup(subkey);
            var manager = new ManagerViewModel(
                new Catalog(),
                new AppSettings(),
                _ => null,
                _ => null,
                () => Task.FromResult(0),
                new StartupRegistration(@"C:\Apps\QuickPalette.exe", subkey),
                _ => { });
            Assert.True(manager.SaveSettings());
            Assert.Equal("Settings saved.", manager.StatusMessage);
            Assert.Equal("disabled", manager.AutostartStatus);

            Assert.Equal("Search template cannot be empty.", WebSearchSettings.ValidateTemplate(" "));
            Assert.False(HotkeyGesture.TryParse("Ctrl+Alt", out _, out var hotkeyError));
            Assert.Equal("A main key is required after the modifiers.", hotkeyError);

            var launchError = Assert.Throws<LaunchException>(() => WebSearchUrlBuilder.Build(" ", new WebSearchSettings { Enabled = true }));
            Assert.Equal("Empty search query.", launchError.Message);

            using var dir = new TempDirectory();
            var missing = Path.Combine(dir.Path, "missing");
            var result = new LaunchService().Launch(new CatalogItem
            {
                Id = "folder",
                Kind = ItemKind.Folder,
                Name = "Missing",
                Target = missing,
            });
            Assert.False(result.Success);
            Assert.Equal($"Working folder not found: {missing}", result.Error);
        }
        finally
        {
            L10n.SetLanguage(original);
            Registry.CurrentUser.DeleteSubKeyTree(subkey, throwOnMissingSubKey: false);
        }
    }

    private sealed class NoopLauncher : ILauncher
    {
        public LaunchResult Launch(CatalogItem item) => LaunchResult.Ok();

        public LaunchResult OpenWebSearch(string query, WebSearchSettings settings) => LaunchResult.Ok();
    }

    private sealed class RegistryCleanup : IDisposable
    {
        private readonly string _subkey;

        public RegistryCleanup(string subkey) => _subkey = subkey;

        public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_subkey, throwOnMissingSubKey: false);
    }
}
