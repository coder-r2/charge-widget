using Windows.Win32;

namespace ChargeWidget.Platform;

/// <summary>
/// One instance per user session (SPEC §7.3): a named mutex, plus a named event through which a second launch
/// asks the running instance to open its flyout.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string Name = @"Local\ChargeWidget-5E1F3B7A";
    private const string ShowEventName = Name + "-show";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _show;
    private RegisteredWaitHandle? _wait;

    private SingleInstance(Mutex mutex, EventWaitHandle show)
    {
        _mutex = mutex;
        _show = show;
    }

    /// <summary>Null if another instance is already running.</summary>
    public static SingleInstance? TryAcquire()
    {
        var mutex = new Mutex(initiallyOwned: true, Name, out bool created);
        if (!created)
        {
            mutex.Dispose();
            return null;
        }
        return new SingleInstance(mutex, OpenShowEvent());
    }

    /// <summary>Asks the running instance to show its flyout, letting it take the foreground from us.</summary>
    public static void SignalRunningInstance()
    {
        PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
        // Opens or creates: if the first instance has not created the event yet, it stays set until it does.
        using var show = OpenShowEvent();
        show.Set();
    }

    /// <summary>Calls <paramref name="onShowRequested"/> on a pool thread for each signal.</summary>
    public void OnShowRequested(Action onShowRequested) =>
        _wait = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => onShowRequested(), null, Timeout.Infinite, executeOnlyOnce: false);

    private static EventWaitHandle OpenShowEvent() => new(false, EventResetMode.AutoReset, ShowEventName);

    /// <summary>Call on the thread that acquired the instance (the mutex is thread-owned).</summary>
    public void Dispose()
    {
        _wait?.Unregister(null);
        _show.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
