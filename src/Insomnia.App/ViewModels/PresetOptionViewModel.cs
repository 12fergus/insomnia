using System;
using Insomnia.Core.Models;

namespace Insomnia.App.ViewModels;

public sealed class PresetOptionViewModel : ViewModelBase
{
    private readonly Action<PresetOptionViewModel> _onSelected;
    private bool _isSelected;

    public PresetOptionViewModel(string key, string label, TimeSpan? duration, Action<PresetOptionViewModel> onSelected)
    {
        Key = key;
        Label = label;
        Duration = duration;
        _onSelected = onSelected ?? throw new ArgumentNullException(nameof(onSelected));
    }

    public string Key { get; }

    public string Label { get; }

    /// <summary>Null for Unlimited and for Custom (custom duration comes from the hour/minute inputs).</summary>
    public TimeSpan? Duration { get; }

    public bool IsCustom => Key == DurationPreset.CustomKey;

    public bool IsUnlimited => Key == DurationPreset.UnlimitedKey;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value) && value)
            {
                _onSelected(this);
            }
        }
    }

    internal void SetSelectedSilently(bool value) => SetProperty(ref _isSelected, value, nameof(IsSelected));
}
