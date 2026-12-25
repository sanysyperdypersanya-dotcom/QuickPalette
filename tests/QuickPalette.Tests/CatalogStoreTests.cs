using System.IO;
using QuickPalette.Core.Catalog;
using QuickPalette.Tests.TestSupport;

namespace QuickPalette.Tests;

public class CatalogStoreTests
{
    [Fact]
    public void Load_MissingFile_ReturnsEmptyCatalogWithoutWarning()
    {
        using var dir = new TempDirectory();
        var store = new CatalogStore(dir.Path);

        var result = store.Load();

        Assert.Empty(result.Catalog.Items);
        Assert.Null(result.Warning);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsAllFields()
    {
        using var dir = new TempDirectory();
        var store = new CatalogStore(dir.Path);
        var item = new CatalogItem
        {
            Id = "manual:1",
            Kind = ItemKind.Project,
            Name = "Проєкт «Альфа»",
            Aliases = ["alpha", "prj"],
            Keywords = ["wpf", "C#"],
            Target = @"D:\Робота\Alpha",
            Arguments = "--flag \"x\"",
            WorkingDirectory = @"D:\Робота",
            Opener = new ProjectOpener(ProjectOpenerKind.Custom, "code \"{path}\""),
            RunInConsole = false,
            Source = "manual",
            Enabled = false,
            IconPath = @"D:\Робота\alpha.ico",
        };
        store.Save(new Catalog { Items = [item] });

        var loaded = store.Load();

        Assert.Null(loaded.Warning);
        var actual = Assert.Single(loaded.Catalog.Items);
        Assert.Equal(item.Id, actual.Id);
        Assert.Equal(ItemKind.Project, actual.Kind);
        Assert.Equal(item.Name, actual.Name);
        Assert.Equal(item.Aliases, actual.Aliases);
        Assert.Equal(item.Keywords, actual.Keywords);
        Assert.Equal(item.Target, actual.Target);
        Assert.Equal(item.Arguments, actual.Arguments);
        Assert.Equal(item.WorkingDirectory, actual.WorkingDirectory);
        Assert.Equal(item.Opener, actual.Opener);
        Assert.False(actual.RunInConsole);
        Assert.Equal("manual", actual.Source);
        Assert.False(actual.Enabled);
        Assert.Equal(item.IconPath, actual.IconPath);
    }

    [Fact]
    public void Save_ReplacesFileAtomicallyAndLeavesNoTemporaryFiles()
    {
        using var dir = new TempDirectory();
        var store = new CatalogStore(dir.Path);

        store.Save(new Catalog { Items = [new CatalogItem { Id = "a", Name = "One" }] });
        store.Save(new Catalog { Items = [new CatalogItem { Id = "b", Name = "Two" }] });

        Assert.Equal(["catalog.json"], Directory.GetFiles(dir.Path).Select(Path.GetFileName));
        var loaded = store.Load();
        var item = Assert.Single(loaded.Catalog.Items);
        Assert.Equal("b", item.Id);
    }

    [Fact]
    public void Load_CorruptJson_BacksUpFileAndReturnsEmptyCatalogWithWarning()
    {
        using var dir = new TempDirectory();
        var path = dir.File("catalog.json");
        File.WriteAllText(path, "{ definitely broken");
        var store = new CatalogStore(dir.Path);

        var result = store.Load();

        Assert.Empty(result.Catalog.Items);
        Assert.False(string.IsNullOrWhiteSpace(result.Warning));
        Assert.False(File.Exists(path));
        Assert.Equal("{ definitely broken", File.ReadAllText(dir.File("catalog.json.corrupt")));
    }

    [Fact]
    public void Load_UnsupportedVersion_BacksUpFileAndReturnsEmptyCatalogWithWarning()
    {
        using var dir = new TempDirectory();
        var path = dir.File("catalog.json");
        File.WriteAllText(path, "{\"version\":99,\"items\":[]}");
        var store = new CatalogStore(dir.Path);

        var result = store.Load();

        Assert.Empty(result.Catalog.Items);
        Assert.False(string.IsNullOrWhiteSpace(result.Warning));
        Assert.True(File.Exists(dir.File("catalog.json.corrupt")));
    }

    [Fact]
    public void Load_NullItems_ReturnsEmptyList()
    {
        using var dir = new TempDirectory();
        File.WriteAllText(dir.File("catalog.json"), "{\"version\":1,\"items\":null}");
        var store = new CatalogStore(dir.Path);

        var result = store.Load();

        Assert.Null(result.Warning);
        Assert.NotNull(result.Catalog.Items);
        Assert.Empty(result.Catalog.Items);
    }
}
