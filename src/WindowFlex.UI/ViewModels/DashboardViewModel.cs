using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Threading;
using WindowFlex.Core;
using WindowFlex.UI.Mvvm;
using WindowFlex.UI.Services;

namespace WindowFlex.UI.ViewModels;

public sealed class GestureDecisionItemViewModel : ObservableObject
{
    public GestureDecision Decision { get; }

    public string TimeText { get; }
    public string KindText => LocalizationService.FormatGestureKind(Decision.Kind);
    public string ProcessName => Decision.ProcessName;
    public bool Accepted => Decision.Accepted;
    public string AcceptedText => Decision.Accepted
        ? LocalizationService.GetString("Decision_Accepted")
        : LocalizationService.GetString("Decision_Refused");
    public string Reason => Decision.Reason;

    public GestureDecisionItemViewModel(GestureDecision decision)
    {
        Decision = decision;
        TimeText = decision.TimeUtc.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
    }

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(KindText));
        OnPropertyChanged(nameof(AcceptedText));
    }
}

public sealed class DashboardViewModel : ObservableObject, IDisposable
{
    public const int MaxDecisions = 20;

    private readonly AppSettings _settings;
    private readonly IWindowFlexEngine _engine;
    private readonly Action _onSettingsChanged;
    private readonly Action? _onClearSharedHistory;
    private EngineState _state;
    private bool _disposed;

    public ObservableCollection<GestureDecisionItemViewModel> Decisions { get; } = new();

    public RelayCommand ClearDecisionsCommand { get; }

    public DashboardViewModel(
        AppSettings settings,
        IWindowFlexEngine engine,
        Action onSettingsChanged,
        IEnumerable<GestureDecision>? initialDecisions = null,
        Action? onClearSharedHistory = null)
    {
        _settings = settings;
        _engine = engine;
        _onSettingsChanged = onSettingsChanged;
        _onClearSharedHistory = onClearSharedHistory;
        _state = engine.State;

        if (initialDecisions is not null)
        {
            foreach (var d in initialDecisions.Take(MaxDecisions))
                Decisions.Add(new GestureDecisionItemViewModel(d));
        }

        ClearDecisionsCommand = new RelayCommand(ClearDecisions, () => Decisions.Count > 0);

        _engine.StateChanged += OnEngineStateChanged;
        _engine.DecisionMade += OnEngineDecisionMade;
        LocalizationService.LanguageChanged += OnLanguageChanged;
    }

    public bool IsEnabled
    {
        get => _settings.Enabled;
        set
        {
            if (_settings.Enabled == value)
                return;

            _settings.Enabled = value;
            _engine.IsEnabled = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public EngineState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(StateText));
                OnPropertyChanged(nameof(IsRunning));
                OnPropertyChanged(nameof(IsPaused));
                OnPropertyChanged(nameof(IsFaulted));
            }
        }
    }

    public string StateText => LocalizationService.FormatEngineState(_state);
    public bool IsRunning => _state == EngineState.Running;
    public bool IsPaused => _state == EngineState.Paused;
    public bool IsFaulted => _state == EngineState.Faulted;

    public string MoveHotkeyText =>
        LocalizationService.FormatHotkeyCombo(_settings.Hotkeys.Modifiers, _settings.Hotkeys.MoveButton);

    public string ResizeHotkeyText =>
        LocalizationService.FormatHotkeyCombo(_settings.Hotkeys.Modifiers, _settings.Hotkeys.ResizeButton);

    public bool HasNoDecisions => Decisions.Count == 0;

    // The cheat sheet shows only the snapping gestures that are switched on.
    public bool EdgeSnappingOn => _settings.Snap.EdgeSnapping;
    public bool EdgeZonesOn => _settings.Snap.EdgeZones;
    public bool DoubleClickOn => _settings.Hotkeys.DoubleClickMaximize;
    public string DoubleClickHotkeyText => string.Format(LocalizationService.GetString("Dashboard_DoubleClickFormat"), MoveHotkeyText);

    public bool UndoOn => _settings.Hotkeys.UndoShortcut != WindowFlex.Core.ModifierKeys.None;
    public bool PauseOn => _settings.Hotkeys.PauseShortcut != WindowFlex.Core.ModifierKeys.None;
    public string UndoText => string.Format(LocalizationService.GetString("Dashboard_UndoFormat"),
        LocalizationService.FormatShortcut(_settings.Hotkeys.UndoShortcut, HotkeySettings.UndoKey));
    public string PauseText => string.Format(LocalizationService.GetString("Dashboard_PauseFormat"),
        LocalizationService.FormatShortcut(_settings.Hotkeys.PauseShortcut, HotkeySettings.PauseKey));

    public void RefreshFromSettings()
    {
        OnPropertyChanged(nameof(UndoOn));
        OnPropertyChanged(nameof(PauseOn));
        OnPropertyChanged(nameof(UndoText));
        OnPropertyChanged(nameof(PauseText));
        OnPropertyChanged(nameof(IsEnabled));
        OnPropertyChanged(nameof(MoveHotkeyText));
        OnPropertyChanged(nameof(DoubleClickHotkeyText));
        OnPropertyChanged(nameof(ResizeHotkeyText));
        OnPropertyChanged(nameof(EdgeSnappingOn));
        OnPropertyChanged(nameof(EdgeZonesOn));
        OnPropertyChanged(nameof(DoubleClickOn));
    }

    private void ClearDecisions()
    {
        Decisions.Clear();
        _onClearSharedHistory?.Invoke();
        OnPropertyChanged(nameof(HasNoDecisions));
        ClearDecisionsCommand.RaiseCanExecuteChanged();
    }

    private void OnEngineStateChanged(EngineState newState)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            _ = dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => ApplyStateChange(newState)));
        }
        else
        {
            ApplyStateChange(newState);
        }
    }

    private void ApplyStateChange(EngineState newState)
    {
        if (_disposed)
            return;

        State = newState;
    }

    private void OnEngineDecisionMade(GestureDecision decision)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            _ = dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => ApplyDecision(decision)));
        }
        else
        {
            ApplyDecision(decision);
        }
    }

    private void ApplyDecision(GestureDecision decision)
    {
        if (_disposed)
            return;

        Decisions.Insert(0, new GestureDecisionItemViewModel(decision));
        while (Decisions.Count > MaxDecisions)
            Decisions.RemoveAt(Decisions.Count - 1);

        OnPropertyChanged(nameof(HasNoDecisions));
        ClearDecisionsCommand.RaiseCanExecuteChanged();
    }

    private void OnLanguageChanged()
    {
        if (_disposed)
            return;

        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(UndoText));
        OnPropertyChanged(nameof(PauseText));
        OnPropertyChanged(nameof(MoveHotkeyText));
        OnPropertyChanged(nameof(DoubleClickHotkeyText));
        OnPropertyChanged(nameof(ResizeHotkeyText));
        foreach (var item in Decisions)
            item.RefreshLocalization();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _engine.StateChanged -= OnEngineStateChanged;
        _engine.DecisionMade -= OnEngineDecisionMade;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
    }
}
