using System.Runtime.InteropServices;
using WindowFlex.Core;

namespace WindowFlex.WindowEngine;

/// <summary>Where a window was before a gesture. The process id guards against a reused window handle.</summary>
internal sealed record WindowUndo(nint Window, uint ProcessId, RectI Rect, Native.Placement Placement)
{
    internal static WindowUndo Capture(nint window, RectI rect)
    {
        Native.GetWindowThreadProcessId(window, out uint process);
        var placement = new Native.Placement { Length = (uint)Marshal.SizeOf<Native.Placement>() };
        Native.GetWindowPlacement(window, ref placement);
        return new(window, process, rect, placement);
    }

    internal bool IsUsable()
    {
        if (!Native.IsWindow(Window)) return false;
        Native.GetWindowThreadProcessId(Window, out uint process);
        return process == ProcessId;
    }

    internal void Apply()
    {
        bool maximize = Placement.ShowCommand == 3;
        if (maximize || Native.IsZoomed(Window) || Native.IsIconic(Window))
        {
            var placement = Placement;
            placement.Flags = 4; // WPF_ASYNCWINDOWPLACEMENT: a hung window must not block the motion thread
            placement.ShowCommand = maximize ? 3u : 4u; // SW_SHOWNOACTIVATE
            Native.SetWindowPlacement(Window, placement);
            if (maximize) return;
        }
        // The placement holds the pre-snap rectangle of a window that Windows had snapped, so the real one is set here.
        // Sent twice: crossing to a monitor with another scale makes the window resize itself after the first call.
        for (int i = 0; i < 2; i++)
            Native.SetWindowPos(Window, 0, Rect.Left, Rect.Top, Rect.Width, Rect.Height, 0x4214);
    }
}
