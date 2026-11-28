namespace Insomnia.Core.Services;

public interface IClock
{
    /// <summary>
    /// Monotonic milliseconds. Not affected by wall-clock changes; keeps counting while the machine
    /// is suspended (GetTickCount64 semantics), so sleep time is counted against the session.
    /// </summary>
    long MonotonicMilliseconds { get; }

    /// <summary>Current local wall-clock time, used only for display.</summary>
    DateTimeOffset Now { get; }
}

public sealed class SystemClock : IClock
{
    public long MonotonicMilliseconds => Environment.TickCount64;

    public DateTimeOffset Now => DateTimeOffset.Now;
}
