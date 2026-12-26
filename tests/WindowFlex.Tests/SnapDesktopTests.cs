using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using WindowFlex.Core;
using WindowFlex.InputManager;
using Xunit;

namespace WindowFlex.Tests;

public sealed partial class DesktopTests
{
    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void ReleasingAtTheLeftEdgeGivesTheLeftHalf() => WithWindow((window, engine) =>
    {
        var frame = Frame(window.Handle);
        var (monitor, work) = MonitorOf(window.Handle);
        window.PlaceCursor((frame.Left + frame.Right) / 2, frame.Top + 14);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        MoveCursor(monitor.Left + 200, (monitor.Top + monitor.Bottom) / 2);
        MoveCursor(monitor.Left, (monitor.Top + monitor.Bottom) / 2);
        window.WaitFor(() => OverlayVisible(zone: true));
        Capture("zone_preview", new RectI(monitor.Left, monitor.Top + 100, monitor.Left + 700, monitor.Top + 500));
        Button(MouseButtonKind.Right, false);
        Key(0x12, false);
        var expected = SnapMath.ZoneRect(SnapZone.Left, work);
        window.WaitFor(() => Near(Frame(window.Handle), expected, 2));
        window.WaitFor(() => !OverlayVisible(zone: true));
    });

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void MovingNearTheEdgeSnapsToIt() => WithWindow((window, engine) =>
    {
        var frame = Frame(window.Handle);
        var (_, work) = MonitorOf(window.Handle);
        int x = (frame.Left + frame.Right) / 2, y = frame.Top + 14;
        window.PlaceCursor(x, y);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        // Leave the visible left edge 5 px from the work area's left edge.
        MoveCursor(x - (frame.Left - work.Left - 5), y + 40);
        window.WaitFor(() => Frame(window.Handle).Left == work.Left);
        Button(MouseButtonKind.Right, false);
        Key(0x12, false);
        Thread.Sleep(150);
        Assert.Equal(work.Left, Frame(window.Handle).Left);
    });

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void ShiftMovesFreelyWithoutSnapping() => WithWindow((window, engine) =>
    {
        var frame = Frame(window.Handle);
        var (_, work) = MonitorOf(window.Handle);
        int x = (frame.Left + frame.Right) / 2, y = frame.Top + 14;
        window.PlaceCursor(x, y);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        Key(0x10, true);
        MoveCursor(x - (frame.Left - work.Left - 5), y + 40);
        window.WaitFor(() => Frame(window.Handle).Left == work.Left + 5);
        Button(MouseButtonKind.Right, false);
        Key(0x10, false);
        Key(0x12, false);
        Thread.Sleep(150);
        Assert.Equal(work.Left + 5, Frame(window.Handle).Left);
    });

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void ResizeLabelShowsTheVisibleSize() => WithWindow((window, engine) =>
    {
        var frame = Frame(window.Handle);
        window.PlaceCursor(frame.Right - 40, frame.Bottom - 40);
        Key(0x12, true);
        Button(MouseButtonKind.Left, true);
        window.WaitForDecision(true);
        MoveCursor(frame.Right + 60, frame.Bottom + 30);
        window.WaitFor(() => Frame(window.Handle).Width >= frame.Width + 80);
        Thread.Sleep(200);
        var now = Frame(window.Handle);
        window.WaitFor(() => LabelText() == $"{now.Width} × {now.Height}");
        InputNative.GetCursorPos(out var c);
        Capture("resize_label_and_cursor", new RectI(c.X - 120, c.Y - 80, c.X + 260, c.Y + 120));
        Button(MouseButtonKind.Left, false);
        Key(0x12, false);
        window.WaitFor(() => !OverlayVisible(zone: false));
    });

    private static bool Near(RectI a, RectI b, int tolerance) =>
        Math.Abs(a.Left - b.Left) <= tolerance && Math.Abs(a.Top - b.Top) <= tolerance
        && Math.Abs(a.Right - b.Right) <= tolerance && Math.Abs(a.Bottom - b.Bottom) <= tolerance;

    private static RectI Frame(nint window)
    {
        Assert.Equal(0, DwmGetWindowAttribute(window, 9, out var r, Marshal.SizeOf<TestRect>()));
        return new(r.Left, r.Top, r.Right, r.Bottom);
    }

    private static (RectI Monitor, RectI Work) MonitorOf(nint window)
    {
        var info = new TestMonitorInfo { Size = Marshal.SizeOf<TestMonitorInfo>() };
        Assert.True(GetMonitorInfo(MonitorFromWindow(window, 2), ref info));
        return (new(info.Monitor.Left, info.Monitor.Top, info.Monitor.Right, info.Monitor.Bottom),
                new(info.Work.Left, info.Work.Top, info.Work.Right, info.Work.Bottom));
    }

    /// <summary>The overlay windows belong to the engine running in this test process.</summary>
    private static List<nint> OverlayWindows()
    {
        var found = new List<nint>();
        nint after = 0;
        while ((after = FindWindowEx(0, after, "WindowFlexOverlay", null)) != 0) found.Add(after);
        return found;
    }

    private static string Title(nint window)
    {
        var text = new StringBuilder(128);
        GetWindowText(window, text, text.Capacity);
        return text.ToString();
    }

    private static bool OverlayVisible(bool zone) =>
        OverlayWindows().Any(w => IsWindowVisible(w) && (Title(w) == "WindowFlex zone preview") == zone);

    private static string? LabelText() =>
        OverlayWindows().Where(w => IsWindowVisible(w) && Title(w) != "WindowFlex zone preview").Select(Title).FirstOrDefault();

    /// <summary>Saves a small screen region with the cursor drawn in, for checking the feedback by eye.</summary>
    private static void Capture(string name, RectI region)
    {
        string? dir = Environment.GetEnvironmentVariable("WINDOWFLEX_SCREENSHOT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        using var bmp = new Bitmap(region.Width, region.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(region.Left, region.Top, 0, 0, bmp.Size, CopyPixelOperation.SourceCopy);
            var ci = new CursorInfo { Size = Marshal.SizeOf<CursorInfo>() };
            if (GetCursorInfo(ref ci) && ci.Cursor != 0)
            {
                nint dc = g.GetHdc();
                DrawIconEx(dc, ci.X - region.Left, ci.Y - region.Top, ci.Cursor, 0, 0, 0, 0, 3);
                g.ReleaseHdc(dc);
            }
        }
        bmp.Save(Path.Combine(dir, name + ".png"), ImageFormat.Png);
    }

    [StructLayout(LayoutKind.Sequential)] private struct TestMonitorInfo { public int Size; public TestRect Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] private struct CursorInfo { public int Size, Flags; public nint Cursor; public int X, Y; }
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, int attribute, out TestRect value, int size);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(nint monitor, ref TestMonitorInfo info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowEx(nint parent, nint after, string cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint window, StringBuilder text, int max);
    [DllImport("user32.dll", EntryPoint = "IsWindowVisible")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32.dll")] private static extern bool DrawIconEx(nint dc, int x, int y, nint icon, int w, int h, uint step, nint brush, uint flags);
}
