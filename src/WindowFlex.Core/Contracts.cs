namespace WindowFlex.Core;

public readonly record struct PointI(int X, int Y);

/// <summary>Rectangle in physical screen pixels. Right and Bottom are exclusive, as in Win32 RECT.</summary>
public readonly record struct RectI(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public bool Contains(PointI p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom;
}

public enum GestureKind { Move, Resize }

public enum MouseButtonKind { Left, Right, Middle }

[Flags]
public enum ModifierKeys { None = 0, Alt = 1, Ctrl = 2, Shift = 4, Win = 8 }

[Flags]
public enum ResizeHandle { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

public enum DetectionMode
{
    /// <summary>WindowFlex never acts on this application.</summary>
    Disabled,
    /// <summary>Acts only where the point is proven safe. Unknown means refuse.</summary>
    SafeZones,
    /// <summary>Acts anywhere in the window. Must be enabled explicitly per application.</summary>
    Anywhere,
}

public enum MaximizedBehavior { Ignore, RestoreAndContinue }

public enum EngineState { Stopped, Paused, Running, Faulted }

public interface IAppLog
{
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? ex = null);
}

/// <summary>Why a gesture was accepted or refused. Shown in the dashboard for compatibility checks.</summary>
public sealed record GestureDecision(
    DateTime TimeUtc,
    GestureKind Kind,
    string ProcessName,
    bool Accepted,
    string Reason);

/// <summary>The only surface the UI uses to talk to the engine.</summary>
public interface IWindowFlexEngine : IDisposable
{
    EngineState State { get; }

    /// <summary>Installs the mouse hook on its own thread. Safe to call once.</summary>
    void Start();

    /// <summary>True: gestures are processed. False: hook passes everything through untouched.</summary>
    bool IsEnabled { get; set; }

    /// <summary>Puts the last moved, resized or maximized window back; repeated calls go further back. Ignored during a gesture. Any thread.</summary>
    void UndoLastGesture();

    /// <summary>Atomically replaces the active settings. Any thread.</summary>
    void ApplySettings(AppSettings settings);

    /// <summary>Raised on a background thread; UI must marshal.</summary>
    event Action<EngineState>? StateChanged;

    /// <summary>Raised on a background thread; UI must marshal.</summary>
    event Action<GestureDecision>? DecisionMade;
}

public interface ISettingsStore
{
    string SettingsPath { get; }
    string LogDirectory { get; }
    bool IsPortable { get; }

    /// <summary>Never throws: a missing or corrupt file gives defaults (a corrupt one is kept as .bak).</summary>
    AppSettings Load();

    /// <summary>Atomic write through a temp file.</summary>
    void Save(AppSettings settings);
}

public interface IAutoStartService
{
    bool IsEnabled { get; }
    void SetEnabled(bool enabled);
}
