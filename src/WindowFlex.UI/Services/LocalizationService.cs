using System.Globalization;
using WindowFlex.Core;

namespace WindowFlex.UI.Services;

public static class LocalizationService
{
    private static System.Windows.ResourceDictionary? _activeDictionary;
    private static string _currentLanguageCode = "en";

    public static event Action? LanguageChanged;

    public static string CurrentLanguageCode => _currentLanguageCode;

    public static string ResolveLanguageCode(string? languageSetting)
    {
        if (string.Equals(languageSetting, "tr", StringComparison.OrdinalIgnoreCase))
            return "tr";
        if (string.Equals(languageSetting, "en", StringComparison.OrdinalIgnoreCase))
            return "en";

        var uiIso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return string.Equals(uiIso, "tr", StringComparison.OrdinalIgnoreCase) ? "tr" : "en";
    }

    public static void ApplyLanguage(string? languageSetting)
    {
        var code = ResolveLanguageCode(languageSetting);
        var uri = new Uri($"pack://application:,,,/Resources/Strings.{code}.xaml", UriKind.Absolute);
        var dict = new System.Windows.ResourceDictionary { Source = uri };

        _activeDictionary = dict;
        _currentLanguageCode = code;

        var app = System.Windows.Application.Current;
        if (app is not null)
        {
            var merged = app.Resources.MergedDictionaries;
            var existingIndex = -1;
            for (var i = 0; i < merged.Count; i++)
            {
                var source = merged[i].Source?.OriginalString;
                if (source is not null && source.Contains("Resources/Strings.", StringComparison.OrdinalIgnoreCase))
                {
                    existingIndex = i;
                    break;
                }
            }

            if (existingIndex >= 0)
                merged[existingIndex] = dict;
            else
                merged.Insert(0, dict);
        }

        LanguageChanged?.Invoke();
    }

    public static string GetString(string key)
    {
        var app = System.Windows.Application.Current;
        if (app?.TryFindResource(key) is string fromApp)
            return fromApp;

        if (_activeDictionary is not null && _activeDictionary.Contains(key) && _activeDictionary[key] is string fromDict)
            return fromDict;

        return key;
    }

    public static string FormatEngineState(EngineState state) => state switch
    {
        EngineState.Running => GetString("State_Running"),
        EngineState.Paused => GetString("State_Paused"),
        EngineState.Faulted => GetString("State_Faulted"),
        _ => GetString("State_Stopped"),
    };

    public static string FormatGestureKind(GestureKind kind) => kind switch
    {
        GestureKind.Move => GetString("Gesture_Move"),
        GestureKind.Resize => GetString("Gesture_Resize"),
        _ => kind.ToString(),
    };

    public static string FormatMouseButton(MouseButtonKind button) => button switch
    {
        MouseButtonKind.Left => GetString("MouseButton_Left"),
        MouseButtonKind.Right => GetString("MouseButton_Right"),
        MouseButtonKind.Middle => GetString("MouseButton_Middle"),
        _ => button.ToString(),
    };

    public static string FormatModifiers(WindowFlex.Core.ModifierKeys modifiers)
    {
        var parts = new List<string>(4);
        if (modifiers.HasFlag(WindowFlex.Core.ModifierKeys.Ctrl))
            parts.Add(GetString("Hotkeys_ModCtrl"));
        if (modifiers.HasFlag(WindowFlex.Core.ModifierKeys.Alt))
            parts.Add(GetString("Hotkeys_ModAlt"));
        if (modifiers.HasFlag(WindowFlex.Core.ModifierKeys.Shift))
            parts.Add(GetString("Hotkeys_ModShift"));
        if (modifiers.HasFlag(WindowFlex.Core.ModifierKeys.Win))
            parts.Add(GetString("Hotkeys_ModWin"));
        return string.Join(" + ", parts);
    }

    public static string FormatHotkeyCombo(WindowFlex.Core.ModifierKeys modifiers, MouseButtonKind button)
    {
        var modText = FormatModifiers(modifiers);
        var btnText = FormatMouseButton(button);
        return string.IsNullOrEmpty(modText) ? btnText : $"{modText} + {btnText}";
    }

    public static string FormatShortcut(WindowFlex.Core.ModifierKeys modifiers, char key) => $"{FormatModifiers(modifiers)} + {key}";

    public static string FormatDetectionMode(DetectionMode mode) => mode switch
    {
        DetectionMode.Disabled => GetString("DetectionMode_Disabled"),
        DetectionMode.SafeZones => GetString("DetectionMode_SafeZones"),
        DetectionMode.Anywhere => GetString("DetectionMode_Anywhere"),
        _ => mode.ToString(),
    };

    public static string FormatMaximizedBehavior(MaximizedBehavior behavior) => behavior switch
    {
        MaximizedBehavior.Ignore => GetString("Maximized_Ignore"),
        MaximizedBehavior.RestoreAndContinue => GetString("Maximized_RestoreAndContinue"),
        _ => behavior.ToString(),
    };

    public static string FormatZoneEdge(ZoneEdge edge) => edge switch
    {
        ZoneEdge.Top => GetString("ZoneEdge_Top"),
        ZoneEdge.Bottom => GetString("ZoneEdge_Bottom"),
        ZoneEdge.Left => GetString("ZoneEdge_Left"),
        ZoneEdge.Right => GetString("ZoneEdge_Right"),
        _ => edge.ToString(),
    };
}
