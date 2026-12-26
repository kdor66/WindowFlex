using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using WindowFlex.Core;

namespace WindowFlex.InputManager;

public readonly record struct DecisionRequest(int Generation, PointI Point, GestureKind Kind);

public sealed class HookService : IDisposable
{
    private readonly IAppLog _log;
    private readonly HookStateMachine _machine = new();
    private readonly InputNative.HookProc _callback;
    private readonly Thread _thread;
    private readonly AutoResetEvent _wake = new(false);
    private AppSettings _settings;
    private nint _hook;
    private volatile bool _stop, _enabled, _reinstall;
    private int _cancel;
    private long _answer, _point;
    private HookEffect _effects;
    private int _started;
    private int _heldButtons;
    // Injection never runs on the hook thread: an injected event comes back to this same hook, and a hook
    // that cannot answer in time is removed by Windows without notice.
    private readonly BlockingCollection<ButtonEvent[]> _injections = new();
    private readonly Thread _injector;
    private readonly ButtonEvent[] _late = new ButtonEvent[64];
    private int _lateCount;
    private bool _replaying;
    private volatile bool _injectionDone;
    public event Action<DecisionRequest>? DecisionRequested;
    public event Action? GestureStarted;
    public event Action<bool>? GestureEnded;
    public event Action<bool>? HealthChanged;
    public PointI LatestPoint { get { long p = Interlocked.Read(ref _point); return new((int)(p >> 32), (int)p); } }
    public bool Enabled { get => _enabled; set { _enabled = value; if (!value) Interlocked.Exchange(ref _cancel, 1); _wake.Set(); } }

    public HookService(IAppLog log, AppSettings settings)
    {
        _log = log;
        _settings = settings;
        _enabled = settings.Enabled;
        _callback = Callback;
        _thread = new Thread(Run) { IsBackground = true, Name = "WindowFlex hook", Priority = ThreadPriority.AboveNormal };
        _injector = new Thread(InjectLoop) { IsBackground = true, Name = "WindowFlex input injector", Priority = ThreadPriority.AboveNormal };
    }

    public void Start() { if (Interlocked.Exchange(ref _started, 1) == 0) { _injector.Start(); _thread.Start(); } }
    public void ApplySettings(AppSettings settings) { Volatile.Write(ref _settings, settings); Interlocked.Exchange(ref _cancel, 1); _wake.Set(); }
    public void Answer(int generation, bool accept) { Interlocked.Exchange(ref _answer, ((long)generation << 2) | (accept ? 3L : 2L)); _wake.Set(); }
    public void Cancel() { Interlocked.Exchange(ref _cancel, 1); _wake.Set(); }
    public void Reinstall() { _reinstall = true; _wake.Set(); }

    private unsafe nint Callback(int code, nuint message, nint data)
    {
        if (code < 0) return InputNative.CallNextHookEx(_hook, code, message, data);
        var mouse = (InputNative.MouseHook*)data;
        if (mouse->Extra == InputNative.Signature) return InputNative.CallNextHookEx(_hook, code, message, data);
        MouseButtonKind? button = message switch { 0x201 or 0x202 => MouseButtonKind.Left, 0x204 or 0x205 => MouseButtonKind.Right, 0x207 or 0x208 => MouseButtonKind.Middle, 0x20B or 0x20C => (MouseButtonKind)(2 + (mouse->Data >> 16)), _ => null };
        bool down = message is 0x201 or 0x204 or 0x207 or 0x20B;
        var p = new PointI(mouse->Point.X, mouse->Point.Y);
        Interlocked.Exchange(ref _point, ((long)p.X << 32) | (uint)p.Y);
        // Tracked from the events themselves: async key state misses swallowed buttons and lags injected ones.
        int bit = button is { } pressed ? 1 << (int)pressed : 0;
        bool other = (_heldButtons & ~bit) != 0;
        if (down) _heldButtons |= bit; else _heldButtons &= ~bit;
        if (_replaying)
        {
            // Keeps real button events behind the replay already on its way. Moves carry no order and pass.
            if (button is not { } late || _lateCount == _late.Length) return InputNative.CallNextHookEx(_hook, code, message, data);
            _late[_lateCount++] = new(late, down);
            return 1;
        }
        ModifierKeys modifiers = ModifierKeys.None;
        if (Held(0x12)) modifiers |= ModifierKeys.Alt;
        if (Held(0x11)) modifiers |= ModifierKeys.Ctrl;
        if (Held(0x10)) modifiers |= ModifierKeys.Shift;
        if (Held(0x5B) || Held(0x5C)) modifiers |= ModifierKeys.Win;
        var input = new HookEvent(p, button, down, modifiers, other, Environment.TickCount64);
        var effect = _machine.Process(input, Volatile.Read(ref _settings).Hotkeys, _enabled);
        _effects |= effect;
        return (effect & HookEffect.Swallow) != 0 ? 1 : InputNative.CallNextHookEx(_hook, code, message, data);
    }

    private static bool Held(int key) => InputNative.GetAsyncKeyState(key) < 0;

    private void InjectLoop()
    {
        try
        {
            foreach (var events in _injections.GetConsumingEnumerable())
            {
                bool ok = events.Length == 0 ? InputNative.MaskMenu() : InputNative.Replay(events);
                if (!ok) _log.Warn(events.Length == 0 ? "Menu mask injection failed." : "Input replay failed.");
                if (events.Length != 0) { _injectionDone = true; _wake.Set(); }
            }
        }
        catch (Exception ex) { _log.Error("Input injector failed.", ex); _injectionDone = true; _wake.Set(); }
    }

    private unsafe void Run()
    {
        long lastInstall = 0, lastLoop = Environment.TickCount64;
        try
        {
            while (!_stop)
            {
                long now = Environment.TickCount64;
                if (now - lastLoop > 10_000) _reinstall = true;
                lastLoop = now;
                if ((_hook == 0 && now - lastInstall >= 5000) || lastInstall == 0
                    || ((_reinstall || now - lastInstall >= 60_000) && _machine.Phase == HookPhase.Idle))
                {
                    if (_hook != 0) InputNative.UnhookWindowsHookEx(_hook);
                    _hook = InputNative.SetWindowsHookEx(14, _callback, InputNative.GetModuleHandle(null), 0);
                    lastInstall = now;
                    _reinstall = false;
                    HealthChanged?.Invoke(_hook != 0);
                    if (_hook == 0) _log.Error("Mouse hook installation failed: " + Marshal.GetLastWin32Error());
                }
                if (Interlocked.Exchange(ref _cancel, 0) != 0) _effects |= _machine.Cancel();
                long answer = Interlocked.Exchange(ref _answer, 0);
                if (answer != 0) _effects |= _machine.Decide((int)(answer >> 2), (answer & 1) != 0);
                DrainEffects();
                while (true)
                {
                    bool available = InputNative.PeekMessage(out var message, 0, 0, 0, 1);
                    // PeekMessage dispatches sent hook callbacks even when no queued message is returned.
                    DrainEffects();
                    if (!available) break;
                    InputNative.DispatchMessage(message);
                    DrainEffects();
                }
                FinishReplay();
                nint wakeHandle = _wake.SafeWaitHandle.DangerousGetHandle();
                InputNative.MsgWaitForMultipleObjectsEx(1, (nint)(&wakeHandle), 5000, 0x04FF, 4);
            }
        }
        catch (Exception ex) { _log.Error("Hook thread failed.", ex); HealthChanged?.Invoke(false); }
        finally
        {
            _effects |= _machine.Cancel();
            DrainEffects();
            if (_hook != 0) InputNative.UnhookWindowsHookEx(_hook);
            GC.KeepAlive(_callback);
        }
    }

    private void FinishReplay()
    {
        if (!_replaying || !_injectionDone) return;
        _injectionDone = false;
        if (_lateCount == 0) { _replaying = false; return; }
        _injections.Add(_late.AsSpan(0, _lateCount).ToArray());
        _lateCount = 0;
    }

    private void DrainEffects()
    {
        var effects = _effects;
        _effects = HookEffect.None;
        if ((effects & HookEffect.Replay) != 0)
        {
            _replaying = true;
            _injections.Add(_machine.Buffered.ToArray());
        }
        if ((effects & HookEffect.Request) != 0)
            DecisionRequested?.Invoke(new(_machine.Generation, _machine.StartPoint, _machine.Kind));
        if ((effects & HookEffect.Start) != 0)
        {
            if ((_settings.Hotkeys.Modifiers & (ModifierKeys.Alt | ModifierKeys.Win)) != 0)
                _injections.Add([]);
            GestureStarted?.Invoke();
        }
        if ((effects & (HookEffect.End | HookEffect.Cancel)) != 0)
            GestureEnded?.Invoke((effects & HookEffect.Cancel) != 0);
    }

    public void Dispose()
    {
        _stop = true;
        _wake.Set();
        if (_started != 0 && Thread.CurrentThread != _thread) _thread.Join();
        _injections.CompleteAdding();
        if (_started != 0 && Thread.CurrentThread != _injector) _injector.Join();
    }
}
