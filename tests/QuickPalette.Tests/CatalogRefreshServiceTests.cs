using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;
using QuickPalette.Core.Settings;

namespace QuickPalette.Tests;

public class CatalogRefreshServiceTests
{
    [Fact]
    public async Task Refresh_PreservesManualAndDisabledDiscoveredItems_RemovesStale_AndAddsNew()
    {
        var manual = new CatalogItem { Id = "manual:1", Kind = ItemKind.Project, Name = "Ручний", Target = @"D:\M", Source = "manual", Enabled = false };
        var manualWithoutSource = new CatalogItem { Id = "manual:2", Kind = ItemKind.Folder, Name = "Без джерела", Target = @"D:\N", Source = null };
        var staleProject = new CatalogItem { Id = "project:old", Kind = ItemKind.Project, Name = "Старий", Target = @"D:\Old", Source = CatalogSources.Project };
        var staleScript = new CatalogItem { Id = "script:old", Kind = ItemKind.Script, Name = "old", Target = @"D:\old.ps1", Source = CatalogSources.Script };
        var disabledProject = new CatalogItem { Id = "project:keep", Kind = ItemKind.Project, Name = "Стара назва", Target = @"D:\Keep", Source = CatalogSources.Project, Enabled = false };
        var existing = new Catalog
        {
            Items = [manual, manualWithoutSource, staleProject, staleScript, disabledProject],
        };

        var scanners = new IItemScanner[]
        {
            new FakeScanner(CatalogSources.Project, _ =>
            [
                new CatalogItem { Id = "project:keep", Kind = ItemKind.Project, Name = "Оновлена назва", Target = @"D:\Keep", Source = CatalogSources.Project, Enabled = true },
                new CatalogItem { Id = "project:new", Kind = ItemKind.Project, Name = "Новий", Target = @"D:\New", Source = CatalogSources.Project, Enabled = true },
            ]),
            new FakeScanner(CatalogSources.Script, _ =>
            [
                new CatalogItem { Id = "script:new", Kind = ItemKind.Script, Name = "new", Target = @"D:\new.ps1", Source = CatalogSources.Script, Enabled = true },
            ]),
        };

        var service = new CatalogRefreshService(scanners, () => existing);

        var refreshed = await service.RefreshAsync(new AppSettings());

        Assert.Equal(
            ["manual:1", "manual:2", "project:keep", "project:new", "script:new"],
            refreshed.Items.Select(i => i.Id).ToArray());
        Assert.Same(manual, Assert.Single(refreshed.Items, i => i.Id == "manual:1"));
        Assert.False(manual.Enabled);
        Assert.Same(manualWithoutSource, Assert.Single(refreshed.Items, i => i.Id == "manual:2"));
        var kept = Assert.Single(refreshed.Items, i => i.Id == "project:keep");
        Assert.False(kept.Enabled);
        Assert.Equal("Оновлена назва", kept.Name);
        Assert.Equal(Catalog.CurrentVersion, refreshed.Version);
        Assert.DoesNotContain(refreshed.Items, i => i.Id is "project:old" or "script:old");
    }

    [Fact]
    public async Task Refresh_FailingScanner_IsNonFatal_PreservesThatSourcesExistingItems()
    {
        var oldStartMenu = new CatalogItem
        {
            Id = "app:startmenu:old",
            Kind = ItemKind.App,
            Name = "Старий застосунок",
            Target = @"C:\old.exe",
            Source = CatalogSources.StartMenu,
            Enabled = false,
        };
        var staleProject = new CatalogItem
        {
            Id = "project:stale",
            Kind = ItemKind.Project,
            Name = "Stale",
            Target = @"D:\Stale",
            Source = CatalogSources.Project,
        };
        var existing = new Catalog { Items = [oldStartMenu, staleProject] };

        var scanners = new IItemScanner[]
        {
            new FakeScanner(CatalogSources.Project, _ =>
            [
                new CatalogItem { Id = "project:new", Kind = ItemKind.Project, Name = "New", Target = @"D:\New", Source = CatalogSources.Project, Enabled = true },
            ]),
            new FakeScanner(
                CatalogSources.StartMenu,
                (Func<CancellationToken, IReadOnlyList<CatalogItem>>)(_ => throw new InvalidOperationException("COM unavailable"))),
            new FakeScanner(CatalogSources.Packaged, _ =>
            [
                new CatalogItem { Id = "app:aumid:calc", Kind = ItemKind.App, Name = "Calc", Target = "Calc!App", Source = CatalogSources.Packaged, Enabled = true },
            ]),
        };

        var service = new CatalogRefreshService(scanners, () => existing);

        var refreshed = await service.RefreshAsync(new AppSettings());

        Assert.Equal(
            ["app:aumid:calc", "app:startmenu:old", "project:new"],
            refreshed.Items.Select(i => i.Id).OrderBy(i => i, StringComparer.Ordinal).ToArray());
        Assert.False(Assert.Single(refreshed.Items, i => i.Id == "app:startmenu:old").Enabled);
        Assert.DoesNotContain(refreshed.Items, i => i.Id == "project:stale");
    }

    [Fact]
    public async Task Refresh_DuplicateDiscoveredIds_AreCollapsedFirstWins()
    {
        var scanners = new IItemScanner[]
        {
            new FakeScanner(CatalogSources.Project, _ =>
            [
                new CatalogItem { Id = "dup", Name = "First", Source = CatalogSources.Project, Enabled = true },
                new CatalogItem { Id = "dup", Name = "Second", Source = CatalogSources.Project, Enabled = true },
            ]),
            new FakeScanner(CatalogSources.Script, _ =>
            [
                new CatalogItem { Id = "dup", Name = "Third", Source = CatalogSources.Script, Enabled = true },
            ]),
        };
        var service = new CatalogRefreshService(scanners, () => new Catalog());

        var refreshed = await service.RefreshAsync(new AppSettings());

        var item = Assert.Single(refreshed.Items);
        Assert.Equal("First", item.Name);
        Assert.Equal(CatalogSources.Project, item.Source);
    }

    [Fact]
    public async Task Refresh_Cancellation_Propagates()
    {
        using var cts = new CancellationTokenSource();
        var scanners = new IItemScanner[]
        {
            new FakeScanner(CatalogSources.Project, async ct =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return [];
            }),
        };
        var service = new CatalogRefreshService(scanners, () => new Catalog());

        cts.CancelAfter(60);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.RefreshAsync(new AppSettings(), cts.Token));
    }

    [Fact]
    public async Task Refresh_PassesSettingsToScannersAndSupportsPlanSignature()
    {
        AppSettings? seen = null;
        var scanners = new IItemScanner[]
        {
            new FakeScanner(CatalogSources.Project, (settings, _) =>
            {
                seen = settings;
                return [];
            }),
        };
        var settings = new AppSettings { ScanStartMenu = false };
        var service = new CatalogRefreshService(scanners, () => new Catalog());

        var refreshed = await service.RefreshAsync(settings);

        Assert.Same(settings, seen);
        Assert.Empty(refreshed.Items);
    }

    private sealed class FakeScanner : IItemScanner
    {
        public FakeScanner(string source, Func<CancellationToken, IReadOnlyList<CatalogItem>> scan)
            : this(source, (_, ct) => Task.FromResult(scan(ct)))
        {
        }

        public FakeScanner(string source, Func<CancellationToken, Task<IReadOnlyList<CatalogItem>>> scan)
            : this(source, (_, ct) => scan(ct))
        {
        }

        public FakeScanner(string source, Func<AppSettings, CancellationToken, IReadOnlyList<CatalogItem>> scan)
        {
            Source = source;
            _scan = (settings, ct) => Task.FromResult(scan(settings, ct));
        }

        public FakeScanner(string source, Func<AppSettings, CancellationToken, Task<IReadOnlyList<CatalogItem>>> scan)
        {
            Source = source;
            _scan = scan;
        }

        public string Source { get; }

        private readonly Func<AppSettings, CancellationToken, Task<IReadOnlyList<CatalogItem>>> _scan;

        public Task<IReadOnlyList<CatalogItem>> ScanAsync(AppSettings settings, CancellationToken cancellationToken) =>
            _scan(settings, cancellationToken);
    }
}
