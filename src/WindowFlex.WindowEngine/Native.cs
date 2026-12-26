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

