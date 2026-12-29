namespace Falchion.App.Services;

internal sealed class SingleInstanceGuard : IDisposable
{
    // Local\ is scoped to the current Windows user logon session and matches Inno Setup AppMutex.
    public const string MutexName = @"Local\Falchion-Lite.SingleInstance";
    public const string ActivateEventName = @"Local\Falchion-Lite.Activate";
    public const string ShutdownEventName = @"Local\Falchion-Lite.Shutdown";

    private readonly Mutex? _mutex;
    private readonly bool _ownsMutex;
    private readonly EventWaitHandle? _activateEvent;
    private readonly EventWaitHandle? _shutdownEvent;
    private RegisteredWaitHandle? _activateRegistration;
    private RegisteredWaitHandle? _shutdownRegistration;
    private bool _disposed;

    private SingleInstanceGuard(
        Mutex? mutex,
        bool ownsMutex,
        EventWaitHandle? activateEvent,
        EventWaitHandle? shutdownEvent)
    {
        _mutex = mutex;
        _ownsMutex = ownsMutex;
        _activateEvent = activateEvent;
        _shutdownEvent = shutdownEvent;
    }

    public bool IsPrimaryInstance => _ownsMutex;

    public static SingleInstanceGuard TryAcquire(
        string mutexName = MutexName,
        string activateEventName = ActivateEventName,
        string shutdownEventName = ShutdownEventName)
    {
        var mutex = new Mutex(initiallyOwned: false, mutexName);
        bool ownsMutex;
        try
        {
            ownsMutex = mutex.WaitOne(0, exitContext: false);
        }
        catch (AbandonedMutexException)
        {
            // Previous instance terminated unexpectedly; ownership is now transferred to this instance.
            ownsMutex = true;
        }

        if (!ownsMutex)
        {
            mutex.Dispose();
            return new SingleInstanceGuard(null, false, null, null);
        }

        var activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, activateEventName);
        var shutdownEvent = new EventWaitHandle(false, EventResetMode.AutoReset, shutdownEventName);
        return new SingleInstanceGuard(mutex, true, activateEvent, shutdownEvent);
    }

    public static bool SignalActivate(string activateEventName = ActivateEventName) =>
        TrySignalEvent(activateEventName);

    public static bool SignalShutdown(string shutdownEventName = ShutdownEventName) =>
        TrySignalEvent(shutdownEventName);

    public void StartListening(Action onActivate, Action onShutdown)
    {
        if (!_ownsMutex || _disposed)
            return;

        if (_activateEvent is not null && _activateRegistration is null)
        {
            _activateRegistration = ThreadPool.RegisterWaitForSingleObject(
                _activateEvent,
                static (state, timedOut) =>
                {
                    if (!timedOut)
                        ((Action)state!)();
                },
                onActivate,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }

        if (_shutdownEvent is not null && _shutdownRegistration is null)
        {
            _shutdownRegistration = ThreadPool.RegisterWaitForSingleObject(
                _shutdownEvent,
                static (state, timedOut) =>
                {
                    if (!timedOut)
                        ((Action)state!)();
                },
                onShutdown,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        _activateRegistration?.Unregister(null);
        _activateRegistration = null;
        _shutdownRegistration?.Unregister(null);
        _shutdownRegistration = null;

        _activateEvent?.Dispose();
        _shutdownEvent?.Dispose();

        if (_mutex is not null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // Ignore if already released or disposed on a different thread during shutdown.
                }
            }

            _mutex.Dispose();
        }
    }

    private static bool TrySignalEvent(string eventName)
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            using var handle = EventWaitHandle.OpenExisting(eventName);
            return handle.Set();
        }
        catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }
}
