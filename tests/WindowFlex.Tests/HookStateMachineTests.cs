using WindowFlex.Core;
using WindowFlex.InputManager;
using Xunit;

namespace WindowFlex.Tests;

public sealed class HookStateMachineTests
{
    private readonly HookStateMachine _machine = new();
    private readonly HotkeySettings _hotkeys = new();
    private HookEffect Input(MouseButtonKind? button = MouseButtonKind.Left, bool down = true,
        long time = 0, ModifierKeys modifiers = ModifierKeys.Alt, bool other = false, bool enabled = true) =>
        _machine.Process(new(new(20, 30), button, down, modifiers, other, time), _hotkeys, enabled);
    private void Pending() => Assert.Equal(HookEffect.Swallow | HookEffect.Request, Input());
    private void Active() { Pending(); Assert.Equal(HookEffect.Start, _machine.Decide(_machine.Generation, true)); }

    [Fact]
    public void CancelledGestureSwallowsTheHeldButtonUpOnce()
    {
        Active();
        Assert.Equal(HookEffect.Cancel, _machine.Cancel());
        Assert.Equal(HookEffect.Swallow, Input(down: false, modifiers: ModifierKeys.None));
        Assert.Equal(HookEffect.None, Input(down: false, modifiers: ModifierKeys.None));
    }

    [Fact]
    public void OtherButtonCancelSwallowsBothUps()
    {
        Active();
        Assert.Equal(HookEffect.Swallow | HookEffect.Cancel, Input(MouseButtonKind.Right));
        Assert.Equal(HookEffect.Swallow, Input(MouseButtonKind.Right, down: false));
        Assert.Equal(HookEffect.Swallow, Input(down: false));
        Assert.Equal(HookEffect.None, Input(down: false));
    }

    [Fact]
    public void StaleSwallowIsClearedByTheNextDown()
    {
        Active();
        _machine.Cancel();
        Assert.Equal(HookEffect.None, Input(modifiers: ModifierKeys.None));
        Assert.Equal(HookEffect.None, Input(down: false, modifiers: ModifierKeys.None));
    }

    [Fact]
    public void AcceptAfterBufferedDoubleClickSwallowsTheLastHeldUp()
    {
        Pending();
        Input(down: false);
        Input();
        Assert.Equal(HookEffect.Start | HookEffect.End, _machine.Decide(_machine.Generation, true));
        Assert.Equal(HookEffect.Swallow, Input(down: false));
    }

    [Theory]
    [InlineData(ModifierKeys.None)]
    [InlineData(ModifierKeys.Ctrl | ModifierKeys.Alt)]
    [InlineData(ModifierKeys.Alt | ModifierKeys.Shift)]
    [InlineData(ModifierKeys.Alt | ModifierKeys.Win)]
    public void ExactModifierMatch(ModifierKeys modifiers) => Assert.Equal(HookEffect.None, Input(modifiers: modifiers));

    [Fact]
    public void IdlePassesMovesUpsUnassignedButtonsOtherHeldAndDisabled()
    {
        Assert.Equal(HookEffect.None, Input(null));
        Assert.Equal(HookEffect.None, Input(down: false));
        Assert.Equal(HookEffect.None, Input(MouseButtonKind.Middle));
        Assert.Equal(HookEffect.None, Input(other: true));
        Assert.Equal(HookEffect.None, Input(enabled: false));
        Assert.Equal(HookPhase.Idle, _machine.Phase);
    }

    [Theory]
    [InlineData(MouseButtonKind.Left, GestureKind.Resize)]
    [InlineData(MouseButtonKind.Right, GestureKind.Move)]
    public void RequestCapturesGesture(MouseButtonKind button, GestureKind kind)
    {
        Assert.Equal(HookEffect.Request | HookEffect.Swallow, Input(button));
        Assert.Equal(HookPhase.Pending, _machine.Phase);
        Assert.Equal(new PointI(20, 30), _machine.StartPoint);
        Assert.Equal(kind, _machine.Kind);
        Assert.Equal(button, _machine.Button);
        Assert.Equal(1, _machine.Generation);
    }

    [Fact]
    public void PendingSwallowsMovesAndEveryButtonInOrder()
    {
        Pending();
        Assert.Equal(HookEffect.Swallow, Input(null));
        Assert.Equal(HookEffect.Swallow, Input(MouseButtonKind.Right));
        Assert.Equal(HookEffect.Swallow, Input(MouseButtonKind.Middle, false));
        Assert.Equal(HookEffect.Replay, _machine.Decide(1, false));
        Assert.Equal(new[] { new ButtonEvent(MouseButtonKind.Left, true), new(MouseButtonKind.Right, true), new(MouseButtonKind.Middle, false) }, Buffered());
        Assert.Equal(HookPhase.Idle, _machine.Phase);
    }

    [Fact]
    public void AltDoubleClickRejectReplaysDownUpDownUp()
    {
        Pending();
        Input(down: false, time: 10);
        Input(time: 20);
        Input(down: false, time: 30);
        Assert.Equal(HookEffect.Replay, _machine.Decide(1, false));
        Assert.Equal(new[] { new ButtonEvent(MouseButtonKind.Left, true), new(MouseButtonKind.Left, false), new(MouseButtonKind.Left, true), new(MouseButtonKind.Left, false) }, Buffered());
    }

    [Fact]
    public void RejectHeldDownReplaysDownAndLaterUpPasses()
    {
        Pending();
        Assert.Equal(HookEffect.Replay, _machine.Decide(1, false));
        Assert.Single(Buffered());
        Assert.Equal(HookEffect.None, Input(down: false));
    }

    [Fact]
    public void AcceptBufferedUpStartsAndEndsImmediately()
    {
        Pending();
        Input(down: false);
        Assert.Equal(HookEffect.Start | HookEffect.End, _machine.Decide(1, true));
        Assert.Equal(HookPhase.Idle, _machine.Phase);
    }

    [Fact]
    public void AcceptWithBufferedOtherDownCancels()
    {
        Pending();
        Input(MouseButtonKind.Right);
        Assert.Equal(HookEffect.Start | HookEffect.Cancel, _machine.Decide(1, true));
        Assert.Equal(HookPhase.Idle, _machine.Phase);
    }

    [Fact]
    public void ActiveMovesPassAndButtonUpEnds()
    {
        Active();
        Assert.Equal(HookEffect.None, Input(null));
        Assert.Equal(HookEffect.None, Input(MouseButtonKind.Right, false));
        Assert.Equal(HookPhase.Active, _machine.Phase);
        Assert.Equal(HookEffect.Swallow | HookEffect.End, Input(down: false));
        Assert.Equal(HookPhase.Idle, _machine.Phase);
    }

    [Theory]
    [InlineData(MouseButtonKind.Right)]
    [InlineData(MouseButtonKind.Middle)]
    [InlineData(MouseButtonKind.Left)]
    public void NewDownCancelsActive(MouseButtonKind button)
    {
        Active();
        Assert.Equal(HookEffect.Swallow | HookEffect.Cancel, Input(button));
        Assert.Equal(HookPhase.Idle, _machine.Phase);
    }

    [Fact]
    public void FailsafeReplaysCurrentUpAfterOriginalDown()
    {
        Pending();
        Assert.Equal(HookEffect.Swallow, Input(null, time: 299));
        Assert.Equal(HookEffect.Replay | HookEffect.Swallow, Input(down: false, time: 300));
        Assert.Equal(new[] { new ButtonEvent(MouseButtonKind.Left, true), new(MouseButtonKind.Left, false) }, Buffered());
        Assert.Equal(HookEffect.None, _machine.Decide(1, true));
    }

    [Fact]
    public void TimeoutOnMoveReplaysAndDoesNotStartAgain()
    {
        Pending();
        Assert.Equal(HookEffect.Replay | HookEffect.Swallow, Input(null, time: 301));
        Assert.Equal(HookPhase.Idle, _machine.Phase);
    }

    [Fact]
    public void DisableDuringPendingReplaysAndDuringActiveCancels()
    {
        Pending();
        Assert.Equal(HookEffect.Replay | HookEffect.Swallow, Input(down: false, enabled: false));
        Assert.Equal(2, _machine.BufferedCount);
        Active();
        Assert.Equal(HookEffect.Cancel, Input(null, enabled: false));
        Assert.Equal(HookPhase.Idle, _machine.Phase);
    }

    [Fact]
    public void ExplicitCancelAndStaleAnswersAreHarmless()
    {
        Assert.Equal(HookEffect.None, _machine.Cancel());
        Pending();
        Assert.Equal(HookEffect.None, _machine.Decide(0, true));
        Assert.Equal(HookPhase.Pending, _machine.Phase);
        Assert.Equal(HookEffect.Replay, _machine.Cancel());
        Pending();
        Assert.Equal(HookEffect.None, _machine.Decide(1, true));
        Assert.Equal(HookEffect.Start, _machine.Decide(2, true));
        Assert.Equal(HookEffect.None, _machine.Decide(2, false));
        Assert.Equal(HookEffect.Cancel, _machine.Cancel());
    }

    [Fact]
    public void ExplicitDisableOrDisposeReplaysPendingAndCancelsActive()
    {
        Pending();
        Input(down: false);
        Assert.Equal(HookEffect.Replay, _machine.Cancel());
        Assert.Equal(2, _machine.BufferedCount);
        Active();
        Assert.Equal(HookEffect.Cancel, _machine.Cancel());
        Assert.Equal(HookEffect.None, _machine.Cancel());
    }

    [Fact]
    public void CustomHotkeysAndSideButtonsFollowSameTransitions()
    {
        _hotkeys.Modifiers = ModifierKeys.Ctrl | ModifierKeys.Shift;
        _hotkeys.MoveButton = MouseButtonKind.Middle;
        Assert.Equal(HookEffect.None, Input(MouseButtonKind.Middle));
        Assert.Equal(HookEffect.Request | HookEffect.Swallow, Input(MouseButtonKind.Middle, modifiers: _hotkeys.Modifiers));
        Assert.Equal(GestureKind.Move, _machine.Kind);
        Assert.Equal(HookEffect.Start, _machine.Decide(1, true));
        Assert.Equal(HookEffect.Cancel | HookEffect.Swallow, Input((MouseButtonKind)3));
    }

    [Fact]
    public void BoundedBufferRejectsWithoutDroppingCurrentEvent()
    {
        Pending();
        for (int i = 1; i < 256; i++) Assert.Equal(HookEffect.Swallow, Input(down: i % 2 == 0));
        Assert.Equal(HookEffect.Swallow | HookEffect.Replay, Input(down: false));
        Assert.Equal(257, _machine.BufferedCount);
        Assert.False(_machine.BufferedAt(256).Down);
    }

    private ButtonEvent[] Buffered() => Enumerable.Range(0, _machine.BufferedCount).Select(_machine.BufferedAt).ToArray();
}
