using System.Windows.Threading;
using WindowFlex.Core;
using WindowFlex.Settings;
using WindowFlex.UI.Services;
using WindowFlex.UI.ViewModels;
using WindowFlex.WindowEngine;

namespace WindowFlex.UI;

public partial class App : System.Windows.Application
{
    public const string SingleInstanceMutexName = @"Local\WindowFlex.SingleInstance";
    public const string ShowWindowEventName = @"Local\WindowFlex.ShowWindow";

    private Mutex? _singleInstanceMutex;
    private bool _ownsMutex;
    private EventWaitHandle? _showWindowEvent;
    private ManualResetEvent? _stopListenerEvent;
    private Thread? _instanceListenerThread;

    private SettingsStore? _store;
    private FileLog? _log;
    private AutoStartService? _autoStart;
    private IWindowFlexEngine? _engine;
    private AppSettings? _settings;
    private DispatcherTimer? _saveTimer;

    private readonly List<GestureDecision> _recentDecisions = new(DashboardViewModel.MaxDecisions);

    private MainWindow? _mainWindow;
    private MainViewModel? _mainViewModel;
    private bool _isExiting;
    private GlobalShortcuts? _shortcuts;

    private System.Windows.Forms.NotifyIcon? _notifyIcon;
    private System.Windows.Forms.ContextMenuStrip? _trayMenu;
    private System.Windows.Forms.ToolStripMenuItem? _trayOpenItem;
    private System.Windows.Forms.ToolStripMenuItem? _trayEnabledItem;
    private System.Windows.Forms.ToolStripMenuItem? _trayExitItem;
    private System.Drawing.Icon? _iconEnabled;
    private System.Drawing.Icon? _iconDisabled;

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            SignalExistingInstance();
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            Shutdown();
            return;
        }
        _ownsMutex = true;

        _store = new SettingsStore(AppContext.BaseDirectory);
        _settings = _store.Load();
        _log = new FileLog(_store.LogDirectory) { InfoEnabled = _settings.DiagnosticLogging };
        _autoStart = new AutoStartService(Environment.ProcessPath!);

        try
        {
            _settings.Startup.RunAtLogin = _autoStart.IsEnabled;
        }
        catch (Exception ex)
        {
            _log.Error("Could not read auto-start registry on startup.", ex);
        }

        LocalizationService.ApplyLanguage(_settings.Language);
        LocalizationService.LanguageChanged += OnLanguageChanged;

        _saveTimer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(500),
            DispatcherPriority.Normal,
            OnSaveTimerTick,
            Dispatcher)
        {
            IsEnabled = false,
        };

        _engine = EngineFactory.Create(_log, _settings.Clone());
        _engine.StateChanged += OnEngineStateChanged;
        _engine.DecisionMade += OnEngineDecisionMade;
        _engine.Start();
        _engine.IsEnabled = _settings.Enabled;

        InitializeTrayIcon();
        _shortcuts = new GlobalShortcuts(() => _engine?.UndoLastGesture(), TogglePauseFromShortcut);
        ApplyShortcuts();
        StartSingleInstanceListener();

        var isTrayLaunch = e.Args.Any(arg => string.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase));
        if (!isTrayLaunch || !_settings.Startup.StartMinimizedToTray)
        {
            ShowMainWindow();
        }
    }

    private static void SignalExistingInstance()
    {
        try
        {
            using var evt = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
            evt.Set();
        }
        catch
        {
            // Ignore if existing instance is closing.
        }
    }

    private void StartSingleInstanceListener()
    {
        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
        _stopListenerEvent = new ManualResetEvent(false);

        _instanceListenerThread = new Thread(ListenForShowWindowSignal)
        {
            IsBackground = true,
            Name = "WindowFlex.SingleInstanceListener",
        };
        _instanceListenerThread.Start();
    }

    private void ListenForShowWindowSignal()
    {
        if (_showWindowEvent is null || _stopListenerEvent is null)
            return;

        WaitHandle[] handles = [_showWindowEvent, _stopListenerEvent];
        while (true)
        {
            int signaled;
            try
            {
                signaled = WaitHandle.WaitAny(handles);
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            if (signaled == 0)
            {
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(ShowMainWindow));
            }
            else
            {
                break;
            }
        }
    }

    private void InitializeTrayIcon()
    {
        _iconEnabled = LoadPackIcon("pack://application:,,,/Assets/WindowFlex.ico");
        _iconDisabled = LoadPackIcon("pack://application:,,,/Assets/WindowFlexOff.ico");

        _trayMenu = new System.Windows.Forms.ContextMenuStrip();
        _trayOpenItem = new System.Windows.Forms.ToolStripMenuItem(
            LocalizationService.GetString("Tray_Open"),
            null,
            (_, _) => _ = Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(ShowMainWindow)));

        _trayEnabledItem = new System.Windows.Forms.ToolStripMenuItem(
            LocalizationService.GetString("Tray_Enabled"),
            null,
            (_, _) => _ = Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(ToggleEnabledFromTray)))
        {
            Checked = _settings?.Enabled ?? true,
        };

        _trayExitItem = new System.Windows.Forms.ToolStripMenuItem(
            LocalizationService.GetString("Tray_Exit"),
            null,
            (_, _) => _ = Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(ExitApplication)));

        _trayMenu.Items.Add(_trayOpenItem);
        _trayMenu.Items.Add(_trayEnabledItem);
        _trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        _trayMenu.Items.Add(_trayExitItem);

        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            ContextMenuStrip = _trayMenu,
            Visible = true,
        };
        _notifyIcon.DoubleClick += (_, _) =>
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(ShowMainWindow));

        UpdateTrayState();
    }

    private static System.Drawing.Icon? LoadPackIcon(string packUri)
    {
        var streamInfo = GetResourceStream(new Uri(packUri, UriKind.Absolute));
        if (streamInfo is null)
            return null;

        using var stream = streamInfo.Stream;
        return new System.Drawing.Icon(stream);
    }

    private void UpdateTrayState()
    {
        if (_notifyIcon is null || _settings is null || _engine is null)
            return;

        var enabled = _settings.Enabled;
        _notifyIcon.Icon = enabled ? _iconEnabled : (_iconDisabled ?? _iconEnabled);

        if (_trayOpenItem is not null)
            _trayOpenItem.Text = LocalizationService.GetString("Tray_Open");
        if (_trayEnabledItem is not null)
        {
            _trayEnabledItem.Text = LocalizationService.GetString("Tray_Enabled");
            _trayEnabledItem.Checked = enabled;
        }
        if (_trayExitItem is not null)
            _trayExitItem.Text = LocalizationService.GetString("Tray_Exit");

        var stateText = LocalizationService.FormatEngineState(_engine.State);
        var tooltip = string.Format(LocalizationService.GetString("Tray_TooltipFormat"), stateText);
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
    }

    private void ToggleEnabledFromTray()
    {
        if (_settings is null || _engine is null)
            return;

        _settings.Enabled = !_settings.Enabled;
        _engine.IsEnabled = _settings.Enabled;
        _mainViewModel?.RefreshExternalSettingsChange();
        OnSettingsChangedFromUi();
    }

    private void TogglePauseFromShortcut()
    {
        if (_settings is null)
            return;

        ToggleEnabledFromTray();
        // The tray icon is often hidden in the overflow area, so the new state is also announced.
        _notifyIcon?.ShowBalloonTip(
            2000,
            LocalizationService.GetString("App_Title"),
            LocalizationService.GetString(_settings.Enabled ? "Tray_ResumedNotice" : "Tray_PausedNotice"),
            System.Windows.Forms.ToolTipIcon.Info);
    }

    private void ApplyShortcuts()
    {
        if (_shortcuts is null || _settings is null)
            return;

        _shortcuts.Apply(_settings.Hotkeys, _settings.Enabled);
        ShowShortcutStatus();
    }

    private void ShowShortcutStatus()
    {
        if (_shortcuts is not null)
            _mainViewModel?.Hotkeys.SetShortcutStatus(_shortcuts.UndoUnavailable, _shortcuts.PauseUnavailable);
    }

    public void ShowMainWindow()
    {
        if (_isExiting || _settings is null || _store is null || _autoStart is null || _engine is null || _log is null)
            return;

        if (_mainWindow is null)
        {
            _mainViewModel = new MainViewModel(
                _settings,
                _store,
                _autoStart,
                _engine,
                _log,
                OnSettingsChangedFromUi,
                _recentDecisions,
                () => _recentDecisions.Clear());
            ShowShortcutStatus();

            _mainWindow = new MainWindow
            {
                DataContext = _mainViewModel,
            };
            _mainWindow.Closed += OnMainWindowClosed;
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == System.Windows.WindowState.Minimized)
            _mainWindow.WindowState = System.Windows.WindowState.Normal;

        _mainWindow.Activate();
    }

    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (_mainWindow is not null)
        {
            _mainWindow.Closed -= OnMainWindowClosed;
            _mainWindow.DataContext = null;
            _mainWindow = null;
        }

        if (_mainViewModel is not null)
        {
            _mainViewModel.Dispose();
            _mainViewModel = null;
        }

        if (_isExiting || (_settings is not null && !_settings.Startup.CloseToTray))
        {
            Shutdown();
            return;
        }

        // The tray state should not keep paying for the window that was just closed.
        _ = Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(TrimMemory));
    }

    private static void TrimMemory()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        SetProcessWorkingSetSize(process.Handle, -1, -1);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(nint process, nint minimum, nint maximum);

    private void ExitApplication()
    {
        _isExiting = true;
        if (_mainWindow is not null)
        {
            _mainWindow.Close();
        }
        else
        {
            Shutdown();
        }
    }

    private void OnSettingsChangedFromUi()
    {
        if (_settings is null || _engine is null || _log is null)
            return;

        _log.InfoEnabled = _settings.DiagnosticLogging;
        _engine.IsEnabled = _settings.Enabled;
        _engine.ApplySettings(_settings.Clone());
        ApplyShortcuts();
        UpdateTrayState();

        if (_saveTimer is not null)
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }
    }

    private void OnSaveTimerTick(object? sender, EventArgs e)
    {
        _saveTimer?.Stop();
        SaveSettingsNow();
    }

    private void SaveSettingsNow()
    {
        if (_store is null || _settings is null)
            return;

        try
        {
            _store.Save(_settings.Clone());
        }
        catch (Exception ex)
        {
            _log?.Error("Failed to save settings.", ex);
            var errorText = LocalizationService.GetString("App_SaveError");
            if (_mainViewModel is not null)
            {
                _mainViewModel.ShowError(errorText);
            }
            else
            {
                System.Windows.MessageBox.Show(
                    errorText,
                    LocalizationService.GetString("App_Title"),
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
            }
        }
    }

    private void OnEngineStateChanged(EngineState state)
    {
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(UpdateTrayState));
    }

    private void OnEngineDecisionMade(GestureDecision decision)
    {
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            _recentDecisions.Insert(0, decision);
            while (_recentDecisions.Count > DashboardViewModel.MaxDecisions)
                _recentDecisions.RemoveAt(_recentDecisions.Count - 1);
        }));
    }

    private void OnLanguageChanged()
    {
        UpdateTrayState();
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        _isExiting = true;

        if (_saveTimer is not null && _saveTimer.IsEnabled)
        {
            _saveTimer.Stop();
            SaveSettingsNow();
        }

        LocalizationService.LanguageChanged -= OnLanguageChanged;

        if (_stopListenerEvent is not null)
        {
            try { _stopListenerEvent.Set(); } catch { }
        }
        _instanceListenerThread?.Join(TimeSpan.FromMilliseconds(500));
        _showWindowEvent?.Dispose();
        _stopListenerEvent?.Dispose();

        if (_mainViewModel is not null)
        {
            _mainViewModel.Dispose();
            _mainViewModel = null;
        }

        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
        _trayMenu?.Dispose();
        _shortcuts?.Dispose();
        _shortcuts = null;
        _iconEnabled?.Dispose();
        _iconDisabled?.Dispose();

        if (_engine is not null)
        {
            _engine.StateChanged -= OnEngineStateChanged;
            _engine.DecisionMade -= OnEngineDecisionMade;
            _engine.Dispose();
            _engine = null;
        }

        _log?.Dispose();
        _log = null;

        if (_singleInstanceMutex is not null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _singleInstanceMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
            }
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.Error("Unhandled UI dispatcher exception.", e.Exception);
        e.Handled = true;
    }

    private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        _log?.Error("Unhandled AppDomain exception.", e.ExceptionObject as Exception);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        _log?.Error("Unobserved task exception.", e.Exception);
        e.SetObserved();
    }
}
