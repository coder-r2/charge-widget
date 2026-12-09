using ChargeWidget.Core;
using Windows.Devices.Enumeration;

namespace ChargeWidget.Providers.Bluetooth;

/// <summary>
/// Bluetooth battery provider (SPEC §5.1). Everything comes from <b>device-node properties</b> via
/// CfgMgr32 (milliseconds), not from association-endpoint queries, which take 30–60 s (STATUS D-034).
/// <list type="bullet">
/// <item>One reading per physical device: nodes are grouped by MAC; the device node
/// (<c>BTHLE\DEV_…</c> / <c>BTHENUM\DEV_…</c>) supplies name, connected flag and category; the battery
/// may sit on the device node (LE) or on a service child node (Classic Hands-Free).</item>
/// <item>A device-kind <see cref="DeviceWatcher"/> (no radio discovery) raises <see cref="DevicesChanged"/>
/// when a Bluetooth device node appears, disappears, or its connected/battery property changes.</item>
/// </list>
/// </summary>
internal sealed class BluetoothProvider : IBatteryProvider
{
    internal const string WatcherAqs =
        "System.Devices.DeviceInstanceId:~<\"BTHLE\\DEV_\" OR System.Devices.DeviceInstanceId:~<\"BTHENUM\\DEV_\"";

    internal static readonly string[] WatchedProperties =
    [
        "{4340A6C5-93FA-4706-972C-7B648008A5A7} 2", // DEVPKEY_Device_DevNodeStatus (carries DN_DEVICE_DISCONNECTED)
        "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2", // DEVPKEY_Bluetooth_Battery
    ];

    private readonly object _gate = new();
    private DeviceWatcher? _watcher;
    private EventHandler? _devicesChanged;
    private volatile bool _enumerated;
    private bool _disposed;

    public string Name => "bluetooth";

    /// <summary>Subscribing starts the watcher; it runs until <see cref="Dispose"/>.</summary>
    public event EventHandler? DevicesChanged
    {
        add
        {
            lock (_gate)
            {
                _devicesChanged += value;
                StartWatcher();
            }
        }
        remove
        {
            lock (_gate) _devicesChanged -= value;
        }
    }

    public Task<IReadOnlyList<DeviceReading>> ReadAllAsync(CancellationToken ct) =>
        Task.Run(() => Merge(BluetoothNodeReader.ReadAll(), DateTimeOffset.Now), ct);

    /// <summary>
    /// Collapses all nodes of one MAC into one reading. MACs without a device node are ignored
    /// (not a paired device). Battery is reported only while connected: a disconnected device's last
    /// value is the registry's job (SPEC §4.2), not a possibly stale node value.
    /// </summary>
    internal static IReadOnlyList<DeviceReading> Merge(IEnumerable<BluetoothNode> nodes, DateTimeOffset now)
    {
        var readings = new List<DeviceReading>();
        foreach (var group in nodes.GroupBy(n => n.Mac, StringComparer.OrdinalIgnoreCase))
        {
            var deviceNodes = group.Where(n => n.IsDeviceNode).ToList();
            if (deviceNodes.Count == 0) continue;

            bool connected = deviceNodes.Any(n => n.IsConnected == true);
            int? battery = connected ? group.Select(n => n.Battery).FirstOrDefault(b => b is not null) : null;

            readings.Add(new DeviceReading(
                Id: $"bt:{group.Key.ToUpperInvariant()}",
                DefaultName: deviceNodes.Select(n => n.Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? group.Key.ToUpperInvariant(),
                Kind: KindOf(deviceNodes),
                IsConnected: connected,
                Percent: battery,
                IsCharging: null, // Windows does not expose Bluetooth charging state
                Timestamp: now,
                Source: "bluetooth"));
        }
        return readings;
    }

    private static DeviceKind KindOf(IReadOnlyList<BluetoothNode> deviceNodes)
    {
        foreach (var n in deviceNodes)
            if (BluetoothKindMapper.FromCategories(n.Categories) is var k && k != DeviceKind.Generic) return k;
        foreach (var n in deviceNodes)
            if (n.ClassOfDevice is uint cod && BluetoothKindMapper.FromClassOfDevice(cod) is var k && k != DeviceKind.Generic) return k;
        return DeviceKind.Generic;
    }

    private void StartWatcher()
    {
        if (_watcher is not null || _disposed) return;
        _enumerated = false;
        var watcher = DeviceInformation.CreateWatcher(WatcherAqs, WatchedProperties, DeviceInformationKind.Device);
        watcher.Added += (_, _) => Raise();
        watcher.Removed += (_, _) => Raise();
        watcher.Updated += (_, _) => Raise();
        watcher.EnumerationCompleted += (_, _) => _enumerated = true;
        watcher.Stopped += (sender, _) =>
        {
            lock (_gate)
            {
                if (_disposed || !ReferenceEquals(sender, _watcher)) return;
                _watcher = null;
                StartWatcher(); // aborted (e.g. radio reset): recreate
            }
        };
        _watcher = watcher;
        watcher.Start();
    }

    private void Raise()
    {
        if (!_enumerated) return; // ignore the initial "Added" burst
        _devicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        DeviceWatcher? watcher;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            watcher = _watcher;
            _watcher = null;
        }
        if (watcher is { Status: DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted })
            watcher.Stop();
    }
}
