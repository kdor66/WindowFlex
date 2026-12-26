using System.IO;
using System.Windows.Forms;
using WindowFlex.Core;
using WindowFlex.Settings;
using WindowFlex.WindowEngine;
using Xunit;

namespace WindowFlex.Tests;

public sealed class UndoTests
{
    [Fact]
    public void HistoryIsLastInFirstOutAndDropsTheOldest()
    {
        var history = new UndoHistory<int>(3);
        for (int i = 1; i <= 4; i++) history.Push(i);
        Assert.Equal(3, history.Count);
        foreach (int expected in new[] { 4, 3, 2 })
        {
            Assert.True(history.TryPop(_ => true, out int entry));
            Assert.Equal(expected, entry);
        }
        Assert.False(history.TryPop(_ => true, out _));
    }

    [Fact]
    public void HistorySkipsUnusableEntries()
    {
        var history = new UndoHistory<int>(5);
        foreach (int i in new[] { 1, 2, 3 }) history.Push(i);
        Assert.True(history.TryPop(i => i == 1, out int entry));
        Assert.Equal(1, entry);
        Assert.Equal(0, history.Count);
    }

    [Theory]
    [InlineData("Shift", ModifierKeys.Win | ModifierKeys.Alt)] // would swallow a capital letter everywhere
    [InlineData("None", ModifierKeys.None)]
    [InlineData("Alt, Ctrl", ModifierKeys.Ctrl | ModifierKeys.Alt)]
    public void OnlyOfferedShortcutsAreLoaded(string saved, ModifierKeys expected)
    {
        string root = Path.Combine(Path.GetTempPath(), "WindowFlexTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var store = new SettingsStore(root, root, root);
            File.WriteAllText(store.SettingsPath, $$"""{"Hotkeys":{"UndoShortcut":"{{saved}}","PauseShortcut":"{{saved}}"} }""");
            var hotkeys = store.Load().Hotkeys;
            Assert.Equal(expected, hotkeys.UndoShortcut);
            Assert.Equal(expected, hotkeys.PauseShortcut);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    // These use a real window but no mouse or keyboard input, so they are safe while the PC is in use.

    [Fact]
    public void UndoRestoresMovedAndResizedWindow() => WithForm(form =>
    {
        var before = Rect(form);
        var undo = WindowUndo.Capture(form.Handle, before);
        form.SetBounds(300, 260, 520, 410);
        Undo(undo);
        Assert.Equal(before, Rect(form));
    });

    [Fact]
    public void UndoRestoresWindowThatWasMaximizedByTheGesture() => WithForm(form =>
    {
        var before = Rect(form);
        var undo = WindowUndo.Capture(form.Handle, before);
        form.WindowState = FormWindowState.Maximized;
        Undo(undo);
        Assert.False(Native.IsZoomed(form.Handle));
        Assert.Equal(before, Rect(form));
    });

    [Fact]
    public void UndoMaximizesAgainAndKeepsTheNormalRectangle() => WithForm(form =>
    {
        var normal = Rect(form);
        form.WindowState = FormWindowState.Maximized;
        var maximized = Rect(form);
        var undo = WindowUndo.Capture(form.Handle, maximized);
        form.WindowState = FormWindowState.Normal;
        form.SetBounds(300, 260, 520, 410);
        Undo(undo);
        Assert.True(Native.IsZoomed(form.Handle));
        Assert.Equal(maximized, Rect(form));
        form.WindowState = FormWindowState.Normal;
        Assert.Equal(normal, Rect(form));
    });

    [Fact]
    public void ClosedWindowIsNotUsable()
    {
        WindowUndo? undo = null;
        WithForm(form => { undo = WindowUndo.Capture(form.Handle, Rect(form)); Assert.True(undo.IsUsable()); });
        Assert.False(undo!.IsUsable());
    }

    private static RectI Rect(Form form)
    {
        Assert.True(Native.GetWindowRect(form.Handle, out var rect));
        return rect.Value;
    }

    private static void Undo(WindowUndo undo)
    {
        // Applied from another thread, as in the engine; the form's own thread has to pump the posted changes.
        var worker = Task.Run(undo.Apply);
        long end = Environment.TickCount64 + 500;
        while (Environment.TickCount64 < end) { Application.DoEvents(); Thread.Sleep(5); }
        Assert.True(worker.IsCompletedSuccessfully);
    }

    private sealed class QuietForm : Form { protected override bool ShowWithoutActivation => true; }

    private static void WithForm(Action<Form> test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new QuietForm { StartPosition = FormStartPosition.Manual, Left = 120, Top = 110, Width = 400, Height = 300, ShowInTaskbar = false };
                form.Show();
                Application.DoEvents();
                test(form);
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
    }
}
