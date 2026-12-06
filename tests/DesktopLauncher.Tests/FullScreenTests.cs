using System.Windows;
using DesktopLauncher.Services;

namespace DesktopLauncher.Tests;

public class FullScreenTests
{
    private static readonly Int32Rect Primary = new(0, 0, 1920, 1080);
    private static readonly Int32Rect Secondary = new(1920, 0, 2560, 1440);

    private static ScreenWindow App(Int32Rect bounds) => new(bounds, false, false, false);

    [Fact]
    public void BorderlessWindowCoveringMonitor_IsFullScreen()
    {
        Assert.True(FullScreen.IsCovered([App(Primary)], Primary));
    }

    [Fact]
    public void TopmostFullScreenWindow_IsFullScreen()
    {
        Assert.True(FullScreen.IsCovered([new ScreenWindow(Primary, true, false, false)], Primary));
    }

    [Fact]
    public void WindowLargerThanMonitor_IsFullScreen()
    {
        Assert.True(FullScreen.IsCovered([App(new Int32Rect(-1, -1, 1922, 1082))], Primary));
    }

    [Fact]
    public void MaximizedWindowWithTitleBar_IsNotFullScreen()
    {
        // With an auto-hidden taskbar a maximized window also spills over the whole monitor.
        var maximized = new ScreenWindow(new Int32Rect(-8, -8, 1936, 1096), false, false, true);

        Assert.False(FullScreen.IsCovered([maximized], Primary));
    }

    [Fact]
    public void MaximizedWindowLeavingTaskbar_IsNotFullScreen()
    {
        Assert.False(FullScreen.IsCovered([App(new Int32Rect(0, 0, 1920, 1032))], Primary));
    }

    [Fact]
    public void NormalWindowAboveFullScreenApp_IsNotFullScreen()
    {
        var editor = App(new Int32Rect(200, 200, 800, 600));

        Assert.False(FullScreen.IsCovered([editor, App(Primary)], Primary));
    }

    [Fact]
    public void SmallTopmostOrOverlayWindowsAbove_ArePassedOver()
    {
        var clock = new ScreenWindow(new Int32Rect(1700, 20, 200, 80), true, false, false);
        var overlay = new ScreenWindow(new Int32Rect(0, 0, 400, 300), false, true, false);

        Assert.True(FullScreen.IsCovered([clock, overlay, App(Primary)], Primary));
    }

    [Fact]
    public void FullScreenOnOtherMonitor_DoesNotCount()
    {
        Assert.False(FullScreen.IsCovered([App(Secondary)], Primary));
        Assert.True(FullScreen.IsCovered([App(Secondary)], Secondary));
    }

    [Fact]
    public void WorkingOnOtherMonitor_KeepsFullScreenOnThisOne()
    {
        var browserOnSecondary = App(new Int32Rect(2000, 100, 1600, 1000));

        Assert.True(FullScreen.IsCovered([browserOnSecondary, App(Primary)], Primary));
    }

    [Fact]
    public void NoWindows_IsNotFullScreen()
    {
        Assert.False(FullScreen.IsCovered([], Primary));
    }
}
