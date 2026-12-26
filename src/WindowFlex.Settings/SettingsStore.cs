using System.Text.Json;
using System.Text.Json.Serialization;
using WindowFlex.Core;

namespace WindowFlex.Settings;

public sealed class SettingsStore : ISettingsStore
{
    public const string PortableMarker = "WindowFlex.portable";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IAppLog? _log;

    public string SettingsPath { get; }
    public string LogDirectory { get; }
    public bool IsPortable { get; }

    public SettingsStore(string exeDirectory, IAppLog? log = null)
        : this(exeDirectory,
               Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WindowFlex"),
               Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowFlex", "logs"),
               log)
    {
    }

    /// <summary>Paths are injectable so tests never touch the real profile.</summary>
    public SettingsStore(string exeDirectory, string roamingDirectory, string installedLogDirectory, IAppLog? log = null)
    {
        _log = log;
        var portable = File.Exists(Path.Combine(exeDirectory, PortableMarker)) && IsWritable(exeDirectory);
        IsPortable = portable;
        SettingsPath = Path.Combine(portable ? exeDirectory : roamingDirectory, "settings.json");
        LogDirectory = portable ? Path.Combine(exeDirectory, "logs") : installedLogDirectory;
    }

    public AppSettings Load()
    {
        if (!File.Exists(SettingsPath))
            return new AppSettings();

        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), JsonOptions);
            if (settings is null)
                return new AppSettings();
            return Normalize(settings);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _log?.Error("Settings could not be read; defaults are in use.", ex);
            TryKeepCorruptCopy();
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        var temp = SettingsPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(temp, SettingsPath, overwrite: true);
    }

    /// <summary>Repairs out-of-range values from hand-edited files. JSON "Profiles" replaces the defaults entirely.</summary>
    internal static AppSettings Normalize(AppSettings s)
    {
        s.Hotkeys ??= new();
        s.Motion ??= new();
        s.Snap ??= new();
        s.Feedback ??= new();
        // Version 1 saved Ignore as its default, so it says nothing about what the user wanted.
        if (s.SchemaVersion < 2 && s.Motion.Maximized == MaximizedBehavior.Ignore)
            s.Motion.Maximized = MaximizedBehavior.RestoreAndContinue;
        s.SchemaVersion = AppSettings.CurrentSchemaVersion;
        s.Detection ??= new();
        s.Startup ??= new();
        s.Profiles ??= new();

        s.Motion.UpdateRateHz = Math.Clamp(s.Motion.UpdateRateHz, 30, 240);
        s.Motion.Sensitivity = double.IsFinite(s.Motion.Sensitivity) ? Math.Clamp(s.Motion.Sensitivity, 0.25, 3.0) : 1.0;
        s.Motion.MinVisibleDip = Math.Clamp(s.Motion.MinVisibleDip, 8, 400);
        s.Motion.MinWidthDip = Math.Clamp(s.Motion.MinWidthDip, 40, 2000);
        s.Motion.MinHeightDip = Math.Clamp(s.Motion.MinHeightDip, 30, 2000);
        s.Snap.SnapDistanceDip = Math.Clamp(s.Snap.SnapDistanceDip, 4, 40);
        s.Detection.NcHitTestTimeoutMs = Math.Clamp(s.Detection.NcHitTestTimeoutMs, 5, 100);
        s.Detection.UiaTimeoutMs = Math.Clamp(s.Detection.UiaTimeoutMs, 10, 150);
        if (s.Hotkeys.Modifiers == ModifierKeys.None)
            s.Hotkeys.Modifiers = ModifierKeys.Alt;
        if (s.Hotkeys.MoveButton == s.Hotkeys.ResizeButton)
            s.Hotkeys = new HotkeySettings { Modifiers = s.Hotkeys.Modifiers };
        // Anything else, such as Shift alone, would take a plain letter away from every application.
        if (!HotkeySettings.ShortcutModifiers.Contains(s.Hotkeys.UndoShortcut))
            s.Hotkeys.UndoShortcut = ModifierKeys.Win | ModifierKeys.Alt;
        if (!HotkeySettings.ShortcutModifiers.Contains(s.Hotkeys.PauseShortcut))
            s.Hotkeys.PauseShortcut = ModifierKeys.Win | ModifierKeys.Alt;
        if (s.Language is not ("auto" or "en" or "tr"))
            s.Language = "auto";

        foreach (var profile in s.Profiles)
        {
            profile.ProcessName = (profile.ProcessName ?? "").Trim().ToLowerInvariant();
            profile.SafeZones ??= new();
        }
        s.Profiles = s.Profiles.Where(p => p.ProcessName.Length > 0)
                               .GroupBy(p => p.ProcessName).Select(g => g.Last()).ToList();
        return s;
    }

    private void TryKeepCorruptCopy()
    {
        try
        {
            File.Copy(SettingsPath, SettingsPath + ".bak", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Warn("Could not keep a copy of the corrupt settings: " + ex.Message);
        }
    }

    private static bool IsWritable(string directory)
    {
        try
        {
            var probe = Path.Combine(directory, ".wf-write-probe-" + Environment.ProcessId);
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
