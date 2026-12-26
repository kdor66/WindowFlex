using System.IO;
using WindowFlex.Core;
using WindowFlex.Settings;
using Xunit;

namespace WindowFlex.Tests;

public sealed class SnapTests
{
    private static readonly RectI Work = new(0, 0, 1920, 1040);
    private static readonly RectI Screen = new(0, 0, 1920, 1080);

    [Fact]
    public void MoveSnapsToWorkAreaEdgeWithinDistance()
    {
        Assert.Equal(new(0, 100, 400, 400), SnapMath.SnapMove(new(7, 100, 407, 400), 10, [Work], []));
        Assert.Equal(new(1520, 100, 1920, 400), SnapMath.SnapMove(new(1512, 100, 1912, 400), 10, [Work], []));
        Assert.Equal(new(500, 740, 900, 1040), SnapMath.SnapMove(new(500, 731, 900, 1031), 10, [Work], []));
    }

    [Fact]
    public void MoveOutsideDistanceIsUnchanged()
    {
        var r = new RectI(11, 100, 411, 400);
        Assert.Equal(r, SnapMath.SnapMove(r, 10, [Work], []));
        Assert.Equal(r, SnapMath.SnapMove(r, 0, [Work], []));
    }

    [Fact]
    public void MoveSnapsNextToAnotherWindowOnlyWhenTheyOverlapVertically()
    {
        RectI other = new(800, 200, 1200, 600);
        Assert.Equal(new(400, 300, 800, 500), SnapMath.SnapMove(new(394, 300, 794, 500), 10, [], [other]));
        Assert.Equal(new(1200, 300, 1500, 500), SnapMath.SnapMove(new(1205, 300, 1505, 500), 10, [], [other]));
        var farBelow = new RectI(394, 700, 794, 900);
        Assert.Equal(farBelow, SnapMath.SnapMove(farBelow, 10, [], [other]));
    }

    [Fact]
    public void MoveTakesTheClosestCandidate()
    {
        RectI other = new(410, 0, 600, 1000);
        // Left edge is 4 from the work area, right edge 2 from the other window: the nearer one wins.
        Assert.Equal(new(6, 100, 410, 300), SnapMath.SnapMove(new(4, 100, 408, 300), 10, [Work], [other]));
    }

    [Fact]
    public void ResizeSnapsOnlyTheDraggedEdge()
    {
        var r = new RectI(100, 100, 1912, 500);
        Assert.Equal(new(100, 100, 1920, 500), SnapMath.SnapResize(r, ResizeHandle.Right, false, 10, [Work], [], 100, 100));
        Assert.Equal(r, SnapMath.SnapResize(r, ResizeHandle.Bottom, false, 10, [Work], [], 100, 100));
        Assert.Equal(r, SnapMath.SnapResize(r, ResizeHandle.Right, true, 10, [Work], [], 100, 100));
    }

    [Fact]
    public void ResizeNeverSnapsBelowTheMinimum()
    {
        var r = new RectI(0, 0, 110, 300);
        RectI other = new(104, 0, 400, 300);
        Assert.Equal(r, SnapMath.SnapResize(r, ResizeHandle.Right, false, 10, [], [other], 108, 100));
        Assert.Equal(new(0, 0, 104, 300), SnapMath.SnapResize(r, ResizeHandle.Right, false, 10, [], [other], 100, 100));
    }

    [Theory]
    [InlineData(0, 540, SnapZone.Left)]
    [InlineData(1919, 540, SnapZone.Right)]
    [InlineData(960, 0, SnapZone.Maximize)]
    [InlineData(0, 0, SnapZone.TopLeft)]
    [InlineData(0, 100, SnapZone.TopLeft)]
    [InlineData(1919, 1079, SnapZone.BottomRight)]
    [InlineData(100, 0, SnapZone.TopLeft)]
    [InlineData(1850, 0, SnapZone.TopRight)]
    [InlineData(960, 1079, SnapZone.None)]
    [InlineData(500, 500, SnapZone.None)]
    public void ZonesOnASingleMonitor(int x, int y, SnapZone expected) =>
        Assert.Equal(expected, SnapMath.ZoneAt(new(x, y), Screen, [Screen], 3));

    [Fact]
    public void SharedMonitorEdgeIsNotAZone()
    {
        RectI second = new(1920, 0, 3840, 1080);
        Assert.Equal(SnapZone.None, SnapMath.ZoneAt(new(1919, 540), Screen, [Screen, second], 3));
        Assert.Equal(SnapZone.Right, SnapMath.ZoneAt(new(3839, 540), second, [Screen, second], 3));
        RectI offset = new(1920, 300, 3840, 1380);
        Assert.Equal(SnapZone.Right, SnapMath.ZoneAt(new(1919, 200), Screen, [Screen, offset], 3));
    }

    [Fact]
    public void ZoneRectanglesSplitTheWorkArea()
    {
        Assert.Equal(new(0, 0, 960, 1040), SnapMath.ZoneRect(SnapZone.Left, Work));
        Assert.Equal(new(960, 0, 1920, 1040), SnapMath.ZoneRect(SnapZone.Right, Work));
        Assert.Equal(new(960, 520, 1920, 1040), SnapMath.ZoneRect(SnapZone.BottomRight, Work));
        Assert.Equal(Work, SnapMath.ZoneRect(SnapZone.Maximize, Work));
        RectI negative = new(-1920, -200, 0, 880);
        Assert.Equal(new(-1920, -200, -960, 340), SnapMath.ZoneRect(SnapZone.TopLeft, negative));
    }

    [Fact]
    public void SnapAndFeedbackSettingsAreClonedAndNormalized()
    {
        var s = new AppSettings();
        var copy = s.Clone();
        copy.Snap.EdgeSnapping = false;
        copy.Feedback.ChangeCursor = false;
        Assert.True(s.Snap.EdgeSnapping);
        Assert.True(s.Feedback.ChangeCursor);

        string root = Path.Combine(Path.GetTempPath(), "WindowFlexSnap-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(root, Path.Combine(root, "roaming"), Path.Combine(root, "logs"));
            Directory.CreateDirectory(Path.GetDirectoryName(store.SettingsPath)!);
            File.WriteAllText(store.SettingsPath, """{ "SchemaVersion": 2, "Snap": { "SnapDistanceDip": 500 } }""");
            var loaded = store.Load();
            Assert.Equal(40, loaded.Snap.SnapDistanceDip);
            Assert.True(loaded.Feedback.ShowSizeLabel);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
