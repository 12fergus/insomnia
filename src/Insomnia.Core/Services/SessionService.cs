using Insomnia.Core.Helpers;
using Insomnia.Core.Models;

namespace Insomnia.Core.Services;

public sealed class SessionStoppedEventArgs(StopReason reason, SessionSnapshot finalSnapshot) : EventArgs
{
    public StopReason Reason { get; } = reason;
    public SessionSnapshot FinalSnapshot { get; } = finalSnapshot;
}

public sealed class PowerErrorEventArgs(PowerManagementException error, string operation) : EventArgs
{
    public PowerManagementException Error { get; } = error;
    public string Operation { get; } = operation;
}

/// <summary>
/// Single source of truth for the awake session. Status is Active only while Windows has accepted the
/// power request. Events are raised outside the internal lock, possibly on a thread-pool thread.
/// </summary>
public sealed class SessionService : IDisposable
{
    public static readonly TimeSpan WarningThreshold = TimeSpan.FromMinutes(5);

    private readonly IPowerManagementService _power;
    private readonly CountdownService _countdown;
    private readonly ITickSource _ticks;
    private readonly object _gate = new();
    private SessionStatus _status = SessionStatus.Inactive;
    private PowerRequestMode _mode;
    private bool _warningRaised;
    private bool _disposed;

    public SessionService(IPowerManagementService power, CountdownService countdown, ITickSource ticks,
        PowerRequestMode initialMode = PowerRequestMode.SystemOnly)
    {
        _power = power ?? throw new ArgumentNullException(nameof(power));
        _countdown = countdown ?? throw new ArgumentNullException(nameof(countdown));
        _ticks = ticks ?? throw new ArgumentNullException(nameof(ticks));
        _mode = initialMode;
        _ticks.Tick += OnTick;
    }

    public event EventHandler<SessionSnapshot>? Started;
    public event EventHandler<SessionStoppedEventArgs>? Stopped;
    public event EventHandler<SessionSnapshot>? Extended;
    public event EventHandler<SessionSnapshot>? WarningReached;
    public event EventHandler<SessionSnapshot>? Ticked;
    public event EventHandler<SessionSnapshot>? StateChanged;
    public event EventHandler<PowerErrorEventArgs>? PowerError;

    public SessionStatus Status { get { lock (_gate) { return _status; } } }

    public PowerRequestMode Mode { get { lock (_gate) { return _mode; } } }

    public bool IsActive => Status == SessionStatus.Active;

    public SessionSnapshot GetSnapshot()
    {
        lock (_gate) { return SnapshotUnsafe(); }
    }

    /// <summary>Starts (or restarts) a session. Returns false if Windows rejected the power request.</summary>
    /// <param name="duration">Length, or null for unlimited.</param>
    public bool Start(TimeSpan? duration, PowerRequestMode mode)
    {
        if (duration is { } d && (d < DurationValidator.MinDuration || d > CountdownService.MaxTotalDuration))
        {
            throw new ArgumentOutOfRangeException(nameof(duration), d, "Duration is outside the supported range.");
        }

        PowerManagementException? failure = null;
        SessionSnapshot snapshot;
        lock (_gate)
        {
            ThrowIfDisposed();
            try
            {
                _power.Apply(mode);
            }
            catch (PowerManagementException ex)
            {
                failure = ex;
                ResetUnsafe();
                TryReleaseUnsafe();
            }

            if (failure is null)
            {
                _mode = mode;
                _countdown.Start(duration);
                _status = SessionStatus.Active;
                _warningRaised = duration is null || duration.Value <= WarningThreshold;
            }

            snapshot = SnapshotUnsafe();
        }

        if (failure is not null)
        {
            PowerError?.Invoke(this, new PowerErrorEventArgs(failure, "start"));
            StateChanged?.Invoke(this, snapshot);
            return false;
        }

        _ticks.Start();
        Started?.Invoke(this, snapshot);
        StateChanged?.Invoke(this, snapshot);
        return true;
    }

    public void Stop(StopReason reason = StopReason.Manual)
    {
        PowerManagementException? failure = null;
        SessionSnapshot finalSnapshot;
        SessionSnapshot snapshot;
        lock (_gate)
        {
            if (_status != SessionStatus.Active)
            {
                return;
            }

            finalSnapshot = SnapshotUnsafe();
            ResetUnsafe();
            failure = TryReleaseUnsafe();
            snapshot = SnapshotUnsafe();
        }

        if (failure is not null)
        {
            PowerError?.Invoke(this, new PowerErrorEventArgs(failure, "stop"));
        }

        Stopped?.Invoke(this, new SessionStoppedEventArgs(reason, finalSnapshot));
        StateChanged?.Invoke(this, snapshot);
    }

    /// <summary>Adds time to a timed session. Returns false when there is nothing to extend.</summary>
    public bool Extend(TimeSpan amount)
    {
        SessionSnapshot snapshot;
        lock (_gate)
        {
            if (_status != SessionStatus.Active || _countdown.IsUnlimited)
            {
                return false;
            }

            _countdown.Extend(amount);
            if (_countdown.Remaining > WarningThreshold)
            {
                _warningRaised = false;
            }

            snapshot = SnapshotUnsafe();
        }

        Extended?.Invoke(this, snapshot);
        StateChanged?.Invoke(this, snapshot);
        return true;
    }

    /// <summary>
    /// Switches between system-only and system-plus-display. When inactive this only records the preference.
    /// On failure the previous request stays in force and false is returned.
    /// </summary>
    public bool SetMode(PowerRequestMode mode)
    {
        PowerManagementException? failure = null;
        SessionSnapshot snapshot;
        lock (_gate)
        {
            if (_mode == mode)
            {
                return true;
            }

            if (_status == SessionStatus.Active)
            {
                try
                {
                    _power.Apply(mode);
                    _mode = mode;
                }
                catch (PowerManagementException ex)
                {
                    failure = ex;
                }
            }
            else
            {
                _mode = mode;
            }

            snapshot = SnapshotUnsafe();
        }

        if (failure is not null)
        {
            PowerError?.Invoke(this, new PowerErrorEventArgs(failure, "change mode"));
        }

        StateChanged?.Invoke(this, snapshot);
        return failure is null;
    }

    /// <summary>Recalculates state: fires the five-minute warning and expires the session when due.</summary>
    public void Evaluate()
    {
        SessionSnapshot snapshot;
        var warn = false;
        var expired = false;
        lock (_gate)
        {
            if (_disposed || _status != SessionStatus.Active)
            {
                return;
            }

            if (_countdown.IsExpired)
            {
                expired = true;
                snapshot = SnapshotUnsafe();
            }
            else
            {
                if (!_warningRaised && _countdown.Remaining <= WarningThreshold)
                {
                    _warningRaised = true;
                    warn = true;
                }

                snapshot = SnapshotUnsafe();
            }
        }

        if (expired)
        {
            Stop(StopReason.Expired);
            return;
        }

        if (warn)
        {
            WarningReached?.Invoke(this, snapshot);
        }

        Ticked?.Invoke(this, snapshot);
    }

    /// <summary>
    /// Call after the system resumes from sleep or hibernation. Expires overdue sessions immediately and
    /// re-asserts the request for sessions that are still running.
    /// </summary>
    public void HandleResume()
    {
        Evaluate();

        PowerManagementException? failure = null;
        lock (_gate)
        {
            if (_disposed || _status != SessionStatus.Active)
            {
                return;
            }

            try
            {
                _power.Apply(_mode);
            }
            catch (PowerManagementException ex)
            {
                failure = ex;
            }
        }

        if (failure is not null)
        {
            PowerError?.Invoke(this, new PowerErrorEventArgs(failure, "resume"));
            Stop(StopReason.PowerFailure);
        }
    }

    private void OnTick(object? sender, EventArgs e) => Evaluate();

    private SessionSnapshot SnapshotUnsafe()
    {
        if (_status != SessionStatus.Active)
        {
            return SessionSnapshot.Inactive(_mode);
        }

        return new SessionSnapshot(
            SessionStatus.Active,
            _mode,
            _countdown.IsUnlimited,
            _countdown.TotalDuration,
            _countdown.Elapsed,
            _countdown.Remaining,
            _countdown.StartedAt,
            _countdown.ExpectedEnd);
    }

    private void ResetUnsafe()
    {
        _status = SessionStatus.Inactive;
        _countdown.Reset();
        _warningRaised = false;
        _ticks.Stop();
    }

    private PowerManagementException? TryReleaseUnsafe()
    {
        try
        {
            _power.Release();
            return null;
        }
        catch (PowerManagementException ex)
        {
            return ex;
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop(StopReason.ApplicationExit);
        lock (_gate) { _disposed = true; }
        _ticks.Tick -= OnTick;
        _ticks.Dispose();
    }
}
