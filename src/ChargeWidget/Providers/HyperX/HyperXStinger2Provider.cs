using System.IO;
using ChargeWidget.Core;
using ChargeWidget.Platform.Devices;
using ChargeWidget.Platform.Hid;
using Windows.Win32;
using static ChargeWidget.Providers.HyperX.Stinger2Protocol;

namespace ChargeWidget.Providers.HyperX;

/// <summary>An opened dongle control channel and the product name the dongle reports.</summary>
internal sealed record OpenedDongle(IHidReportChannel Channel, string? ProductName);

/// <summary>
/// HyperX Cloud Stinger 2 Wireless through its USB dongle, by direct HID (SPEC §5.2), built to
/// <c>docs/stinger2-protocol.md</c>. Three states (protocol doc §5):
/// <list type="bullet">
/// <item>dongle absent → no reading (the registry greys a previously seen headset);</item>
/// <item>dongle present, battery query unanswered → headset off (disconnected);</item>
/// <item>battery reply → connected, with % and charging.</item>
/// </list>
/// Connection pushes and dongle plug/unplug raise <see cref="DevicesChanged"/> so the scheduler re-reads at once.
/// Only the allow-listed battery and charging requests are ever sent (SPEC §5.2, STATUS D-026).
/// </summary>
internal sealed class HyperXStinger2Provider : IBatteryProvider
{
    public const string DeviceId = "hyperx:03F0:0D93";
    public const string FallbackName = "HyperX Cloud Stinger 2 Wireless";

    /// <summary>
    /// A session that fails sooner than this after opening does not raise <see cref="DevicesChanged"/>:
    /// otherwise a dongle that opens but cannot be read would be re-opened in a tight loop.
    /// </summary>
    public static readonly TimeSpan MinSessionAgeForFailureEvent = TimeSpan.FromSeconds(5);

    private readonly Func<OpenedDongle?> _open;
    private readonly Func<Action, IDisposable?> _watchDongle;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _oneRead = new(1, 1);
    private readonly object _gate = new();

    // Guarded by _gate.
    private Stinger2Session? _session;
    private string _name = FallbackName;
    private IDisposable? _dongleWatch;
    private EventHandler? _devicesChanged;
    private bool _disposed;

    public HyperXStinger2Provider()
        : this(OpenDongle, WatchDongle, TimeProvider.System)
    {
    }

    /// <param name="open">Opens the control collection; null when the dongle is not plugged in.</param>
    /// <param name="watchDongle">Starts calling back on dongle arrival/removal; null if unavailable.</param>
    internal HyperXStinger2Provider(Func<OpenedDongle?> open, Func<Action, IDisposable?> watchDongle, TimeProvider time)
    {
        _open = open;
        _watchDongle = watchDongle;
        _time = time;
    }

    public string Name => "hyperx";

    /// <summary>Subscribing starts the dongle plug/unplug watch; it runs until <see cref="Dispose"/>.</summary>
    public event EventHandler? DevicesChanged
    {
        add
        {
            lock (_gate)
            {
                _devicesChanged += value;
                if (_dongleWatch is null && !_disposed) _dongleWatch = _watchDongle(Raise);
            }
        }
        remove
        {
            lock (_gate) _devicesChanged -= value;
        }
    }

    public async Task<IReadOnlyList<DeviceReading>> ReadAllAsync(CancellationToken ct)
    {
        await _oneRead.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await ReadCoreAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _oneRead.Release();
        }
    }

    private async Task<IReadOnlyList<DeviceReading>> ReadCoreAsync(CancellationToken ct)
    {
        var session = GetOrOpenSession();
        if (session is null) return []; // dongle absent

        try
        {
            // One retry: a reply is occasionally lost while the headset is on (STATUS D-044).
            var battery = await session.QueryAsync(Command.Battery, ct).ConfigureAwait(false)
                          ?? await session.QueryAsync(Command.Battery, ct).ConfigureAwait(false);
            if (battery is not { } b) return [Reading(connected: false, percent: null, charging: null)]; // headset off

            int? percent = BatteryPercent(b);
            if (percent is null) Log.Warn($"hyperx: battery byte out of range: {b.Byte7}");

            var charging = await session.QueryAsync(Command.Charging, ct).ConfigureAwait(false);
            return [Reading(connected: true, percent, charging is { } c ? IsCharging(c.Byte4) : null)];
        }
        catch (IOException ex)
        {
            // Dongle unplugged (or its handle broke): absent until it is back (protocol doc §5).
            Log.Info($"hyperx: dongle connection lost ({ex.Message})");
            CloseSession(session);
            return [];
        }
    }

    private Stinger2Session? GetOrOpenSession()
    {
        Stinger2Session? dead;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_session is { IsFaulted: false }) return _session;
            dead = _session;
        }
        if (dead is not null) CloseSession(dead);

        // Throws if the dongle is present but cannot be opened: the scheduler counts that as a failure.
        if (_open() is not { } dongle) return null;

        var session = new Stinger2Session(dongle.Channel, _time, OnConnectionPush, OnSessionFailed);
        lock (_gate)
        {
            if (_disposed)
            {
                session.Dispose();
                ObjectDisposedException.ThrowIf(true, this);
            }
            _session = session;
            _name = string.IsNullOrWhiteSpace(dongle.ProductName) ? FallbackName : dongle.ProductName.Trim();
        }
        session.Start();
        Log.Info($"hyperx: dongle opened ({_name})");
        return session;
    }

    private void CloseSession(Stinger2Session session)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_session, session)) _session = null;
        }
        session.Dispose();
    }

    private DeviceReading Reading(bool connected, int? percent, bool? charging)
    {
        string name;
        lock (_gate) name = _name;
        return new DeviceReading(DeviceId, name, DeviceKind.Headset, connected, percent, charging, _time.GetLocalNow(), "hyperx-hid");
    }

    private void OnConnectionPush(bool? connected)
    {
        Log.Info($"hyperx: headset {connected switch { true => "connected", false => "disconnected", null => "state unknown" }} (dongle push)");
        Raise(); // re-read: a reply confirms "connected" and fetches %, a timeout confirms "off"
    }

    private void OnSessionFailed(Exception ex)
    {
        Log.Info($"hyperx: dongle read loop ended ({ex.Message})");
        Stinger2Session? session;
        lock (_gate) session = _session;
        if (session is not null && _time.GetElapsedTime(session.OpenedAt) >= MinSessionAgeForFailureEvent) Raise();
    }

    private void Raise()
    {
        EventHandler? handler;
        lock (_gate) handler = _disposed ? null : _devicesChanged;
        handler?.Invoke(this, EventArgs.Empty);
    }

    private static OpenedDongle? OpenDongle()
    {
        var control = HidEnumerator.Enumerate(VendorId, ProductId).FirstOrDefault(IsControlCollection);
        return control is null ? null : new OpenedDongle(HidConnection.Open(control), control.Product);
    }

    private static IDisposable? WatchDongle(Action onChange)
    {
        try
        {
            PInvoke.HidD_GetHidGuid(out Guid hidInterface);
            return new DeviceInterfaceNotifier(hidInterface, (path, _) =>
            {
                if (IsDonglePath(path)) onChange();
            });
        }
        catch (Exception ex)
        {
            // Without notifications the dongle is still found by the 60 s poll.
            Log.Error("hyperx: cannot watch for dongle plug/unplug", ex);
            return null;
        }
    }

    public void Dispose()
    {
        Stinger2Session? session;
        IDisposable? watch;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            session = _session;
            _session = null;
            watch = _dongleWatch;
            _dongleWatch = null;
        }
        watch?.Dispose();
        session?.Dispose();
    }
}
