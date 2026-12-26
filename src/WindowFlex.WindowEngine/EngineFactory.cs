using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Win32;
using WindowFlex.Core;
using WindowFlex.InputManager;

namespace WindowFlex.WindowEngine;

public static class EngineFactory
{
    public static IWindowFlexEngine Create(IAppLog log, AppSettings settings) => new WindowEngine(log, settings);
}

internal sealed record Target(nint Window, RectI Rect, PointI Point, GestureKind Kind, bool Maximized, AppSettings Settings);
internal readonly record struct MotionCommand(Target? Target, bool End, bool Cancel, PointI Point, bool Undo = false);

internal sealed class WindowEngine : IWindowFlexEngine
{
    private static readonly HashSet<string> ExcludedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow",
        "MultitaskingViewFrame", "TaskSwitcherWnd", "#32768", "tooltips_class32", "ForegroundStaging",
    };
    private readonly IAppLog _log;
    private readonly HookService _hook;
    private readonly ConcurrentQueue<DecisionRequest> _requests = new();
    private readonly ConcurrentQueue<MotionCommand> _commands = new();
    private readonly AutoResetEvent _decisionWake = new(false), _motionWake = new(false);
    private readonly Thread _decisionThread, _motionThread;
    private AppSettings _settings;
    private Target? _candidate;
    private GestureOverlay? _overlay;
    private volatile bool _stop;
    private int _started, _disposed, _state;
    public EngineState State => (EngineState)Volatile.Read(ref _state);
    public event Action<EngineState>? StateChanged;
    public event Action<GestureDecision>? DecisionMade;
    public bool IsEnabled
    {
        get => _hook.Enabled;
        set { _hook.Enabled = value; if (_started != 0 && State != EngineState.Faulted) SetState(value ? EngineState.Running : EngineState.Paused); }
    }

    public WindowEngine(IAppLog log, AppSettings settings)
    {
        _log = log;
        _settings = settings.Clone();
        _hook = new(log, _settings);
        _hook.DecisionRequested += request => { _requests.Enqueue(request); _decisionWake.Set(); };
        _hook.GestureStarted += () =>
        {
            _commands.Enqueue(new(Volatile.Read(ref _candidate), false, false, _hook.LatestPoint));
            _motionWake.Set();
        };
        _hook.GestureEnded += cancel => { _commands.Enqueue(new(null, true, cancel, _hook.LatestPoint)); _motionWake.Set(); };
        _hook.HealthChanged += healthy => SetState(healthy ? (IsEnabled ? EngineState.Running : EngineState.Paused) : EngineState.Faulted);
        _decisionThread = new(DecideLoop) { IsBackground = true, Name = "WindowFlex decisions" };
        _motionThread = new(MotionLoop) { IsBackground = true, Name = "WindowFlex motion" };
    }

    private void SetState(EngineState state)
    {
        if (Interlocked.Exchange(ref _state, (int)state) != (int)state)
            try { StateChanged?.Invoke(state); } catch (Exception ex) { _log.Error("State observer failed.", ex); }
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (Interlocked.Exchange(ref _started, 1) != 0) return;
        SystemEvents.SessionSwitch += SessionSwitch;
        SystemEvents.PowerModeChanged += PowerChanged;
        _decisionThread.Start();
        _motionThread.Start();
        // Recovers the user's cursors if an earlier run ended in the middle of a gesture.
        CursorFeedback.Reload();
        _hook.Start();
    }

    private void SessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect)
            _hook.Cancel();
    }
    private void PowerChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) _hook.Reinstall();
        else if (e.Mode == PowerModes.Suspend) _hook.Cancel();
    }

    public void UndoLastGesture()
    {
        _commands.Enqueue(new(null, false, false, default, Undo: true));
        _motionWake.Set();
    }

    public void ApplySettings(AppSettings settings)
    {
        var snapshot = settings.Clone();
        Volatile.Write(ref _settings, snapshot);
        _hook.ApplySettings(snapshot);
        IsEnabled = snapshot.Enabled;
    }

    private void DecideLoop()
    {
        using var uia = new UiaProbe();
        uia.WarmUp();
        while (!_stop)
        {
            _decisionWake.WaitOne();
            while (!_stop && _requests.TryDequeue(out var request))
            {
                Target? target = null;
                string process = "", reason = "Unknown target";
                try { target = Resolve(request, uia, out process, out reason); }
                catch (Exception ex) { _log.Error("Decision failed.", ex); }
                Volatile.Write(ref _candidate, target);
                _hook.Answer(request.Generation, target is not null);
                try { DecisionMade?.Invoke(new(DateTime.UtcNow, request.Kind, process, target is not null, reason)); }
                catch (Exception ex) { _log.Error("Decision observer failed.", ex); }
            }
        }
    }

    private Target? Resolve(DecisionRequest request, UiaProbe uia, out string process, out string reason)
    {
        process = "";
        reason = "Target is unavailable or excluded";
        var settings = Volatile.Read(ref _settings);
        var watch = Stopwatch.StartNew();
        int budget = Math.Clamp(settings.Detection.NcHitTestTimeoutMs, 5, 100) + Math.Clamp(settings.Detection.UiaTimeoutMs, 10, 150);
        int Remaining() => Math.Max(0, budget - (int)watch.ElapsedMilliseconds);
        var point = new Native.Point { X = request.Point.X, Y = request.Point.Y };
        nint window = Native.GetAncestor(Native.WindowFromPoint(point), 2);
        if (window == 0 || !Native.IsWindowVisible(window) || Native.IsIconic(window)
            || Native.DwmGetWindowAttribute(window, 14, out uint cloaked, 4) != 0 || cloaked != 0
            || ExcludedClasses.Contains(Native.ClassName(window))) return null;
        long style = Native.GetWindowLongPtr(window, -16).ToInt64();
        if ((style & 0x40000000) != 0) return null;
        string? name = Native.ProcessName(window);
        if (name is null) return null;
        process = name;
        var profile = ProfileResolver.Resolve(settings, process);
        reason = "Application disabled";
        if (profile.Mode == DetectionMode.Disabled || !Native.GetWindowRect(window, out var rect)) return null;
        bool caption = (style & 0x00C00000) == 0x00C00000;
        var monitor = Native.Monitor(request.Point).Monitor.Value;
                reason = "Fullscreen window";
        if (!caption && rect.Left <= monitor.Left && rect.Top <= monitor.Top && rect.Right >= monitor.Right && rect.Bottom >= monitor.Bottom) return null;
        bool maximized = Native.IsZoomed(window);
        reason = "Maximized window";
        if (maximized && settings.Motion.Maximized == MaximizedBehavior.Ignore) return null;
        reason = "Window is not resizable";
        if (request.Kind == GestureKind.Resize && (style & 0x40000) == 0) return null;
        reason = "Borderless popup window";
        if (request.Kind == GestureKind.Move && (style & 0x80000000L) != 0 && !caption && profile.Mode != DetectionMode.Anywhere) return null;
        Target Accept(string why)
        {
            return new(window, rect.Value, request.Point, request.Kind, maximized, settings);
        }
        if (Remaining() == 0) { reason = "Decision budget exceeded"; return null; }
        if (profile.Mode == DetectionMode.Anywhere) { reason = "Anywhere profile"; return Accept(reason); }
        uint dpi = Native.GetDpiForWindow(window);
        if (dpi == 0) return null;
        if (SafeZoneEvaluator.Contains(rect.Value, request.Point, profile.SafeZones, dpi / 96.0)) { reason = "User safe zone"; return Accept(reason); }
        int timeout = Math.Min(Remaining(), Math.Clamp(settings.Detection.NcHitTestTimeoutMs, 5, 100));
        reason = "Hit test timed out";
        if (timeout <= 0 || Native.SendMessageTimeout(window, 0x84, 0, (nint)((point.Y & 0xFFFF) << 16 | (point.X & 0xFFFF)), 3, (uint)timeout, out nuint hit) == 0) return null;
        int result = unchecked((int)hit);
        if (Remaining() == 0) return null;
        if (result == 2 || result is >= 10 and <= 17) { reason = "Non-client drag region"; return Accept(reason); }
        reason = "Hit test: not a drag region (" + result + ")";
        if (result != 1) return null;
        // Explorer's title bar is a child window: the root answers HTCLIENT there, and only the child reports the caption.
        nint under = Native.WindowFromPoint(point);
        if (under != window && under != 0 && Remaining() > 0
            && Native.SendMessageTimeout(under, 0x84, 0, (nint)((point.Y & 0xFFFF) << 16 | (point.X & 0xFFFF)), 3, (uint)Math.Min(Remaining(), timeout), out nuint childHit) != 0
            && unchecked((int)childHit) == 2)
        { reason = "Non-client drag region (child window)"; return Accept(reason); }
        reason = "Web content";
        // Chromium hosts answer HTCAPTION on real drag regions. UIA here would also switch the browser's accessibility mode on.
        if (Native.ClassName(window).StartsWith("Chrome_WidgetWin", StringComparison.Ordinal)) return null;
        if (!Native.ScreenToClient(window, ref point)) return null;
        nint child = Native.RealChildWindowFromPoint(window, point);
        if (child == 0 || Native.ClassName(child) == "Chrome_RenderWidgetHostHWND") return null;
        reason = "UI Automation refused or timed out";
        timeout = Math.Min(Remaining(), Math.Clamp(settings.Detection.UiaTimeoutMs, 10, 150));
        if (!uia.Check(request.Point, profile, timeout) || Remaining() == 0) return null;
        reason = "UI Automation safe region";
        return Accept(reason);
    }

    private void MotionLoop()
    {
        Target? active = null;
        RectI start = default, original = default;
        ResizeHandle handle = ResizeHandle.None;
        bool symmetric = false;
        RectI[] areas = [];
        int minW = 0, minH = 0;
        double dpi = 1;
        RectI? lastRequested = null, lastActual = null;
        int stableReads = 0;
        bool restoring = false;
        // A release during the restore still has to land the window under the cursor.
        bool endAfterRestore = false;
        PointI endPoint = default;
        long restoreUntil = 0;
        // Snapping works on visible frames; insets convert between them and GetWindowRect.
        RectI insets = default, zoneWork = default;
        RectI[] monitors = [], snapWindows = [];
        SnapZone zone = SnapZone.None;
        bool feedbackOn = false;
        // A maximized window is restored only once the press turns into a drag, so a plain click leaves it alone.
        bool pendingRestore = false, moved = false, consumed = false;
        var clicks = new DoubleClickTracker();
        var history = new UndoHistory<WindowUndo>(20);
        WindowUndo? before = null;
        try
        {
            while (!_stop)
            {
                if (active is null) EndFeedback();
                _motionWake.WaitOne(active is null ? Timeout.Infinite : Math.Max(1, 1000 / Math.Clamp(active.Settings.Motion.UpdateRateHz, 30, 240)));
                while (_commands.TryDequeue(out var command))
                {
                    if (command.Undo)
                    {
                        if (active is null && history.TryPop(entry => entry.IsUsable(), out var last)) last.Apply();
                        continue;
                    }
                    if (command.Target is { } target)
                    {
                        active = target;
                        before = WindowUndo.Capture(target.Window, target.Rect);
                        original = start = target.Rect;
                        dpi = Math.Max(96, Native.GetDpiForWindow(target.Window)) / 96.0;
                        areas = Native.WorkAreas();
                        minW = Math.Max((int)Math.Ceiling(target.Settings.Motion.MinWidthDip * dpi), Native.GetSystemMetrics(34));
                        minH = Math.Max((int)Math.Ceiling(target.Settings.Motion.MinHeightDip * dpi), Native.GetSystemMetrics(35));
                        handle = GestureMath.HandleFromPoint(start, target.Point, target.Settings.Motion.CenterCellResizesSymmetrically, out symmetric);
                        lastRequested = lastActual = null;
                        stableReads = 0;
                        restoring = false;
                        pendingRestore = target.Maximized;
                        moved = false;
                        consumed = target.Kind == GestureKind.Move && target.Settings.Hotkeys.DoubleClickMaximize
                            && clicks.Press(target.Window, target.Point, Environment.TickCount64, (int)Native.GetDoubleClickTime(),
                                Native.GetSystemMetrics(36), Native.GetSystemMetrics(37));
                        if (consumed && ToggleMaximize(target.Window)) history.Push(before);
                        restoreUntil = Environment.TickCount64 + 250;
                        endAfterRestore = false;
                        insets = Native.FrameInsets(target.Window, target.Rect);
                        monitors = Native.MonitorBounds();
                        var snap = target.Settings.Snap;
                        snapWindows = snap.EdgeSnapping && snap.SnapToWindows ? Native.SnapTargets(target.Window, ExcludedClasses) : [];
                        zone = SnapZone.None;
                        if (target.Settings.Feedback.ChangeCursor && !consumed) CursorFeedback.Apply(target.Kind, handle);
                        feedbackOn = true;
                        if (target.Settings.Motion.BringToFront) Native.SetForegroundWindow(target.Window);
                    }
                    if (command.End && active is not null)
                    {
                        if (!command.Cancel && restoring) { endAfterRestore = true; endPoint = command.Point; }
                        else
                        {
                            bool untouched = pendingRestore || consumed;
                            if (command.Cancel) { if (!untouched) Restore(active, original); }
                            else if (!untouched) Finish(command.Point);
                            active = null;
                            endAfterRestore = false;
                        }
                    }
                }
                if (active is null) continue;
                nint desktop = Native.OpenInputDesktop(0, false, 1);
                bool unsafeDesktop = desktop == 0;
                if (desktop != 0) Native.CloseDesktop(desktop);
                if (!Native.IsWindow(active.Window) || unsafeDesktop || InputNative.GetAsyncKeyState(0x1B) < 0)
                {
                    if (!pendingRestore && !consumed) Restore(active, original);
                    active = null;
                    _hook.Cancel();
                    continue;
                }
                var cursor = _hook.LatestPoint;
                if (!moved && (Math.Abs(cursor.X - active.Point.X) > Native.GetSystemMetrics(68) || Math.Abs(cursor.Y - active.Point.Y) > Native.GetSystemMetrics(69)))
                {
                    moved = true;
                    clicks.Dragged();
                }
                if (consumed) continue;
                if (pendingRestore)
                {
                    if (!moved) continue;
                    pendingRestore = false;
                    restoring = true;
                    restoreUntil = Environment.TickCount64 + 250;
                    Native.ShowWindowAsync(active.Window, 9);
                    continue;
                }
                if (restoring)
                {
                    // SW_RESTORE is asynchronous: IsZoomed turns false before the rect shrinks, so wait for the new size.
                    bool timedOut = Environment.TickCount64 >= restoreUntil;
                    if (!Native.IsZoomed(active.Window) && Native.GetWindowRect(active.Window, out var restored)
                        && (restored.Value != original || timedOut))
                    {
                        double fx = (active.Point.X - original.Left) / (double)Math.Max(1, original.Width);
                        double fy = (active.Point.Y - original.Top) / (double)Math.Max(1, original.Height);
                        int x = active.Point.X - (int)(restored.Value.Width * fx), y = active.Point.Y - (int)(restored.Value.Height * fy);
                        start = new(x, y, x + restored.Value.Width, y + restored.Value.Height);
                        handle = GestureMath.HandleFromPoint(start, active.Point, active.Settings.Motion.CenterCellResizesSymmetrically, out symmetric);
                        restoring = false;
                        insets = Native.FrameInsets(active.Window, restored.Value);
                        if (active.Settings.Feedback.ChangeCursor && active.Kind == GestureKind.Resize) CursorFeedback.Apply(active.Kind, handle);
                        // Bring the restored window under the cursor now, not on the next mouse move.
                        Native.SetWindowPos(active.Window, 0, start.Left, start.Top, 0, 0, 0x0004 | 0x0010 | 0x0200 | 0x4000 | 0x0001);
                        if (endAfterRestore) { Finish(endPoint); active = null; endAfterRestore = false; }
                    }
                    else if (timedOut) { Restore(active, original); active = null; endAfterRestore = false; _hook.Cancel(); }
                    continue;
                }
                Move(_hook.LatestPoint);
            }
        }
        catch (Exception ex) { _log.Error("Motion worker failed.", ex); _hook.Cancel(); SetState(EngineState.Faulted); }
        finally { if (active is not null) Restore(active, original); EndFeedback(); }

        RectI ToVisible(RectI r) => new(r.Left + insets.Left, r.Top + insets.Top, r.Right - insets.Right, r.Bottom - insets.Bottom);
        RectI FromVisible(RectI r) => new(r.Left - insets.Left, r.Top - insets.Top, r.Right + insets.Right, r.Bottom + insets.Bottom);

        void EndFeedback()
        {
            if (!feedbackOn) return;
            feedbackOn = false;
            zone = SnapZone.None;
            CursorFeedback.Restore();
            _overlay?.Hide();
        }

        void Finish(PointI point)
        {
            Move(point);
            // A click that changed nothing must not use up an undo step.
            bool changed = ApplyZone() || active!.Maximized || (lastRequested is { } last && last != original);
            if (changed && before is not null) history.Push(before);
        }

        bool ApplyZone()
        {
            if (active is not { Kind: GestureKind.Move } || zone == SnapZone.None || !moved) return false;
            if (zone == SnapZone.Maximize) return Native.ShowWindowAsync(active.Window, 3);
            var r = FromVisible(SnapMath.ZoneRect(zone, zoneWork));
            return Native.SetWindowPos(active.Window, 0, r.Left, r.Top, r.Width, r.Height, 0x0004 | 0x0010 | 0x0200 | 0x4000);
        }

        void Move(PointI point)
        {
            if (active is null) return;
            var motion = active.Settings.Motion;
            int dx = (int)Math.Round((point.X - active.Point.X) * motion.Sensitivity);
            int dy = (int)Math.Round((point.Y - active.Point.Y) * motion.Sensitivity);
            if (active.Kind == GestureKind.Resize && lastRequested is { } previous && Native.GetWindowRect(active.Window, out var actual))
            {
                // ASYNCWINDOWPOS may still be queued; wait for a stable observation before learning.
                stableReads = lastActual == actual.Value ? stableReads + 1 : 0;
                lastActual = actual.Value;
                if (stableReads >= 2)
                {
                    if (actual.Value.Width > previous.Width) minW = Math.Max(minW, actual.Value.Width);
                    if (actual.Value.Height > previous.Height) minH = Math.Max(minH, actual.Value.Height);
                }
            }
            var next = active.Kind == GestureKind.Move
                ? GestureMath.ApplyMove(start, dx, dy, areas, (int)Math.Ceiling(motion.MinVisibleDip * dpi))
                : GestureMath.ApplyResize(start, handle, symmetric, dx, dy, minW, minH, motion.ClampResizeToWorkArea ? Native.Monitor(point).Work.Value : null);

            var snap = active.Settings.Snap;
            bool bypass = InputNative.GetAsyncKeyState(0x10) < 0; // Shift held: no snapping, no zones
            var visible = ToVisible(next);
            // A click without movement must never make the window jump to a nearby edge.
            if (snap.EdgeSnapping && !bypass && (dx != 0 || dy != 0))
            {
                int distance = (int)Math.Round(snap.SnapDistanceDip * dpi);
                visible = active.Kind == GestureKind.Move
                    ? SnapMath.SnapMove(visible, distance, areas, snapWindows)
                    : SnapMath.SnapResize(visible, handle, symmetric, distance, areas, snapWindows,
                        minW - insets.Left - insets.Right, minH - insets.Top - insets.Bottom);
                next = FromVisible(visible);
            }
            zone = SnapZone.None;
            if (active.Kind == GestureKind.Move && snap.EdgeZones && !bypass)
            {
                var monitor = Native.Monitor(point);
                zoneWork = monitor.Work.Value;
                zone = SnapMath.ZoneAt(point, monitor.Monitor.Value, monitors, Math.Max(2, (int)Math.Round(3 * dpi)));
            }
            RectI? preview = zone == SnapZone.None ? null : SnapMath.ZoneRect(zone, zoneWork);
            string? label = active.Kind == GestureKind.Resize && active.Settings.Feedback.ShowSizeLabel ? $"{visible.Width} × {visible.Height}" : null;
            if (preview is not null || label is not null) (_overlay ??= new GestureOverlay()).Show(preview, label, point);
            else _overlay?.Hide();

            if (lastRequested == next || (lastRequested is null && next == start)) return;
            uint flags = 0x0004 | 0x0010 | 0x0200 | 0x4000;
            if (active.Kind == GestureKind.Move) flags |= 1;
            if (!Native.SetWindowPos(active.Window, 0, next.Left, next.Top, next.Width, next.Height, flags))
            { _hook.Cancel(); return; }
            lastRequested = next;
        }
    }

    /// <summary>Maximizes, or restores a maximized window, like a double click on its title bar. False when the window cannot.</summary>
    private static bool ToggleMaximize(nint window)
    {
        if (Native.IsZoomed(window)) return Native.ShowWindowAsync(window, 9);
        return (Native.GetWindowLongPtr(window, -16).ToInt64() & 0x10000) != 0 && Native.ShowWindowAsync(window, 3); // WS_MAXIMIZEBOX
    }

    private static void Restore(Target target, RectI original)
    {
        Native.SetWindowPos(target.Window, 0, original.Left, original.Top, original.Width, original.Height, 0x4214);
        if (target.Maximized) Native.ShowWindowAsync(target.Window, 3);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        SystemEvents.SessionSwitch -= SessionSwitch;
        SystemEvents.PowerModeChanged -= PowerChanged;
        _hook.Dispose();
        _stop = true;
        _decisionWake.Set();
        _motionWake.Set();
        if (_started != 0)
        {
            if (Thread.CurrentThread != _decisionThread) _decisionThread.Join();
            if (Thread.CurrentThread != _motionThread) _motionThread.Join();
        }
        CursorFeedback.Restore();
        _overlay?.Dispose();
        SetState(EngineState.Stopped);
    }
}


