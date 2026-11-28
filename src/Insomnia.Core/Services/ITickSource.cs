namespace Insomnia.Core.Services;

/// <summary>Periodic heartbeat that drives re-evaluation of the session. Ticks only trigger recalculation.</summary>
public interface ITickSource : IDisposable
{
    event EventHandler? Tick;

    void Start();

    void Stop();
}

public sealed class ThreadingTickSource : ITickSource
{
    private readonly Timer _timer;
    private readonly TimeSpan _interval;
    private int _disposed;

    /// <param name="interval">Sub-second by default so the displayed second never skips.</param>
    public ThreadingTickSource(TimeSpan? interval = null)
    {
        _interval = interval ?? TimeSpan.FromMilliseconds(250);
        _timer = new Timer(_ => Tick?.Invoke(this, EventArgs.Empty), null, Timeout.Infinite, Timeout.Infinite);
    }

    public event EventHandler? Tick;

    public void Start()
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            _timer.Change(TimeSpan.Zero, _interval);
        }
    }

    public void Stop()
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _timer.Dispose();
        }
    }
}
