using System.Globalization;
using WindowFlex.Core;
using WindowFlex.UI.Mvvm;
using WindowFlex.UI.Services;

namespace WindowFlex.UI.ViewModels;

public sealed class MotionSensitivityViewModel : ObservableObject, IDisposable
{
    private readonly AppSettings _settings;
    private readonly Action _onSettingsChanged;
    private bool _disposed;

    public IReadOnlyList<LocalizedOption<MaximizedBehavior>> MaximizedOptions { get; }

    public MotionSensitivityViewModel(AppSettings settings, Action onSettingsChanged)
    {
        _settings = settings;
        _onSettingsChanged = onSettingsChanged;

        MaximizedOptions =
        [
            new LocalizedOption<MaximizedBehavior>(MaximizedBehavior.Ignore, "Maximized_Ignore"),
            new LocalizedOption<MaximizedBehavior>(MaximizedBehavior.RestoreAndContinue, "Maximized_RestoreAndContinue"),
        ];

        LocalizationService.LanguageChanged += OnLanguageChanged;
    }

    public int UpdateRateHz
    {
        get => _settings.Motion.UpdateRateHz;
        set
        {
            var clamped = Math.Clamp(value, 30, 240);
            if (_settings.Motion.UpdateRateHz == clamped)
                return;

            _settings.Motion.UpdateRateHz = clamped;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public double Sensitivity
    {
        get => _settings.Motion.Sensitivity;
        set
        {
            var sanitized = double.IsFinite(value) ? Math.Round(Math.Clamp(value, 0.25, 3.0), 2) : 1.0;
            if (Math.Abs(_settings.Motion.Sensitivity - sanitized) < 0.001)
                return;

            _settings.Motion.Sensitivity = sanitized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SensitivityText));
            _onSettingsChanged();
        }
    }

    public string SensitivityText =>
        string.Format(CultureInfo.InvariantCulture, "{0:0.00}×", _settings.Motion.Sensitivity);

    public bool CenterCellResizesSymmetrically
    {
        get => _settings.Motion.CenterCellResizesSymmetrically;
        set
        {
            if (_settings.Motion.CenterCellResizesSymmetrically == value)
                return;

            _settings.Motion.CenterCellResizesSymmetrically = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public bool ClampResizeToWorkArea
    {
        get => _settings.Motion.ClampResizeToWorkArea;
        set
        {
            if (_settings.Motion.ClampResizeToWorkArea == value)
                return;

            _settings.Motion.ClampResizeToWorkArea = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public int MinVisibleDip
    {
        get => _settings.Motion.MinVisibleDip;
        set
        {
            var clamped = Math.Clamp(value, 8, 400);
            if (_settings.Motion.MinVisibleDip == clamped)
                return;

            _settings.Motion.MinVisibleDip = clamped;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public int MinWidthDip
    {
        get => _settings.Motion.MinWidthDip;
        set
        {
            var clamped = Math.Clamp(value, 40, 2000);
            if (_settings.Motion.MinWidthDip == clamped)
                return;

            _settings.Motion.MinWidthDip = clamped;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public int MinHeightDip
    {
        get => _settings.Motion.MinHeightDip;
        set
        {
            var clamped = Math.Clamp(value, 30, 2000);
            if (_settings.Motion.MinHeightDip == clamped)
                return;

            _settings.Motion.MinHeightDip = clamped;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public MaximizedBehavior Maximized
    {
        get => _settings.Motion.Maximized;
        set
        {
            if (_settings.Motion.Maximized == value)
                return;

            _settings.Motion.Maximized = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    public bool BringToFront
    {
        get => _settings.Motion.BringToFront;
        set
        {
            if (_settings.Motion.BringToFront == value)
                return;

            _settings.Motion.BringToFront = value;
            OnPropertyChanged();
            _onSettingsChanged();
        }
    }

    private void OnLanguageChanged()
    {
        if (_disposed)
            return;

        foreach (var opt in MaximizedOptions)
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
