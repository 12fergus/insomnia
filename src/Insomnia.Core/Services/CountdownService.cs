using Insomnia.Core.Helpers;

namespace Insomnia.Core.Services;

/// <summary>
/// Countdown arithmetic based on a monotonic clock. Remaining time is always derived from
/// (now - start) instead of counting timer ticks, so missed ticks, clock changes and suspend do not drift it.
/// </summary>
public sealed class CountdownService
{
    /// <summary>Upper bound for a session, including extensions.</summary>
    public static readonly TimeSpan MaxTotalDuration = TimeSpan.FromDays(30);

    private readonly IClock _clock;
    private long _startMilliseconds;
    private TimeSpan? _duration;

    public CountdownService(IClock clock)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public bool IsRunning { get; private set; }

    public bool IsUnlimited => IsRunning && _duration is null;

    public TimeSpan? TotalDuration => IsRunning ? _duration : null;

    public TimeSpan Elapsed =>
        IsRunning ? TimeSpan.FromMilliseconds(Math.Max(0, _clock.MonotonicMilliseconds - _startMilliseconds)) : TimeSpan.Zero;

    public TimeSpan? Remaining
    {
        get
        {
            if (!IsRunning || _duration is null)
            {
                return null;
            }

            var remaining = _duration.Value - Elapsed;
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }

    public bool IsExpired => IsRunning && _duration is not null && Elapsed >= _duration.Value;

    /// <summary>Start time projected from current wall clock minus monotonic elapsed time.</summary>
    public DateTimeOffset? StartedAt => IsRunning ? _clock.Now - Elapsed : null;

    /// <summary>Expected completion projected from current wall clock plus remaining time.</summary>
    public DateTimeOffset? ExpectedEnd => Remaining is { } remaining ? _clock.Now + remaining : null;

    /// <param name="duration">Session length, or null for unlimited.</param>
    public void Start(TimeSpan? duration)
    {
        if (duration is { } d)
        {
            if (d < DurationValidator.MinDuration)
            {
                throw new ArgumentOutOfRangeException(nameof(duration), d, "Duration must be at least 1 minute.");
            }

            if (d > MaxTotalDuration)
            {
                throw new ArgumentOutOfRangeException(nameof(duration), d, "Duration exceeds the maximum session length.");
            }
        }

        _startMilliseconds = _clock.MonotonicMilliseconds;
        _duration = duration;
        IsRunning = true;
    }

    public void Extend(TimeSpan amount)
    {
        if (!IsRunning)
        {
            throw new InvalidOperationException("No countdown is running.");
        }

        if (_duration is null)
        {
            throw new InvalidOperationException("An unlimited session cannot be extended.");
        }

        if (amount <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Extension must be positive.");
        }

        // Extending an already-expired countdown counts from now rather than resurrecting lost time.
        var baseline = _duration.Value > Elapsed ? _duration.Value : Elapsed;
        var extended = baseline + amount;
        if (extended > MaxTotalDuration)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Extension exceeds the maximum session length.");
        }

        _duration = extended;
    }

    public void Reset()
    {
        IsRunning = false;
        _duration = null;
        _startMilliseconds = 0;
    }
}
