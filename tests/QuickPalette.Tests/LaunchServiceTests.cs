using System.ComponentModel;
using System.IO;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Usage;
using QuickPalette.Tests.TestSupport;

namespace QuickPalette.Tests;

public class LaunchServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Launch_ExistingFolder_StartsExplorerRecordsUsageAndPersists()
    {
        using var dir = new TempDirectory();
        var specs = new List<LaunchSpec>();
        var persisted = new List<UsageData>();
        var usage = new UsageData();
        var service = new LaunchService(usage, specs.Add, null, persisted.Add, () => Now);
        var item = Item(ItemKind.Folder, dir.Path, "Мої документи");

        var result = service.Launch(item);

        Assert.True(result.Success);
        Assert.Null(result.Error);
        var spec = Assert.Single(specs);
        Assert.Equal("explorer.exe", spec.FileName);
        Assert.Equal(CommandLine.Quote(dir.Path), spec.Arguments);
        Assert.Equal(dir.Path, spec.WorkingDirectory);
        var entry = usage.Get(item.Id);
        Assert.NotNull(entry);
        Assert.Equal(1, entry.Count);
        Assert.Equal(Now, entry.LastUsedUtc);
        Assert.Single(persisted);
    }

    [Fact]
    public void Launch_ExistingApp_StartsAndRecordsUsage()
    {
        using var dir = new TempDirectory();
        var exe = dir.File("tool.exe");
        File.WriteAllText(exe, "fake");
        var specs = new List<LaunchSpec>();
        var usage = new UsageData();
        var service = new LaunchService(usage, specs.Add, null, null, () => Now);
        var item = Item(ItemKind.App, exe, "Tool");
        item.Arguments = "--flag";

        var result = service.Launch(item);

        Assert.True(result.Success);
        var spec = Assert.Single(specs);
        Assert.Equal(exe, spec.FileName);
        Assert.Equal("--flag", spec.Arguments);
        Assert.Equal(dir.Path, spec.WorkingDirectory);
        Assert.Equal(1, usage.Get(item.Id)!.Count);
    }

    [Fact]
    public void Launch_MissingFolder_FailsWithoutStartingOrRecordingUsage()
    {
        using var dir = new TempDirectory();
        var specs = new List<LaunchSpec>();
        var usage = new UsageData();
        var service = new LaunchService(usage, specs.Add, null, null, () => Now);
        var item = Item(ItemKind.Folder, dir.File("missing"), "Зникла папка");

        var result = service.Launch(item);

        Assert.False(result.Success);
        Assert.Contains("не знайдено", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(specs);
        Assert.Null(usage.Get(item.Id));
    }

    [Fact]
    public void Launch_MissingScript_FailsWithoutStarting()
    {
        using var dir = new TempDirectory();
        var specs = new List<LaunchSpec>();
        var service = new LaunchService(new UsageData(), specs.Add);
        var item = Item(ItemKind.Script, dir.File("missing.ps1"), "Зниклий скрипт");

        var result = service.Launch(item);

        Assert.False(result.Success);
        Assert.Contains("не знайдено", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(specs);
    }

    [Fact]
    public void Launch_MissingRootedApp_FailsWithoutStarting()
    {
        using var dir = new TempDirectory();
        var specs = new List<LaunchSpec>();
        var service = new LaunchService(new UsageData(), specs.Add);
        var item = Item(ItemKind.App, dir.File("missing.exe"), "Зникла програма");

        var result = service.Launch(item);

        Assert.False(result.Success);
        Assert.Contains("не знайдено", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(specs);
    }

    [Fact]
    public void Launch_MissingWorkingDirectory_FailsWithoutStarting()
    {
        using var dir = new TempDirectory();
        var exe = dir.File("tool.exe");
        File.WriteAllText(exe, "fake");
        var specs = new List<LaunchSpec>();
        var service = new LaunchService(new UsageData(), specs.Add);
        var item = Item(ItemKind.App, exe, "Tool");
        item.WorkingDirectory = dir.File("removed");

        var result = service.Launch(item);

        Assert.False(result.Success);
        Assert.Contains("Робочу папку", result.Error);
        Assert.Empty(specs);
    }

    [Fact]
    public void Launch_StarterFailure_ReturnsReadableErrorWithoutRecordingUsage()
    {
        using var dir = new TempDirectory();
        var usage = new UsageData();
        var persisted = 0;
        var service = new LaunchService(
            usage,
            _ => throw new Win32Exception(2, "Система не може знайти вказаний файл."),
            null,
            _ => persisted++,
            () => Now);
        var item = Item(ItemKind.Folder, dir.Path, "Папка");

        var result = service.Launch(item);

        Assert.False(result.Success);
        Assert.Contains("Папка", result.Error);
        Assert.Contains("Система не може знайти", result.Error);
        Assert.Null(usage.Get(item.Id));
        Assert.Equal(0, persisted);
    }

    [Fact]
    public void Launch_InvalidItem_ReturnsErrorInsteadOfThrowing()
    {
        var service = new LaunchService(new UsageData(), _ => { });
        var item = Item(ItemKind.Script, @"C:\Scripts\old.vbs", "Старий скрипт");

        var result = service.Launch(item);

        Assert.False(result.Success);
        Assert.Contains(".vbs", result.Error);
    }

    [Fact]
    public void Launch_UsagePersistFailure_DoesNotTurnSuccessfulLaunchIntoError()
    {
        using var dir = new TempDirectory();
        var usage = new UsageData();
        var service = new LaunchService(
            usage,
            _ => { },
            null,
            _ => throw new IOException("disk full"),
            () => Now);
        var item = Item(ItemKind.Folder, dir.Path, "Папка");

        var result = service.Launch(item);

        Assert.True(result.Success);
        Assert.Equal(1, usage.Get(item.Id)!.Count);
    }

    [Fact]
    public void OpenWebSearch_Enabled_OpensEncodedUrlWithoutUsage()
    {
        var opened = new List<string>();
        var specs = new List<LaunchSpec>();
        var usage = new UsageData();
        var service = new LaunchService(usage, specs.Add, opened.Add, null, () => Now);
        var settings = new WebSearchSettings { Enabled = true, Provider = "DuckDuckGo" };

        var result = service.OpenWebSearch("  kimi k3  ", settings);

        Assert.True(result.Success);
        Assert.Equal(["https://duckduckgo.com/?q=kimi%20k3"], opened);
        Assert.Empty(specs);
        Assert.Empty(usage.Items);
    }

    [Fact]
    public void OpenWebSearch_Disabled_FailsWithoutOpeningUrl()
    {
        var opened = new List<string>();
        var service = new LaunchService(new UsageData(), null, opened.Add);
        var settings = new WebSearchSettings { Enabled = false, Provider = "Google" };

        var result = service.OpenWebSearch("kimi", settings);

        Assert.False(result.Success);
        Assert.Contains("вимкнено", result.Error);
        Assert.Empty(opened);
    }

    [Fact]
    public void OpenWebSearch_InvalidTemplate_FailsWithoutOpeningUrl()
    {
        var opened = new List<string>();
        var service = new LaunchService(new UsageData(), null, opened.Add);
        var settings = new WebSearchSettings
        {
            Enabled = true,
            Provider = "Custom",
            CustomTemplate = "http://insecure.example/?q={query}",
        };

        var result = service.OpenWebSearch("kimi", settings);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.Empty(opened);
    }

    [Fact]
    public void OpenWebSearch_EmptyQuery_FailsWithoutOpeningUrl()
    {
        var opened = new List<string>();
        var service = new LaunchService(new UsageData(), null, opened.Add);
        var settings = new WebSearchSettings { Enabled = true, Provider = "Google" };

        var result = service.OpenWebSearch("   ", settings);

        Assert.False(result.Success);
        Assert.Equal("Порожній пошуковий запит.", result.Error);
        Assert.Empty(opened);
    }

    [Fact]
    public void OpenWebSearch_BrowserFailure_ReturnsReadableError()
    {
        var service = new LaunchService(
            new UsageData(),
            null,
            _ => throw new Win32Exception(1155, "Не знайдено застосунку для відкриття посилання."));
        var settings = new WebSearchSettings { Enabled = true, Provider = "Bing" };

        var result = service.OpenWebSearch("kimi", settings);

        Assert.False(result.Success);
        Assert.Contains("браузер", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Не знайдено застосунку", result.Error);
    }

    private static CatalogItem Item(ItemKind kind, string target, string name) => new()
    {
        Id = $"{kind}:{target}",
        Kind = kind,
        Name = name,
        Target = target,
    };
}
