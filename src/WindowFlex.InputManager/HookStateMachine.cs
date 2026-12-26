using WindowFlex.Core;

namespace WindowFlex.InputManager;

public enum HookPhase { Idle, Pending, Active }
[Flags]
public enum HookEffect { None = 0, Swallow = 1, Request = 2, Start = 4, End = 8, Cancel = 16, Replay = 32 }
public readonly record struct ButtonEvent(MouseButtonKind Button, bool Down);
public readonly record struct HookEvent(PointI Point, MouseButtonKind? Button, bool Down, ModifierKeys Modifiers, bool OtherButtonHeld, long TimeMs);

public sealed class HookStateMachine
{
    private readonly ButtonEvent[] _buffer = new ButtonEvent[257];
    private int _count;
    private long _pendingSince;
    private int _swallowUps;
    public HookPhase Phase { get; private set; }
    public MouseButtonKind Button { get; private set; }
    public GestureKind Kind { get; private set; }
    public PointI StartPoint { get; private set; }
    public int Generation { get; private set; }
    public int BufferedCount => _count;
    public ReadOnlySpan<ButtonEvent> Buffered => _buffer.AsSpan(0, _count);
    public ButtonEvent BufferedAt(int index) => _buffer[index];

    public HookEffect Process(in HookEvent e, HotkeySettings hotkeys, bool enabled)
    {
        HookEffect effect = HookEffect.None;
        if (e.Button is { } tracked && (Phase == HookPhase.Idle || Button != tracked))
        {
            int bit = 1 << (int)tracked;
            if ((_swallowUps & bit) != 0)
            {
                _swallowUps &= ~bit;
                // A stray right-up would open a context menu in the application under the cursor.
                if (!e.Down) return HookEffect.Swallow;
            }
        }
        if (!enabled || (Phase == HookPhase.Pending && e.TimeMs - _pendingSince >= 300))
        {
            effect = Cancel();
            if ((effect & HookEffect.Replay) != 0)
            {
                if (e.Button is { } replayButton) _buffer[_count++] = new(replayButton, e.Down);
                return effect | HookEffect.Swallow;
            }
        }
        if (Phase == HookPhase.Pending)
        {
            if (e.Button is { } button)
            {
                if (_count == _buffer.Length - 1)
                {
                    _buffer[_count++] = new(button, e.Down);
                    return Cancel() | HookEffect.Swallow;
                }
                _buffer[_count++] = new(button, e.Down);
            }
            return effect | HookEffect.Swallow;
        }
        if (Phase == HookPhase.Active)
        {
            if (e.Button == Button && !e.Down) { Phase = HookPhase.Idle; return HookEffect.Swallow | HookEffect.End; }
            if (e.Button is { } other && e.Down)
            {
                Phase = HookPhase.Idle;
                _swallowUps |= (1 << (int)Button) | (1 << (int)other);
                return HookEffect.Swallow | HookEffect.Cancel;
            }
            return effect;
        }
        // A replay must be drained before another request can reuse the buffer.
        if (effect != HookEffect.None || !enabled || !e.Down || e.Button is null || e.OtherButtonHeld || e.Modifiers != hotkeys.Modifiers)
            return effect;
        if (e.Button != hotkeys.MoveButton && e.Button != hotkeys.ResizeButton) return effect;
        _count = 1;
        Button = e.Button.Value;
        _buffer[0] = new(Button, true);
        Kind = Button == hotkeys.MoveButton ? GestureKind.Move : GestureKind.Resize;
        StartPoint = e.Point;
        _pendingSince = e.TimeMs;
        Generation++;
        Phase = HookPhase.Pending;
        return HookEffect.Swallow | HookEffect.Request;
    }

    public HookEffect Decide(int generation, bool accept)
    {
        if (Phase != HookPhase.Pending || generation != Generation) return HookEffect.None;
        if (!accept) { Phase = HookPhase.Idle; return HookEffect.Replay; }
        Phase = HookPhase.Active;
        var finish = HookEffect.None;
        for (int i = 0; i < _count && finish == HookEffect.None; i++)
        {
            if (_buffer[i].Button != Button && _buffer[i].Down) finish = HookEffect.Cancel;
            else if (_buffer[i].Button == Button && !_buffer[i].Down) finish = HookEffect.End;
        }
        if (finish == HookEffect.None) return HookEffect.Start;
        Phase = HookPhase.Idle;
        // Buffered events are dropped with the gesture, so an up for any button still held must not leak out later.
        _swallowUps = 0;
        for (int i = 0; i < _count; i++)
        {
            int bit = 1 << (int)_buffer[i].Button;
            _swallowUps = _buffer[i].Down ? _swallowUps | bit : _swallowUps & ~bit;
        }
        return HookEffect.Start | finish;
    }

    public HookEffect Cancel()
    {
        var effect = Phase == HookPhase.Pending ? HookEffect.Replay : Phase == HookPhase.Active ? HookEffect.Cancel : HookEffect.None;
        if (Phase == HookPhase.Active) _swallowUps |= 1 << (int)Button;
        Phase = HookPhase.Idle;
        return effect;
    }
}


