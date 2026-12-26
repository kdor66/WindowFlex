using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using WindowFlex.Core;
using WindowFlex.InputManager;
using WindowFlex.WindowEngine;
using Xunit;

namespace WindowFlex.Tests;

public sealed class CompatFactAttribute : FactAttribute
{
    public CompatFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WINDOWFLEX_COMPAT_REPORT")))
            Skip = "Set WINDOWFLEX_COMPAT_REPORT=<file> to drive real applications with real input.";
        else if (Process.GetProcessesByName("WindowFlex").Length > 0)
            Skip = "Another WindowFlex is running. Its hook would take the test input first, so results would not be valid. Exit it from the tray.";
    }
}

/// <summary>
/// Drives real applications, only in windows this test opened itself. Nothing is pressed unless the cursor is
/// verifiably on that window. Results are recorded for TEST_REPORT.md, not asserted per application.
/// </summary>
[Collection("Desktop")]
public sealed partial class CompatTests
{
    private sealed record App(string Name, string Class, string? Exe, string Arguments, string ProcessName);

    [CompatFact]
    [Trait("Category", "Compat")]
    public void RealApplications()
    {
        string scratch = Path.Combine(Path.GetTempPath(), "WindowFlexCompat-" + Guid.NewGuid().ToString("N"));
        string folder = Path.Combine(scratch, "folder");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "sample.txt"), "sample");
        File.WriteAllText(Path.Combine(folder, "sheet.csv"), "a,b,c\n1,2,3\n");
        var report = new StringBuilder("| Application | Point | Gesture | Decision | Reason | Decision ms | Window changed |\n|---|---|---|---|---|---|---|\n");
        GetCursorPos(out var cursor);
        App[] apps =
        [
            new("File Explorer", "CabinetWClass", "explorer.exe", $"\"{folder}\"", "explorer"),
            new("Notepad", "Notepad", "notepad.exe", "", "notepad"),
            new("Microsoft Edge", "Chrome_WidgetWin_1", Find(@"Microsoft\Edge\Application\msedge.exe"), $"--user-data-dir=\"{Path.Combine(scratch, "edge")}\" --no-first-run --new-window about:blank", "msedge"),
            new("Brave", "Chrome_WidgetWin_1", Find(@"BraveSoftware\Brave-Browser\Application\brave.exe"), $"--user-data-dir=\"{Path.Combine(scratch, "brave")}\" --no-first-run --new-window about:blank", "brave"),
            new("Google Chrome", "Chrome_WidgetWin_1", Find(@"Google\Chrome\Application\chrome.exe"), $"--user-data-dir=\"{Path.Combine(scratch, "chrome")}\" --no-first-run --new-window about:blank", "chrome"),
            new("Visual Studio Code", "Chrome_WidgetWin_1", FindCode(), $"--user-data-dir \"{Path.Combine(scratch, "code")}\" --extensions-dir \"{Path.Combine(scratch, "ext")}\" --new-window --disable-workspace-trust", "code"),
            new("Microsoft Word", "OpusApp", Find(@"Microsoft Office\root\Office16\WINWORD.EXE"), "/q /w", "winword"),
            new("Microsoft Excel", "XLMAIN", Find(@"Microsoft Office\root\Office16\EXCEL.EXE"), $"/x \"{Path.Combine(folder, "sheet.csv")}\"", "excel"),
        ];
        try
        {
            string? only = Environment.GetEnvironmentVariable("WINDOWFLEX_COMPAT_ONLY");
            foreach (var app in apps.Where(a => only is null || a.Name == only))
                RunApp(app, report);
        }
        finally
        {
            SetCursorPos(cursor.X, cursor.Y);
            File.WriteAllText(Environment.GetEnvironmentVariable("WINDOWFLEX_COMPAT_REPORT")!, report.ToString());
            try { Directory.Delete(scratch, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void RunApp(App app, StringBuilder report)
    {
        if (app.Exe is null) { report.Append($"| {app.Name} | - | - | not installed | - | - | - |\n"); return; }
        var before = Windows(app).ToHashSet();
        var existingPids = Process.GetProcessesByName(app.ProcessName).Select(p => p.Id).ToHashSet();
        Process? launcher = null;
        nint window = 0;
        try
        {
            launcher = Process.Start(new ProcessStartInfo(app.Exe, app.Arguments) { UseShellExecute = true });
            var deadline = Stopwatch.StartNew();
            while (window == 0 && deadline.Elapsed < TimeSpan.FromSeconds(30))
            {
                Thread.Sleep(200);
                // Never a window of a process that was already running: it may belong to the user.
                window = Windows(app).FirstOrDefault(w => !before.Contains(w) && !existingPids.Contains(ProcessOf(w)));
            }
            if (window == 0) { report.Append($"| {app.Name} | - | - | no new window appeared; not tested | - | - | - |\n"); return; }
            Thread.Sleep(2500);
            ShowWindow(window, s_maximized ? 3 : 9);
            Thread.Sleep(500);
            if (!s_maximized) SetWindowPos(window, -1, 120, 80, 1100, 760, 0x0040);
            else SetWindowPos(window, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
            Thread.Sleep(500);

            var settings = new AppSettings();
            settings.Motion.BringToFront = false;
            settings.Detection.AnywhereInAllApps = Environment.GetEnvironmentVariable("WINDOWFLEX_COMPAT_ANYWHERE") == "1";
            using var engine = EngineFactory.Create(new NullLog(), settings);
            GestureDecision? decision = null;
            using var decided = new ManualResetEventSlim();
            engine.DecisionMade += d => { decision = d; decided.Set(); };
            using var running = new ManualResetEventSlim();
            engine.StateChanged += s => { if (s == EngineState.Running) running.Set(); };
            engine.Start();
            Assert.True(running.Wait(TimeSpan.FromSeconds(5)));
            Thread.Sleep(600); // UIA warm-up

            GetWindowRect(window, out var r);
            int titleX = ScanTitle(app, window, r, report);
            Gesture(app, window, "Title bar blank", titleX, r.Top + 16, MouseButtonKind.Right, decided, () => decision, report);
            GetWindowRect(window, out r);
            Gesture(app, window, "Title bar blank", titleX, r.Top + 16, MouseButtonKind.Left, decided, () => decision, report);
            GetWindowRect(window, out r);
            Gesture(app, window, "Content centre", (r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2 + 60, MouseButtonKind.Left, decided, () => decision, report);
            if (app.Class == "CabinetWClass")
            {
                var item = FirstItem(window);
                if (item is { } p) Gesture(app, window, "File item", p.X, p.Y, MouseButtonKind.Left, decided, () => decision, report);
                else report.Append($"| {app.Name} | File item | - | item not located by UIA | - | - | - |\n");
            }
        }
        finally
        {
            ReleaseKnown();
            if (window != 0)
            {
                GetWindowThreadProcessId(window, out uint pid);
                PostMessage(window, 0x0010, 0, 0);
                Thread.Sleep(1200);
                // Only browser-style instances: they run on a throwaway profile opened by this test.
                if (app.ProcessName is "msedge" or "chrome" or "code" or "brave" && !existingPids.Contains((int)pid))
                    try { Process.GetProcessById((int)pid).Kill(entireProcessTree: true); } catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
            launcher?.Dispose();
        }
    }

    private static void Gesture(App app, nint window, string where, int x, int y, MouseButtonKind button, ManualResetEventSlim decided, Func<GestureDecision?> decision, StringBuilder report)
    {
        string kind = button == MouseButtonKind.Right ? "Move" : "Resize";
        void Row(string d, string reason, string ms, string changed) =>
            report.Append($"| {app.Name} | {where} | {kind} | {d} | {reason} | {ms} | {changed} |\n");

        decided.Reset();
        var guardClock = Stopwatch.StartNew();
        bool onWindow = false;
        while (!onWindow && guardClock.Elapsed < TimeSpan.FromSeconds(2))
        {
            SetCursorPos(x, y);
            Thread.Sleep(80);
            onWindow = CursorOn(window, x, y);
        }
        if (!onWindow)
        {
            GetCursorPos(out var at);
            var under = GetAncestor(WindowFromPoint(at), 2);
            var name = new char[256];
            int length = GetClassName(under, name, 256);
            Row("guard stopped; no input sent", $"cursor at {at.X},{at.Y} wanted {x},{y}; window under it: {new string(name, 0, length)}", "-", "-");
            return;
        }
        GetWindowRect(window, out var before);
        Key(0x12, true);
        var watch = Stopwatch.StartNew();
        s_diagBefore = Snapshot(window);
        Mouse(button, true);
        bool got = decided.Wait(2000);
        long ms = watch.ElapsedMilliseconds;
        var result = decision();
        if (!got || result is null)
        {
            Mouse(button, false);
            Key(0x12, false);
            Row("no decision", $"before press: {s_diagBefore}; send={s_lastSend}; now: {Snapshot(window)}", ms.ToString(), "-");
            return;
        }
        if (result.Accepted)
        {
            Move(x + 60, y + 40);
            Thread.Sleep(250);
        }
        Mouse(button, false);
        Thread.Sleep(60);
        Key(0x12, false);
        Thread.Sleep(150);
        GetWindowRect(window, out var after);
        bool changed = before.Left != after.Left || before.Top != after.Top || before.Right != after.Right || before.Bottom != after.Bottom;
        string state = s_maximized ? (IsZoomed(window) ? "; still maximized" : "; restored") : "";
        Row(result.Accepted ? "accepted" : "refused, click replayed", result.Reason + state, ms.ToString(), changed ? "yes" : "no");
        // A refused Alt+right click opens the window's own context menu.
        if (!result.Accepted && button == MouseButtonKind.Right) { Key(0x1B, true); Key(0x1B, false); Thread.Sleep(100); }
        // Put the window back for the next gesture.
        if (s_maximized) { ShowWindow(window, 3); SetWindowPos(window, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040); Thread.Sleep(400); }
        else SetWindowPos(window, -1, before.Left, before.Top, before.Right - before.Left, before.Bottom - before.Top, 0x0040);
        Thread.Sleep(200);
    }

    /// <summary>Runs every application maximized, as many people use browsers.</summary>
    private static readonly bool s_maximized = Environment.GetEnvironmentVariable("WINDOWFLEX_COMPAT_MAXIMIZED") == "1";

    [DllImport("user32.dll")] private static extern bool IsZoomed(nint window);

    /// <summary>Read-only: asks the window what it reports along its title row. Sends no input.</summary>
    private static int ScanTitle(App app, nint window, R r, StringBuilder report)
    {
        var hits = new StringBuilder();
        int chosen = r.Right - 320;
        bool found = false;
        for (int x = r.Right - 200; x > r.Left + 100; x -= 100)
        {
            nint l = (nint)(((r.Top + 16) & 0xFFFF) << 16 | (x & 0xFFFF));
            nint ok = SendMessageTimeout(window, 0x84, 0, l, 3, 200, out nint hit);
            hits.Append(ok == 0 ? "T " : hit + " ");
            if (!found && ok != 0 && hit == 2) { chosen = x; found = true; }
        }
        report.Append($"| {app.Name} | Title row hit-test scan, right to left | - | {hits}| 2 is HTCAPTION, 1 is HTCLIENT | - | - |\n");
        var probe = new StringBuilder();
        for (int x = r.Right - 200; x > r.Left + 100; x -= 200)
        {
            var at = new P { X = x, Y = r.Top + 16 };
            nint child = WindowFromPoint(at);
            var name = new char[256];
            string cls = new string(name, 0, GetClassName(child, name, 256));
            nint l = (nint)(((r.Top + 16) & 0xFFFF) << 16 | (x & 0xFFFF));
            SendMessageTimeout(child, 0x84, 0, l, 3, 200, out nint childHit);
            probe.Append($"x-{r.Right - x}: {cls} hit={childHit}");
            if (app.Class == "CabinetWClass")
            {
                try
                {
                    var e = AutomationElement.FromPoint(new System.Windows.Point(x, r.Top + 16)).Current;
                    probe.Append($" uia={e.ControlType.ProgrammaticName} class={e.ClassName} name={e.Name} focus={e.IsKeyboardFocusable}");
                }
                catch (Exception ex) { probe.Append(" uia error " + ex.GetType().Name); }
            }
            probe.Append("; ");
        }
        report.Append($"PROBE {app.Name}: {probe}\n");
        return chosen;
    }

    private static PointI? FirstItem(nint window)
    {
        try
        {
            var root = AutomationElement.FromHandle(window);
            var item = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem));
            if (item is null) return null;
            var b = item.Current.BoundingRectangle;
            return new((int)(b.Left + b.Width / 2), (int)(b.Top + b.Height / 2));
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or COMException) { return null; }
    }

    private static string? Find(string relative)
    {
        foreach (var root in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData })
        {
            string path = Path.Combine(Environment.GetFolderPath(root), relative);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    private static string? FindCode() => Find(@"Programs\Microsoft VS Code\Code.exe") ?? Find(@"Microsoft VS Code\Code.exe");

    private static List<nint> Windows(App app)
    {
        var found = new List<nint>();
        EnumProc callback = (w, _) =>
        {
            if (!IsWindowVisible(w)) return true;
            var name = new char[256];
            int length = GetClassName(w, name, 256);
            if (new string(name, 0, length) != app.Class) return true;
            GetWindowRect(w, out var r);
            if (r.Right - r.Left < 300 || r.Bottom - r.Top < 200) return true;
            GetWindowThreadProcessId(w, out uint pid);
            try
            {
                using var process = Process.GetProcessById((int)pid);
                if (string.Equals(process.ProcessName, app.ProcessName, StringComparison.OrdinalIgnoreCase)) found.Add(w);
            }
            catch (ArgumentException) { }
            return true;
        };
        EnumWindows(callback, 0);
        GC.KeepAlive(callback);
        return found;
    }

    private static bool CursorOn(nint window, int x, int y)
    {
        GetCursorPos(out var p);
        if (p.X != x || p.Y != y) return false;
        var under = GetAncestor(WindowFromPoint(p), 2);
        if (under == window) return true;
        // A popup of the same process, such as a first-run bubble of the throwaway browser profile, is equally ours.
        GetWindowThreadProcessId(window, out uint expected);
        GetWindowThreadProcessId(under, out uint actual);
        return expected == actual && !IsSharedShell(window);
    }

    private static uint s_lastSend;
    private static string s_diagBefore = "";

    private static string Snapshot(nint window)
    {
        var fg = GetForegroundWindow();
        var name = new char[256];
        string cls = new string(name, 0, GetClassName(fg, name, 256));
        uint thread = GetWindowThreadProcessId(window, out _);
        var info = new GuiInfo { Size = Marshal.SizeOf<GuiInfo>() };
        GetGUIThreadInfo(thread, ref info);
        return $"fg={cls} fgIsTarget={fg == window} flags=0x{info.Flags:X} capture={info.Capture} zoomed={IsZoomed(window)}";
    }

    [StructLayout(LayoutKind.Sequential)] private struct GuiInfo { public int Size; public uint Flags; public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret; public R CaretRect; }
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);

    private static int ProcessOf(nint window) { GetWindowThreadProcessId(window, out uint pid); return (int)pid; }

    private static bool IsSharedShell(nint window)
    {
        var name = new char[256];
        return new string(name, 0, GetClassName(window, name, 256)) == "CabinetWClass";
    }

    private static readonly HashSet<MouseButtonKind> HeldButtons = new();
    private static readonly HashSet<ushort> HeldKeys = new();

    private static unsafe void ReleaseKnown()
    {
        foreach (var b in HeldButtons.ToArray()) Mouse(b, false);
        foreach (var k in HeldKeys.ToArray()) Key(k, false);
    }

    private static unsafe void Mouse(MouseButtonKind button, bool down)
    {
        if (down) HeldButtons.Add(button); else HeldButtons.Remove(button);
        uint flags = button == MouseButtonKind.Left ? 2u : 8u;
        InputNative.Input input = new() { Value = new() { Mouse = new() { Flags = down ? flags : flags * 2 } } };
        s_lastSend = InputNative.SendInput(1, &input, Marshal.SizeOf<InputNative.Input>());
    }

    private static unsafe void Key(ushort key, bool down)
    {
        if (down) HeldKeys.Add(key); else HeldKeys.Remove(key);
        InputNative.Input input = new() { Type = 1, Value = new() { Key = new() { Key = key, Flags = down ? 0u : 2u } } };
        InputNative.SendInput(1, &input, Marshal.SizeOf<InputNative.Input>());
    }

    /// <summary>Through SendInput like a real mouse: SetCursorPos produces no hook event, so the engine would never see the drag.</summary>
    private static unsafe void Move(int x, int y)
    {
        int left = GetSystemMetrics(76), top = GetSystemMetrics(77), width = GetSystemMetrics(78), height = GetSystemMetrics(79);
        InputNative.Input input = new() { Value = new() { Mouse = new()
        {
            X = (int)Math.Round((x - left) * 65535.0 / (width - 1)),
            Y = (int)Math.Round((y - top) * 65535.0 / (height - 1)), Flags = 0xC001,
        } } };
        InputNative.SendInput(1, &input, Marshal.SizeOf<InputNative.Input>());
    }

    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

    private delegate bool EnumProc(nint window, nint data);
    [StructLayout(LayoutKind.Sequential)] private struct P { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct R { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern nint SendMessageTimeout(nint window, uint message, nint w, nint l, uint flags, uint timeout, out nint result);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, nint data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, [Out] char[] name, int count);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out R rect);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint window, uint message, nint w, nint l);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out P point);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(P point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);

    private sealed class NullLog : IAppLog
    {
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message, Exception? ex = null) { }
    }
}
