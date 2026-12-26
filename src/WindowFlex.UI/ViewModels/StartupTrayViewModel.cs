using System.IO;
using System.Diagnostics;
using WindowFlex.Core;
using WindowFlex.UI.Mvvm;
using WindowFlex.UI.Services;

namespace WindowFlex.UI.ViewModels;

public sealed class StartupTrayViewModel : ObservableObject, IDisposable
{
    private readonly AppSettings _settings;
    private readonly ISettingsStore _store;
    private readonly IAutoStartService _autoStart;
    private readonly IAppLog _log;
    private readonly Action _onSettingsChanged;
    private readonly Action<string>? _onError;
    private bool _runAtLogin;
    private bool _disposed;

    public IReadOnlyList<LocalizedOption<string>> LanguageOptions { get; }

    public RelayCommand OpenLogsFolderCommand { get; }

    public StartupTrayViewModel(
        AppSettings settings,
        ISettingsStore store,
        IAutoStartService autoStart,
        IAppLog log,
        Action onSettingsChanged,
        Action<string>? onError = null)
    {
        _settings = settings;
        _store = store;
        _autoStart = autoStart;
        _log = log;
        _onSettingsChanged = onSettingsChanged;
        _onError = onError;

        try
        {
            _runAtLogin = _autoStart.IsEnabled;
            _settings.Startup.RunAtLogin = _runAtLogin;
        }
        catch (Exception ex)
        {
            _log.Error("Could not read auto-start registry state.", ex);
            _runAtLogin = _settings.Startup.RunAtLogin;
        }

        LanguageOptions =
        [
            new LocalizedOption<string>("auto", "Lang_Auto"),
            new LocalizedOption<string>("en", "Lang_English"),
            new LocalizedOption<string>("tr", "Lang_Turkish"),
        ];

        OpenLogsFolderCommand = new RelayCommand(OpenLogsFolder);
        LocalizationService.LanguageChanged += OnLanguageChanged;
    }

    public bool RunAtLogin
    {
        get => _runAtLogin;
        set
        {
            if (_runAtLogin == value)
                return;

            try
            {
                _autoStart.SetEnabled(value);
                _runAtLogin = _autoStart.IsEnabled;
                _settings.Startup.RunAtLogin = _runAtLogin;
                OnPropertyChanged();
                _onSettingsChanged();
            }
            catch (Exception ex)
            {
                _log.Error("Failed to update auto-start registry value.", ex);
                _onError?.Invoke(LocalizationService.GetString("App_AutoStartError"));
                OnPropertyChanged();
            }
        }
    }

    public bool StartMinimizedToTray
    {
        get => _settings.Startup.StartMinimizedToTray;
        set
        {
            if (_settings.Startup.StartMinimizedToTray == value)
                return;

            _settings.Startup.StartMinimizedToTray = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public bool CloseToTray
    {
        get => _settings.Startup.CloseToTray;
        set
        {
            if (_settings.Startup.CloseToTray == value)
                return;

            _settings.Startup.CloseToTray = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public string Language
    {
        get => _settings.Language is "en" or "tr" ? _settings.Language : "auto";
        set
        {
            var normalized = value is "en" or "tr" ? value : "auto";
            if (string.Equals(_settings.Language, normalized, StringComparison.OrdinalIgnoreCase))
                return;

            _settings.Language = normalized;
            OnPropertyChanged();
            LocalizationService.ApplyLanguage(normalized);
            _onSettingsChanged();
        }
    }

    public bool DiagnosticLogging
    {
        get => _settings.DiagnosticLogging;
        set
        {
            if (_settings.DiagnosticLogging == value)
                return;

            _settings.DiagnosticLogging = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    private void OpenLogsFolder()
    {
        try
        {
            Directory.CreateDirectory(_store.LogDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = _store.LogDirectory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            _log.Error("Failed to open logs folder.", ex);
            _onError?.Invoke(LocalizationService.GetString("App_OpenLogsError"));
        }
    }

    private void OnLanguageChanged()
    {
        if (_disposed)
            return;

        foreach (var opt in LanguageOptions)
            opt.RefreshLocalization();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
    }
}
