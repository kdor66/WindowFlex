using WindowFlex.Core;
using WindowFlex.UI.Mvvm;

namespace WindowFlex.UI.ViewModels;

public enum NavigationSection
{
    Dashboard,
    Hotkeys,
    AppExceptions,
    MotionSensitivity,
    StartupTray,
    About,
}

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly Action _onSettingsChanged;
    private NavigationSection _selectedSection = NavigationSection.Dashboard;
    private ObservableObject _currentViewModel;
    private string _errorMessage = string.Empty;
    private bool _disposed;

    public DashboardViewModel Dashboard { get; }
    public HotkeysViewModel Hotkeys { get; }
    public AppExceptionsViewModel AppExceptions { get; }
    public MotionSensitivityViewModel MotionSensitivity { get; }
    public StartupTrayViewModel StartupTray { get; }
    public AboutViewModel About { get; }

    public RelayCommand DismissErrorCommand { get; }

    public MainViewModel(
        AppSettings settings,
        ISettingsStore store,
        IAutoStartService autoStart,
        IWindowFlexEngine engine,
        IAppLog log,
        Action onSettingsChanged,
        IEnumerable<GestureDecision>? initialDecisions = null,
        Action? onClearSharedHistory = null)
    {
        _onSettingsChanged = onSettingsChanged;

        Dashboard = new DashboardViewModel(settings, engine, HandleChildSettingsChanged, initialDecisions, onClearSharedHistory);
        Hotkeys = new HotkeysViewModel(settings, HandleChildSettingsChanged);
        AppExceptions = new AppExceptionsViewModel(settings, HandleChildSettingsChanged);
        MotionSensitivity = new MotionSensitivityViewModel(settings, HandleChildSettingsChanged);
        StartupTray = new StartupTrayViewModel(settings, store, autoStart, log, HandleChildSettingsChanged, ShowError);
        About = new AboutViewModel(store);

        _currentViewModel = Dashboard;
        DismissErrorCommand = new RelayCommand(() => ErrorMessage = string.Empty);
    }

    public ObservableObject CurrentViewModel
    {
        get => _currentViewModel;
        private set => SetProperty(ref _currentViewModel, value);
    }

    public NavigationSection SelectedSection
    {
        get => _selectedSection;
        set
        {
            if (!SetProperty(ref _selectedSection, value))
                return;

            CurrentViewModel = value switch
            {
                NavigationSection.Dashboard => Dashboard,
                NavigationSection.Hotkeys => Hotkeys,
                NavigationSection.AppExceptions => AppExceptions,
                NavigationSection.MotionSensitivity => MotionSensitivity,
                NavigationSection.StartupTray => StartupTray,
                NavigationSection.About => About,
                _ => Dashboard,
            };

            OnPropertyChanged(nameof(IsDashboardSelected));
            OnPropertyChanged(nameof(IsHotkeysSelected));
            OnPropertyChanged(nameof(IsAppExceptionsSelected));
            OnPropertyChanged(nameof(IsMotionSelected));
            OnPropertyChanged(nameof(IsStartupTraySelected));
            OnPropertyChanged(nameof(IsAboutSelected));
        }
    }

    public bool IsDashboardSelected
    {
        get => _selectedSection == NavigationSection.Dashboard;
        set { if (value) SelectedSection = NavigationSection.Dashboard; }
    }

    public bool IsHotkeysSelected
    {
        get => _selectedSection == NavigationSection.Hotkeys;
        set { if (value) SelectedSection = NavigationSection.Hotkeys; }
    }

    public bool IsAppExceptionsSelected
    {
        get => _selectedSection == NavigationSection.AppExceptions;
        set { if (value) SelectedSection = NavigationSection.AppExceptions; }
    }

    public bool IsMotionSelected
    {
        get => _selectedSection == NavigationSection.MotionSensitivity;
        set { if (value) SelectedSection = NavigationSection.MotionSensitivity; }
    }

    public bool IsStartupTraySelected
    {
        get => _selectedSection == NavigationSection.StartupTray;
        set { if (value) SelectedSection = NavigationSection.StartupTray; }
    }

    public bool IsAboutSelected
    {
        get => _selectedSection == NavigationSection.About;
        set { if (value) SelectedSection = NavigationSection.About; }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(_errorMessage);

    public void ShowError(string message)
    {
        ErrorMessage = message;
    }

    public void RefreshExternalSettingsChange()
    {
        Dashboard.RefreshFromSettings();
    }

    private void HandleChildSettingsChanged()
    {
        Dashboard.RefreshFromSettings();
        _onSettingsChanged();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Dashboard.Dispose();
        Hotkeys.Dispose();
        AppExceptions.Dispose();
        MotionSensitivity.Dispose();
        StartupTray.Dispose();
        About.Dispose();
    }
}
