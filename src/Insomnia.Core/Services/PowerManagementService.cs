using System.Collections.Concurrent;
using Insomnia.Core.Models;
using Insomnia.Core.Native;

namespace Insomnia.Core.Services;

/// <summary>
/// Owns one dedicated, long-lived thread. SetThreadExecutionState state belongs to the calling thread,
/// so every set and clear is marshalled onto that thread; the state is guaranteed to be released from
/// the same thread that established it. If the process dies, Windows drops the thread's request.
/// </summary>
public sealed class PowerManagementService : IPowerManagementService
{
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(5);

    private readonly INativePowerApi _api;
    private readonly BlockingCollection<Action> _queue = new();
    private readonly Thread _worker;
    private readonly object _stateGate = new();
    private PowerRequestMode? _activeMode;
    private int _disposed;

    public PowerManagementService(INativePowerApi api)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _worker = new Thread(RunWorker)
        {
            IsBackground = true,
            Name = "Insomnia.PowerManagement",
        };
        _worker.Start();
    }

    /// <summary>Managed thread id of the worker; exposed for diagnostics and tests.</summary>
    public int WorkerThreadId => _worker.ManagedThreadId;

    public PowerRequestMode? ActiveMode
    {
        get { lock (_stateGate) { return _activeMode; } }
    }

    public bool IsRequestActive => ActiveMode is not null;

    public void Apply(PowerRequestMode mode) => Invoke(() => ApplyOnWorker(mode));

    public void Release() => Invoke(ReleaseOnWorker);

    public static uint FlagsFor(PowerRequestMode mode) => mode switch
    {
        PowerRequestMode.SystemOnly =>
            (uint)(ExecutionStateFlags.ES_CONTINUOUS | ExecutionStateFlags.ES_SYSTEM_REQUIRED),
        PowerRequestMode.SystemAndDisplay =>
            (uint)(ExecutionStateFlags.ES_CONTINUOUS | ExecutionStateFlags.ES_SYSTEM_REQUIRED | ExecutionStateFlags.ES_DISPLAY_REQUIRED),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown power request mode."),
    };

    private void ApplyOnWorker(PowerRequestMode mode)
    {
        var flags = FlagsFor(mode);
        var previous = _api.SetThreadExecutionState(flags);
        if (previous == 0)
        {
            throw new PowerManagementException("Windows rejected the sleep prevention request.", _api.GetLastError());
        }

        lock (_stateGate) { _activeMode = mode; }
    }

    private void ReleaseOnWorker()
    {
        lock (_stateGate)
        {
            if (_activeMode is null)
            {
                return;
            }
        }

        var previous = _api.SetThreadExecutionState((uint)ExecutionStateFlags.ES_CONTINUOUS);

        // The request is treated as gone either way: reporting "active" after a failed clear would be a lie,
        // and the worker thread's state is dropped by Windows when the process exits.
        lock (_stateGate) { _activeMode = null; }

        if (previous == 0)
        {
            throw new PowerManagementException("Windows rejected the request to release sleep prevention.", _api.GetLastError());
        }
    }

    private void Invoke(Action action)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            throw new ObjectDisposedException(nameof(PowerManagementService));
        }

        if (Environment.CurrentManagedThreadId == _worker.ManagedThreadId)
        {
            action();
            return;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            _queue.Add(() =>
            {
                try
                {
                    action();
                    completion.SetResult();
                }
                catch (Exception ex)
                {
                    completion.SetException(ex);
                }
            });
        }
        catch (InvalidOperationException ex)
        {
            throw new ObjectDisposedException(nameof(PowerManagementService), ex);
        }

        // Wait on the handle rather than Task.Wait, which would wrap failures in AggregateException.
        if (!((IAsyncResult)completion.Task).AsyncWaitHandle.WaitOne(CallTimeout))
        {
            throw new PowerManagementException("The power management thread did not respond in time.");
        }

        // Rethrows the original PowerManagementException with its stack trace.
        completion.Task.GetAwaiter().GetResult();
    }

    private void RunWorker()
    {
        foreach (var work in _queue.GetConsumingEnumerable())
        {
            work();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (IsRequestActive)
        {
            var released = new ManualResetEventSlim();
            _queue.Add(() =>
            {
                try { ReleaseOnWorker(); }
                catch (PowerManagementException) { /* process exit clears thread state anyway */ }
                finally { released.Set(); }
            });
            released.Wait(CallTimeout);
        }

        _queue.CompleteAdding();
        _worker.Join(CallTimeout);
        _queue.Dispose();
    }
}
