using System;
using System.Threading;

namespace Insomnia.App.Helpers;

/// <summary>
/// Per-user single instance via a named mutex. A second launch signals the first one through a named event
/// so the running instance can bring its window to the front.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private const string Id = "Insomnia-7E1C2B8A-4F3D-4C9E-9B1A-2D6F8E0A5C31";

    private Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _registration;
    private bool _ownsMutex;

    public bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, $@"Local\{Id}.Mutex", out var createdNew);
        _ownsMutex = createdNew;
        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{Id}.Activate");
        return createdNew;
    }

    public void SignalExistingInstance() => _activateEvent?.Set();

    public void ListenForActivation(Action onActivate)
    {
        if (_activateEvent is null)
        {
            throw new InvalidOperationException("Call TryAcquire first.");
        }

        _registration = ThreadPool.RegisterWaitForSingleObject(
            _activateEvent, (_, _) => onActivate(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _registration = null;

        if (_ownsMutex && _mutex is not null)
        {
            try { _mutex.ReleaseMutex(); }
            catch (ApplicationException) { /* released by a different thread; OS frees it at exit */ }
            _ownsMutex = false;
        }

        _mutex?.Dispose();
        _mutex = null;
        _activateEvent?.Dispose();
        _activateEvent = null;
    }
}
