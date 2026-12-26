using System.Runtime.InteropServices;
using WindowFlex.Core;
using Xunit;

namespace WindowFlex.Tests;

public sealed partial class DesktopTests
{
    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void DoubleClickMaximizesAndAgainRestores() => WithWindow((window, engine) =>
    {
        var before = window.Rect;
        DoubleClickMove(window, (before.Left + before.Right) / 2, before.Top + 14);
        window.WaitFor(() => IsZoomedWindow(window.Handle));

        var max = window.Rect;
        DoubleClickMove(window, (max.Left + max.Right) / 2, max.Top + 20);
        window.WaitFor(() => !IsZoomedWindow(window.Handle));
        Thread.Sleep(200);
        Assert.Equal(before.Width, window.Rect.Width);
        Assert.Equal(before.Height, window.Rect.Height);
    }, maximized: MaximizedBehavior.RestoreAndContinue);

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void SingleClickLeavesAMaximizedWindowMaximized() => WithWindow((window, engine) =>
    {
        window.Maximize();
        var max = window.Rect;
        window.PlaceCursor((max.Left + max.Right) / 2, max.Top + 20);
        window.Decision.Reset();
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        Button(MouseButtonKind.Right, false);
        Thread.Sleep(100);
        Key(0x12, false);
        Thread.Sleep(700);
        Assert.True(IsZoomedWindow(window.Handle), "A click without movement must not restore a maximized window.");
        Assert.Equal(max, window.Rect);
    }, maximized: MaximizedBehavior.RestoreAndContinue);

    /// <summary>Two Alt + move-button clicks on the same spot, well inside the double-click time.</summary>
    private static void DoubleClickMove(TestWindow window, int x, int y)
    {
        window.PlaceCursor(x, y);
        Key(0x12, true);
        for (int i = 0; i < 2; i++)
        {
            window.Decision.Reset();
            Button(MouseButtonKind.Right, true);
            window.WaitForDecision(true);
            Button(MouseButtonKind.Right, false);
            Thread.Sleep(60);
        }
        Thread.Sleep(100);
        Key(0x12, false);
    }

    [DllImport("user32.dll", EntryPoint = "IsZoomed")] private static extern bool IsZoomedWindow(nint window);
}
