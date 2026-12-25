using QuickPalette.App;

namespace QuickPalette.Tests;

public class WindowPlacementTests
{
    [Fact]
    public void CenterInWorkArea_PrimaryMonitor_ReturnsCenteredPixel()
    {
        var work = new PixelRect(0, 0, 1920, 1040);

        var point = WindowPlacement.CenterInWorkArea(work, 660, 440);

        Assert.Equal(new PixelPoint(630, 300), point);
    }

    [Fact]
    public void CenterInWorkArea_MonitorWithNegativeCoordinates_IsStillCentered()
    {
        var work = new PixelRect(-2560, 120, 2560, 1400);

        var point = WindowPlacement.CenterInWorkArea(work, 660, 440);

        Assert.Equal(new PixelPoint(-1610, 600), point);
    }

    [Fact]
    public void CenterInWorkArea_OddDifference_DoesNotLeaveWorkArea()
    {
        var work = new PixelRect(10, 20, 101, 81);

        var point = WindowPlacement.CenterInWorkArea(work, 660, 440);

        Assert.Equal(work.Left + (work.Width - 660) / 2, point.X);
        Assert.Equal(work.Top + (work.Height - 440) / 2, point.Y);
    }
}
