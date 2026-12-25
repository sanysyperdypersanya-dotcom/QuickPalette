using System.IO;
using QuickPalette.App.ViewModels;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;
using QuickPalette.Core.Launching;
using QuickPalette.Core.Settings;
using QuickPalette.Tests.TestSupport;

namespace QuickPalette.Tests;

public class FileSearchTests
{
    [Fact]
    public async Task FileScanner_FindsImagesAndDocuments_WithinDepth_PrunesNoiseAndUnsupported()
    {
        using var dir = new TempDirectory();
        var root = dir.File("files");
        Directory.CreateDirectory(Path.Combine(root, "Word"));
        File.WriteAllText(Path.Combine(root, "Word", "Звіт.docx"), "x");
        Directory.CreateDirectory(Path.Combine(root, "Photos", "2026"));
        File.WriteAllBytes(Path.Combine(root, "Photos", "2026", "Відпустка.JPG"), [1, 2, 3]);
        File.WriteAllText(Path.Combine(root, "~$Звіт.docx"), "tmp");
        File.WriteAllText(Path.Combine(root, "notes.xyz"), "x");
        Directory.CreateDirectory(Path.Combine(root, "node_modules", "pkg"));
        File.WriteAllBytes(Path.Combine(root, "node_modules", "pkg", "logo.png"), [1]);
        Directory.CreateDirectory(Path.Combine(root, "a", "b", "c"));
        File.WriteAllText(Path.Combine(root, "a", "b", "c", "deep.pdf"), "x");

        var scanner = new FileScanner(_ => [new FileScanRoot(root, 2)]);
        var items = await scanner.ScanAsync(new AppSettings(), CancellationToken.None);

        Assert.Equal(2, items.Count);
        Assert.Contains(items, i => i.Name == "Звіт.docx" && i.Target == Path.Combine(root, "Word", "Звіт.docx"));
        Assert.Contains(items, i => i.Name == "Відпустка.JPG" && i.Target == Path.Combine(root, "Photos", "2026", "Відпустка.JPG"));
        Assert.All(items, item =>
        {
            Assert.Equal(ItemKind.File, item.Kind);
            Assert.Equal(CatalogSources.File, item.Source);
            Assert.True(item.Enabled);
            Assert.StartsWith("file:", item.Id);
            Assert.True(Path.IsPathRooted(item.Target));
            Assert.True(File.Exists(item.Target));
        });
        Assert.Contains("docx", items.Single(i => i.Name == "Звіт.docx").Keywords);
        Assert.Contains("jpg", items.Single(i => i.Name == "Відпустка.JPG").Keywords);
    }

    [Fact]
    public async Task FileScanner_DeduplicatesOverlappingRoots()
    {
        using var dir = new TempDirectory();
        var root = dir.File("root");
        var sub = Path.Combine(root, "Photos");
        Directory.CreateDirectory(sub);
        File.WriteAllBytes(Path.Combine(sub, "cat.png"), [1]);

        var scanner = new FileScanner(_ =>
        [
            new FileScanRoot(root, 3),
            new FileScanRoot(sub, 1),
        ]);
        var items = await scanner.ScanAsync(new AppSettings(), CancellationToken.None);

        Assert.Single(items);
        Assert.Equal("cat.png", items[0].Name);
    }

    [Fact]
    public void FileItem_LaunchesViaShellExecute_AndMissingFileFails()
    {
        using var dir = new TempDirectory();
        var report = dir.File("report.docx");
        File.WriteAllText(report, "doc");
        var item = new CatalogItem { Id = "file:1", Kind = ItemKind.File, Name = "report.docx", Target = report };

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal(report, spec.FileName);
        Assert.Equal(string.Empty, spec.Arguments);
        Assert.True(spec.UseShellExecute);

        var started = new List<LaunchSpec>();
        var service = new LaunchService(usage: new QuickPalette.Core.Usage.UsageData(), processStarter: started.Add);
        Assert.True(service.Launch(item).Success);
        Assert.Equal(report, Assert.Single(started).FileName);

        var missing = new CatalogItem { Id = "file:2", Kind = ItemKind.File, Name = "gone.pdf", Target = dir.File("gone.pdf") };
        var failed = service.Launch(missing);
        Assert.False(failed.Success);
        Assert.Contains("Файл не знайдено", failed.Error);

        Assert.Null(CatalogValidation.ValidateTarget(ItemKind.File, report));
        Assert.NotNull(CatalogValidation.ValidateTarget(ItemKind.File, dir.File("gone.pdf")));
        Assert.NotNull(CatalogValidation.ValidateTarget(ItemKind.File, dir.File("folder-not-file")));
    }

    [Fact]
    public void BuiltinExplorer_IsAddedOnce_AndRespectsUserState()
    {
        var catalog = new Catalog();

        BuiltinCatalog.EnsureDefaults(catalog);

        var explorer = Assert.Single(catalog.Items);
        Assert.Equal(BuiltinCatalog.ExplorerId, explorer.Id);
        Assert.Equal(ItemKind.App, explorer.Kind);
        Assert.Equal("Провідник", explorer.Name);
        Assert.Equal("shell:MyComputerFolder", explorer.Target);
        Assert.Equal("builtin", explorer.Source);
        Assert.True(explorer.Enabled);
        var spec = LaunchSpecBuilder.Build(explorer);
        Assert.Equal("explorer.exe", spec.FileName);
        Assert.Contains("shell:MyComputerFolder", spec.Arguments);
        Assert.True(spec.UseShellExecute);

        explorer.Enabled = false;
        BuiltinCatalog.EnsureDefaults(catalog);
        Assert.Single(catalog.Items);
        Assert.False(explorer.Enabled);

        catalog.Items.Add(new CatalogItem { Id = "manual:x", Kind = ItemKind.File, Name = "X.pdf", Target = @"C:\X.pdf" });
        BuiltinCatalog.EnsureDefaults(catalog);
        Assert.Equal(2, catalog.Items.Count);
    }

    [Fact]
    public void CatalogEditor_AddsManualFile_AndLabelsFileKind()
    {
        using var dir = new TempDirectory();
        var image = dir.File("photo.png");
        File.WriteAllBytes(image, [1]);
        var catalog = new Catalog();
        var vm = new CatalogManagementViewModel(catalog, _ => null);

        Assert.Contains(vm.KindOptions, option => option.Value == ItemKind.File);

        vm.NewItem();
        vm.Name = "Фото";
        vm.Kind = ItemKind.File;
        vm.Target = dir.File("missing.png");
        Assert.False(vm.Save());
        Assert.NotNull(vm.ErrorMessage);

        vm.Target = image;
        Assert.True(vm.Save(), vm.ErrorMessage);
        var saved = Assert.Single(catalog.Items);
        Assert.Equal(ItemKind.File, saved.Kind);
        Assert.Equal(CatalogSources.Manual, saved.Source);
        Assert.Equal("Файл", vm.Selected!.KindLabel);
    }
}
