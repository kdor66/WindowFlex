namespace WindowFlex.Core;

/// <summary>
/// Tells a double click of the move gesture apart from two separate clicks, with the same rules as Windows: the second
/// press must come within the double-click time, inside the double-click rectangle around the first, on the same window,
/// and the first press must not have turned into a drag.
/// </summary>
public sealed class DoubleClickTracker
{
    private nint _window;
    private PointI _point;
    private long _time;
    private bool _armed;

    /// <summary>Registers a press and returns true when it completes a double click.</summary>
    public bool Press(nint window, PointI point, long timeMs, int maxMs, int rectWidth, int rectHeight)
    {
        bool isDouble = _armed && window == _window && timeMs - _time <= maxMs
            && Math.Abs(point.X - _point.X) <= rectWidth / 2 && Math.Abs(point.Y - _point.Y) <= rectHeight / 2;
        if (isDouble)
        {
            // A third press starts a new pair instead of toggling again.
            _armed = false;
            return true;
        }
        _window = window;
        _point = point;
        _time = timeMs;
        _armed = true;
        return false;
    }

    /// <summary>The current press became a drag, so it cannot be the first half of a double click.</summary>
    public void Dragged() => _armed = false;
}
