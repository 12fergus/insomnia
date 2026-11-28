using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Input;
using Insomnia.App.Commands;
using Insomnia.App.Helpers;
using Insomnia.Core.Helpers;
using Insomnia.Core.Models;
using Insomnia.Core.Services;

namespace Insomnia.App.ViewModels;

public sealed class MainViewModel : ViewModelBase, IDisposable
{
    public static readonly TimeSpan ShortExtension = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan LongExtension = TimeSpan.FromHours(1);
    private const string DefaultPresetKey = "1h";
    private const string NoValue = "—";

    private readonly SessionService _session;
    private readonly ISettingsService _settings;
    private readonly IUiDispatcher _ui;

    private PresetOptionViewModel _selectedPreset;
    private int _refreshQueued;
    private string _customHours;
    private string _customMinutes;
    private string? _customError;
    private bool _keepDisplayAwake;
    private bool _minimizeToTray;
    private bool _isActive;
    private bool _isUnlimitedActive;
    private bool _canExtend;
    private string _statusText = "Inactive";
    private string _countdownText = "00:00:00";
    private string _countdownCaption = "Selected duration";
    private string _startTimeText = NoValue;
    private string _endTimeText = NoValue;
    private string? _errorMessage;
    private string _trayTooltip = "Insomnia — Inactive";

    public MainViewModel(SessionService session, ISettingsService settings, IUiDispatcher ui)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        Presets = new ObservableCollection<PresetOptionViewModel>(
            DurationPreset.All.Select(p => new PresetOptionViewModel(p.Key, p.Label, p.Duration, OnPresetSelected)));
        Presets.Add(new PresetOptionViewModel(DurationPreset.CustomKey, "Custom", null, OnPresetSelected));

        var current = settings.Current;
        _customHours = current.LastCustomHours.ToString(CultureInfo.InvariantCulture);
        _customMinutes = current.LastCustomMinutes.ToString(CultureInfo.InvariantCulture);
        var initialKey = current.RememberLastDuration ? current.LastDurationKey : DefaultPresetKey;
        _selectedPreset = Presets.FirstOrDefault(p => p.Key == initialKey) ?? Presets.First(p => p.Key == DefaultPresetKey);
        _selectedPreset.SetSelectedSilently(true);
        _keepDisplayAwake = session.Mode == PowerRequestMode.SystemAndDisplay;
        _minimizeToTray = current.MinimizeToTrayOnMinimize;

        StartCommand = new RelayCommand(Start, () => !IsActive && IsSelectionValid);
        StopCommand = new RelayCommand(() => _session.Stop(StopReason.Manual), () => IsActive);
        ExtendShortCommand = new RelayCommand(() => Extend(ShortExtension), () => CanExtend);
        ExtendLongCommand = new RelayCommand(() => Extend(LongExtension), () => CanExtend);
        OpenSettingsCommand = new RelayCommand(() => SettingsRequested?.Invoke(this, EventArgs.Empty));
        DismissErrorCommand = new RelayCommand(() => ErrorMessage = null);

        _session.StateChanged += OnSessionChanged;
        _session.Ticked += OnSessionChanged;
        _session.PowerError += OnPowerError;
        _settings.Changed += OnSettingsChanged;

        ValidateCustom();
        Refresh();
    }

    public event EventHandler? SettingsRequested;

    /// <summary>Raised on the UI thread after every refresh; used to update the tray icon.</summary>
    public event EventHandler<SessionSnapshot>? SnapshotRefreshed;

    public ObservableCollection<PresetOptionViewModel> Presets { get; }

    public ICommand StartCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand ExtendShortCommand { get; }
    public ICommand ExtendLongCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand DismissErrorCommand { get; }

    public PresetOptionViewModel SelectedPreset => _selectedPreset;

    public bool IsCustomSelected => _selectedPreset.IsCustom;

    public string CustomHours
    {
        get => _customHours;
        set
        {
            if (SetProperty(ref _customHours, value))
            {
                ValidateCustom();
                Refresh();
            }
        }
    }

    public string CustomMinutes
    {
        get => _customMinutes;
        set
        {
            if (SetProperty(ref _customMinutes, value))
            {
                ValidateCustom();
                Refresh();
            }
        }
    }

    public string? CustomError
    {
        get => _customError;
        private set
        {
            if (SetProperty(ref _customError, value))
            {
                OnPropertyChanged(nameof(HasCustomError));
            }
        }
    }

    public bool HasCustomError => IsCustomSelected && CustomError is not null;

    public bool IsSelectionValid => !IsCustomSelected || CustomError is null;

    public bool KeepDisplayAwake
    {
        get => _keepDisplayAwake;
        set
        {
            if (_keepDisplayAwake == value)
            {
                return;
            }

            var mode = value ? PowerRequestMode.SystemAndDisplay : PowerRequestMode.SystemOnly;
            if (_session.SetMode(mode))
            {
                _keepDisplayAwake = value;
            }

            // Posted so a rejected change also reverts the checkbox after the binding finishes its update.
            OnPropertyChanged();
            _ui.Post(() => OnPropertyChanged(nameof(KeepDisplayAwake)));
        }
    }

    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set
        {
            if (SetProperty(ref _minimizeToTray, value))
            {
                _settings.Update(s => s with { MinimizeToTrayOnMinimize = value });
            }
        }
    }

    public bool IsActive
    {
        get => _isActive;
        private set
        {
            if (SetProperty(ref _isActive, value))
            {
                OnPropertyChanged(nameof(CanEditDuration));
            }
        }
    }

    public bool CanEditDuration => !IsActive;

    public bool IsUnlimitedActive
    {
        get => _isUnlimitedActive;
        private set => SetProperty(ref _isUnlimitedActive, value);
    }

    public bool CanExtend
    {
        get => _canExtend;
        private set => SetProperty(ref _canExtend, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string CountdownText
    {
        get => _countdownText;
        private set => SetProperty(ref _countdownText, value);
    }

    public string CountdownCaption
    {
        get => _countdownCaption;
        private set => SetProperty(ref _countdownCaption, value);
    }

    public string StartTimeText
    {
        get => _startTimeText;
        private set => SetProperty(ref _startTimeText, value);
    }

    public string EndTimeText
    {
        get => _endTimeText;
        private set => SetProperty(ref _endTimeText, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => ErrorMessage is not null;

    public string TrayTooltip
    {
        get => _trayTooltip;
        private set => SetProperty(ref _trayTooltip, value);
    }

    /// <summary>Tray menu entry point: selects the preset and starts (or restarts) the session.</summary>
    public void StartPreset(string presetKey)
    {
        var option = Presets.FirstOrDefault(p => p.Key == presetKey && !p.IsCustom)
            ?? throw new ArgumentException($"Unknown preset '{presetKey}'.", nameof(presetKey));
        option.IsSelected = true;
        StartSession(option.Duration);
    }

    /// <summary>Re-reads the session snapshot. Safe to call after wall-clock changes.</summary>
    public void Refresh()
    {
        Interlocked.Exchange(ref _refreshQueued, 0);
        var snapshot = _session.GetSnapshot();
        var wasActive = IsActive;
        var couldExtend = CanExtend;
        var wasValid = IsSelectionValid;

        IsActive = snapshot.IsActive;
        IsUnlimitedActive = snapshot.IsActive && snapshot.IsUnlimited;
        CanExtend = snapshot.IsActive && !snapshot.IsUnlimited;
        StatusText = snapshot.IsActive ? "Active" : "Inactive";

        if (snapshot.IsActive)
        {
            StartTimeText = FormatClock(snapshot.StartedAt);
            if (snapshot.IsUnlimited)
            {
                CountdownText = TimeFormatter.FormatElapsed(snapshot.Elapsed);
                CountdownCaption = "Elapsed · unlimited session";
                EndTimeText = "Until stopped";
                TrayTooltip = $"Insomnia — Active\nUnlimited · {CountdownText} elapsed";
            }
            else
            {
                CountdownText = TimeFormatter.FormatCountdown(snapshot.Remaining ?? TimeSpan.Zero);
                CountdownCaption = "Remaining";
                EndTimeText = FormatClock(snapshot.ExpectedEnd);
                TrayTooltip = $"Insomnia — Active\n{CountdownText} remaining";
            }
        }
        else
        {
            StartTimeText = NoValue;
            EndTimeText = NoValue;
            TrayTooltip = "Insomnia — Inactive";
            if (_selectedPreset.IsUnlimited)
            {
                CountdownText = "∞";
                CountdownCaption = "Unlimited · until you stop it";
            }
            else if (TryGetSelectedDuration(out var duration) && duration is { } d)
            {
                CountdownText = TimeFormatter.FormatCountdown(d);
                CountdownCaption = "Selected duration";
            }
            else
            {
                CountdownText = "--:--:--";
                CountdownCaption = "Enter a valid duration";
            }
        }

        if (wasActive != IsActive || couldExtend != CanExtend || wasValid != IsSelectionValid)
        {
            RelayCommand.RaiseAll();
        }

        SnapshotRefreshed?.Invoke(this, snapshot);
    }

    private void Start()
    {
        if (!TryGetSelectedDuration(out var duration))
        {
            ValidateCustom();
            return;
        }

        StartSession(duration);
    }

    private void StartSession(TimeSpan? duration)
    {
        ErrorMessage = null;
        var mode = KeepDisplayAwake ? PowerRequestMode.SystemAndDisplay : PowerRequestMode.SystemOnly;
        if (_session.Start(duration, mode))
        {
            PersistLastDuration();
        }

        Refresh();
    }

    private void Extend(TimeSpan amount)
    {
        try
        {
            _session.Extend(amount);
        }
        catch (ArgumentOutOfRangeException)
        {
            ErrorMessage = "The session cannot be extended beyond 30 days.";
        }

        Refresh();
    }

    private bool TryGetSelectedDuration(out TimeSpan? duration)
    {
        if (_selectedPreset.IsCustom)
        {
            var result = DurationValidator.Validate(CustomHours, CustomMinutes);
            duration = result.IsValid ? result.Duration : null;
            return result.IsValid;
        }

        duration = _selectedPreset.Duration;
        return true;
    }

    private void ValidateCustom()
    {
        var result = DurationValidator.Validate(CustomHours, CustomMinutes);
        CustomError = result.IsValid ? null : result.Error;
        OnPropertyChanged(nameof(HasCustomError));
        OnPropertyChanged(nameof(IsSelectionValid));
    }

    private void PersistLastDuration()
    {
        if (!_settings.Current.RememberLastDuration)
        {
            return;
        }

        var key = _selectedPreset.Key;
        var custom = DurationValidator.Validate(CustomHours, CustomMinutes);
        _settings.Update(s => s with
        {
            LastDurationKey = key,
            LastCustomHours = custom.IsValid ? custom.Duration.Days * 24 + custom.Duration.Hours : s.LastCustomHours,
            LastCustomMinutes = custom.IsValid ? custom.Duration.Minutes : s.LastCustomMinutes,
        });
    }

    private void OnPresetSelected(PresetOptionViewModel selected)
    {
        foreach (var option in Presets.Where(p => !ReferenceEquals(p, selected)))
        {
            option.SetSelectedSilently(false);
        }

        _selectedPreset = selected;
        OnPropertyChanged(nameof(SelectedPreset));
        OnPropertyChanged(nameof(IsCustomSelected));
        OnPropertyChanged(nameof(HasCustomError));
        OnPropertyChanged(nameof(IsSelectionValid));
        Refresh();
        RelayCommand.RaiseAll();
    }

    private void OnSessionChanged(object? sender, SessionSnapshot snapshot)
    {
        // Coalesce: ticks arrive several times per second from a pool thread.
        if (Interlocked.Exchange(ref _refreshQueued, 1) == 0)
        {
            _ui.Post(Refresh);
        }
    }

    private void OnPowerError(object? sender, PowerErrorEventArgs e) =>
        _ui.Post(() => ErrorMessage = $"Could not {e.Operation} sleep prevention: {e.Error.Message}");

    private void OnSettingsChanged(object? sender, AppSettings settings) =>
        _ui.Post(() =>
        {
            if (_minimizeToTray != settings.MinimizeToTrayOnMinimize)
            {
                _minimizeToTray = settings.MinimizeToTrayOnMinimize;
                OnPropertyChanged(nameof(MinimizeToTray));
            }
        });

    private static string FormatClock(DateTimeOffset? value)
    {
        if (value is not { } time)
        {
            return NoValue;
        }

        var local = time.ToLocalTime();
        var shortTime = local.ToString("t", CultureInfo.CurrentCulture);
        return local.Date == DateTime.Today
            ? shortTime
            : $"{local.ToString("ddd", CultureInfo.CurrentCulture)} {shortTime}";
    }

    public void Dispose()
    {
        _session.StateChanged -= OnSessionChanged;
        _session.Ticked -= OnSessionChanged;
        _session.PowerError -= OnPowerError;
        _settings.Changed -= OnSettingsChanged;
    }
}
