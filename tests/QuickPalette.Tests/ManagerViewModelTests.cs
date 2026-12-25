using System.IO;
using Microsoft.Win32;
using QuickPalette.App.ViewModels;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Startup;

namespace QuickPalette.Tests;

public class ManagerViewModelTests
{
    [Fact]
    public async Task ManagerViewModel_ValidatesSavesRescansAndManagesAutostart()
    {
        var subkey = @"Software\QuickPalette\Tests\Manager" + Guid.NewGuid().ToString("N");
        try
        {
            var catalog = new Catalog();
            var settings = new AppSettings();
            var startup = new StartupRegistration(@"C:\Apps\QuickPalette.exe", subkey);
            var applied = new List<AppSettings>();
            string? applyError = null;
            var rescanCount = 7;
            var opened = new List<string>();

            var vm = new ManagerViewModel(
                catalog,
                settings,
                _ => null,
                next =>
                {
                    applied.Add(next);
                    return applyError;
                },
                () => Task.FromResult(rescanCount),
                startup,
                opened.Add);

            Assert.False(vm.AutostartEnabled);
            Assert.False(vm.HasError);
            Assert.False(vm.HasStatus);

            vm.Settings.Hotkey = "Ctrl+Alt+";
            Assert.False(vm.SaveSettings());
            Assert.True(vm.HasError);
            Assert.Empty(applied);

            vm.Settings.Hotkey = "Ctrl+Alt+Space";
            applyError = "Гаряча клавіша зайнята.";
            Assert.False(vm.SaveSettings());
            Assert.Equal("Гаряча клавіша зайнята.", vm.ErrorMessage);
            Assert.Single(applied);
            Assert.False(vm.HasStatus);

            applyError = null;
            Assert.True(vm.SaveSettings());
            Assert.False(vm.HasError);
            Assert.Equal("Налаштування збережено.", vm.StatusMessage);
            Assert.Equal("Ctrl+Alt+Space", applied[^1].Hotkey);

            Assert.True(vm.SetAutostart(true));
            Assert.True(vm.AutostartEnabled);
            Assert.True(startup.IsEnabled);
            Assert.Contains("Автозапуск увімкнено.", vm.StatusMessage);

            Assert.True(vm.SetAutostart(false));
            Assert.False(vm.AutostartEnabled);
            Assert.False(startup.IsEnabled);
            Assert.Contains("Автозапуск вимкнено.", vm.StatusMessage);

            Assert.True(await vm.SaveAndRescanAsync());
            Assert.Contains("7", vm.StatusMessage);
            Assert.Equal(3, applied.Count);

            vm.OpenDataFolder();
            vm.OpenLogFolder();
            Assert.Equal(2, opened.Count);
            Assert.EndsWith("QuickPalette", opened[0], StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith(Path.Combine("QuickPalette", "logs"), opened[1], StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(subkey, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public async Task ManagerViewModel_RescanFailure_IsReportedAsError()
    {
        var subkey = @"Software\QuickPalette\Tests\Manager" + Guid.NewGuid().ToString("N");
        try
        {
            var vm = new ManagerViewModel(
                new Catalog(),
                new AppSettings(),
                _ => null,
                _ => null,
                () => throw new InvalidOperationException("disk offline"),
                new StartupRegistration(@"C:\Apps\QuickPalette.exe", subkey),
                _ => { });

            var saved = await vm.SaveAndRescanAsync();

            Assert.False(saved);
            Assert.True(vm.HasError);
            Assert.Contains("disk offline", vm.ErrorMessage);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(subkey, throwOnMissingSubKey: false);
        }
    }
}
