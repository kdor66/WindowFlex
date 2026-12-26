using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using WindowFlex.Core;
using WindowFlex.InputManager;
using WindowFlex.WindowEngine;
using Xunit;

namespace WindowFlex.Tests;

public sealed class DesktopFactAttribute : FactAttribute
{
    public DesktopFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("WINDOWFLEX_DESKTOP_TESTS") != "1")
            Skip = "Set WINDOWFLEX_DESKTOP_TESTS=1 to allow real cursor and keyboard input.";
        else if (System.Diagnostics.Process.GetProcessesByName("WindowFlex").Length > 0)
            Skip = "Another WindowFlex is running. Its hook would take the test input first, so results would not be valid. Exit it from the tray.";
    }
}

[CollectionDefinition("Desktop", DisableParallelization = true)]
public sealed class DesktopCollection { }

[Collection("Desktop")]
public sealed partial class DesktopTests
{
    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void MoveWorks() => WithWindow((window, engine) =>
    {
        var before = window.Rect;
        window.PlaceCursor(before.Left + 120, before.Top + 110);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        MoveCursor(before.Left + 200, before.Top + 170);
        window.WaitFor(() => window.Rect.Left >= before.Left + 70 && window.Rect.Top >= before.Top + 50);
        Button(MouseButtonKind.Right, false);
        Key(0x12, false);
        Assert.Equal(before.Width, window.Rect.Width);
    });

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void ResizeWorks() => WithWindow((window, engine) =>
    {
        var before = window.Rect;
        window.PlaceCursor(before.Right - 35, before.Bottom - 35);
        Key(0x12, true);
        Button(MouseButtonKind.Left, true);
        window.WaitForDecision(true);
        MoveCursor(before.Right + 45, before.Bottom + 25);
        window.WaitFor(() => window.Rect.Width >= before.Width + 70 && window.Rect.Height >= before.Height + 50);
        Button(MouseButtonKind.Left, false);
        Key(0x12, false);
        Assert.Equal(before.Left, window.Rect.Left);
        Assert.Equal(before.Top, window.Rect.Top);
    });

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void ButtonClickRejectReplayReachesButton() => WithWindow((window, engine) =>
    {
        var rect = window.Rect;
        window.PlaceCursor(rect.Left + 65, rect.Top + 80);
        Key(0x12, true);
        Button(MouseButtonKind.Left, true);
        Button(MouseButtonKind.Left, false);
        window.WaitForDecision(false);
        Thread.Sleep(100); // A person holds Alt past the mouse-up; a zero-gap Alt tap would open the form's menu loop.
        Key(0x12, false);
        window.WaitFor(() => File.Exists(window.ClickPath));
        Assert.Equal(rect, window.Rect);
    }, safe: true);

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void AltClickOnAppBackgroundIsReplayed() => WithWindow((window, engine) =>
    {
        var rect = window.Rect;
        window.PlaceCursor(rect.Left + 230, rect.Top + 180);
        Key(0x12, true);
        Button(MouseButtonKind.Left, true);
        Button(MouseButtonKind.Left, false);
        window.WaitForDecision(false);
        Thread.Sleep(100);
        Key(0x12, false);
        window.WaitFor(() => File.Exists(window.BackgroundPath));
        Assert.Equal(rect, window.Rect);
    }, disabled: true);

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void EscapeCancelsAndRestoresRectangle() => WithWindow((window, engine) =>
    {
        var before = window.Rect;
        window.PlaceCursor(before.Left + 150, before.Top + 140);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        MoveCursor(before.Left + 260, before.Top + 200);
        window.WaitFor(() => window.Rect.Left > before.Left + 80);
        Key(0x1B, true);
        window.WaitFor(() => window.Rect == before);
        Key(0x1B, false);
        Button(MouseButtonKind.Right, false);
        Key(0x12, false);
    });

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void TitleBarDragMovesInSafeZonesMode() => WithWindow((window, engine) =>
    {
        var before = window.Rect;
        window.PlaceCursor(before.Left + 200, before.Top + 14);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        MoveCursor(before.Left + 280, before.Top + 74);
        window.WaitFor(() => window.Rect.Left >= before.Left + 70 && window.Rect.Top >= before.Top + 50);
        Button(MouseButtonKind.Right, false);
        Key(0x12, false);
    }, safe: true);

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void SafeZonesResizesOnBlankFormArea() => WithWindow((window, engine) =>
    {
        var before = window.Rect;
        window.PlaceCursor(before.Right - 40, before.Bottom - 40);
        Key(0x12, true);
        Button(MouseButtonKind.Left, true);
        window.WaitForDecision(true);
        MoveCursor(before.Right + 40, before.Bottom + 30);
        window.WaitFor(() => window.Rect.Width >= before.Width + 60);
        Button(MouseButtonKind.Left, false);
        Key(0x12, false);
    }, safe: true);

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void HookSurvivesRepeatedRejectReplays() => WithWindow((window, engine) =>
    {
        var rect = window.Rect;
        for (int i = 0; i < 15; i++)
        {
            window.Decision.Reset();
            window.PlaceCursor(rect.Left + 65, rect.Top + 80);
            Key(0x12, true);
            Button(MouseButtonKind.Left, true);
            Button(MouseButtonKind.Left, false);
            window.WaitForDecision(false);
            Key(0x12, false);
            Thread.Sleep(40);
        }
        window.Decision.Reset();
        window.PlaceCursor(rect.Right - 40, rect.Bottom - 40);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        MoveCursor(rect.Right + 40, rect.Bottom + 30);
        window.WaitFor(() => window.Rect.Left >= rect.Left + 60);
        Button(MouseButtonKind.Right, false);
        Key(0x12, false);
    }, safe: true);

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void MaximizedWindowIsRestoredAndFollowsTheCursor() => WithWindow((window, engine) =>
    {
        window.Maximize();
        var max = window.Rect;
        window.PlaceCursor((max.Left + max.Right) / 2, max.Top + 20);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        MoveCursor((max.Left + max.Right) / 2 + 150, max.Top + 140);
        var target = new PointI((max.Left + max.Right) / 2 + 150, max.Top + 140);
        window.WaitFor(() => !IsZoomed(window.Handle) && window.Rect.Width < max.Width && window.Rect.Contains(target));
        Button(MouseButtonKind.Right, false);
        Key(0x12, false);
        var restored = window.Rect;
        Assert.True(restored.Left < (max.Left + max.Right) / 2 + 150 && restored.Right > (max.Left + max.Right) / 2 + 150,
            $"Window {restored} should stay under the cursor.");
    }, safe: true, maximized: MaximizedBehavior.RestoreAndContinue);

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void EscapeOnMaximizedWindowMaximizesAgain() => WithWindow((window, engine) =>
    {
        window.Maximize();
        var max = window.Rect;
        window.PlaceCursor((max.Left + max.Right) / 2, max.Top + 20);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(true);
        MoveCursor((max.Left + max.Right) / 2 + 150, max.Top + 140);
        window.WaitFor(() => !IsZoomed(window.Handle));
        Key(0x1B, true);
        window.WaitFor(() => IsZoomed(window.Handle));
        Key(0x1B, false);
        Button(MouseButtonKind.Right, false);
        Key(0x12, false);
    }, safe: true, maximized: MaximizedBehavior.RestoreAndContinue);

    [DesktopFact]
    [Trait("Category", "Desktop")]
    public void MaximizedWindowIsLeftAloneWhenIgnored() => WithWindow((window, engine) =>
    {
        window.Maximize();
        var max = window.Rect;
        window.PlaceCursor((max.Left + max.Right) / 2, max.Top + 20);
        Key(0x12, true);
        Button(MouseButtonKind.Right, true);
        window.WaitForDecision(false);
        Button(MouseButtonKind.Right, false);
        Thread.Sleep(100);
        Key(0x12, false);
        Key(0x1B, true);
        Key(0x1B, false);
        Assert.True(IsZoomed(window.Handle));
    }, safe: true, maximized: MaximizedBehavior.Ignore);

    private static void WithWindow(Action<TestWindow, IWindowFlexEngine> test, bool safe = false, bool disabled = false,
        MaximizedBehavior maximized = MaximizedBehavior.Ignore)
    {
        InputNative.GetCursorPos(out var cursor);
        try
        {
            using var window = new TestWindow();
            s_current = window;
            var settings = new AppSettings { Profiles = [new() { ProcessName = "powershell.exe", Mode = disabled ? DetectionMode.Disabled : safe ? DetectionMode.SafeZones : DetectionMode.Anywhere }] };
            settings.Motion.BringToFront = false;
            settings.Motion.Maximized = maximized;
            using var engine = EngineFactory.Create(new TestLog(), settings);
            engine.DecisionMade += decision => { window.Accepted = decision.Accepted; window.Reason = decision.ProcessName + ": " + decision.Reason; window.Decision.Set(); };
            using var running = new ManualResetEventSlim();
            engine.StateChanged += state => { if (state == EngineState.Running) running.Set(); };
            engine.Start();
            Assert.True(running.Wait(TimeSpan.FromSeconds(5)), "Hook did not start.");
            // Released while the test window is still under the cursor, so a stray up cannot reach another application.
            try { test(window, engine); }
            finally { ReleaseAll(); Thread.Sleep(100); }
        }
        finally { InputNative.SetCursorPos(cursor.X, cursor.Y); }
    }

    private static readonly HashSet<MouseButtonKind> Pressed = new();
    private static readonly HashSet<ushort> PressedKeys = new();
    private static TestWindow? s_current;
    private static string s_keysAtPress = "";

    /// <summary>Releases only what this test pressed, so nothing stray reaches the user's applications.</summary>
    private static unsafe void ReleaseAll()
    {
        foreach (var button in Pressed)
        {
            uint flag = button == MouseButtonKind.Left ? 4u : button == MouseButtonKind.Right ? 16u : 64u;
            InputNative.Input input = new() { Value = new() { Mouse = new() { Flags = flag } } };
            InputNative.SendInput(1, &input, Marshal.SizeOf<InputNative.Input>());
        }
        foreach (ushort key in PressedKeys)
        {
            InputNative.Input input = new() { Type = 1, Value = new() { Key = new() { Key = key, Flags = 2 } } };
            InputNative.SendInput(1, &input, Marshal.SizeOf<InputNative.Input>());
        }
        Pressed.Clear();
        PressedKeys.Clear();
    }
    private static unsafe void Button(MouseButtonKind button, bool down)
    {
        uint flags = button == MouseButtonKind.Left ? 2u : button == MouseButtonKind.Right ? 8u : 32u;
        InputNative.Input input = new() { Value = new() { Mouse = new() { Flags = down ? flags : flags * 2 } } };
        Assert.Equal(1u, InputNative.SendInput(1, &input, Marshal.SizeOf<InputNative.Input>()));
    }

    private static unsafe void Key(ushort key, bool down)
    {
        InputNative.Input input = new() { Type = 1, Value = new() { Key = new() { Key = key, Flags = down ? 0u : 2u } } };
        Assert.Equal(1u, InputNative.SendInput(1, &input, Marshal.SizeOf<InputNative.Input>()));
    }

    private static unsafe void MoveCursor(int x, int y)
    {
        // Virtual-desktop absolute motion also covers monitors with negative coordinates.
        int left = GetSystemMetrics(76), top = GetSystemMetrics(77);
        int width = GetSystemMetrics(78), height = GetSystemMetrics(79);
        InputNative.Input input = new() { Value = new() { Mouse = new()
        {
            X = (int)Math.Round((x - left) * 65535.0 / (width - 1)),
            Y = (int)Math.Round((y - top) * 65535.0 / (height - 1)), Flags = 0xC001,
        } } };
        Assert.Equal(1u, InputNative.SendInput(1, &input, Marshal.SizeOf<InputNative.Input>()));
    }

    [LibraryImport("user32.dll")] private static partial int GetSystemMetrics(int index);
    [LibraryImport("user32.dll")] private static partial nint WindowFromPoint(TestPoint point);
    [LibraryImport("user32.dll")] private static partial nint GetAncestor(nint window, uint flags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsZoomed(nint window);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool ShowWindow(nint window, int command);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetWindowRect(nint window, out TestRect rect);
    [StructLayout(LayoutKind.Sequential)] private struct TestPoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct TestRect { public int Left, Top, Right, Bottom; }

    private sealed class TestWindow : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "WindowFlexDesktop-" + Guid.NewGuid().ToString("N"));
        private Process? _process;
        private nint _handle;
        private (int X, int Y)? _expected;
        public readonly ManualResetEventSlim Decision = new();
        public bool Accepted;
        public string Reason = "";
        public string ClickPath => Path.Combine(_directory, "button");
        public string BackgroundPath => Path.Combine(_directory, "background");
        public nint Handle => _handle;

        public void Maximize()
        {
            ShowWindow(_handle, 3);
            WaitFor(() => IsZoomed(_handle));
            Thread.Sleep(300);
        }

        public RectI Rect
        {
            get { Assert.True(GetWindowRect(_handle, out var r)); return new(r.Left, r.Top, r.Right, r.Bottom); }
        }

        public TestWindow()
        {
            Directory.CreateDirectory(_directory);
            try
            {
                string escaped = _directory.Replace("'", "''");
                string script = """
                    Add-Type -AssemblyName System.Windows.Forms
                    Add-Type -AssemblyName System.Drawing
                    [System.Windows.Forms.Application]::EnableVisualStyles()
                    $form = New-Object System.Windows.Forms.Form
                    $form.Text = 'WindowFlex desktop test'
                    $form.StartPosition = 'Manual'
                    $form.TopMost = $true
                    $area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
                    $form.SetBounds($area.X + 100, $area.Y + 100, 480, 360)
                    $form.BackColor = [System.Drawing.Color]::White
                    $button = New-Object System.Windows.Forms.Button
                    $button.SetBounds(20, 30, 130, 50)
                    $button.Text = 'Test button'
                    $button.Add_Click({ [System.IO.File]::WriteAllText('DIRECTORY/button', 'clicked') })
                    $form.Controls.Add($button)
                    $form.Add_MouseDown({ [System.IO.File]::WriteAllText('DIRECTORY/background', 'down') })
                    $form.Add_Shown({ [System.IO.File]::WriteAllText('DIRECTORY/handle', $form.Handle.ToInt64().ToString()); $form.Activate() })
                    [System.Windows.Forms.Application]::Run($form)
                    """;
                script = script.Replace("DIRECTORY", escaped);
                var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
                foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-Sta", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) }) start.ArgumentList.Add(argument);
                _process = Process.Start(start)!;
                string handlePath = Path.Combine(_directory, "handle");
                WaitFor(() => File.Exists(handlePath) && new FileInfo(handlePath).Length > 0);
                _handle = (nint)long.Parse(File.ReadAllText(handlePath));
                Thread.Sleep(400); // Let the shell finish presenting the new window.
            }
            catch { Dispose(); throw; }
        }

        /// <summary>Never press anything unless the cursor is verifiably on this window.</summary>
        public void PlaceCursor(int x, int y)
        {
            _expected = (x, y);
            var deadline = Stopwatch.StartNew();
            while (deadline.Elapsed < TimeSpan.FromSeconds(3))
            {
                InputNative.SetCursorPos(x, y);
                Thread.Sleep(30);
                if (CursorOverWindow()) return;
            }
            AssertCursorOverWindow();
        }

        public void ClearExpected() => _expected = null;

        public void AssertCursorOverWindow() =>
            Assert.True(CursorOverWindow(), "Cursor is not on the test window; no input was sent. Was the mouse in use?");

        private bool CursorOverWindow()
        {
            InputNative.GetCursorPos(out var p);
            if (_expected is { } e && (p.X != e.X || p.Y != e.Y)) return false;
            return GetAncestor(WindowFromPoint(new TestPoint { X = p.X, Y = p.Y }), 2) == _handle;
        }

        public void WaitForDecision(bool accepted)
        {
            Assert.True(Decision.Wait(TimeSpan.FromSeconds(5)), "No gesture decision arrived.");
            Assert.True(accepted == Accepted, $"Expected accepted={accepted}, got \"{Reason}\"");
        }
        public void WaitFor(Func<bool> predicate)
        {
            var deadline = Stopwatch.StartNew();
            while (deadline.Elapsed < TimeSpan.FromSeconds(10))
            {
                if (predicate()) return;
                if (_process?.HasExited == true) throw new InvalidOperationException("Test window process exited.");
                Thread.Sleep(20);
            }
            Assert.Fail("Timed out waiting for desktop test window.");
        }
        public void Dispose()
        {
            try
            {
                if (_process is { HasExited: false }) { _process.Kill(entireProcessTree: true); _process.WaitForExit(5000); }
            }
            finally
            {
                _process?.Dispose();
                Decision.Dispose();
                if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
            }
        }
    }
    private sealed class TestLog : IAppLog
    {
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message, Exception? ex = null) { }
    }
}

