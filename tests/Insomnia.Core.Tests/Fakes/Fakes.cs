using Insomnia.Core.Models;
using Insomnia.Core.Native;
using Insomnia.Core.Services;

namespace Insomnia.Core.Tests.Fakes;

public sealed class FakeClock : IClock
{
    public long MonotonicMilliseconds { get; private set; } = 1_000_000;

    public DateTimeOffset Now { get; set; } = new(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(2));

    /// <summary>Advances both monotonic time and wall clock, as real time passing does.</summary>
    public void Advance(TimeSpan amount)
    {
        MonotonicMilliseconds += (long)amount.TotalMilliseconds;
        Now += amount;
    }

    /// <summary>Changes only the wall clock (user or NTP adjusts the system time).</summary>
    public void ChangeWallClock(TimeSpan delta) => Now += delta;
}

public sealed class FakeNativePowerApi : INativePowerApi
{
    private readonly object _gate = new();
    private uint _state;

    public List<(uint Flags, int ThreadId)> Calls { get; } = [];

    /// <summary>When set, the next calls return 0 (failure) with this Win32 error.</summary>
    public int? FailWithError { get; set; }

    public uint CurrentState { get { lock (_gate) { return _state; } } }

    public uint SetThreadExecutionState(uint flags)
    {
        lock (_gate)
        {
            Calls.Add((flags, Environment.CurrentManagedThreadId));
            if (FailWithError is not null)
            {
                return 0;
            }

            var previous = _state | (uint)ExecutionStateFlags.ES_CONTINUOUS;
            _state = flags;
            return previous;
        }
    }

    public int GetLastError() => FailWithError ?? 0;
}

public sealed class FakePowerService : IPowerManagementService
{
    public PowerRequestMode? ActiveMode { get; private set; }
    public bool IsRequestActive => ActiveMode is not null;
    public bool FailApply { get; set; }
    public bool FailRelease { get; set; }
    public int ApplyCount { get; private set; }
    public int ReleaseCount { get; private set; }

    public void Apply(PowerRequestMode mode)
    {
        ApplyCount++;
        if (FailApply)
        {
            throw new PowerManagementException("simulated apply failure", 87);
        }

        ActiveMode = mode;
    }

    public void Release()
    {
        ReleaseCount++;
        var wasActive = ActiveMode is not null;
        ActiveMode = null;
        if (FailRelease && wasActive)
        {
            throw new PowerManagementException("simulated release failure", 5);
        }
    }

    public void Dispose() => ActiveMode = null;
}

public sealed class ManualTickSource : ITickSource
{
    public event EventHandler? Tick;
    public bool IsRunning { get; private set; }
    public void Start() => IsRunning = true;
    public void Stop() => IsRunning = false;
    public void Fire() => Tick?.Invoke(this, EventArgs.Empty);
    public void Dispose() => IsRunning = false;
}

public sealed class RecordingPresenter : INotificationPresenter
{
    public List<(string Title, string Message, NotificationKind Kind)> Shown { get; } = [];

    public void Show(string title, string message, NotificationKind kind) => Shown.Add((title, message, kind));
}

public sealed class SessionHarness
{
    public FakeClock Clock { get; } = new();
    public FakePowerService Power { get; } = new();
    public ManualTickSource Ticks { get; } = new();
    public CountdownService Countdown { get; }
    public SessionService Session { get; }

    public SessionHarness()
    {
        Countdown = new CountdownService(Clock);
        Session = new SessionService(Power, Countdown, Ticks);
    }

    public void Advance(TimeSpan amount)
    {
        Clock.Advance(amount);
        Ticks.Fire();
    }
}
