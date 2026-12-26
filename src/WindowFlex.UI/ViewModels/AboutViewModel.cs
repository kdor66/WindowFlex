using System.Reflection;
using WindowFlex.Core;
using WindowFlex.UI.Mvvm;
using WindowFlex.UI.Services;

namespace WindowFlex.UI.ViewModels;

public sealed class AboutViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsStore _store;
    private bool _disposed;

    public string Version { get; }
    public string SettingsPath => _store.SettingsPath;
    public string LogDirectory => _store.LogDirectory;
    public bool IsPortable => _store.IsPortable;

    public string DeploymentModeText => _store.IsPortable
        ? LocalizationService.GetString("About_ModePortable")
        : LocalizationService.GetString("About_ModeInstalled");

    public AboutViewModel(ISettingsStore store)
    {
        _store = store;

        var asm = typeof(AboutViewModel).Assembly;
        var infoVersion = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVersion))
        {
            var plusIdx = infoVersion.IndexOf('+');
            Version = plusIdx > 0 ? infoVersion[..plusIdx] : infoVersion;
        }
        else
        {
            Version = asm.GetName().Version?.ToString(3) ?? "1.0.0";
        }

        LocalizationService.LanguageChanged += OnLanguageChanged;
    }

    private void OnLanguageChanged()
    {
        if (_disposed)
            return;

        OnPropertyChanged(nameof(DeploymentModeText));
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
    }
}
