using System;
using Insomnia.Core.Models;
using Insomnia.Core.Services;

namespace Insomnia.App.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settings;
    private readonly IStartupService _startup;
    private bool _launchWithWindows;
    private bool _startMinimized;
    private bool _rememberLastDuration;
    private bool _keepDisplayOnByDefault;
    private bool _notificationsEnabled;
    private bool _minimizeToTrayOnClose;
    private bool _minimizeToTrayOnMinimize;
    private bool _keepTrayIconVisible;
    private ThemePreference _theme;
    private string? _error;

    public SettingsViewModel(ISettingsService settings, IStartupService startup)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _startup = startup ?? throw new ArgumentNullException(nameof(startup));

        var s = settings.Current;
        _launchWithWindows = s.LaunchWithWindows;
        _startMinimized = s.StartMinimized;
        _rememberLastDuration = s.RememberLastDuration;
        _keepDisplayOnByDefault = s.KeepDisplayOnByDefault;
        _notificationsEnabled = s.NotificationsEnabled;
        _minimizeToTrayOnClose = s.MinimizeToTrayOnClose;
        _minimizeToTrayOnMinimize = s.MinimizeToTrayOnMinimize;
        _keepTrayIconVisible = s.KeepTrayIconVisible;
        _theme = s.Theme;
    }

    public bool LaunchWithWindows { get => _launchWithWindows; set => SetProperty(ref _launchWithWindows, value); }
    public bool StartMinimized { get => _startMinimized; set => SetProperty(ref _startMinimized, value); }
    public bool RememberLastDuration { get => _rememberLastDuration; set => SetProperty(ref _rememberLastDuration, value); }
    public bool KeepDisplayOnByDefault { get => _keepDisplayOnByDefault; set => SetProperty(ref _keepDisplayOnByDefault, value); }
    public bool NotificationsEnabled { get => _notificationsEnabled; set => SetProperty(ref _notificationsEnabled, value); }
    public bool MinimizeToTrayOnClose { get => _minimizeToTrayOnClose; set => SetProperty(ref _minimizeToTrayOnClose, value); }
    public bool MinimizeToTrayOnMinimize { get => _minimizeToTrayOnMinimize; set => SetProperty(ref _minimizeToTrayOnMinimize, value); }
    public bool KeepTrayIconVisible { get => _keepTrayIconVisible; set => SetProperty(ref _keepTrayIconVisible, value); }

    public bool ThemeSystem { get => _theme == ThemePreference.System; set { if (value) SetTheme(ThemePreference.System); } }
    public bool ThemeLight { get => _theme == ThemePreference.Light; set { if (value) SetTheme(ThemePreference.Light); } }
    public bool ThemeDark { get => _theme == ThemePreference.Dark; set { if (value) SetTheme(ThemePreference.Dark); } }

    public ThemePreference Theme => _theme;

    public string? Error
    {
        get => _error;
        private set
        {
            if (SetProperty(ref _error, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => Error is not null;

    /// <summary>Applies the startup registration and persists settings. Returns false and sets Error on failure.</summary>
    public bool Save()
    {
        Error = null;
        var launchWithWindows = LaunchWithWindows;
        try
        {
            if (_startup.IsEnabled() != launchWithWindows)
            {
                _startup.SetEnabled(launchWithWindows);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            Error = $"Could not update Windows startup registration: {ex.Message}";
            launchWithWindows = _startup.IsEnabled();
            LaunchWithWindows = launchWithWindows;
        }

        try
        {
            _settings.Update(s => s with
            {
                LaunchWithWindows = launchWithWindows,
                StartMinimized = StartMinimized,
                RememberLastDuration = RememberLastDuration,
                KeepDisplayOnByDefault = KeepDisplayOnByDefault,
                NotificationsEnabled = NotificationsEnabled,
                MinimizeToTrayOnClose = MinimizeToTrayOnClose,
                MinimizeToTrayOnMinimize = MinimizeToTrayOnMinimize,
                KeepTrayIconVisible = KeepTrayIconVisible,
                Theme = _theme,
            });
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.IO.IOException)
        {
            Error = $"Could not save settings: {ex.Message}";
            return false;
        }

        return Error is null;
    }

    private void SetTheme(ThemePreference theme)
    {
        if (_theme == theme)
        {
            return;
        }

        _theme = theme;
        OnPropertyChanged(nameof(ThemeSystem));
        OnPropertyChanged(nameof(ThemeLight));
        OnPropertyChanged(nameof(ThemeDark));
        OnPropertyChanged(nameof(Theme));
    }
}
