namespace WindowFlex.Core;

public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 2;
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public bool Enabled { get; set; } = true;

    /// <summary>"auto", "en" or "tr".</summary>
    public string Language { get; set; } = "auto";

    public HotkeySettings Hotkeys { get; set; } = new();
    public MotionSettings Motion { get; set; } = new();
    public DetectionSettings Detection { get; set; } = new();
    public StartupSettings Startup { get; set; } = new();
    public SnapSettings Snap { get; set; } = new();
    public FeedbackSettings Feedback { get; set; } = new();
    public List<AppProfile> Profiles { get; set; } = DefaultProfiles.Create();
    public bool DiagnosticLogging { get; set; }

    public AppSettings Clone()
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.Hotkeys = (HotkeySettings)Hotkeys.ShallowCopy();
        copy.Motion = (MotionSettings)Motion.ShallowCopy();
        copy.Detection = (DetectionSettings)Detection.ShallowCopy();
        copy.Startup = (StartupSettings)Startup.ShallowCopy();
        copy.Snap = (SnapSettings)Snap.ShallowCopy();
        copy.Feedback = (FeedbackSettings)Feedback.ShallowCopy();
        copy.Profiles = Profiles.Select(p => p.Clone()).ToList();
        return copy;
    }
}

public sealed class HotkeySettings
{
    /// <summary>The held modifiers must match exactly, so AltGr (Ctrl+Alt) never triggers the default.</summary>
    public ModifierKeys Modifiers { get; set; } = ModifierKeys.Alt;
    public MouseButtonKind ResizeButton { get; set; } = MouseButtonKind.Left;
    public MouseButtonKind MoveButton { get; set; } = MouseButtonKind.Right;

    /// <summary>Double-clicking the move gesture maximizes the window, or restores it when it is maximized.</summary>
    public bool DoubleClickMaximize { get; set; } = true;

    public const char UndoKey = 'Z', PauseKey = 'P';

    /// <summary>Modifier sets offered for the global shortcuts. None switches a shortcut off.</summary>
    public static readonly IReadOnlyList<ModifierKeys> ShortcutModifiers =
    [
        ModifierKeys.Win | ModifierKeys.Alt,
        ModifierKeys.Ctrl | ModifierKeys.Alt | ModifierKeys.Shift,
        ModifierKeys.Ctrl | ModifierKeys.Alt,
        ModifierKeys.None,
    ];

    /// <summary>With UndoKey: puts the last moved or resized window back.</summary>
    public ModifierKeys UndoShortcut { get; set; } = ModifierKeys.Win | ModifierKeys.Alt;

    /// <summary>With PauseKey: pauses and resumes WindowFlex.</summary>
    public ModifierKeys PauseShortcut { get; set; } = ModifierKeys.Win | ModifierKeys.Alt;
    internal object ShallowCopy() => MemberwiseClone();
}

public sealed class MotionSettings
{
    /// <summary>Upper bound on SetWindowPos calls per second. Range 30-240.</summary>
    public int UpdateRateHz { get; set; } = 90;

    /// <summary>Multiplier on mouse delta. Range 0.25-3.0.</summary>
    public double Sensitivity { get; set; } = 1.0;

    /// <summary>Resize from centre, symmetrically, when grabbing the middle third of the window.</summary>
    public bool CenterCellResizesSymmetrically { get; set; }

    /// <summary>Resized edges stop at the work-area boundary.</summary>
    public bool ClampResizeToWorkArea { get; set; } = true;

    /// <summary>Pixels (at 96 DPI) of a moved window that must stay on some work area.</summary>
    public int MinVisibleDip { get; set; } = 48;

    /// <summary>Absolute floor at 96 DPI; the window's own larger minimum always wins.</summary>
    public int MinWidthDip { get; set; } = 120;
    public int MinHeightDip { get; set; } = 60;

    /// <summary>Like dragging a maximized title bar in Windows: the window restores and follows the cursor.</summary>
    public MaximizedBehavior Maximized { get; set; } = MaximizedBehavior.RestoreAndContinue;
    public bool BringToFront { get; set; } = true;
    internal object ShallowCopy() => MemberwiseClone();
}

public sealed class DetectionSettings
{
    /// <summary>Applied to any process with no profile.</summary>
    public DetectionMode DefaultMode { get; set; } = DetectionMode.SafeZones;

    /// <summary>Treats every application as Anywhere. Profiles set to Disabled stay excluded.</summary>
    public bool AnywhereInAllApps { get; set; }
    public int NcHitTestTimeoutMs { get; set; } = 25;
    public int UiaTimeoutMs { get; set; } = 60;
    internal object ShallowCopy() => MemberwiseClone();
}

public sealed class SnapSettings
{
    /// <summary>Edges snap to work-area edges, and to other windows when SnapToWindows is on. Shift held during a drag bypasses it.</summary>
    public bool EdgeSnapping { get; set; } = true;
    public bool SnapToWindows { get; set; } = true;

    /// <summary>At 96 DPI. Range 4-40.</summary>
    public int SnapDistanceDip { get; set; } = 10;

    /// <summary>Releasing a move at a screen edge gives half screen, at a corner a quarter, at the top edge maximized.</summary>
    public bool EdgeZones { get; set; } = true;
    internal object ShallowCopy() => MemberwiseClone();
}

public sealed class FeedbackSettings
{
    /// <summary>The cursor shows the move or resize arrow while a gesture runs.</summary>
    public bool ChangeCursor { get; set; } = true;

    /// <summary>A label next to the cursor shows the window size while resizing.</summary>
    public bool ShowSizeLabel { get; set; } = true;
    internal object ShallowCopy() => MemberwiseClone();
}

public sealed class StartupSettings
{
    public bool RunAtLogin { get; set; }
    public bool StartMinimizedToTray { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    internal object ShallowCopy() => MemberwiseClone();
}

public enum ZoneEdge { Top, Bottom, Left, Right }

/// <summary>User-defined safe band along one window edge, thickness at 96 DPI.</summary>
public sealed record SafeZone(ZoneEdge Edge, int ThicknessDip);

public sealed class AppProfile
{
    /// <summary>Executable name, lower-case, without path. Example "explorer.exe".</summary>
    public string ProcessName { get; set; } = "";
    public DetectionMode Mode { get; set; } = DetectionMode.SafeZones;

    /// <summary>Treat the empty area of a List or Tree (no item at the point) as safe.</summary>
    public bool AllowBlankListArea { get; set; }

    public List<SafeZone> SafeZones { get; set; } = new();

    public AppProfile Clone()
    {
        var copy = (AppProfile)MemberwiseClone();
        copy.SafeZones = SafeZones.ToList();
        return copy;
    }
}

public static class DefaultProfiles
{
    public static List<AppProfile> Create() =>
    [
        new() { ProcessName = "explorer.exe", Mode = DetectionMode.SafeZones, AllowBlankListArea = true },
        new() { ProcessName = "chrome.exe", Mode = DetectionMode.SafeZones },
        new() { ProcessName = "msedge.exe", Mode = DetectionMode.SafeZones },
        // VS Code reports HTCLIENT across its whole title row, so only a zone can make that row draggable.
        new() { ProcessName = "code.exe", Mode = DetectionMode.SafeZones, SafeZones = [new SafeZone(ZoneEdge.Top, 30)] },
        new() { ProcessName = "notepad.exe", Mode = DetectionMode.SafeZones },
        new() { ProcessName = "winword.exe", Mode = DetectionMode.SafeZones },
        new() { ProcessName = "excel.exe", Mode = DetectionMode.SafeZones },
        new() { ProcessName = "powerpnt.exe", Mode = DetectionMode.SafeZones },
        new() { ProcessName = "siemens.automation.portal.exe", Mode = DetectionMode.SafeZones },
    ];
}
