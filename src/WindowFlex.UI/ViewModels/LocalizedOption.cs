using WindowFlex.UI.Mvvm;
using WindowFlex.UI.Services;

namespace WindowFlex.UI.ViewModels;

public sealed class LocalizedOption<T> : ObservableObject
{
    private readonly string _resourceKey;

    public T Value { get; }

    public string DisplayName => LocalizationService.GetString(_resourceKey);

    public LocalizedOption(T value, string resourceKey)
    {
        Value = value;
        _resourceKey = resourceKey;
    }

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(DisplayName));
    }
}
