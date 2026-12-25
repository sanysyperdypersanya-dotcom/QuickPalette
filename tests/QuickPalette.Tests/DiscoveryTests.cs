using System.IO;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Discovery;
using QuickPalette.Core.Settings;
using QuickPalette.Tests.TestSupport;

namespace QuickPalette.Tests;

public class DiscoveryTests
{
    [Fact]
    public void ProjectScanner_FindsMarkedProjectsWithinDepthAndSkipsExcludedDirectories()
    {
        using var dir = new TempDirectory();
        var root = dir.File("root");
        Directory.CreateDirectory(Path.Combine(root, "Alpha", ".git"));
        Directory.CreateDirectory(Path.Combine(root, "Alpha", "Beta"));
        File.WriteAllText(Path.Combine(root, "Alpha", "Beta", "package.json"), "{}");
        Directory.CreateDirectory(Path.Combine(root, "Alpha", "Beta", "Gamma"));
        File.WriteAllText(Path.Combine(root, "Alpha", "Beta", "Gamma", "Gamma.csproj"), "<Project/>");
        Directory.CreateDirectory(Path.Combine(root, "Alpha", "Beta", "Gamma", "Delta"));
        File.WriteAllText(Path.Combine(root, "Alpha", "Beta", "Gamma", "Delta", "Delta.sln"), "");
        Directory.CreateDirectory(Path.Combine(root, "plain", "ChildProject"));
        File.WriteAllText(Path.Combine(root, "plain", "ChildProject", "pyproject.toml"), "");
        Directory.CreateDirectory(Path.Combine(root, "plain", "NotAProject"));
        File.WriteAllText(Path.Combine(root, "plain", "NotAProject", "readme.txt"), "");
        Directory.CreateDirectory(Path.Combine(root, "node_modules", "Ignored"));
        File.WriteAllText(Path.Combine(root, "node_modules", "Ignored", "package.json"), "{}");
        Directory.CreateDirectory(Path.Combine(root, "bin", "IgnoredProject"));
        File.WriteAllText(Path.Combine(root, "bin", "IgnoredProject", "IgnoredProject.csproj"), "<Project/>");

        var roots = new List<ScanRoot>
        {
            new()
            {
                Path = root,
                Depth = 3,
                Opener = new ProjectOpener(ProjectOpenerKind.VsCode),
            },
        };

        var items = new ProjectScanner().Scan(roots);

        Assert.Equal(
            ["Alpha", "Beta", "ChildProject", "Gamma"],
            items.Select(i => i.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        Assert.All(items, item =>
        {
            Assert.Equal(ItemKind.Project, item.Kind);
            Assert.Equal(CatalogSources.Project, item.Source);
            Assert.True(item.Enabled);
            Assert.True(item.RunInConsole);
            Assert.Equal(ProjectOpenerKind.VsCode, item.Opener!.Kind);
            Assert.StartsWith("project:", item.Id);
            Assert.True(Path.IsPathRooted(item.Target));
            Assert.NotEmpty(item.Id);
        });
        Assert.Equal(items.Count, items.Select(i => i.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void ProjectScanner_DetectsMarkerVariety()
    {
        using var dir = new TempDirectory();
        var root = dir.File("root");
        var markers = new Dictionary<string, string>
        {
            ["Git"] = ".git",
            ["Hg"] = ".hg",
            ["Sln"] = "App.sln",
            ["Csproj"] = "App.csproj",
            ["Package"] = "package.json",
            ["Py"] = "pyproject.toml",
            ["Cargo"] = "Cargo.toml",
            ["Go"] = "go.mod",
            ["Pom"] = "pom.xml",
            ["Cmake"] = "CMakeLists.txt",
        };

        foreach (var (folder, marker) in markers)
        {
            var path = Path.Combine(root, folder, marker);
            if (marker.StartsWith('.'))
            {
                Directory.CreateDirectory(path);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, "");
            }
        }

        var items = new ProjectScanner().Scan([new ScanRoot { Path = root, Depth = 1 }]);

        Assert.Equal(
            markers.Keys.OrderBy(n => n, StringComparer.Ordinal).ToArray(),
            items.Select(i => i.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void ProjectScanner_DepthZero_ChecksOnlyRootDirectory()
    {
        using var dir = new TempDirectory();
        var root = dir.File("MyRoot");
        Directory.CreateDirectory(Path.Combine(root, "Child"));
        File.WriteAllText(Path.Combine(root, "Root.sln"), "");
        File.WriteAllText(Path.Combine(root, "Child", "Child.csproj"), "<Project/>");

        var items = new ProjectScanner().Scan([new ScanRoot { Path = root, Depth = 0 }]);

        var item = Assert.Single(items);
        Assert.Equal("MyRoot", item.Name);
        Assert.Equal(Path.GetFullPath(root), item.Target);
    }

    [Fact]
    public void ProjectScanner_MissingRoot_DuplicateRootsAndStableIds_AreHandled()
    {
        using var dir = new TempDirectory();
        var root = dir.File("Alpha Root");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "Alpha.sln"), "");
        var missing = dir.File("does-not-exist");
        var roots = new List<ScanRoot>
        {
            new() { Path = missing, Depth = 2 },
            new() { Path = root, Depth = 2 },
            new() { Path = root + Path.DirectorySeparatorChar, Depth = 2 },
        };

        var scanner = new ProjectScanner();
        var first = scanner.Scan(roots);
        var second = scanner.Scan(roots);

        var item = Assert.Single(first);
        Assert.Equal("Alpha Root", item.Name);
        Assert.Equal(item.Id, Assert.Single(second).Id);
        Assert.Equal(ProjectOpenerKind.Explorer, item.Opener!.Kind);
    }

    [Fact]
    public void ScriptScanner_FindsSupportedScriptsAndSkipsExcludedDirectories()
    {
        using var dir = new TempDirectory();
        var root = dir.File("root");
        Directory.CreateDirectory(Path.Combine(root, "sub"));
        Directory.CreateDirectory(Path.Combine(root, "sub", "deep"));
        Directory.CreateDirectory(Path.Combine(root, "node_modules"));

        foreach (var file in new[] { "deploy.ps1", "build.cmd", "run.BAT", "tool.py", "web.js", "notes.txt", "old.vbs" })
        {
            File.WriteAllText(Path.Combine(root, file), "");
        }

        File.WriteAllText(Path.Combine(root, "sub", "sub.ps1"), "");
        File.WriteAllText(Path.Combine(root, "sub", "deep", "deep.js"), "");
        File.WriteAllText(Path.Combine(root, "node_modules", "ignored.js"), "");

        var scanner = new ScriptScanner();
        var depthOne = scanner.Scan([new ScanRoot { Path = root, Depth = 1 }]);

        Assert.Equal(
            ["build", "deploy", "run", "sub", "tool", "web"],
            depthOne.Select(i => i.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray());
        Assert.All(depthOne, item =>
        {
            Assert.Equal(ItemKind.Script, item.Kind);
            Assert.Equal(CatalogSources.Script, item.Source);
            Assert.True(item.RunInConsole);
            Assert.True(item.Enabled);
            Assert.Equal("", item.Arguments);
            Assert.Equal(Path.GetFullPath(item.Target), item.Target);
            Assert.StartsWith("script:", item.Id);
            var extension = Path.GetExtension(item.Target).ToLowerInvariant();
            Assert.Contains(extension, new[] { ".ps1", ".cmd", ".bat", ".py", ".js" });
        });

        var depthTwo = scanner.Scan([new ScanRoot { Path = root, Depth = 2 }]);
        Assert.Contains(depthTwo, i => i.Name == "deep");
        Assert.DoesNotContain(depthTwo, i => i.Name == "ignored");
        Assert.Equal(depthOne.Select(i => i.Id).OrderBy(i => i), depthTwo.Where(i => i.Name != "deep").Select(i => i.Id).OrderBy(i => i));

        var depthZero = scanner.Scan([new ScanRoot { Path = root, Depth = 0 }]);
        Assert.DoesNotContain(depthZero, i => i.Name == "sub");
        Assert.Equal(5, depthZero.Count);
    }

    [Fact]
    public void ScriptScanner_MissingRoot_ReturnsEmpty()
    {
        using var dir = new TempDirectory();

        var items = new ScriptScanner().Scan([new ScanRoot { Path = dir.File("missing"), Depth = 3 }]);

        Assert.Empty(items);
    }

    [Fact]
    public void StartMenuScanner_ResolvesShortcuts_SkipsNoiseAndFailures()
    {
        using var dir = new TempDirectory();
        var user = dir.File("user");
        var common = dir.File("common");
        Directory.CreateDirectory(Path.Combine(user, "Nested"));
        Directory.CreateDirectory(common);

        var notepad = Path.Combine(user, "Notepad.lnk");
        var myApp = Path.Combine(user, "Nested", "My App.lnk");
        var broken = Path.Combine(user, "Broken.lnk");
        var throws = Path.Combine(user, "Throws.lnk");
        var shared = Path.Combine(common, "Shared App.lnk");
        var noise = new[]
        {
            Path.Combine(user, "Uninstall Tool.lnk"),
            Path.Combine(user, "Readme.lnk"),
            Path.Combine(user, "Help.lnk"),
            Path.Combine(user, "Uninstall.lnk"),
            Path.Combine(user, "Documentation.lnk"),
            Path.Combine(user, "Manual.lnk"),
            Path.Combine(user, "Samples.lnk"),
            Path.Combine(user, "Broken Icon.lnk"),
        };

        foreach (var lnk in new[] { notepad, myApp, broken, throws, shared }.Concat(noise))
        {
            File.WriteAllText(lnk, "fake");
        }

        var resolver = new FakeShortcutResolver(new Dictionary<string, ShortcutInfo?>(StringComparer.OrdinalIgnoreCase)
        {
            [notepad] = new(@"C:\Windows\System32\notepad.exe", "--x", @"C:\Windows"),
            [myApp] = new(@"C:\Program Files\My App\app.exe", "--profile \"A B\"", @"C:\Program Files\My App"),
            [shared] = new(@"C:\Shared\app.exe"),
            [broken] = null,
            [noise[0]] = new(@"C:\Program Files\Tool\uninstall.exe"),
            [noise[1]] = new(@"C:\Windows\System32\notepad.exe"),
            [noise[2]] = new(@"C:\Windows\System32\notepad.exe"),
            [noise[3]] = new(@"C:\Program Files\Tool\uninstall.exe"),
            [noise[4]] = new(@"C:\Program Files\Tool\docs\index.html"),
            [noise[5]] = new(@"C:\Program Files\Tool\docs\manual.pdf"),
            [noise[6]] = new(@"C:\Program Files\Tool\Samples"),
            [noise[7]] = new(@"C:\Windows\Installer\{GUID}\icon.ico"),
        })
        {
            ThrowFor = throws,
        };

        var scanner = new StartMenuScanner([user, common], resolver);
        var items = scanner.Scan();

        Assert.Equal(
            ["My App", "Notepad", "Shared App"],
            items.Select(i => i.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        var app = Assert.Single(items, i => i.Name == "My App");
        Assert.Equal(@"C:\Program Files\My App\app.exe", app.Target);
        Assert.Equal("--profile \"A B\"", app.Arguments);
        Assert.Equal(@"C:\Program Files\My App", app.WorkingDirectory);
        Assert.Equal(ItemKind.App, app.Kind);
        Assert.Equal(CatalogSources.StartMenu, app.Source);
        Assert.StartsWith("app:startmenu:", app.Id);
        Assert.True(app.Enabled);
        Assert.DoesNotContain(items, i => i.Name.Contains("Uninstall", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(items, i => i.Name.Contains("Readme", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(items, i => i.Name.Contains("Help", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(items, i => i.Name is "Broken" or "Throws" or "Documentation" or "Manual" or "Samples" or "Broken Icon");

        var again = scanner.Scan();
        Assert.Equal(items.Select(i => i.Id).OrderBy(i => i), again.Select(i => i.Id).OrderBy(i => i));
    }

    [Fact]
    public void PackagedAppScanner_ReturnsUniqueValidPackagedAppsAndSkipsNoise()
    {
        var provider = new FakePackagedAppProvider(
        [
            new("Калькулятор", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
            new("Калькулятор (дубль)", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
            new("Годинник", "Microsoft.WindowsAlarms_8wekyb3d8bbwe!App"),
            new("Uninstall Helper", "Microsoft.Foo_8wekyb3d8bbwe!App"),
            new("Readme", "Microsoft.Bar_8wekyb3d8bbwe!App"),
            new("Help", "Microsoft.Baz_8wekyb3d8bbwe!App"),
            new("Звичайна програма", @"C:\Tools\app.exe"),
            new("", "Microsoft.Empty_8wekyb3d8bbwe!App"),
            new("Без ідентифікатора", ""),
        ]);

        var items = new PackagedAppScanner(provider).Scan();

        Assert.Equal(
            ["Годинник", "Калькулятор"],
            items.Select(i => i.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        var calc = Assert.Single(items, i => i.Name == "Калькулятор");
        Assert.Equal("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", calc.Target);
        Assert.Equal(ItemKind.App, calc.Kind);
        Assert.Equal(CatalogSources.Packaged, calc.Source);
        Assert.StartsWith("app:aumid:", calc.Id);
        Assert.True(calc.Enabled);
        Assert.True(calc.RunInConsole);

        var again = new PackagedAppScanner(provider).Scan();
        Assert.Equal(items.Select(i => i.Id).OrderBy(i => i), again.Select(i => i.Id).OrderBy(i => i));
    }

    private sealed class FakeShortcutResolver(Dictionary<string, ShortcutInfo?> shortcuts) : IShortcutResolver
    {
        public string? ThrowFor { get; init; }

        public ShortcutInfo? Resolve(string shortcutPath)
        {
            if (string.Equals(shortcutPath, ThrowFor, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("COM failure for one shortcut");
            }

            return shortcuts.TryGetValue(shortcutPath, out var info) ? info : null;
        }
    }

    private sealed class FakePackagedAppProvider(IReadOnlyList<PackagedAppInfo> apps) : IPackagedAppProvider
    {
        public IReadOnlyList<PackagedAppInfo> GetApps() => apps;
    }
}
