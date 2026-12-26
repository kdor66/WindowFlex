namespace WindowFlex.Core;

public enum SnapZone { None, Left, Right, Maximize, TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>
/// Magnetic edges and edge zones. All rectangles are visible frames (DWM extended frame bounds), not GetWindowRect,
/// so windows meet edge to edge without the invisible resize borders of Windows 10 and 11 in between.
/// </summary>
public static class SnapMath
{
    public static RectI SnapMove(RectI r, int distance, IReadOnlyList<RectI> workAreas, IReadOnlyList<RectI> windows)
    {
        if (distance <= 0) return r;
        int dx = BestDelta(r.Left, r.Right, XTargets(r, distance, workAreas, windows), distance);
        int dy = BestDelta(r.Top, r.Bottom, YTargets(r, distance, workAreas, windows), distance);
        return new(r.Left + dx, r.Top + dy, r.Right + dx, r.Bottom + dy);
    }

    /// <summary>Snaps only the edges being dragged, and never below the minimum size.</summary>
    public static RectI SnapResize(RectI r, ResizeHandle handle, bool symmetric, int distance,
        IReadOnlyList<RectI> workAreas, IReadOnlyList<RectI> windows, int minWidth, int minHeight)
    {
        if (distance <= 0 || symmetric) return r;
        int l = r.Left, t = r.Top, right = r.Right, b = r.Bottom;
        var xs = XTargets(r, distance, workAreas, windows);
        var ys = YTargets(r, distance, workAreas, windows);
        if (handle.HasFlag(ResizeHandle.Left)) { int v = Nearest(l, xs, distance); if (right - v >= minWidth) l = v; }
        if (handle.HasFlag(ResizeHandle.Right)) { int v = Nearest(right, xs, distance); if (v - l >= minWidth) right = v; }
        if (handle.HasFlag(ResizeHandle.Top)) { int v = Nearest(t, ys, distance); if (b - v >= minHeight) t = v; }
        if (handle.HasFlag(ResizeHandle.Bottom)) { int v = Nearest(b, ys, distance); if (v - t >= minHeight) b = v; }
        return new(l, t, right, b);
    }

    /// <summary>
    /// The zone under the cursor. An edge counts only where the cursor stops, so the edge shared by two monitors is
    /// never a zone. Corners take a share of each edge.
    /// </summary>
    public static SnapZone ZoneAt(PointI p, RectI monitor, IReadOnlyList<RectI> monitors, int edgePx, double cornerShare = 0.15)
    {
        bool Open(int x, int y) => !monitors.Any(m => m.Contains(new PointI(x, y)));
        bool left = p.X - monitor.Left < edgePx && Open(monitor.Left - 1, p.Y);
        bool right = monitor.Right - 1 - p.X < edgePx && Open(monitor.Right, p.Y);
        bool top = p.Y - monitor.Top < edgePx && Open(p.X, monitor.Top - 1);
        bool bottom = monitor.Bottom - 1 - p.Y < edgePx && Open(p.X, monitor.Bottom);
        int cornerH = (int)(monitor.Height * cornerShare), cornerW = (int)(monitor.Width * cornerShare);
        bool nearTop = p.Y - monitor.Top < cornerH, nearBottom = monitor.Bottom - p.Y <= cornerH;
        bool nearLeft = p.X - monitor.Left < cornerW, nearRight = monitor.Right - p.X <= cornerW;

        if (left) return top || nearTop ? SnapZone.TopLeft : bottom || nearBottom ? SnapZone.BottomLeft : SnapZone.Left;
        if (right) return top || nearTop ? SnapZone.TopRight : bottom || nearBottom ? SnapZone.BottomRight : SnapZone.Right;
        if (top) return nearLeft ? SnapZone.TopLeft : nearRight ? SnapZone.TopRight : SnapZone.Maximize;
        return SnapZone.None;
    }

    /// <summary>The visible frame a zone gives; Maximize gives the whole work area.</summary>
    public static RectI ZoneRect(SnapZone zone, RectI work)
    {
        int midX = work.Left + work.Width / 2, midY = work.Top + work.Height / 2;
        return zone switch
        {
            SnapZone.Left => new(work.Left, work.Top, midX, work.Bottom),
            SnapZone.Right => new(midX, work.Top, work.Right, work.Bottom),
            SnapZone.TopLeft => new(work.Left, work.Top, midX, midY),
            SnapZone.TopRight => new(midX, work.Top, work.Right, midY),
            SnapZone.BottomLeft => new(work.Left, midY, midX, work.Bottom),
            SnapZone.BottomRight => new(midX, midY, work.Right, work.Bottom),
            _ => work,
        };
    }

    private static List<int> XTargets(RectI r, int d, IReadOnlyList<RectI> areas, IReadOnlyList<RectI> windows)
    {
        var xs = new List<int>();
        foreach (var a in areas)
            if (r.Top < a.Bottom && r.Bottom > a.Top) { xs.Add(a.Left); xs.Add(a.Right); }
        foreach (var w in windows)
            if (r.Top < w.Bottom + d && r.Bottom > w.Top - d) { xs.Add(w.Left); xs.Add(w.Right); }
        return xs;
    }

    private static List<int> YTargets(RectI r, int d, IReadOnlyList<RectI> areas, IReadOnlyList<RectI> windows)
    {
        var ys = new List<int>();
        foreach (var a in areas)
            if (r.Left < a.Right && r.Right > a.Left) { ys.Add(a.Top); ys.Add(a.Bottom); }
        foreach (var w in windows)
            if (r.Left < w.Right + d && r.Right > w.Left - d) { ys.Add(w.Top); ys.Add(w.Bottom); }
        return ys;
    }

    private static int BestDelta(int lowEdge, int highEdge, List<int> targets, int distance)
    {
        int best = 0, bestAbs = int.MaxValue;
        foreach (int t in targets)
        {
            foreach (int edge in (ReadOnlySpan<int>)[lowEdge, highEdge])
            {
                int delta = t - edge;
                if (Math.Abs(delta) <= distance && Math.Abs(delta) < bestAbs) { best = delta; bestAbs = Math.Abs(delta); }
            }
        }
        return best;
    }

    private static int Nearest(int edge, List<int> targets, int distance)
    {
        int best = edge, bestAbs = int.MaxValue;
        foreach (int t in targets)
            if (Math.Abs(t - edge) <= distance && Math.Abs(t - edge) < bestAbs) { best = t; bestAbs = Math.Abs(t - edge); }
        return best;
    }
}
