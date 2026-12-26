namespace WindowFlex.Core;

public static class GestureMath
{
    public static ResizeHandle HandleFromPoint(RectI r, PointI p, bool symmetricCentre, out bool symmetric)
    {
        int x = Math.Clamp((p.X - r.Left) * 3 / Math.Max(1, r.Width), 0, 2);
        int y = Math.Clamp((p.Y - r.Top) * 3 / Math.Max(1, r.Height), 0, 2);
        symmetric = x == 1 && y == 1 && symmetricCentre;
        var h = (x == 0 ? ResizeHandle.Left : x == 2 ? ResizeHandle.Right : ResizeHandle.None)
              | (y == 0 ? ResizeHandle.Top : y == 2 ? ResizeHandle.Bottom : ResizeHandle.None);
        if (h != ResizeHandle.None) return h;
        if (symmetric) return ResizeHandle.Right | ResizeHandle.Bottom;
        int[] distances = [p.X - r.Left, p.Y - r.Top, r.Right - p.X, r.Bottom - p.Y];
        ResizeHandle[] edges = [ResizeHandle.Left, ResizeHandle.Top, ResizeHandle.Right, ResizeHandle.Bottom];
        return edges[Array.IndexOf(distances, distances.Min())];
    }

    public static RectI ApplyResize(RectI s, ResizeHandle h, bool symmetric, int dx, int dy, int minW, int minH, RectI? clamp)
    {
        int l = s.Left, t = s.Top, r = s.Right, b = s.Bottom;
        if (h.HasFlag(ResizeHandle.Left)) { l += dx; if (symmetric) r -= dx; }
        if (h.HasFlag(ResizeHandle.Right)) { r += dx; if (symmetric) l -= dx; }
        if (h.HasFlag(ResizeHandle.Top)) { t += dy; if (symmetric) b -= dy; }
        if (h.HasFlag(ResizeHandle.Bottom)) { b += dy; if (symmetric) t -= dy; }
        if (clamp is { } c)
        {
            if (symmetric)
            {
                if ((h & (ResizeHandle.Left | ResizeHandle.Right)) != 0)
                {
                    int expansion = Math.Min(r - s.Right, Math.Min(s.Left - c.Left, c.Right - s.Right));
                    l = s.Left - expansion;
                    r = s.Right + expansion;
                }
                if ((h & (ResizeHandle.Top | ResizeHandle.Bottom)) != 0)
                {
                    int expansion = Math.Min(b - s.Bottom, Math.Min(s.Top - c.Top, c.Bottom - s.Bottom));
                    t = s.Top - expansion;
                    b = s.Bottom + expansion;
                }
            }
            else
            {
                if (h.HasFlag(ResizeHandle.Left)) l = Math.Max(l, c.Left);
                if (h.HasFlag(ResizeHandle.Right)) r = Math.Min(r, c.Right);
                if (h.HasFlag(ResizeHandle.Top)) t = Math.Max(t, c.Top);
                if (h.HasFlag(ResizeHandle.Bottom)) b = Math.Min(b, c.Bottom);
            }
        }
        if (r - l < minW)
        {
            if (symmetric) { l = s.Left + (s.Width - minW) / 2; r = l + minW; }
            else if (h.HasFlag(ResizeHandle.Left)) l = r - minW;
            else r = l + minW;
        }
        if (b - t < minH)
        {
            if (symmetric) { t = s.Top + (s.Height - minH) / 2; b = t + minH; }
            else if (h.HasFlag(ResizeHandle.Top)) t = b - minH;
            else b = t + minH;
        }
        return new(l, t, r, b);
    }

    public static RectI ApplyMove(RectI s, int dx, int dy, IReadOnlyList<RectI> workAreas, int minVisiblePx)
    {
        int x = s.Left + dx, y = s.Top + dy;
        int bestX = x, bestY = y;
        double best = double.MaxValue;
        foreach (var area in workAreas)
        {
            int vx = Math.Min(Math.Max(1, minVisiblePx), Math.Min(s.Width, area.Width));
            int vy = Math.Min(Math.Max(1, minVisiblePx), Math.Min(s.Height, area.Height));
            int cx = Math.Clamp(x, area.Left + vx - s.Width, area.Right - vx);
            // The top edge stays on screen, so the title bar remains reachable without WindowFlex.
            int cy = Math.Clamp(y, area.Top, area.Bottom - vy);
            double distance = (double)(cx - x) * (cx - x) + (double)(cy - y) * (cy - y);
            if (distance < best) { best = distance; bestX = cx; bestY = cy; }
        }
        return new(bestX, bestY, bestX + s.Width, bestY + s.Height);
    }
}
