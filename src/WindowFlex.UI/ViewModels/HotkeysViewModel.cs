using WindowFlex.Core;
using WindowFlex.UI.Mvvm;
using WindowFlex.UI.Services;

namespace WindowFlex.UI.ViewModels;

public sealed class HotkeysViewModel : ObservableObject, IDisposable
{
    private readonly AppSettings _settings;
    private readonly Action _onSettingsChanged;
    private bool _alt;
    private bool _ctrl;
    private bool _shift;
    private bool _win;
    private MouseButtonKind _moveButton;
    private MouseButtonKind _resizeButton;
    private bool _hasModifierError;
    private bool _hasButtonError;
    private bool _disposed;

    public IReadOnlyList<LocalizedOption<MouseButtonKind>> MouseButtonOptions { get; }

    public HotkeysViewModel(AppSettings settings, Action onSettingsChanged)
    {
        _settings = settings;
        _onSettingsChanged = onSettingsChanged;

        var mods = settings.Hotkeys.Modifiers;
        _alt = mods.HasFlag(WindowFlex.Core.ModifierKeys.Alt);
        _ctrl = mods.HasFlag(WindowFlex.Core.ModifierKeys.Ctrl);
        _shift = mods.HasFlag(WindowFlex.Core.ModifierKeys.Shift);
        _win = mods.HasFlag(WindowFlex.Core.ModifierKeys.Win);
        _moveButton = settings.Hotkeys.MoveButton;
        _resizeButton = settings.Hotkeys.ResizeButton;

        MouseButtonOptions =
        [
            new LocalizedOption<MouseButtonKind>(MouseButtonKind.Left, "MouseButton_Left"),
            new LocalizedOption<MouseButtonKind>(MouseButtonKind.Right, "MouseButton_Right"),
            new LocalizedOption<MouseButtonKind>(MouseButtonKind.Middle, "MouseButton_Middle"),
        ];

        LocalizationService.LanguageChanged += OnLanguageChanged;
    }

    public bool Alt
    {
        get => _alt;
        set
        {
            if (SetProperty(ref _alt, value))
                ValidateAndApply();
        }
    }

    public bool Ctrl
    {
        get => _ctrl;
        set
        {
            if (SetProperty(ref _ctrl, value))
                ValidateAndApply();
        }
    }

    public bool Shift
    {
        get => _shift;
        set
        {
            if (SetProperty(ref _shift, value))
                ValidateAndApply();
        }
    }

    public bool Win
    {
        get => _win;
        set
        {
            if (SetProperty(ref _win, value))
                ValidateAndApply();
        }
    }

    public MouseButtonKind MoveButton
    {
        get => _moveButton;
        set
        {
            if (SetProperty(ref _moveButton, value))
                ValidateAndApply();
        }
    }

    public MouseButtonKind ResizeButton
    {
        get => _resizeButton;
        set
        {
            if (SetProperty(ref _resizeButton, value))
                ValidateAndApply();
        }
    }

    public bool DoubleClickMaximize
    {
        get => _settings.Hotkeys.DoubleClickMaximize;
        set
        {
            if (_settings.Hotkeys.DoubleClickMaximize == value) return;
            _settings.Hotkeys.DoubleClickMaximize = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public bool HasModifierError
    {
        get => _hasModifierError;
        private set
        {
            if (SetProperty(ref _hasModifierError, value))
            {
                OnPropertyChanged(nameof(HasValidationError));
                OnPropertyChanged(nameof(ValidationMessage));
            }
        }
    }

    public bool HasButtonError
    {
        get => _hasButtonError;
        private set
        {
            if (SetProperty(ref _hasButtonError, value))
            {
                OnPropertyChanged(nameof(HasValidationError));
                OnPropertyChanged(nameof(ValidationMessage));
            }
        }
    }

    public bool HasValidationError => _hasModifierError || _hasButtonError;

    public string ValidationMessage
    {
        get
        {
            if (_hasModifierError)
                return LocalizationService.GetString("Validation_ModifierRequired");
            if (_hasButtonError)
                return LocalizationService.GetString("Validation_ButtonsMustDiffer");
            return string.Empty;
        }
    }

    private void ValidateAndApply()
    {
        var modifiers = WindowFlex.Core.ModifierKeys.None;
        if (_alt) modifiers |= WindowFlex.Core.ModifierKeys.Alt;
        if (_ctrl) modifiers |= WindowFlex.Core.ModifierKeys.Ctrl;
        if (_shift) modifiers |= WindowFlex.Core.ModifierKeys.Shift;
        if (_win) modifiers |= WindowFlex.Core.ModifierKeys.Win;

        var modErr = modifiers == WindowFlex.Core.ModifierKeys.None;
        var btnErr = _moveButton == _resizeButton;

        HasModifierError = modErr;
        HasButtonError = btnErr;

        if (modErr || btnErr)
            return;

        _settings.Hotkeys.Modifiers = modifiers;
        _settings.Hotkeys.MoveButton = _moveButton;
        _settings.Hotkeys.ResizeButton = _resizeButton;
        _onSettingsChanged();
    }

    private void OnLanguageChanged()
    {
        if (_disposed)
            return;

        foreach (var opt in MouseButtonOptions)
            opt.RefreshLocalization();

        OnPropertyChanged(nameof(ValidationMessage));
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
    }
}
