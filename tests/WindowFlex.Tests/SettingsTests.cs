using System.IO;
using Microsoft.Win32;
using WindowFlex.Core;
using WindowFlex.Settings;
using Xunit;

namespace WindowFlex.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "WindowFlexTests-" + Guid.NewGuid().ToString("N"));
    public SettingsTests() => Directory.CreateDirectory(_root);
    private SettingsStore Store() => new(_root, Path.Combine(_root, "roaming"), Path.Combine(_root, "logs"));

    [Fact]
    public void MissingFileUsesDefaultsAndInstalledPaths()
    {
        var store = Store();
        var settings = store.Load();
        Assert.True(settings.Enabled);
        Assert.Equal(90, settings.Motion.UpdateRateHz);
        Assert.Equal(ModifierKeys.Alt, settings.Hotkeys.Modifiers);
        Assert.Equal(DefaultProfiles.Create().Select(p => p.ProcessName), settings.Profiles.Select(p => p.ProcessName));
        Assert.False(store.IsPortable);
        Assert.Equal(Path.Combine(_root, "roaming", "settings.json"), store.SettingsPath);
        Assert.Equal(Path.Combine(_root, "logs"), store.LogDirectory);
    }

    [Fact]
    public void Version1IgnoreBecomesRestoreAndOtherSettingsStay()
    {
        var store = Store();
        Directory.CreateDirectory(Path.GetDirectoryName(store.SettingsPath)!);
        File.WriteAllText(store.SettingsPath, """{ "SchemaVersion": 1, "Motion": { "Maximized": "Ignore", "UpdateRateHz": 120 }, "Detection": { "AnywhereInAllApps": true } }""");
        var settings = store.Load();
        Assert.Equal(MaximizedBehavior.RestoreAndContinue, settings.Motion.Maximized);
        Assert.Equal(120, settings.Motion.UpdateRateHz);
        Assert.True(settings.Detection.AnywhereInAllApps);
        Assert.Equal(AppSettings.CurrentSchemaVersion, settings.SchemaVersion);
    }

    [Fact]
    public void Version2KeepsAnExplicitIgnore()
    {
        var store = Store();
        var saved = new AppSettings();
        saved.Motion.Maximized = MaximizedBehavior.Ignore;
        store.Save(saved);
        Assert.Equal(MaximizedBehavior.Ignore, store.Load().Motion.Maximized);
    }

    [Fact]
    public void RoundTripAndAtomicReplacement()
    {
        var store = Store();
        store.Save(new());
        var expected = new AppSettings { Enabled = false, Language = "tr", DiagnosticLogging = true, Profiles = [new() { ProcessName = "test.exe", Mode = DetectionMode.Anywhere, SafeZones = [new(ZoneEdge.Top, 25)], AllowBlankListArea = true }] };
        expected.Motion.Sensitivity = 1.75;
        expected.Motion.Maximized = MaximizedBehavior.RestoreAndContinue;
        expected.Startup.RunAtLogin = true;
        store.Save(expected);
        var actual = store.Load();
        Assert.False(actual.Enabled);
        Assert.Equal("tr", actual.Language);
        Assert.True(actual.DiagnosticLogging);
        Assert.Equal(1.75, actual.Motion.Sensitivity);
        Assert.Equal(MaximizedBehavior.RestoreAndContinue, actual.Motion.Maximized);
        Assert.True(actual.Startup.RunAtLogin);
        var profile = Assert.Single(actual.Profiles);
        Assert.Equal("test.exe", profile.ProcessName);
        Assert.Equal(DetectionMode.Anywhere, profile.Mode);
        Assert.True(profile.AllowBlankListArea);
        Assert.Equal(new SafeZone(ZoneEdge.Top, 25), Assert.Single(profile.SafeZones));
        Assert.False(File.Exists(store.SettingsPath + ".tmp"));
    }

    [Fact]
    public void CorruptFilePreservesExactBackup()
    {
        var store = Store();
        Directory.CreateDirectory(Path.GetDirectoryName(store.SettingsPath)!);
        File.WriteAllText(store.SettingsPath, "{broken json");
        Assert.True(store.Load().Enabled);
        Assert.Equal("{broken json", File.ReadAllText(store.SettingsPath + ".bak"));
    }

    [Fact]
    public void HandEditedSettingsAreNormalized()
    {
        var store = Store();
        Directory.CreateDirectory(Path.GetDirectoryName(store.SettingsPath)!);
        File.WriteAllText(store.SettingsPath, """
            {"Language":"bad","Hotkeys":{"Modifiers":"None","MoveButton":"Left","ResizeButton":"Left"},
             "Motion":{"UpdateRateHz":999,"Sensitivity":0,"MinVisibleDip":0,"MinWidthDip":0,"MinHeightDip":9999},
             "Detection":{"NcHitTestTimeoutMs":0,"UiaTimeoutMs":999},"Startup":null,
             "Profiles":[{"ProcessName":" APP.EXE ","Mode":"Disabled"},{"ProcessName":"app.exe","Mode":"Anywhere","SafeZones":null},{"ProcessName":" "}]}
            """);
        var s = store.Load();
        Assert.Equal("auto", s.Language);
        Assert.Equal(ModifierKeys.Alt, s.Hotkeys.Modifiers);
        Assert.NotEqual(s.Hotkeys.MoveButton, s.Hotkeys.ResizeButton);
        Assert.Equal(240, s.Motion.UpdateRateHz);
        Assert.Equal(.25, s.Motion.Sensitivity);
        Assert.Equal(8, s.Motion.MinVisibleDip);
        Assert.Equal(40, s.Motion.MinWidthDip);
        Assert.Equal(2000, s.Motion.MinHeightDip);
        Assert.Equal(5, s.Detection.NcHitTestTimeoutMs);
        Assert.Equal(150, s.Detection.UiaTimeoutMs);
        Assert.NotNull(s.Startup);
        Assert.Equal("app.exe", Assert.Single(s.Profiles).ProcessName);
        Assert.Equal(DetectionMode.Anywhere, s.Profiles[0].Mode);
        Assert.Empty(s.Profiles[0].SafeZones);
    }

    [Fact]
    public void NullSectionsAndEmptyProfilesDoNotRestoreDefaultProfiles()
    {
        var store = Store();
        Directory.CreateDirectory(Path.GetDirectoryName(store.SettingsPath)!);
        File.WriteAllText(store.SettingsPath, """{"Hotkeys":null,"Motion":null,"Detection":null,"Startup":null,"Profiles":null}""");
        var s = store.Load();
        Assert.NotNull(s.Motion);
        Assert.NotNull(s.Hotkeys);
        Assert.NotNull(s.Detection);
        Assert.NotNull(s.Startup);
        Assert.Empty(s.Profiles);
    }

    [Fact]
    public void PortableMarkerRedirectsSettingsAndLogs()
    {
        File.WriteAllText(Path.Combine(_root, SettingsStore.PortableMarker), "");
        var store = Store();
        Assert.True(store.IsPortable);
        Assert.Equal(Path.Combine(_root, "settings.json"), store.SettingsPath);
        Assert.Equal(Path.Combine(_root, "logs"), store.LogDirectory);
        store.Save(new());
        Assert.True(File.Exists(store.SettingsPath));
    }

    [Fact]
    public void AutoStartUsesOnlyThrowawayHkcuKeyAndMatchesExecutable()
    {
        string keyPath = @"Software\WindowFlex.Tests\" + Guid.NewGuid().ToString("N");
        try
        {
            var service = new AutoStartService(@"C:\Test Folder\WindowFlex.exe", keyPath);
            Assert.False(service.IsEnabled);
            service.SetEnabled(true);
            Assert.True(service.IsEnabled);
            using (var key = Registry.CurrentUser.OpenSubKey(keyPath))
                Assert.Equal("\"C:\\Test Folder\\WindowFlex.exe\" --tray", key!.GetValue("WindowFlex"));
            Assert.False(new AutoStartService(@"C:\Other\WindowFlex.exe", keyPath).IsEnabled);
            service.SetEnabled(false);
            service.SetEnabled(false);
            Assert.False(service.IsEnabled);
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false); }
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
