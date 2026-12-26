using WindowFlex.Core;
using Xunit;

namespace WindowFlex.Tests;

public sealed partial class DesktopTests
{
    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void UndoStepsBackThroughGesturesAndIgnoresAPlainClick() => WithWindow((window, engine) =>
    {
        var first = window.Rect;
        DragMove(window, 90, 60);
        var second = window.Rect;
        Assert.NotEqual(first, second);
        DragMove(window, 70, 50);
        Assert.NotEqual(second, window.Rect);
        DragMove(window, 0, 0);

        engine.UndoLastGesture();
        window.WaitFor(() => window.Rect == second);
        engine.UndoLastGesture();
        window.WaitFor(() => window.Rect == first);
    });

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void UndoRevertsDoubleClickMaximize() => WithWindow((window, engine) =>
    {
        var before = window.Rect;
        DoubleClickMove(window, (before.Left + before.Right) / 2, before.Top + 14);
        window.WaitFor(() => IsZoomedWindow(window.Handle));
        engine.UndoLastGesture();
        window.WaitFor(() => !IsZoomedWindow(window.Handle) && window.Rect == before);
    }, maximized: MaximizedBehavior.RestoreAndContinue);

    private static void DragMove(TestWindow window, int dx, int dy)
    {
        var rect = window.Rect;
        window.PlaceCursor(rect.Left + 150, rect.Top + 140);
        window.Decision.Reset();
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        if (dx != 0 || dy != 0)
        {
            MoveCursor(rect.Left + 150 + dx, rect.Top + 140 + dy);
            window.WaitFor(() => window.Rect.Left > rect.Left + dx / 2);
        }
        Button(MouseButtonKind.Right, false);
        Thread.Sleep(700); // Past the double-click time, so the next press is a new gesture.
        Key(0x12, false);
    }
}
