using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using WindowFlex.Core;

namespace WindowFlex.WindowEngine;

/// <summary>
/// Zone preview and size label. Two click-through, never-activated topmost windows on their own thread, so painting
/// never waits on the motion worker and a slow paint never delays a move. The motion worker only stores state and posts.
/// </summary>
internal sealed class GestureOverlay : IDisposable
{
    public const string ClassName = "WindowFlexOverlay";
    private const uint WmUpdate = 0x8001, WmShutdown = 0x8002;
    // A window class is registered once per process, so its procedure must outlive every overlay: it is static and
    // routes each window to the overlay that owns it.
    private static readonly WndProc StaticWndProc = Route;
    private static readonly ConcurrentDictionary<nint, GestureOverlay> Owners = new();
    private static readonly object RegisterGate = new();
    private static bool _registered;
    private readonly object _gate = new();
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private nint _zone, _label, _font;
    private uint _fontDpi;
    private RectI? _zoneRect;
    private string? _labelText;
    private PointI _cursor;

    public GestureOverlay()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "WindowFlex overlay" };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(2));
    }

    public void Show(RectI? zone, string? label, PointI cursor)
    {
        lock (_gate)
        {
            if (_zoneRect == zone && _labelText == label && (label is null || _cursor == cursor)) return;
            _zoneRect = zone;
            _labelText = label;
            _cursor = cursor;
        }
        if (_zone != 0) PostMessage(_zone, WmUpdate, 0, 0);
    }

    public void Hide() => Show(null, null, default);

    private void Run()
    {
        try
        {
            nint instance = GetModuleHandle(null);
            lock (RegisterGate)
            {
                if (!_registered)
                {
                    var wc = new WndClassEx
                    {
                        Size = (uint)Marshal.SizeOf<WndClassEx>(),
                        WndProc = Marshal.GetFunctionPointerForDelegate(StaticWndProc),
                        Instance = instance,
                        ClassName = ClassName,
                    };
                    _registered = RegisterClassEx(ref wc) != 0;
                }
            }
            const uint exStyle = 0x08000000 | 0x00000080 | 0x00000020 | 0x00080000 | 0x00000008; // NOACTIVATE TOOLWINDOW TRANSPARENT LAYERED TOPMOST
            _zone = CreateWindowEx(exStyle, ClassName, "WindowFlex zone preview", 0x80000000, 0, 0, 0, 0, 0, 0, instance, 0);
            _label = CreateWindowEx(exStyle, ClassName, "", 0x80000000, 0, 0, 0, 0, 0, 0, instance, 0);
            Owners[_zone] = this;
            Owners[_label] = this;
            SetLayeredWindowAttributes(_zone, 0, 90, 2);
            SetLayeredWindowAttributes(_label, 0, 235, 2);
        }
        finally { _ready.Set(); }
        while (GetMessage(out var msg, 0, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
    }

    private static nint Route(nint hwnd, uint msg, nint wParam, nint lParam) =>
        Owners.TryGetValue(hwnd, out var owner) ? owner.Proc(hwnd, msg, wParam, lParam) : DefWindowProc(hwnd, msg, wParam, lParam);

    private nint Proc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case WmShutdown:
                Owners.TryRemove(_zone, out _);
                Owners.TryRemove(_label, out _);
                DestroyWindow(_label);
                DestroyWindow(_zone);
                PostQuitMessage(0);
                return 0;
            case WmUpdate:
                Update();
                return 0;
            case 0x0084: // WM_NCHITTEST
                return -1; // HTTRANSPARENT
            case 0x0014: // WM_ERASEBKGND
                return 1;
            case 0x000F: // WM_PAINT
                Paint(hwnd);
                return 0;
        }
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private void Update()
    {
        RectI? zone; string? text; PointI cursor;
        lock (_gate) { zone = _zoneRect; text = _labelText; cursor = _cursor; }
        const uint flags = 0x0010 | 0x0040; // NOACTIVATE SHOWWINDOW
        if (zone is { } z)
        {
            SetWindowPos(_zone, -1, z.Left, z.Top, z.Width, z.Height, flags);
            InvalidateRect(_zone, 0, true);
        }
        else ShowWindow(_zone, 0);

        if (text is null) { ShowWindow(_label, 0); return; }
        SetWindowText(_label, text);
        EnsureFont(_label);
        nint dc = GetDC(_label);
        nint old = SelectObject(dc, _font);
        var measure = new Rect();
        DrawText(dc, text, -1, ref measure, 0x0400 | 0x0020); // CALCRECT SINGLELINE
        SelectObject(dc, old);
        ReleaseDC(_label, dc);
        int pad = (int)(8 * _fontDpi / 96.0);
        int w = measure.Right - measure.Left + pad * 2, h = measure.Bottom - measure.Top + pad;
        var work = Native.Monitor(cursor).Work.Value;
        int x = Math.Clamp(cursor.X + 18, work.Left, Math.Max(work.Left, work.Right - w));
        int y = Math.Clamp(cursor.Y + 22, work.Top, Math.Max(work.Top, work.Bottom - h));
        SetWindowPos(_label, -1, x, y, w, h, flags);
        InvalidateRect(_label, 0, true);
    }

    private void EnsureFont(nint hwnd)
    {
        uint dpi = Math.Max(96u, Native.GetDpiForWindow(hwnd));
        if (_font != 0 && dpi == _fontDpi) return;
        if (_font != 0) DeleteObject(_font);
        _fontDpi = dpi;
        _font = CreateFont(-(int)Math.Round(13 * dpi / 96.0), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
    }

    private void Paint(nint hwnd)
    {
        nint dc = BeginPaint(hwnd, out var ps);
        GetClientRect(hwnd, out var rc);
        if (hwnd == _zone)
        {
            nint fill = CreateSolidBrush(0x00BD6C0F); // #0F6CBD as COLORREF (BGR)
            nint edge = CreateSolidBrush(0x00FFD9A0);
            FillRect(dc, ref rc, fill);
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect { Left = rc.Left + i, Top = rc.Top + i, Right = rc.Right - i, Bottom = rc.Bottom - i };
                FrameRect(dc, ref r, edge);
            }
            DeleteObject(fill);
            DeleteObject(edge);
        }
        else
        {
            nint fill = CreateSolidBrush(0x00202020);
            FillRect(dc, ref rc, fill);
            DeleteObject(fill);
            string text;
            lock (_gate) text = _labelText ?? "";
            SetBkMode(dc, 1);
            SetTextColor(dc, 0x00FFFFFF);
            nint old = SelectObject(dc, _font);
            DrawText(dc, text, -1, ref rc, 0x0001 | 0x0004 | 0x0020); // CENTER VCENTER SINGLELINE
            SelectObject(dc, old);
        }
        EndPaint(hwnd, ref ps);
    }

    public void Dispose()
    {
        if (_zone != 0) PostMessage(_zone, WmShutdown, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(2));
        if (_font != 0) DeleteObject(_font);
    }

    private delegate nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint Size, Style; public nint WndProc; public int ClsExtra, WndExtra;
        public nint Instance, Icon, Cursor, Background; public string? MenuName; public string ClassName; public nint IconSmall;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Msg { public nint Hwnd; public uint Message; public nint WParam, LParam; public uint Time; public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct PaintStruct { public nint Dc; public int Erase; public Rect Paint; public int Restore, IncUpdate; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Reserved; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassEx(ref WndClassEx wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint DefWindowProc(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] private static extern int GetMessage(out Msg m, nint h, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Msg m);
    [DllImport("user32.dll")] private static extern nint DispatchMessage(ref Msg m);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] private static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint h, int cmd);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(nint h, nint r, bool erase);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetWindowText(nint h, string text);
    [DllImport("user32.dll")] private static extern nint GetDC(nint h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint h, nint dc);
    [DllImport("user32.dll")] private static extern nint BeginPaint(nint h, out PaintStruct ps);
    [DllImport("user32.dll")] private static extern bool EndPaint(nint h, ref PaintStruct ps);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint h, out Rect r);
    [DllImport("user32.dll")] private static extern int FillRect(nint dc, ref Rect r, nint brush);
    [DllImport("user32.dll")] private static extern int FrameRect(nint dc, ref Rect r, nint brush);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int DrawText(nint dc, string text, int len, ref Rect r, uint format);
    [DllImport("gdi32.dll")] private static extern nint CreateSolidBrush(uint color);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")] private static extern int SetBkMode(nint dc, int mode);
    [DllImport("gdi32.dll")] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateFont(int h, int w, int esc, int orient, int weight, uint italic, uint underline, uint strike, uint charset, uint outPrec, uint clipPrec, uint quality, uint pitch, string face);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
}

/// <summary>
/// The move or resize arrow during a gesture. The pointer belongs to whichever window is under it, so the only way to
/// show it everywhere is to swap the system cursors for the duration and reload the user's scheme afterwards.
/// </summary>
internal static class CursorFeedback
{
    private static int _applied;
    private static readonly uint[] Replaced = [32512, 32513, 32649]; // OCR_NORMAL, OCR_IBEAM, OCR_HAND

    public static void Apply(GestureKind kind, ResizeHandle handle)
    {
        int id = kind == GestureKind.Move ? 32646 : handle switch // IDC_SIZEALL
        {
            ResizeHandle.Left | ResizeHandle.Top or ResizeHandle.Right | ResizeHandle.Bottom => 32642, // IDC_SIZENWSE
            ResizeHandle.Right | ResizeHandle.Top or ResizeHandle.Left | ResizeHandle.Bottom => 32643, // IDC_SIZENESW
            ResizeHandle.Left or ResizeHandle.Right => 32644, // IDC_SIZEWE
            _ => 32645, // IDC_SIZENS
        };
        nint source = LoadCursor(0, id);
        if (source == 0) return;
        foreach (uint target in Replaced)
        {
            // SetSystemCursor takes ownership of the handle, so each slot gets its own copy.
            nint copy = CopyIcon(source);
            if (copy != 0 && SetSystemCursor(copy, target)) Interlocked.Exchange(ref _applied, 1);
        }
    }

    public static void Restore()
    {
        if (Interlocked.Exchange(ref _applied, 0) != 0) Reload();
    }

    /// <summary>Reloads the user's cursor scheme; also recovers from a crash in the middle of a gesture.</summary>
    public static void Reload() => SystemParametersInfo(0x0057, 0, 0, 0); // SPI_SETCURSORS

    [DllImport("user32.dll")] private static extern nint LoadCursor(nint inst, int id);
    [DllImport("user32.dll")] private static extern nint CopyIcon(nint icon);
    [DllImport("user32.dll")] private static extern bool SetSystemCursor(nint cursor, uint id);
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, nint pv, uint ini);
}
