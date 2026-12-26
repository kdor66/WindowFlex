using WindowFlex.Core;
using Xunit;

namespace WindowFlex.Tests;

public sealed class DoubleClickTests
{
    private readonly DoubleClickTracker _tracker = new();
    private bool Press(nint window = 1, int x = 100, int y = 100, long t = 0) => _tracker.Press(window, new(x, y), t, 500, 4, 4);

    [Fact]
    public void SecondPressInTimeAndPlaceIsADoubleClick()
    {
        Assert.False(Press(t: 0));
        Assert.True(Press(t: 400));
    }

    [Fact]
    public void TooSlowTooFarOrAnotherWindowIsNot()
    {
        Assert.False(Press(t: 0));
        Assert.False(Press(t: 501));
        Assert.False(Press(x: 103, t: 600));
        Assert.False(Press(window: 2, x: 103, t: 700));
        Assert.True(Press(window: 2, x: 104, y: 101, t: 900));
    }

    [Fact]
    public void ADragCancelsTheFirstPress()
    {
        Assert.False(Press(t: 0));
        _tracker.Dragged();
        Assert.False(Press(t: 200));
        Assert.True(Press(t: 300));
    }

    [Fact]
    public void AThirdPressStartsANewPair()
    {
        Assert.False(Press(t: 0));
        Assert.True(Press(t: 100));
        Assert.False(Press(t: 200));
        Assert.True(Press(t: 300));
    }

    [Fact]
    public void DoubleClickSettingIsOnByDefaultAndCloned()
    {
        var s = new AppSettings();
        Assert.True(s.Hotkeys.DoubleClickMaximize);
        var copy = s.Clone();
        copy.Hotkeys.DoubleClickMaximize = false;
        Assert.True(s.Hotkeys.DoubleClickMaximize);
    }
}
