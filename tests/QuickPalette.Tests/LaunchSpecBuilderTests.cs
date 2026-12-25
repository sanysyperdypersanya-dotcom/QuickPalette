using System.IO;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Launching;
using QuickPalette.Tests.TestSupport;

namespace QuickPalette.Tests;

public class LaunchSpecBuilderTests
{
    [Fact]
    public void Build_AppExe_UsesShellExecuteWithRawArgumentsAndWorkingDirectory()
    {
        var item = Item(ItemKind.App, @"C:\Tools\My App\app.exe");
        item.Arguments = "--profile \"My Profile\"";
        item.WorkingDirectory = @"C:\Tools\My App";

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal(@"C:\Tools\My App\app.exe", spec.FileName);
        Assert.Equal("--profile \"My Profile\"", spec.Arguments);
        Assert.Equal(@"C:\Tools\My App", spec.WorkingDirectory);
        Assert.True(spec.UseShellExecute);
        Assert.False(spec.CreateNoWindow);
    }

    [Fact]
    public void Build_AppShortcut_UsesShortcutPathDirectly()
    {
        var item = Item(ItemKind.App, @"C:\Users\Tester\Start Menu\Programs\Slack.lnk");

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal(item.Target, spec.FileName);
        Assert.Equal(string.Empty, spec.Arguments);
        Assert.True(spec.UseShellExecute);
    }

    [Fact]
    public void Build_PackagedApp_UsesAppsFolderThroughExplorer()
    {
        var item = Item(ItemKind.App, "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App");

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("explorer.exe", spec.FileName);
        Assert.Equal("shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", spec.Arguments);
        Assert.True(spec.UseShellExecute);
    }

    [Fact]
    public void Build_Folder_OpensInExplorerWithQuotedPathAsWorkingDirectory()
    {
        var item = Item(ItemKind.Folder, @"D:\Робота\Матеріали проєкту");

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("explorer.exe", spec.FileName);
        Assert.Equal("\"D:\\Робота\\Матеріали проєкту\"", spec.Arguments);
        Assert.Equal(@"D:\Робота\Матеріали проєкту", spec.WorkingDirectory);
        Assert.True(spec.UseShellExecute);
    }

    [Fact]
    public void Build_Project_DefaultOpenerIsExplorer()
    {
        var item = Item(ItemKind.Project, @"D:\My Projects\Alpha");
        item.Opener = null;

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("explorer.exe", spec.FileName);
        Assert.Equal("\"D:\\My Projects\\Alpha\"", spec.Arguments);
        Assert.Equal(@"D:\My Projects\Alpha", spec.WorkingDirectory);
    }

    [Fact]
    public void Build_Project_ExplorerOpener()
    {
        var item = Item(ItemKind.Project, @"D:\My Projects\Alpha");
        item.Opener = new ProjectOpener(ProjectOpenerKind.Explorer);

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("explorer.exe", spec.FileName);
        Assert.Equal("\"D:\\My Projects\\Alpha\"", spec.Arguments);
    }

    [Fact]
    public void Build_Project_VsCodeOpener()
    {
        var item = Item(ItemKind.Project, @"D:\My Projects\Alpha");
        item.Opener = new ProjectOpener(ProjectOpenerKind.VsCode);

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("code.cmd", spec.FileName);
        Assert.Equal("\"D:\\My Projects\\Alpha\"", spec.Arguments);
        Assert.Equal(@"D:\My Projects\Alpha", spec.WorkingDirectory);
        Assert.True(spec.UseShellExecute);
    }

    [Fact]
    public void Build_Project_WindowsTerminalOpener()
    {
        var item = Item(ItemKind.Project, @"D:\My Projects\Alpha");
        item.Opener = new ProjectOpener(ProjectOpenerKind.WindowsTerminal);

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("wt.exe", spec.FileName);
        Assert.Equal("-d \"D:\\My Projects\\Alpha\"", spec.Arguments);
        Assert.Equal(@"D:\My Projects\Alpha", spec.WorkingDirectory);
    }

    [Fact]
    public void Build_Project_CustomTemplateWithQuotedExecutableAndInsideQuotesPlaceholder()
    {
        var item = Item(ItemKind.Project, @"D:\My Projects\Alpha");
        item.Opener = new ProjectOpener(
            ProjectOpenerKind.Custom,
            "\"C:\\Program Files\\JetBrains\\Rider\\bin\\rider64.exe\" --dir=\"{path}\" --line 1");

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal(@"C:\Program Files\JetBrains\Rider\bin\rider64.exe", spec.FileName);
        Assert.Equal("--dir=\"D:\\My Projects\\Alpha\" --line 1", spec.Arguments);
        Assert.Equal(@"D:\My Projects\Alpha", spec.WorkingDirectory);
        Assert.True(spec.UseShellExecute);
    }

    [Fact]
    public void Build_Project_CustomTemplateWithoutQuotesAroundPlaceholder()
    {
        var item = Item(ItemKind.Project, @"D:\My Projects\Alpha");
        item.Opener = new ProjectOpener(ProjectOpenerKind.Custom, "rider64.exe {path}");

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("rider64.exe", spec.FileName);
        Assert.Equal("\"D:\\My Projects\\Alpha\"", spec.Arguments);
    }

    [Theory]
    [InlineData(ProjectOpenerKind.Custom, null)]
    [InlineData(ProjectOpenerKind.Custom, "")]
    [InlineData(ProjectOpenerKind.Custom, "   ")]
    [InlineData(ProjectOpenerKind.Custom, "code --new-window")]
    [InlineData(ProjectOpenerKind.Custom, "code \"{path}")]
    [InlineData(ProjectOpenerKind.Custom, "\"{path}\"")]
    [InlineData(ProjectOpenerKind.Custom, "{path} --flag")]
    public void Build_Project_InvalidCustomTemplate_ThrowsReadableError(ProjectOpenerKind kind, string? template)
    {
        var item = Item(ItemKind.Project, @"D:\My Projects\Alpha");
        item.Opener = new ProjectOpener(kind, template);

        var error = Assert.Throws<LaunchException>(() => LaunchSpecBuilder.Build(item));

        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Theory]
    [InlineData("code \"{path}\"")]
    [InlineData("wt.exe -d \"{path}\"")]
    [InlineData("myapp {path}")]
    [InlineData("\"C:\\Program Files\\Tool\\tool.exe\" \"{path}\" --flag")]
    public void ValidateTemplate_ValidTemplate_ReturnsNull(string template)
    {
        Assert.Null(LaunchSpecBuilder.ValidateTemplate(template));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("code")]
    [InlineData("code --new-window")]
    [InlineData("code \"{path}")]
    [InlineData("\"{path}\"")]
    [InlineData("{path} --flag")]
    public void ValidateTemplate_InvalidTemplate_ReturnsReason(string? template)
    {
        Assert.False(string.IsNullOrWhiteSpace(LaunchSpecBuilder.ValidateTemplate(template)));
    }

    [Fact]
    public void Build_AppWithEmptyTarget_Throws()
    {
        var item = Item(ItemKind.App, "   ");

        Assert.Throws<LaunchException>(() => LaunchSpecBuilder.Build(item));
    }

    [Fact]
    public void Build_PowerShellScript_Visible_ShowsConsoleByDefault()
    {
        var item = Item(ItemKind.Script, @"C:\My Scripts\deploy app.ps1");
        item.Arguments = "-Env Prod";
        item.RunInConsole = true;

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("powershell.exe", spec.FileName);
        Assert.Equal(
            "-NoLogo -NoProfile -ExecutionPolicy Bypass -File \"C:\\My Scripts\\deploy app.ps1\" -Env Prod",
            spec.Arguments);
        Assert.Equal(@"C:\My Scripts", spec.WorkingDirectory);
        Assert.False(spec.UseShellExecute);
        Assert.False(spec.CreateNoWindow);
    }

    [Fact]
    public void Build_PowerShellScript_Hidden_AddsWindowStyleHiddenAndCreateNoWindow()
    {
        var item = Item(ItemKind.Script, @"C:\My Scripts\backup.PS1");
        item.Arguments = "--quiet";
        item.RunInConsole = false;

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("powershell.exe", spec.FileName);
        Assert.Equal(
            "-NoLogo -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"C:\\My Scripts\\backup.PS1\" --quiet",
            spec.Arguments);
        Assert.True(spec.CreateNoWindow);
        Assert.False(spec.UseShellExecute);
    }

    [Theory]
    [InlineData(".cmd", true)]
    [InlineData(".bat", true)]
    [InlineData(".CMD", false)]
    public void Build_CmdAndBatScripts_UseCmdWithSafeQuotingAndConsoleFlag(string extension, bool visible)
    {
        var item = Item(ItemKind.Script, $@"C:\My Scripts\build app{extension}");
        item.Arguments = "--fast";
        item.RunInConsole = visible;

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal("cmd.exe", spec.FileName);
        Assert.Equal("/d /s /c \"\"C:\\My Scripts\\build app" + extension + "\" --fast\"", spec.Arguments);
        Assert.Equal(@"C:\My Scripts", spec.WorkingDirectory);
        Assert.False(spec.UseShellExecute);
        Assert.Equal(!visible, spec.CreateNoWindow);
    }

    [Theory]
    [InlineData(".py", "python.exe")]
    [InlineData(".js", "node.exe")]
    [InlineData(".PY", "python.exe")]
    public void Build_PythonAndNodeScripts_UseInterpreterWithQuotedPath(string extension, string expectedExe)
    {
        var item = Item(ItemKind.Script, $@"C:\My Scripts\tool app{extension}");
        item.Arguments = "--name \"my app\"";
        item.RunInConsole = false;

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal(expectedExe, spec.FileName);
        Assert.Equal("\"C:\\My Scripts\\tool app" + extension + "\" --name \"my app\"", spec.Arguments);
        Assert.Equal(@"C:\My Scripts", spec.WorkingDirectory);
        Assert.False(spec.UseShellExecute);
        Assert.True(spec.CreateNoWindow);
    }

    [Fact]
    public void Build_ScriptWithoutExtraArguments_HasNoTrailingSpace()
    {
        var item = Item(ItemKind.Script, @"C:\Scripts\tool.py");
        item.Arguments = "   ";

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal(@"C:\Scripts\tool.py", spec.Arguments);
    }

    [Fact]
    public void Build_UnsupportedScriptExtension_ThrowsReadableError()
    {
        var item = Item(ItemKind.Script, @"C:\Scripts\old.vbs");

        var error = Assert.Throws<LaunchException>(() => LaunchSpecBuilder.Build(item));

        Assert.Contains(".vbs", error.Message);
    }

    [Fact]
    public void Build_ScriptWithoutPath_Throws()
    {
        var item = Item(ItemKind.Script, "");

        Assert.Throws<LaunchException>(() => LaunchSpecBuilder.Build(item));
    }

    [Fact]
    public void Build_ProjectWithoutPath_Throws()
    {
        var item = Item(ItemKind.Project, "  ");

        Assert.Throws<LaunchException>(() => LaunchSpecBuilder.Build(item));
    }

    [Fact]
    public void Build_WorkingDirectoryFromTempPath_IsPreservedForScripts()
    {
        using var dir = new TempDirectory();
        var script = dir.File("hello.ps1");
        File.WriteAllText(script, "Write-Output hi");
        var item = Item(ItemKind.Script, script);

        var spec = LaunchSpecBuilder.Build(item);

        Assert.Equal(dir.Path, spec.WorkingDirectory);
    }

    private static CatalogItem Item(ItemKind kind, string target) => new()
    {
        Id = $"test:{kind}:{target}",
        Kind = kind,
        Name = "Test item",
        Target = target,
    };
}
