namespace WindowFlex.Core;

public static class ProfileResolver
{
    public static AppProfile Resolve(AppSettings settings, string processName)
    {
        var profile = settings.Profiles.LastOrDefault(p => string.Equals(p.ProcessName, processName, StringComparison.OrdinalIgnoreCase))?.Clone()
            ?? new AppProfile { ProcessName = processName.ToLowerInvariant(), Mode = settings.Detection.DefaultMode };
        // Disabled is how a user keeps an application out of the global switch.
        if (settings.Detection.AnywhereInAllApps && profile.Mode != DetectionMode.Disabled)
            profile.Mode = DetectionMode.Anywhere;
        return profile;
    }
}
