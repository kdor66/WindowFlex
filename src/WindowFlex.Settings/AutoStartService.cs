using Microsoft.Win32;
using WindowFlex.Core;

namespace WindowFlex.Settings;

public sealed class AutoStartService : IAutoStartService
{
    public const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "WindowFlex";

    private readonly string _exePath;
    private readonly string _runKeyPath;

    public AutoStartService(string exePath, string runKeyPath = DefaultRunKeyPath)
    {
        _exePath = exePath;
        _runKeyPath = runKeyPath;
    }

    public string CommandLine => $"\"{_exePath}\" --tray";

    /// <summary>True only when the entry points at this EXE, so a moved portable copy shows as off.</summary>
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: false);
            return string.Equals(key?.GetValue(ValueName) as string, CommandLine, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_runKeyPath, writable: true);
        if (enabled)
            key.SetValue(ValueName, CommandLine, RegistryValueKind.String);
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
