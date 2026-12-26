using System.Runtime.InteropServices;

namespace WindowFlex.InputManager;

public static partial class InputNative
{
    public const nuint Signature = 0x57464C58;
    public delegate nint HookProc(int code, nuint message, nint data);
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct MouseHook { public Point Point; public uint Data, Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct Message { public nint Window; public uint Id; public nuint WParam; public nint LParam; public uint Time; public Point Point; public uint Private; }
    [StructLayout(LayoutKind.Sequential)] public struct MouseInput { public int X, Y; public uint Data, Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct KeyInput { public ushort Key, Scan; public uint Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Explicit)] public struct InputUnion { [FieldOffset(0)] public MouseInput Mouse; [FieldOffset(0)] public KeyInput Key; }
    [StructLayout(LayoutKind.Sequential)] public struct Input { public uint Type; public InputUnion Value; }
    [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)] public static partial nint SetWindowsHookEx(int id, HookProc callback, nint module, uint thread);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool UnhookWindowsHookEx(nint hook);
    [LibraryImport("user32.dll")] public static partial nint CallNextHookEx(nint hook, int code, nuint message, nint data);
    [LibraryImport("user32.dll")] public static partial short GetAsyncKeyState(int key);
    [LibraryImport("user32.dll")] public static partial int GetSystemMetrics(int index);
    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool PeekMessage(out Message message, nint window, uint min, uint max, uint remove);
    [LibraryImport("user32.dll")] public static partial uint MsgWaitForMultipleObjectsEx(uint count, nint handles, uint timeout, uint mask, uint flags);
    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")] public static partial nint DispatchMessage(in Message message);
    [LibraryImport("user32.dll", SetLastError = true)] public static unsafe partial uint SendInput(uint count, Input* inputs, int size);
    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)] public static partial nint GetModuleHandle(string? name);
    [LibraryImport("kernel32.dll")] public static partial ulong GetTickCount64();
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetCursorPos(out Point point);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static partial bool SetCursorPos(int x, int y);

    public static unsafe bool Replay(ReadOnlySpan<ButtonEvent> buttons)
    {
        if (buttons.IsEmpty) return true;
        Input* inputs = stackalloc Input[buttons.Length];
        // The hook reports logical buttons, while SendInput takes physical ones.
        bool swapped = GetSystemMetrics(23) != 0;
        for (int i = 0; i < buttons.Length; i++)
        {
            var button = buttons[i];
            uint flag = button.Button switch
            {
                Core.MouseButtonKind.Left => swapped ? 8u : 2u,
                Core.MouseButtonKind.Right => swapped ? 2u : 8u,
                Core.MouseButtonKind.Middle => 32u,
                _ => 128u,
            };
            inputs[i] = new() { Value = new() { Mouse = new()
            {
                Flags = button.Down ? flag : flag * 2, Extra = Signature,
                Data = (int)button.Button >= 3 ? (uint)((int)button.Button - 2) : 0,
            } } };
        }
        return SendInput((uint)buttons.Length, inputs, Marshal.SizeOf<Input>()) == buttons.Length;
    }

    public static unsafe bool MaskMenu()
    {
        Input* inputs = stackalloc Input[2];
        inputs[0] = new() { Type = 1, Value = new() { Key = new() { Key = 0xE8, Extra = Signature } } };
        inputs[1] = inputs[0];
        inputs[1].Value.Key.Flags = 2;
        return SendInput(2, inputs, Marshal.SizeOf<Input>()) == 2;
    }
}
