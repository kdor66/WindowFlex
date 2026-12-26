using System.IO;
using System.Runtime.InteropServices;
using WindowFlex.Core;

namespace WindowFlex.WindowEngine;

internal static partial class Native
{
    [StructLayout(LayoutKind.Sequential)] internal struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] internal struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly RectI Value => new(Left, Top, Right, Bottom);
    }
    [StructLayout(LayoutKind.Sequential)] internal struct MonitorInfo { public uint Size; public Rect Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] internal struct Placement { public uint Length, Flags, ShowCommand; public Point Min, Max; public Rect Normal; }
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool GetWindowPlacement(nint window, ref Placement placement);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool SetWindowPlacement(nint window, in Placement placement);
    internal delegate bool MonitorProc(nint monitor, nint dc, nint rect, nint data);
    [LibraryImport("user32.dll")] internal static partial nint WindowFromPoint(Point point);
    [LibraryImport("user32.dll")] internal static partial nint GetAncestor(nint window, uint flags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool IsWindow(nint window);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool IsWindowVisible(nint window);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool IsIconic(nint window);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool IsZoomed(nint window);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool GetWindowRect(nint window, out Rect rect);
    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] internal static partial nint GetWindowLongPtr(nint window, int index);
    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")] internal static unsafe partial int GetClassName(nint window, char* text, int count);
    [LibraryImport("user32.dll")] internal static partial uint GetWindowThreadProcessId(nint window, out uint process);
    [LibraryImport("kernel32.dll", SetLastError = true)] internal static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint process);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool CloseHandle(nint handle);
    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW")] [return: MarshalAs(UnmanagedType.Bool)] internal static unsafe partial bool QueryFullProcessImageName(nint process, uint flags, char* name, ref uint size);
    [LibraryImport("dwmapi.dll")] internal static partial int DwmGetWindowAttribute(nint window, uint attribute, out uint value, uint size);
    [LibraryImport("user32.dll")] internal static partial uint GetDpiForWindow(nint window);
    [LibraryImport("user32.dll")] internal static partial nint MonitorFromPoint(Point point, uint flags);
    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool EnumDisplayMonitors(nint dc, nint clip, MonitorProc callback, nint data);
    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] internal static partial nint SendMessageTimeout(nint window, uint message, nuint wparam, nint lparam, uint flags, uint timeout, out nuint result);
    [LibraryImport("user32.dll")] internal static partial nint RealChildWindowFromPoint(nint window, Point point);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool ScreenToClient(nint window, ref Point point);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool ShowWindowAsync(nint window, int command);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool SetForegroundWindow(nint window);
    [LibraryImport("user32.dll")] internal static partial int GetSystemMetrics(int index);
    [LibraryImport("user32.dll")] internal static partial uint GetDoubleClickTime();
    [LibraryImport("user32.dll")] internal static partial nint OpenInputDesktop(uint flags, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint access);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool CloseDesktop(nint desktop);

    internal static unsafe string ClassName(nint window)
    {
        char* text = stackalloc char[256];
        int length = GetClassName(window, text, 256);
        return new string(text, 0, length);
    }

    internal static unsafe string? ProcessName(nint window)
    {
        GetWindowThreadProcessId(window, out uint pid);
        if (pid == Environment.ProcessId) return null;
        nint process = OpenProcess(0x1000, false, pid);
        if (process == 0) return null;
        try
        {
            char* name = stackalloc char[32768];
            uint size = 32768;
            return QueryFullProcessImageName(process, 0, name, ref size) ? Path.GetFileName(new string(name, 0, (int)size)).ToLowerInvariant() : null;
        }
        finally { CloseHandle(process); }
    }

    internal static MonitorInfo Monitor(PointI point)
    {
        MonitorInfo info = new() { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfo(MonitorFromPoint(new() { X = point.X, Y = point.Y }, 2), ref info);
        return info;
    }

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] internal static partial int DwmGetWindowRect(nint window, uint attribute, out Rect value, uint size);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool EnumWindows(MonitorlessProc callback, nint data);
    internal delegate bool MonitorlessProc(nint window, nint data);

    /// <summary>The visible frame (DWMWA_EXTENDED_FRAME_BOUNDS), without the invisible resize borders.</summary>
    internal static RectI? FrameBounds(nint window) =>
        DwmGetWindowRect(window, 9, out var r, (uint)Marshal.SizeOf<Rect>()) == 0 && r.Right > r.Left ? r.Value : null;

    /// <summary>How far each side of the window rect lies outside the visible frame.</summary>
    internal static RectI FrameInsets(nint window, RectI windowRect) =>
        FrameBounds(window) is { } f
            ? new(f.Left - windowRect.Left, f.Top - windowRect.Top, windowRect.Right - f.Right, windowRect.Bottom - f.Bottom)
            : default;

    /// <summary>Visible frames of the other windows a moved window can snap to.</summary>
    internal static RectI[] SnapTargets(nint exclude, HashSet<string> excludedClasses)
    {
        var frames = new List<RectI>();
        uint self = (uint)Environment.ProcessId;
        MonitorlessProc callback = (window, _) =>
        {
            if (frames.Count >= 64) return false;
            if (window == exclude || !IsWindowVisible(window) || IsIconic(window)) return true;
            if (DwmGetWindowAttribute(window, 14, out uint cloaked, 4) == 0 && cloaked != 0) return true;
            long ex = GetWindowLongPtr(window, -20).ToInt64();
            if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return true; // tool window that is not an app window
            GetWindowThreadProcessId(window, out uint pid);
            if (pid == self || excludedClasses.Contains(ClassName(window))) return true;
            if (FrameBounds(window) is { } f && f.Width >= 80 && f.Height >= 60) frames.Add(f);
            return true;
        };
        EnumWindows(callback, 0);
        GC.KeepAlive(callback);
        return frames.ToArray();
    }

    internal static RectI[] MonitorBounds()
    {
        var bounds = new List<RectI>();
        MonitorProc callback = (nint monitor, nint dc, nint rect, nint data) =>
        {
            MonitorInfo info = new() { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(monitor, ref info)) bounds.Add(info.Monitor.Value);
            return true;
        };
        EnumDisplayMonitors(0, 0, callback, 0);
        GC.KeepAlive(callback);
        return bounds.ToArray();
    }

    internal static RectI[] WorkAreas()
    {
        var areas = new List<RectI>();
        MonitorProc callback = (nint monitor, nint dc, nint rect, nint data) =>
        {
            MonitorInfo info = new() { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(monitor, ref info)) areas.Add(info.Work.Value);
            return true;
        };
        EnumDisplayMonitors(0, 0, callback, 0);
        GC.KeepAlive(callback);
        return areas.ToArray();
    }
}

