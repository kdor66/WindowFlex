namespace WindowFlex.Core;

public static class SafeZoneEvaluator
{
    public static bool Contains(RectI window, PointI p, IEnumerable<SafeZone> zones, double dpiScale)
    {
        if (!window.Contains(p) || !double.IsFinite(dpiScale) || dpiScale <= 0) return false;
        foreach (var zone in zones)
        {
            double thickness = Math.Ceiling(Math.Max(0, zone.ThicknessDip) * dpiScale);
            if (zone.Edge switch
            {
                ZoneEdge.Top => p.Y - window.Top < thickness,
                ZoneEdge.Bottom => window.Bottom - p.Y <= thickness,
                ZoneEdge.Left => p.X - window.Left < thickness,
                ZoneEdge.Right => window.Right - p.X <= thickness,
                _ => false,
            }) return true;
        }
        return false;
    }
}
