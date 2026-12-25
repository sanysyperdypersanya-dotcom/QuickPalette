using QuickPalette.App.ViewModels;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Search;
using QuickPalette.Core.Settings;
using QuickPalette.Core.Usage;

namespace QuickPalette.Tests;

public class PaletteViewModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void InitialState_ShowsCatalogEmptyMessage_WhenCatalogIsEmpty()
    {
        var (vm, _, _, _) = CreateVm([]);

        Assert.Empty(vm.Results);
        Assert.Null(vm.SelectedResult);
        Assert.True(vm.ShowEmptyState);
        Assert.Contains("Каталог порожній", vm.EmptyMessage);
        Assert.False(vm.HasError);
    }

    [Fact]
    public void Query_UpdatesResults_AndSelectsBestMatch()
    {
        var (vm, _, _, _) = CreateVm([Item("alpha", "Alpha"), Item("beta", "Beta"), Item("alpine", "Alpine")]);

        vm.Query = "al";

        Assert.Equal(["Alpha", "Alpine"], vm.Results.Select(r => r.Title));
        Assert.Equal("Alpha", vm.SelectedResult!.Title);
        Assert.False(vm.ShowEmptyState);
        Assert.Equal("проєкт", vm.Results[0].KindLabel);
    }

    [Fact]
    public void QueryChange_ResetsSelectionToFirstResult()
    {
        var (vm, _, _, _) = CreateVm([Item("alpha", "Alpha"), Item("alpine", "Alpine")]);
        vm.Query = "al";
        vm.MoveSelection(1);
        Assert.Equal("Alpine", vm.SelectedResult!.Title);

        vm.Query = "alp";

        Assert.Equal("Alpha", vm.SelectedResult!.Title);
    }

    [Fact]
    public void MoveSelection_ClampsAtBounds_AndIgnoresEmptyResults()
    {
        var (vm, _, _, _) = CreateVm([Item("alpha", "Alpha"), Item("alpine", "Alpine")]);
        vm.Query = "al";

        vm.MoveSelection(-5);
        Assert.Equal("Alpha", vm.SelectedResult!.Title);
        vm.MoveSelection(99);
        Assert.Equal("Alpine", vm.SelectedResult!.Title);

        vm.Query = "zzz";
        vm.MoveSelection(1);
        Assert.Null(vm.SelectedResult);
    }

    [Fact]
    public void NoLocalMatches_ShowsNothingFound_AndNoWebRow_WhenWebIsDisabled()
    {
        var (vm, launcher, _, _) = CreateVm([Item("alpha", "Alpha")], new AppSettings());

        vm.Query = "zzz";
        var executed = vm.ExecuteSelected();

        Assert.Empty(vm.Results);
        Assert.Null(vm.SelectedResult);
        Assert.True(vm.ShowEmptyState);
        Assert.Contains("Нічого не знайдено", vm.EmptyMessage);
        Assert.False(executed);
        Assert.Empty(launcher.WebCalls);
    }

    [Fact]
    public void WebEnabled_NoLocalMatches_AddsSingleSelectedWebRow()
    {
        var (vm, _, _, _) = CreateVm([Item("alpha", "Alpha")], WebSettings());

        vm.Query = "  kimi k3  ";

        var row = Assert.Single(vm.Results);
        Assert.True(row.IsWeb);
        Assert.Equal("kimi k3", row.WebQuery);
        Assert.Contains("kimi k3", row.Title);
        Assert.Contains("DuckDuckGo", row.Subtitle);
        Assert.Same(row, vm.SelectedResult);
        Assert.False(vm.ShowEmptyState);
    }

    [Fact]
    public void WebEnabled_LocalMatches_KeepLocalSelected_AndWebRowIsLast()
    {
        var (vm, launcher, _, settings) = CreateVm([Item("alpha", "Alpha"), Item("beta", "Beta")], WebSettings());
        vm.Query = "alp";

        Assert.Equal(2, vm.Results.Count);
        Assert.False(vm.Results[0].IsWeb);
        Assert.True(vm.Results[^1].IsWeb);
        Assert.Equal("Alpha", vm.SelectedResult!.Title);

        vm.MoveSelection(1);

        Assert.True(vm.SelectedResult!.IsWeb);
        var executed = vm.ExecuteSelected();

        Assert.True(executed);
        Assert.Empty(launcher.LaunchedItems);
        var call = Assert.Single(launcher.WebCalls);
        Assert.Equal("alp", call.Query);
        Assert.Same(settings.WebSearch, call.Settings);
    }

    [Fact]
    public void WebEnabled_EmptyQuery_DoesNotShowWebRow()
    {
        var (vm, _, _, _) = CreateVm([Item("alpha", "Alpha")], WebSettings());

        Assert.Single(vm.Results);
        Assert.False(vm.Results[0].IsWeb);
    }

    [Fact]
    public void WebRow_CreatedWhileEnabled_DoesNotOpenAfterWebSearchIsDisabled()
    {
        var (vm, launcher, _, settings) = CreateVm([Item("alpha", "Alpha")], WebSettings());
        vm.Query = "zzz";
        Assert.True(vm.SelectedResult!.IsWeb);

        settings.WebSearch.Enabled = false;
        var executed = vm.ExecuteSelected();

        Assert.False(executed);
        Assert.Empty(launcher.WebCalls);
        Assert.True(vm.HasError);
    }

    [Fact]
    public void ExecuteRow_LaunchesTheClickedRow_AndIgnoresStaleRows()
    {
        var (vm, launcher, _, _) = CreateVm([Item("alpha", "Alpha"), Item("beta", "Beta")]);
        vm.Query = "a"; // matches both; first row selected
        var clicked = vm.Results.First(r => r.Item!.Id == "beta");

        var executed = vm.ExecuteRow(clicked);

        Assert.True(executed);
        Assert.Equal("beta", Assert.Single(launcher.LaunchedItems).Id);
        Assert.Equal("beta", vm.SelectedResult!.Item!.Id);

        vm.Query = "zzz";
        Assert.False(vm.ExecuteRow(clicked)); // row is no longer part of the visible results
        Assert.Single(launcher.LaunchedItems);
    }

    [Fact]
    public void ExecuteSelected_LocalSuccess_InvokesLauncher()
    {
        var (vm, launcher, _, _) = CreateVm([Item("alpha", "Alpha")]);
        vm.Query = "alp";

        var executed = vm.ExecuteSelected();

        Assert.True(executed);
        var item = Assert.Single(launcher.LaunchedItems);
        Assert.Equal("alpha", item.Id);
        Assert.False(vm.HasError);
    }

    [Fact]
    public void ExecuteSelected_LocalFailure_KeepsResultsAndShowsError_UntilQueryChanges()
    {
        var (vm, launcher, _, _) = CreateVm([Item("alpha", "Alpha")]);
        vm.Query = "alp";
        launcher.NextResult = LaunchResult.Fail("Файл не знайдено");

        var executed = vm.ExecuteSelected();

        Assert.False(executed);
        Assert.True(vm.HasError);
        Assert.Equal("Файл не знайдено", vm.ErrorMessage);
        Assert.Single(vm.Results);
        Assert.Equal("alpha", vm.SelectedResult!.Item!.Id);

        vm.Query = "alph";
        Assert.False(vm.HasError);
        Assert.Null(vm.ErrorMessage);
    }

    [Fact]
    public void ExecuteSelected_WebFailure_ShowsLauncherError()
    {
        var (vm, launcher, _, _) = CreateVm([], WebSettings());
        vm.Query = "query";
        launcher.NextResult = LaunchResult.Fail("Браузер не налаштовано");

        var executed = vm.ExecuteSelected();

        Assert.False(executed);
        Assert.Equal("Браузер не налаштовано", vm.ErrorMessage);
        Assert.Single(vm.Results);
    }

    [Fact]
    public void ExecuteSelected_WithoutSelection_ReturnsFalse()
    {
        var (vm, launcher, _, _) = CreateVm([]);

        var executed = vm.ExecuteSelected();

        Assert.False(executed);
        Assert.Empty(launcher.LaunchedItems);
        Assert.Empty(launcher.WebCalls);
    }

    [Fact]
    public void UpdateData_RefreshesCatalogUsageAndSettings()
    {
        var (vm, _, usage, settings) = CreateVm([Item("alpha", "Alpha")]);
        vm.Query = "zzz";
        Assert.True(vm.ShowEmptyState);

        var newSettings = WebSettings();
        var newUsage = new UsageData();
        newUsage.RecordLaunch("beta", Now);
        vm.UpdateData([Item("beta", "Beta")], newUsage, newSettings);
        vm.Query = "zzz";
        settings.WebSearch.Enabled = false;

        Assert.Single(vm.Results);
        Assert.True(vm.Results[0].IsWeb);

        vm.UpdateData([Item("beta", "Beta")], newUsage, new AppSettings());
        vm.Query = "zet";
        Assert.True(vm.ShowEmptyState);
        Assert.Empty(vm.Results);
    }

    private static AppSettings WebSettings() => new()
    {
        WebSearch = new WebSearchSettings { Enabled = true, Provider = "DuckDuckGo" },
    };

    private static (PaletteViewModel Vm, FakeLauncher Launcher, UsageData Usage, AppSettings Settings) CreateVm(
        IReadOnlyList<CatalogItem> items,
        AppSettings? settings = null)
    {
        var usage = new UsageData();
        var resolvedSettings = settings ?? new AppSettings();
        var launcher = new FakeLauncher();
        var vm = new PaletteViewModel(new SearchEngine(), launcher, items, usage, resolvedSettings, () => Now);
        return (vm, launcher, usage, resolvedSettings);
    }

    private static CatalogItem Item(string id, string name) => new()
    {
        Id = id,
        Kind = ItemKind.Project,
        Name = name,
        Target = $@"D:\Work\{name}",
    };

    private sealed class FakeLauncher : ILauncher
    {
        public LaunchResult NextResult { get; set; } = LaunchResult.Ok();

        public List<CatalogItem> LaunchedItems { get; } = [];

        public List<(string Query, WebSearchSettings Settings)> WebCalls { get; } = [];

        public LaunchResult Launch(CatalogItem item)
        {
            LaunchedItems.Add(item);
            return NextResult;
        }

        public LaunchResult OpenWebSearch(string query, WebSearchSettings settings)
        {
            WebCalls.Add((query, settings));
            return NextResult;
        }
    }
}
