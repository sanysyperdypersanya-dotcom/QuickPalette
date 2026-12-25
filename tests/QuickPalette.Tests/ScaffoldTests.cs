namespace QuickPalette.Tests;

public class ScaffoldTests
{
    [Fact]
    public void AppAssembly_IsAvailable()
    {
        Assert.NotNull(typeof(QuickPalette.App.App));
    }
}
