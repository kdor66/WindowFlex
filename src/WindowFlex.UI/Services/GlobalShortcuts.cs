using System.Runtime.InteropServices;
using System.Windows.Interop;
using WindowFlex.Core;

namespace WindowFlex.UI.Services;

/// <summary>System-wide undo and pause shortcuts through RegisterHotKey, so no keyboard hook is needed. UI thread only.</summary>
public sealed class GlobalShortcuts : IDisposable
{
    private const int UndoId = 1, PauseId = 2;
    private readonly HwndSource _window;
    private readonly Action _undo, _pause;

    /// <summary>True when another program already owns the chosen combination.</summary>
    public bool UndoUnavailable { get; private set; }
    public bool PauseUnavailable { get; private set; }

    public GlobalShortcuts(Action undo, Action pause)
    {
        _undo = undo;
        _pause = pause;
        _window = new HwndSource(new HwndSourceParameters("WindowFlex shortcuts") { ParentWindow = -3, WindowStyle = 0 }); // HWND_MESSAGE
        _window.AddHook(OnMessage);
    }

    /// <summary>While paused only the pause shortcut stays registered, so every other key reaches the applications.</summary>
    public void Apply(HotkeySettings settings, bool enabled)
    {
        Unregister();
        UndoUnavailable = enabled && !Register(UndoId, settings.UndoShortcut, HotkeySettings.UndoKey);
        PauseUnavailable = !Register(PauseId, settings.PauseShortcut, HotkeySettings.PauseKey);
    }

    private bool Register(int id, ModifierKeys modifiers, char key)
    {
        if (modifiers == ModifierKeys.None) return true;
        uint native = 0x4000; // MOD_NOREPEAT
        if (modifiers.HasFlag(ModifierKeys.Alt)) native |= 1;
        if (modifiers.HasFlag(ModifierKeys.Ctrl)) native |= 2;
        if (modifiers.HasFlag(ModifierKeys.Shift)) native |= 4;
        if (modifiers.HasFlag(ModifierKeys.Win)) native |= 8;
        return RegisterHotKey(_window.Handle, id, native, key);
    }

    private nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != 0x0312) return 0; // WM_HOTKEY
        handled = true;
        if (wParam == UndoId) _undo();
        else if (wParam == PauseId) _pause();
        return 0;
    }

    private void Unregister()
    {
        UnregisterHotKey(_window.Handle, UndoId);
        UnregisterHotKey(_window.Handle, PauseId);
    }

    public void Dispose()
    {
        Unregister();
        _window.Dispose();
    }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint window, int id);
}
