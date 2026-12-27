using System.IO;
using Microsoft.Win32;
using QuickPalette.App;
using QuickPalette.App.ViewModels;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;
using QuickPalette.Core.Input;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Startup;
using QuickPalette.Tests.TestSupport;

namespace QuickPalette.Tests;

public class ManagementTests
{
    [Fact]
    public void AliasParsing_SplitsTrimsAndDeduplicates()
    {
        var parsed = CatalogText.ParseList(" qp, проєкт; QP \n  wpf ;, ");

        Assert.Equal(["qp", "проєкт", "wpf"], parsed);
        Assert.Equal("qp, проєкт, wpf", CatalogText.FormatList(parsed));
        Assert.Empty(CatalogText.ParseList(null));
        Assert.Equal(string.Empty, CatalogText.FormatList([]));
    }

    [Fact]
    public void CatalogValidation_RequiresNameAndExistingTarget()
    {
        using var dir = new TempDirectory();
        var folder = dir.File("project");
        Directory.CreateDirectory(folder);
        var script = Path.Combine(folder, "run.ps1");
        File.WriteAllText(script, "Write-Host ok");

        Assert.NotNull(CatalogValidation.ValidateName("   "));
        Assert.Null(CatalogValidation.ValidateName("  Назва  "));

        Assert.Null(CatalogValidation.ValidateTarget(ItemKind.Folder, folder));
        Assert.NotNull(CatalogValidation.ValidateTarget(ItemKind.Folder, dir.File("missing")));
        Assert.NotNull(CatalogValidation.ValidateTarget(ItemKind.Folder, script));

        Assert.Null(CatalogValidation.ValidateTarget(ItemKind.Project, folder));
        Assert.NotNull(CatalogValidation.ValidateTarget(ItemKind.Project, Path.Combine(folder, "missing")));

        Assert.Null(CatalogValidation.ValidateTarget(ItemKind.Script, script));
        Assert.NotNull(CatalogValidation.ValidateTarget(ItemKind.Script, Path.Combine(folder, "missing.ps1")));
        Assert.NotNull(CatalogValidation.ValidateTarget(ItemKind.Script, folder));

        Assert.Null(CatalogValidation.ValidateTarget(ItemKind.App, "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"));
        Assert.Null(CatalogValidation.ValidateTarget(ItemKind.App, "shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"));
        Assert.Null(CatalogValidation.ValidateTarget(ItemKind.App, script));
        Assert.NotNull(CatalogValidation.ValidateTarget(ItemKind.App, Path.Combine(folder, "missing.exe")));
        Assert.NotNull(CatalogValidation.ValidateTarget(ItemKind.App, "   "));
    }

    [Fact]
    public void CatalogValidation_ValidatesDepthBoundsAndCustomOpenerTemplate()
    {
        Assert.NotNull(CatalogValidation.ValidateScanRootPath("   "));
        Assert.NotNull(CatalogValidation.ValidateDepth(-1));
        Assert.Null(CatalogValidation.ValidateDepth(0));
        Assert.Null(CatalogValidation.ValidateDepth(CatalogValidation.MaxDepth));
        Assert.NotNull(CatalogValidation.ValidateDepth(CatalogValidation.MaxDepth + 1));

        Assert.NotNull(CatalogValidation.ValidateOpener(new ProjectOpener(ProjectOpenerKind.Custom, "code")));
        Assert.NotNull(CatalogValidation.ValidateOpener(new ProjectOpener(ProjectOpenerKind.Custom, "code \"{path}")));
        Assert.NotNull(CatalogValidation.ValidateOpener(new ProjectOpener(ProjectOpenerKind.Custom, "{path}")));
        Assert.Null(CatalogValidation.ValidateOpener(new ProjectOpener(ProjectOpenerKind.Custom, "code {path}")));
        Assert.Null(CatalogValidation.ValidateOpener(new ProjectOpener(ProjectOpenerKind.VsCode)));
        Assert.Null(CatalogValidation.ValidateOpener(null));
    }

    [Fact]
    public void HotkeyGesture_FromVirtualKey_BuildsValidatedGesture()
    {
        Assert.True(HotkeyGesture.TryFromVirtualKey(
            HotkeyModifiers.Control | HotkeyModifiers.Alt,
            0x20,
            out var space,
            out var error));
        Assert.Null(error);
        Assert.Equal("Ctrl+Alt+Space", space!.Format());

        Assert.True(HotkeyGesture.TryFromVirtualKey(HotkeyModifiers.Control, 0x7B, out var f12, out _));
        Assert.Equal("Ctrl+F12", f12!.Format());

        Assert.False(HotkeyGesture.TryFromVirtualKey(HotkeyModifiers.None, 0x41, out _, out var noModifierError));
        Assert.NotNull(noModifierError);

        Assert.False(HotkeyGesture.TryFromVirtualKey(HotkeyModifiers.Control, 0xE2, out _, out var unknownError));
        Assert.NotNull(unknownError);
    }

    [Fact]
    public void CatalogViewModel_AddsValidatedManualProject_AndPersists()
    {
        using var dir = new TempDirectory();
        var root = dir.File("MyProject");
        Directory.CreateDirectory(root);
        var catalog = new Catalog();
        var saveCount = 0;

        var vm = new CatalogManagementViewModel(catalog, _ =>
        {
            saveCount++;
            return null;
        });

        vm.NewItem();
        vm.Name = "Мій проєкт";
        vm.Kind = ItemKind.Project;
        vm.Target = root;
        vm.AliasesText = "мп, my-proj";
        vm.KeywordsText = "wpf; тест";
        vm.OpenerKind = ProjectOpenerKind.Custom;
        vm.CustomTemplate = "   ";

        Assert.False(vm.Save());
        Assert.NotNull(vm.ErrorMessage);
        Assert.Equal(0, saveCount);
        Assert.Empty(catalog.Items);

        vm.CustomTemplate = "code.cmd \"{path}\"";
        Assert.True(vm.Save(), vm.ErrorMessage);
        Assert.Null(vm.ErrorMessage);
        Assert.Equal(1, saveCount);

        var item = Assert.Single(catalog.Items);
        Assert.StartsWith("manual:", item.Id);
        Assert.Equal(CatalogSources.Manual, item.Source);
        Assert.Equal("Мій проєкт", item.Name);
        Assert.Equal(root, item.Target);
        Assert.Equal(["мп", "my-proj"], item.Aliases);
        Assert.Equal(["wpf", "тест"], item.Keywords);
        Assert.Equal(new ProjectOpener(ProjectOpenerKind.Custom, "code.cmd \"{path}\""), item.Opener);
        Assert.True(item.Enabled);
        Assert.Single(vm.Items);
        Assert.Same(vm.Items[0], vm.Selected);

        vm.Delete();
        Assert.Empty(catalog.Items);
        Assert.Equal(2, saveCount);
    }

    [Fact]
    public void CatalogViewModel_RequiresExistingTargetForFolderAndParsesScriptOptions()
    {
        using var dir = new TempDirectory();
        var script = Path.Combine(dir.File("run.ps1"));
        File.WriteAllText(script, "Write-Host ok");
        var catalog = new Catalog();

        var vm = new CatalogManagementViewModel(catalog, _ => null);
        vm.NewItem();
        vm.Name = "Скрипт";
        vm.Kind = ItemKind.Script;
        vm.Target = dir.File("missing.ps1");
        Assert.False(vm.Save());
        Assert.NotNull(vm.ErrorMessage);
        Assert.Empty(catalog.Items);

        vm.Target = script;
        vm.RunInConsole = false;
        vm.Arguments = " -v ";
        Assert.True(vm.Save(), vm.ErrorMessage);
        var item = Assert.Single(catalog.Items);
        Assert.Equal(ItemKind.Script, item.Kind);
        Assert.False(item.RunInConsole);
        Assert.Equal("-v", item.Arguments);
        Assert.Null(item.Opener);
    }

    [Fact]
    public void CatalogViewModel_EditingDiscoveredItemConvertsItToManual_AndKeepsId()
    {
        using var dir = new TempDirectory();
        var root = dir.File("Discovered");
        Directory.CreateDirectory(root);
        var original = new CatalogItem
        {
            Id = "project:abc",
            Kind = ItemKind.Project,
            Name = "Стара",
            Target = root,
            Source = CatalogSources.Project,
            Opener = new ProjectOpener(ProjectOpenerKind.Explorer),
        };
        var catalog = new Catalog { Items = [original] };
        var saves = 0;
        var vm = new CatalogManagementViewModel(catalog, _ => { saves++; return null; });

        vm.Selected = Assert.Single(vm.Items);
        Assert.Equal("Стара", vm.Name);
        Assert.Equal(root, vm.Target);

        vm.Name = "Нова";
        vm.AliasesText = "nv";
        Assert.True(vm.Save(), vm.ErrorMessage);

        var saved = Assert.Single(catalog.Items);
        Assert.Equal("project:abc", saved.Id);
        Assert.Equal(CatalogSources.Manual, saved.Source);
        Assert.Equal("Нова", saved.Name);
        Assert.Equal(["nv"], saved.Aliases);
        Assert.Equal(1, saves);
    }

    [Fact]
    public void CatalogViewModel_DeleteAndEnable_RollBackWhenSaveFails()
    {
        using var dir = new TempDirectory();
        var root = dir.File("Folder");
        Directory.CreateDirectory(root);
        var catalog = new Catalog
        {
            Items =
            [
                new CatalogItem { Id = "manual:1", Kind = ItemKind.Folder, Name = "Папка", Target = root, Source = CatalogSources.Manual },
            ],
        };
        var failSave = false;
        var saves = 0;
        var vm = new CatalogManagementViewModel(catalog, _ =>
        {
            saves++;
            return failSave ? "Диск недоступний." : null;
        });

        failSave = true;
        vm.Items[0].Enabled = false;
        Assert.True(catalog.Items[0].Enabled);
        Assert.True(vm.Items[0].Enabled);
        Assert.Contains("Диск недоступний", vm.ErrorMessage);

        failSave = false;
        vm.Items[0].Enabled = false;
        Assert.False(catalog.Items[0].Enabled);
        Assert.False(vm.Items[0].Enabled);
        Assert.Equal(2, saves);

        failSave = true;
        vm.Delete(Assert.Single(vm.Items));
        Assert.Single(catalog.Items);
        Assert.Single(vm.Items);

        failSave = false;
        vm.Delete(Assert.Single(vm.Items));
        Assert.Empty(catalog.Items);
        Assert.Empty(vm.Items);
        Assert.Equal(4, saves);
    }

    [Fact]
    public void CatalogViewModel_ReplaceCatalog_RefreshesRows()
    {
        var catalog = new Catalog
        {
            Items =
            [
                new CatalogItem { Id = "manual:1", Kind = ItemKind.Folder, Name = "One", Target = @"C:\", Source = CatalogSources.Manual },
            ],
        };
        var vm = new CatalogManagementViewModel(catalog, _ => null);
        vm.Selected = vm.Items[0];

        var refreshed = new Catalog
        {
            Items =
            [
                new CatalogItem { Id = "manual:1", Kind = ItemKind.Folder, Name = "One updated", Target = @"C:\", Source = CatalogSources.Manual },
                new CatalogItem { Id = "manual:2", Kind = ItemKind.Folder, Name = "Two", Target = @"C:\", Source = CatalogSources.Manual },
            ],
        };

        vm.ReplaceCatalog(refreshed);

        Assert.Equal(2, vm.Items.Count);
        Assert.Equal("manual:1", vm.Selected?.Item.Id);
        Assert.Equal("One updated", vm.Name);
    }

    [Fact]
    public void SettingsViewModel_ValidatesWebTemplateAndScanRoots()
    {
        using var dir = new TempDirectory();
        var root = dir.File("Projects");
        Directory.CreateDirectory(root);
        var vm = new SettingsViewModel(new AppSettings());

        Assert.True(vm.TryCreateSettings(out var initial, out var error), error);
        Assert.Equal("Ctrl+Alt+Space", initial.Hotkey);
        Assert.False(vm.WebSearchEnabled);
        Assert.Equal("Google", vm.WebProvider);

        vm.Hotkey = "ctrl + alt + k";
        vm.Theme = ThemeMode.Dark;
        vm.ScanStartMenu = false;
        vm.ScanRoots.Add(new ScanRootViewModel { Path = root, DepthText = "7" });
        Assert.False(vm.TryCreateSettings(out _, out error));
        Assert.NotNull(error);

        vm.ScanRoots[0].DepthText = "abc";
        Assert.False(vm.TryCreateSettings(out _, out error));

        vm.ScanRoots[0].DepthText = "2";
        vm.ScanRoots[0].OpenerKind = ProjectOpenerKind.Custom;
        vm.ScanRoots[0].CustomTemplate = "wt -d";
        Assert.False(vm.TryCreateSettings(out _, out error));

        vm.ScanRoots[0].CustomTemplate = "wt.exe -d \"{path}\"";
        Assert.True(vm.TryCreateSettings(out _, out error), error);
        vm.ScanRoots.Add(new ScanRootViewModel { Path = dir.File("missing"), DepthText = "1" });
        Assert.False(vm.TryCreateSettings(out _, out error));
        vm.ScanRoots.RemoveAt(1);

        vm.WebSearchEnabled = true;
        vm.WebProvider = "Custom";
        vm.WebCustomTemplate = "http://search.example/?q={query}";
        Assert.False(vm.TryCreateSettings(out _, out error));
        vm.WebCustomTemplate = "https://search.example/?q={query}";
        Assert.True(vm.TryCreateSettings(out _, out error), error);
    }

    [Fact]
    public void SettingsViewModel_BuildsCanonicalSettings_AfterValidation()
    {
        using var dir = new TempDirectory();
        var root = dir.File("Projects");
        Directory.CreateDirectory(root);
        var vm = new SettingsViewModel(new AppSettings
        {
            Hotkey = "Ctrl+Alt+Space",
            WebSearch = new WebSearchSettings { Enabled = false, Provider = "Google" },
        });
        vm.Hotkey = "ctrl + alt + k";
        vm.Theme = ThemeMode.Dark;
        vm.ScanStartMenu = false;
        vm.ScanRoots.Add(new ScanRootViewModel
        {
            Path = root,
            DepthText = "2",
            OpenerKind = ProjectOpenerKind.Custom,
            CustomTemplate = "wt.exe -d \"{path}\"",
        });
        vm.WebSearchEnabled = true;
        vm.WebProvider = "Custom";
        vm.WebCustomTemplate = "https://search.example/?q={query}";

        Assert.True(vm.TryCreateSettings(out var settings, out var error), error);
        Assert.Equal("Ctrl+Alt+K", settings.Hotkey);
        Assert.Equal(ThemeMode.Dark, settings.Theme);
        Assert.False(settings.ScanStartMenu);
        var scanRoot = Assert.Single(settings.ScanRoots);
        Assert.Equal(root, scanRoot.Path);
        Assert.Equal(2, scanRoot.Depth);
        Assert.Equal(ProjectOpenerKind.Custom, scanRoot.Opener.Kind);
        Assert.Equal("wt.exe -d \"{path}\"", scanRoot.Opener.CustomTemplate);
        Assert.True(settings.WebSearch.Enabled);
        Assert.Equal("Custom", settings.WebSearch.Provider);
        Assert.Equal("https://search.example/?q={query}", settings.WebSearch.CustomTemplate);
    }

    [Fact]
    public void SettingsViewModel_RejectsInvalidHotkeyAndHttpWebTemplate()
    {
        using var dir = new TempDirectory();
        var root = dir.File("Projects");
        Directory.CreateDirectory(root);
        var vm = new SettingsViewModel(new AppSettings());
        vm.ScanRoots.Add(new ScanRootViewModel { Path = root, DepthText = "1" });

        vm.Hotkey = "Ctrl+Alt";
        Assert.False(vm.TryCreateSettings(out _, out var error));
        Assert.Contains("клавіш", error, StringComparison.OrdinalIgnoreCase);

        vm.Hotkey = "Ctrl+Alt+Space";
        vm.WebSearchEnabled = true;
        vm.WebProvider = "Custom";
        vm.WebCustomTemplate = "http://search.example/?q={query}";
        Assert.False(vm.TryCreateSettings(out _, out error));
        Assert.Contains("https", error, StringComparison.OrdinalIgnoreCase);

        vm.WebProvider = "Bing";
        vm.WebSearchEnabled = false;
        Assert.True(vm.TryCreateSettings(out var settings, out error), error);
        Assert.False(settings.WebSearch.Enabled);
        Assert.Equal("Bing", settings.WebSearch.Provider);
        Assert.Null(settings.WebSearch.CustomTemplate);
    }

    [Fact]
    public void StartupRegistration_UsesHkcuRunValue()
    {
        var subkey = @"Software\QuickPalette\Tests\" + Guid.NewGuid().ToString("N");
        try
        {
            var registration = new StartupRegistration(@"C:\Apps\QuickPalette.exe", subkey);
            Assert.False(registration.IsEnabled);

            registration.Enable();
            Assert.True(registration.IsEnabled);
            Assert.Equal("\"C:\\Apps\\QuickPalette.exe\" --background", registration.GetCommand());

            registration.Disable();
            Assert.False(registration.IsEnabled);
            Assert.Null(registration.GetCommand());
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(subkey, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void ThemeService_ResolvesModeUsingSystemPreference()
    {
        Assert.False(ThemeService.IsLight(ThemeMode.Dark, () => true));
        Assert.True(ThemeService.IsLight(ThemeMode.Light, () => false));
        Assert.True(ThemeService.IsLight(ThemeMode.System, () => true));
        Assert.False(ThemeService.IsLight(ThemeMode.System, () => false));
        Assert.False(ThemeService.IsLight(ThemeMode.Aqua, () => true));
        Assert.False(ThemeService.IsLight(ThemeMode.Sunset, () => true));
        Assert.False(ThemeService.IsLight(ThemeMode.Forest, () => true));
        Assert.False(ThemeService.IsLight(ThemeMode.Rose, () => true));
        Assert.False(ThemeService.IsLight(ThemeMode.Transparent, () => true));

        Assert.Equal("Resources/Themes/Light.xaml", ThemeService.GetDictionaryPath(ThemeMode.Light, () => false));
        Assert.Equal("Resources/Themes/Dark.xaml", ThemeService.GetDictionaryPath(ThemeMode.Dark, () => true));
        Assert.Equal("Resources/Themes/Light.xaml", ThemeService.GetDictionaryPath(ThemeMode.System, () => true));
        Assert.Equal("Resources/Themes/Dark.xaml", ThemeService.GetDictionaryPath(ThemeMode.System, () => false));
        Assert.Equal("Resources/Themes/Aqua.xaml", ThemeService.GetDictionaryPath(ThemeMode.Aqua, () => true));
        Assert.Equal("Resources/Themes/Sunset.xaml", ThemeService.GetDictionaryPath(ThemeMode.Sunset, () => true));
        Assert.Equal("Resources/Themes/Forest.xaml", ThemeService.GetDictionaryPath(ThemeMode.Forest, () => true));
        Assert.Equal("Resources/Themes/Rose.xaml", ThemeService.GetDictionaryPath(ThemeMode.Rose, () => true));
        Assert.Equal("Resources/Themes/Transparent.xaml", ThemeService.GetDictionaryPath(ThemeMode.Transparent, () => true));
        Assert.Equal("Resources/Styles/Standard.xaml", ThemeService.GetStyleDictionaryPath(VisualStyle.Standard));
        Assert.Equal("Resources/Styles/Glass.xaml", ThemeService.GetStyleDictionaryPath(VisualStyle.Glass));

        var settingsVm = new SettingsViewModel(new AppSettings());
        Assert.Contains(settingsVm.ThemeOptions, option => option.Value == ThemeMode.Aqua);
        Assert.Contains(settingsVm.ThemeOptions, option => option.Value == ThemeMode.Sunset);
        Assert.Contains(settingsVm.ThemeOptions, option => option.Value == ThemeMode.Forest);
        Assert.Contains(settingsVm.ThemeOptions, option => option.Value == ThemeMode.Rose);
        Assert.Contains(settingsVm.ThemeOptions, option => option.Value == ThemeMode.Transparent);
        Assert.Contains(settingsVm.StyleOptions, option => option.Value == VisualStyle.Glass);

        settingsVm.Theme = ThemeMode.Transparent;
        settingsVm.Style = VisualStyle.Glass;
        Assert.True(settingsVm.TryCreateSettings(out var built, out var error), error);
        Assert.Equal(ThemeMode.Transparent, built.Theme);
        Assert.Equal(VisualStyle.Glass, built.Style);
    }
}
