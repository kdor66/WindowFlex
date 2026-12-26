using System.Collections.ObjectModel;
using System.Diagnostics;
using WindowFlex.Core;
using WindowFlex.UI.Mvvm;
using WindowFlex.UI.Services;

namespace WindowFlex.UI.ViewModels;

public sealed class RunningProcessItem
{
    public string ProcessName { get; }
    public string WindowTitle { get; }
    public string DisplayText => string.IsNullOrWhiteSpace(WindowTitle)
        ? ProcessName
        : $"{ProcessName} — {WindowTitle}";

    public RunningProcessItem(string processName, string windowTitle)
    {
        ProcessName = processName;
        WindowTitle = windowTitle;
    }
}

public sealed class SafeZoneItemViewModel : ObservableObject
{
    private readonly Action _onModified;
    private ZoneEdge _edge;
    private int _thicknessDip;

    public IReadOnlyList<LocalizedOption<ZoneEdge>> EdgeOptions { get; }
    public RelayCommand RemoveCommand { get; }

    public SafeZoneItemViewModel(
        SafeZone zone,
        IReadOnlyList<LocalizedOption<ZoneEdge>> edgeOptions,
        Action onModified,
        Action<SafeZoneItemViewModel> onRemove)
    {
        _edge = zone.Edge;
        _thicknessDip = Math.Clamp(zone.ThicknessDip, 1, 1000);
        EdgeOptions = edgeOptions;
        _onModified = onModified;
        RemoveCommand = new RelayCommand(() => onRemove(this));
    }

    public ZoneEdge Edge
    {
        get => _edge;
        set
        {
            if (SetProperty(ref _edge, value))
                _onModified();
        }
    }

    public int ThicknessDip
    {
        get => _thicknessDip;
        set
        {
            var clamped = Math.Clamp(value, 1, 1000);
            if (SetProperty(ref _thicknessDip, clamped))
                _onModified();
        }
    }

    public SafeZone ToModel() => new(_edge, _thicknessDip);
}

public sealed class AppProfileViewModel : ObservableObject
{
    private readonly Action _onSettingsChanged;
    private readonly IReadOnlyList<LocalizedOption<ZoneEdge>> _edgeOptions;
    private ZoneEdge _newZoneEdge = ZoneEdge.Top;
    private int _newZoneThicknessDip = 32;

    public AppProfile Model { get; }

    public ObservableCollection<SafeZoneItemViewModel> SafeZones { get; } = new();

    public RelayCommand AddSafeZoneCommand { get; }

    public AppProfileViewModel(
        AppProfile model,
        IReadOnlyList<LocalizedOption<ZoneEdge>> edgeOptions,
        Action onSettingsChanged)
    {
        Model = model;
        _edgeOptions = edgeOptions;
        _onSettingsChanged = onSettingsChanged;

        foreach (var zone in model.SafeZones)
            SafeZones.Add(new SafeZoneItemViewModel(zone, _edgeOptions, OnZonesModified, RemoveSafeZone));

        AddSafeZoneCommand = new RelayCommand(AddSafeZone);
    }

    public string ProcessName => Model.ProcessName;

    public DetectionMode Mode
    {
        get => Model.Mode;
        set
        {
            if (Model.Mode == value)
                return;

            Model.Mode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ModeText));
            OnPropertyChanged(nameof(IsAnywhereMode));
            _onSettingsChanged();
        }
    }

    public string ModeText => LocalizationService.FormatDetectionMode(Model.Mode);

    public bool IsAnywhereMode => Model.Mode == DetectionMode.Anywhere;

    public bool AllowBlankListArea
    {
        get => Model.AllowBlankListArea;
        set
        {
            if (Model.AllowBlankListArea == value)
                return;

            Model.AllowBlankListArea = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public ZoneEdge NewZoneEdge
    {
        get => _newZoneEdge;
        set => SetProperty(ref _newZoneEdge, value);
    }

    public int NewZoneThicknessDip
    {
        get => _newZoneThicknessDip;
        set => SetProperty(ref _newZoneThicknessDip, Math.Clamp(value, 1, 1000));
    }

    public bool HasNoSafeZones => SafeZones.Count == 0;

    private void AddSafeZone()
    {
        var zone = new SafeZone(_newZoneEdge, Math.Clamp(_newZoneThicknessDip, 1, 1000));
        SafeZones.Add(new SafeZoneItemViewModel(zone, _edgeOptions, OnZonesModified, RemoveSafeZone));
        OnZonesModified();
    }

    private void RemoveSafeZone(SafeZoneItemViewModel item)
    {
        if (SafeZones.Remove(item))
            OnZonesModified();
    }

    private void OnZonesModified()
    {
        Model.SafeZones = SafeZones.Select(z => z.ToModel()).ToList();
        OnPropertyChanged(nameof(HasNoSafeZones));
        _onSettingsChanged();
    }

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(ModeText));
    }
}

public sealed class AppExceptionsViewModel : ObservableObject, IDisposable
{
    private readonly AppSettings _settings;
    private readonly Action _onSettingsChanged;
    private AppProfileViewModel? _selectedProfile;
    private string _newProcessName = string.Empty;
    private RunningProcessItem? _selectedRunningProcess;
    private bool _disposed;

    public IReadOnlyList<LocalizedOption<DetectionMode>> DetectionModeOptions { get; }
    public IReadOnlyList<LocalizedOption<ZoneEdge>> ZoneEdgeOptions { get; }

    public ObservableCollection<AppProfileViewModel> Profiles { get; } = new();
    public ObservableCollection<RunningProcessItem> RunningProcesses { get; } = new();

    public RelayCommand AddTypedProcessCommand { get; }
    public RelayCommand RefreshRunningProcessesCommand { get; }
    public RelayCommand AddRunningProcessCommand { get; }
    public RelayCommand RemoveSelectedProfileCommand { get; }

    public AppExceptionsViewModel(AppSettings settings, Action onSettingsChanged)
    {
        _settings = settings;
        _onSettingsChanged = onSettingsChanged;

        DetectionModeOptions =
        [
            new LocalizedOption<DetectionMode>(DetectionMode.Disabled, "DetectionMode_Disabled"),
            new LocalizedOption<DetectionMode>(DetectionMode.SafeZones, "DetectionMode_SafeZones"),
            new LocalizedOption<DetectionMode>(DetectionMode.Anywhere, "DetectionMode_Anywhere"),
        ];

        ZoneEdgeOptions =
        [
            new LocalizedOption<ZoneEdge>(ZoneEdge.Top, "ZoneEdge_Top"),
            new LocalizedOption<ZoneEdge>(ZoneEdge.Bottom, "ZoneEdge_Bottom"),
            new LocalizedOption<ZoneEdge>(ZoneEdge.Left, "ZoneEdge_Left"),
            new LocalizedOption<ZoneEdge>(ZoneEdge.Right, "ZoneEdge_Right"),
        ];

        foreach (var profile in _settings.Profiles)
            Profiles.Add(new AppProfileViewModel(profile, ZoneEdgeOptions, _onSettingsChanged));

        _selectedProfile = Profiles.FirstOrDefault();

        AddTypedProcessCommand = new RelayCommand(AddTypedProcess, () => !string.IsNullOrWhiteSpace(_newProcessName));
        RefreshRunningProcessesCommand = new RelayCommand(RefreshRunningProcesses);
        AddRunningProcessCommand = new RelayCommand(AddSelectedRunningProcess, () => _selectedRunningProcess is not null);
        RemoveSelectedProfileCommand = new RelayCommand(RemoveSelectedProfile, () => _selectedProfile is not null);

        RefreshRunningProcesses();
        LocalizationService.LanguageChanged += OnLanguageChanged;
    }

    public DetectionMode DefaultMode
    {
        get => _settings.Detection.DefaultMode;
        set
        {
            if (_settings.Detection.DefaultMode == value)
                return;

            _settings.Detection.DefaultMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDefaultModeAnywhere));
            _onSettingsChanged();
        }
    }

    public bool IsDefaultModeAnywhere => _settings.Detection.DefaultMode == DetectionMode.Anywhere;

    public bool AnywhereInAllApps
    {
        get => _settings.Detection.AnywhereInAllApps;
        set
        {
            if (_settings.Detection.AnywhereInAllApps == value)
                return;

            _settings.Detection.AnywhereInAllApps = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public AppProfileViewModel? SelectedProfile
    {
        get => _selectedProfile;
        set
        {
            if (SetProperty(ref _selectedProfile, value))
            {
                OnPropertyChanged(nameof(HasSelectedProfile));
                OnPropertyChanged(nameof(HasNoSelectedProfile));
                RemoveSelectedProfileCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSelectedProfile => _selectedProfile is not null;
    public bool HasNoSelectedProfile => _selectedProfile is null;

    public string NewProcessName
    {
        get => _newProcessName;
        set
        {
            if (SetProperty(ref _newProcessName, value))
                AddTypedProcessCommand.RaiseCanExecuteChanged();
        }
    }

    public RunningProcessItem? SelectedRunningProcess
    {
        get => _selectedRunningProcess;
        set
        {
            if (SetProperty(ref _selectedRunningProcess, value))
                AddRunningProcessCommand.RaiseCanExecuteChanged();
        }
    }

    private void AddTypedProcess()
    {
        var normalized = NormalizeProcessName(_newProcessName);
        if (string.IsNullOrEmpty(normalized))
            return;

        AddOrSelectProfile(normalized);
        NewProcessName = string.Empty;
    }

    private void AddSelectedRunningProcess()
    {
        if (_selectedRunningProcess is null)
            return;

        var normalized = NormalizeProcessName(_selectedRunningProcess.ProcessName);
        if (!string.IsNullOrEmpty(normalized))
            AddOrSelectProfile(normalized);
    }

    private void AddOrSelectProfile(string normalizedName)
    {
        var existing = Profiles.FirstOrDefault(p =>
            string.Equals(p.ProcessName, normalizedName, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            SelectedProfile = existing;
            return;
        }

        var model = new AppProfile
        {
            ProcessName = normalizedName,
            Mode = DetectionMode.SafeZones,
        };
        _settings.Profiles.Add(model);

        var vm = new AppProfileViewModel(model, ZoneEdgeOptions, _onSettingsChanged);
        Profiles.Add(vm);
        SelectedProfile = vm;
        _onSettingsChanged();
    }

    private void RemoveSelectedProfile()
    {
        if (_selectedProfile is null)
            return;

        var toRemove = _selectedProfile;
        var index = Profiles.IndexOf(toRemove);
        Profiles.Remove(toRemove);
        _settings.Profiles.Remove(toRemove.Model);

        if (Profiles.Count > 0)
            SelectedProfile = Profiles[Math.Clamp(index, 0, Profiles.Count - 1)];
        else
            SelectedProfile = null;

        _onSettingsChanged();
    }

    public void RefreshRunningProcesses()
    {
        RunningProcesses.Clear();
        var currentPid = Environment.ProcessId;
        var discovered = new Dictionary<string, RunningProcessItem>(StringComparer.OrdinalIgnoreCase);

        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return;
        }

        foreach (var proc in processes)
        {
            try
            {
                if (proc.Id == currentPid)
                    continue;
                if (proc.MainWindowHandle == IntPtr.Zero)
                    continue;
                var title = proc.MainWindowTitle;
                if (string.IsNullOrWhiteSpace(title))
                    continue;

                var exeName = NormalizeProcessName(proc.ProcessName);
                if (!string.IsNullOrEmpty(exeName) && !discovered.ContainsKey(exeName))
                    discovered[exeName] = new RunningProcessItem(exeName, title.Trim());
            }
            catch
            {
                // Ignore inaccessible processes.
            }
            finally
            {
                proc.Dispose();
            }
        }

        foreach (var item in discovered.Values.OrderBy(x => x.ProcessName, StringComparer.OrdinalIgnoreCase))
            RunningProcesses.Add(item);

        SelectedRunningProcess = RunningProcesses.FirstOrDefault();
    }

    private static string NormalizeProcessName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var trimmed = raw.Trim().Trim('"');
        try
        {
            var fileName = System.IO.Path.GetFileName(trimmed);
            if (!string.IsNullOrWhiteSpace(fileName))
                trimmed = fileName;
        }
        catch
        {
            // Keep trimmed input if path characters are invalid.
        }

        trimmed = trimmed.ToLowerInvariant();
        if (!trimmed.EndsWith(".exe", StringComparison.Ordinal))
            trimmed += ".exe";

        return trimmed;
    }

    private void OnLanguageChanged()
    {
        if (_disposed)
            return;

        foreach (var opt in DetectionModeOptions)
            opt.RefreshLocalization();
        foreach (var opt in ZoneEdgeOptions)
            opt.RefreshLocalization();
        foreach (var profile in Profiles)
            profile.RefreshLocalization();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
    }
}
