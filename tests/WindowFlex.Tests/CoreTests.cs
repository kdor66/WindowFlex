using WindowFlex.Core;
using Xunit;

namespace WindowFlex.Tests;

public sealed class GestureMathTests
{
    private static readonly RectI Start = new(0, 0, 300, 300);

    [Theory]
    [InlineData(20, 20, ResizeHandle.Left | ResizeHandle.Top)]
    [InlineData(150, 20, ResizeHandle.Top)]
    [InlineData(280, 20, ResizeHandle.Right | ResizeHandle.Top)]
    [InlineData(20, 150, ResizeHandle.Left)]
    [InlineData(280, 150, ResizeHandle.Right)]
    [InlineData(20, 280, ResizeHandle.Left | ResizeHandle.Bottom)]
    [InlineData(150, 280, ResizeHandle.Bottom)]
    [InlineData(280, 280, ResizeHandle.Right | ResizeHandle.Bottom)]
    [InlineData(110, 150, ResizeHandle.Left)]
    [InlineData(190, 150, ResizeHandle.Right)]
    [InlineData(150, 110, ResizeHandle.Top)]
    [InlineData(150, 190, ResizeHandle.Bottom)]
    public void GridAndNearestEdge(int x, int y, ResizeHandle expected)
    {
        Assert.Equal(expected, GestureMath.HandleFromPoint(Start, new(x, y), false, out bool symmetric));
        Assert.False(symmetric);
    }

    [Fact]
    public void CentreIsSymmetricOnlyInCentreCell()
    {
        Assert.Equal(ResizeHandle.Right | ResizeHandle.Bottom, GestureMath.HandleFromPoint(Start, new(150, 150), true, out bool symmetric));
        Assert.True(symmetric);
        GestureMath.HandleFromPoint(Start, new(10, 10), true, out symmetric);
        Assert.False(symmetric);
    }

    [Theory]
    [InlineData(ResizeHandle.Left, 10, 0, 300, 300)]
    [InlineData(ResizeHandle.Top, 0, 20, 300, 300)]
    [InlineData(ResizeHandle.Right, 0, 0, 310, 300)]
    [InlineData(ResizeHandle.Bottom, 0, 0, 300, 320)]
    [InlineData(ResizeHandle.Left | ResizeHandle.Top, 10, 20, 300, 300)]
    [InlineData(ResizeHandle.Right | ResizeHandle.Top, 0, 20, 310, 300)]
    [InlineData(ResizeHandle.Left | ResizeHandle.Bottom, 10, 0, 300, 320)]
    [InlineData(ResizeHandle.Right | ResizeHandle.Bottom, 0, 0, 310, 320)]
    [InlineData(ResizeHandle.None, 0, 0, 300, 300)]
    public void EveryHandle(ResizeHandle handle, int l, int t, int r, int b) =>
        Assert.Equal(new(l, t, r, b), GestureMath.ApplyResize(Start, handle, false, 10, 20, 40, 40, null));

    [Theory]
    [InlineData(ResizeHandle.Left | ResizeHandle.Top, 260, 250, 300, 300)]
    [InlineData(ResizeHandle.Right | ResizeHandle.Bottom, 0, 0, 40, 50)]
    public void MinimumKeepsOppositeCornerAnchored(ResizeHandle handle, int l, int t, int r, int b)
    {
        int delta = handle.HasFlag(ResizeHandle.Left) ? 1000 : -1000;
        Assert.Equal(new(l, t, r, b), GestureMath.ApplyResize(Start, handle, false, delta, delta, 40, 50, null));
    }

    [Theory]
    [InlineData(ResizeHandle.Right | ResizeHandle.Bottom, 10, 20, -10, -20, 310, 320)]
    [InlineData(ResizeHandle.Left | ResizeHandle.Top, 10, 20, 10, 20, 290, 280)]
    public void SymmetryPreservesCentre(ResizeHandle handle, int dx, int dy, int l, int t, int r, int b) =>
        Assert.Equal(new(l, t, r, b), GestureMath.ApplyResize(Start, handle, true, dx, dy, 40, 50, null));

    [Fact]
    public void SymmetricMinimumAndNegativeCoordinates()
    {
        Assert.Equal(new(130, 125, 170, 175), GestureMath.ApplyResize(Start, ResizeHandle.Right | ResizeHandle.Bottom, true, -500, -500, 40, 50, null));
        Assert.Equal(new(-800, -600, -350, -150), GestureMath.ApplyResize(new(-800, -600, -400, -200), ResizeHandle.Right | ResizeHandle.Bottom, false, 50, 50, 40, 40, null));
    }

    [Theory]
    [InlineData(ResizeHandle.Left | ResizeHandle.Top, -1000, -1000, -50, -50, 300, 300)]
    [InlineData(ResizeHandle.Right | ResizeHandle.Bottom, 1000, 1000, 0, 0, 350, 350)]
    public void ResizeClamp(ResizeHandle handle, int dx, int dy, int l, int t, int r, int b) =>
        Assert.Equal(new(l, t, r, b), GestureMath.ApplyResize(Start, handle, false, dx, dy, 40, 40, new(-50, -50, 350, 350)));

    [Fact]
    public void SymmetricClampPreservesCentreAndUnaffectedAxis()
    {
        Assert.Equal(new(-20, -40, 320, 340), GestureMath.ApplyResize(Start,
            ResizeHandle.Right | ResizeHandle.Bottom, true, 100, 100, 40, 40, new(-20, -40, 500, 500)));
        Assert.Equal(new(-20, 0, 320, 300), GestureMath.ApplyResize(Start,
            ResizeHandle.Right, true, 100, 100, 40, 40, new(-20, 20, 500, 500)));
    }

    [Fact]
    public void MinimumWinsWhenWorkAreaIsTooSmall()
    {
        Assert.Equal(new(260, 250, 300, 300), GestureMath.ApplyResize(Start,
            ResizeHandle.Left | ResizeHandle.Top, false, 500, 500, 40, 50, new(290, 290, 300, 300)));
    }

    [Fact]
    public void MoveWithinEitherMonitorDoesNotJumpToPrimary()
    {
        RectI[] monitors = [new(-1920, -400, 0, 680), new(0, 0, 1920, 1080)];
        Assert.Equal(new(-1400, -200, -1100, 100), GestureMath.ApplyMove(Start, -1400, -200, monitors, 48));
        Assert.Equal(new(1000, 200, 1300, 500), GestureMath.ApplyMove(Start, 1000, 200, monitors, 48));
    }

    [Fact]
    public void MoveUsesUnionRatherThanBoundingBoxAcrossGap()
    {
        RectI[] monitors = [new(-1000, -800, 0, 0), new(500, 0, 1500, 900)];
        var result = GestureMath.ApplyMove(new(0, 0, 100, 100), 200, 200, monitors, 48);
        Assert.Equal(new(448, 200, 548, 300), result);
        Assert.Contains(monitors, m => Math.Min(m.Right, result.Right) - Math.Max(m.Left, result.Left) >= 48
            && Math.Min(m.Bottom, result.Bottom) - Math.Max(m.Top, result.Top) >= 48);
    }

    [Fact]
    public void MovePreservesSizeClampsNegativeMonitorAndAllowsSmallWindows()
    {
        Assert.Equal(new(-1052, -800, -952, -700), GestureMath.ApplyMove(new(0, 0, 100, 100), -5000, -5000, [new(-1000, -800, 0, 0)], 48));
        Assert.Equal(new(980, 980, 1000, 1000), GestureMath.ApplyMove(new(0, 0, 20, 20), 5000, 5000, [new(0, 0, 1000, 1000)], 48));
        Assert.Equal(new(20, 30, 320, 330), GestureMath.ApplyMove(Start, 20, 30, [], 48));
    }
}

public sealed class DecisionLogicTests
{
    public static IEnumerable<object[]> ZoneCases()
    {
        foreach (double scale in new[] { 1.0, 1.25, 1.5, 1.75, 2.0 })
            foreach (ZoneEdge edge in Enum.GetValues<ZoneEdge>()) yield return [scale, edge];
    }

    [Theory]
    [MemberData(nameof(ZoneCases))]
    public void SafeZonesScaleAndExcludeBoundary(double scale, ZoneEdge edge)
    {
        var window = new RectI(-400, -300, 400, 300);
        int n = (int)(20 * scale);
        PointI Inside(int offset) => edge switch
        {
            ZoneEdge.Top => new(0, window.Top + offset),
            ZoneEdge.Bottom => new(0, window.Bottom - 1 - offset),
            ZoneEdge.Left => new(window.Left + offset, 0),
            _ => new(window.Right - 1 - offset, 0),
        };
        SafeZone[] zones = [new(edge, 20)];
        Assert.True(SafeZoneEvaluator.Contains(window, Inside(n - 1), zones, scale));
        Assert.False(SafeZoneEvaluator.Contains(window, Inside(n), zones, scale));
        Assert.False(SafeZoneEvaluator.Contains(window, new(400, 300), zones, scale));
        Assert.False(SafeZoneEvaluator.Contains(window, new(-401, -301), zones, scale));
    }

    [Fact]
    public void InvalidAndEmptyZonesRefuse()
    {
        Assert.False(SafeZoneEvaluator.Contains(new(0, 0, 100, 100), new(0, 0), [], 1));
        Assert.False(SafeZoneEvaluator.Contains(new(0, 0, 100, 100), new(0, 0), [new(ZoneEdge.Top, -10)], 1));
        Assert.False(SafeZoneEvaluator.Contains(new(0, 0, 100, 100), new(0, 0), [new(ZoneEdge.Top, 10)], double.NaN));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2.0)]
    public void FractionalThicknessRoundsOutwardEquallyAtBothEdges(double scale)
    {
        var window = new RectI(-100, -100, 100, 100);
        int thickness = (int)Math.Ceiling(scale);
        Assert.True(SafeZoneEvaluator.Contains(window, new(-100 + thickness - 1, 0), [new(ZoneEdge.Left, 1)], scale));
        Assert.True(SafeZoneEvaluator.Contains(window, new(100 - thickness, 0), [new(ZoneEdge.Right, 1)], scale));
        Assert.False(SafeZoneEvaluator.Contains(window, new(-100 + thickness, 0), [new(ZoneEdge.Left, 1)], scale));
        Assert.False(SafeZoneEvaluator.Contains(window, new(99 - thickness, 0), [new(ZoneEdge.Right, 1)], scale));
    }

    [Fact]
    public void ProfilesAreCaseInsensitiveLastWinsAndIndependent()
    {
        var settings = new AppSettings { Profiles = [new() { ProcessName = "APP.EXE", Mode = DetectionMode.Disabled }, new() { ProcessName = "app.exe", Mode = DetectionMode.Anywhere, SafeZones = [new(ZoneEdge.Top, 20)] }] };
        var profile = ProfileResolver.Resolve(settings, "App.exe");
        Assert.Equal(DetectionMode.Anywhere, profile.Mode);
        profile.SafeZones.Clear();
        Assert.Single(settings.Profiles[1].SafeZones);
        settings.Detection.DefaultMode = DetectionMode.Disabled;
        var fallback = ProfileResolver.Resolve(settings, "OTHER.EXE");
        Assert.Equal("other.exe", fallback.ProcessName);
        Assert.Equal(DetectionMode.Disabled, fallback.Mode);
        Assert.False(fallback.AllowBlankListArea);
        Assert.Empty(fallback.SafeZones);
    }

    [Fact]
    public void AnywhereInAllAppsOverridesEveryModeExceptDisabled()
    {
        var settings = new AppSettings { Profiles = [new() { ProcessName = "off.exe", Mode = DetectionMode.Disabled }, new() { ProcessName = "safe.exe", Mode = DetectionMode.SafeZones }] };
        settings.Detection.AnywhereInAllApps = true;
        Assert.Equal(DetectionMode.Disabled, ProfileResolver.Resolve(settings, "off.exe").Mode);
        Assert.Equal(DetectionMode.Anywhere, ProfileResolver.Resolve(settings, "safe.exe").Mode);
        Assert.Equal(DetectionMode.Anywhere, ProfileResolver.Resolve(settings, "unknown.exe").Mode);
        settings.Detection.DefaultMode = DetectionMode.Disabled;
        Assert.Equal(DetectionMode.Disabled, ProfileResolver.Resolve(settings, "unknown.exe").Mode);
        Assert.Equal(DetectionMode.SafeZones, settings.Profiles[1].Mode);
    }

    public static IEnumerable<object[]> Controls()
    {
        string[] accepted = ["Pane", "TitleBar", "Window", "ToolBar", "StatusBar", "Group", "Separator", "Custom"];
        string[] refused = ["Button", "CheckBox", "ComboBox", "DataGrid", "DataItem", "Document", "Edit", "Header", "HeaderItem", "Hyperlink", "Image", "List", "ListItem", "Menu", "MenuBar", "MenuItem", "ProgressBar", "RadioButton", "ScrollBar", "Slider", "Spinner", "SplitButton", "Tab", "TabItem", "Table", "Text", "Thumb", "Tree", "TreeItem", "Calendar", "ToolTip", "Unknown", ""];
        foreach (string type in accepted.Concat(refused))
            foreach (bool focus in new[] { false, true })
                foreach (bool invoke in new[] { false, true })
                    yield return ["ControlType." + type, focus, invoke, accepted.Contains(type) && (!focus || type is "Window" or "TitleBar") && !invoke];
    }

    [Theory]
    [MemberData(nameof(Controls))]
    public void EveryControlAndInteractiveFlag(string type, bool focus, bool invoke, bool expected) =>
        Assert.Equal(expected, ControlTypeClassifier.Classify(type, focus, invoke, new()));

    [Theory]
    [InlineData("List")]
    [InlineData("Tree")]
    public void BlankAreaRequiresListOrTreeItself(string type)
    {
        var profile = new AppProfile { AllowBlankListArea = true };
        Assert.True(ControlTypeClassifier.Classify(type, false, false, profile));
        Assert.False(ControlTypeClassifier.Classify(type + "Item", false, false, profile));
        Assert.False(ControlTypeClassifier.Classify(type, false, false, new()));
    }
}
