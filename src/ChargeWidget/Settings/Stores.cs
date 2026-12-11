namespace ChargeWidget.Settings;

/// <summary>The user's settings: loaded once, saved on every change (SPEC §4.5: changes apply immediately).</summary>
internal sealed class SettingsStore
{
    private readonly object _gate = new();
    private readonly string _path;
    private volatile AppSettings _current;

    public SettingsStore(string path)
    {
        _path = path;
        _current = Sanitize(JsonFile.Load(path, StoreJsonContext.Default.AppSettings));
    }

    public AppSettings Current => _current;

    /// <summary>Raised after <see cref="Current"/> changes, on the thread that made the change.</summary>
    public event EventHandler? Changed;

    public void SetThreshold(int percent) => Update(s => s with
    {
        LowBatteryThreshold = Math.Clamp(percent, AppSettings.MinThreshold, AppSettings.MaxThreshold),
    });

    public void SetNotificationsEnabled(bool enabled) => Update(s => s with { NotificationsEnabled = enabled });

    public void SetHidden(string deviceId, bool hidden) => UpdatePrefs(deviceId, p => p with { Hidden = hidden });

    /// <summary>Null or blank resets to the device's own name.</summary>
    public void SetCustomName(string deviceId, string? name) => UpdatePrefs(deviceId, p => p with { CustomName = CleanName(name) });

    private void UpdatePrefs(string deviceId, Func<DevicePrefs, DevicePrefs> change) => Update(s =>
    {
        var before = s.PrefsFor(deviceId);
        var after = change(before);
        if (after == before) return s;

        var devices = new Dictionary<string, DevicePrefs>(s.Devices);
        if (after == DevicePrefs.None) devices.Remove(deviceId);
        else devices[deviceId] = after;
        return s with { Devices = devices };
    });

    private void Update(Func<AppSettings, AppSettings> change)
    {
        lock (_gate)
        {
            var next = change(_current);
            if (next == _current) return;
            _current = next;
            JsonFile.Save(_path, next, StoreJsonContext.Default.AppSettings);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The file can be hand-edited, so repair anything out of range.</summary>
    private static AppSettings Sanitize(AppSettings s) => s with
    {
        LowBatteryThreshold = Math.Clamp(s.LowBatteryThreshold, AppSettings.MinThreshold, AppSettings.MaxThreshold),
        Devices = (s.Devices ?? new Dictionary<string, DevicePrefs>())
            .Where(d => d.Value is not null)
            .ToDictionary(d => d.Key, d => d.Value with { CustomName = CleanName(d.Value.CustomName) }),
    };

    private static string? CleanName(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();
}

/// <summary>Last known device readings and alert state (SPEC §7.1).</summary>
internal sealed class CacheStore(string path)
{
    private readonly object _gate = new();

    public DeviceCache Load()
    {
        var cache = JsonFile.Load(path, StoreJsonContext.Default.DeviceCache);
        return cache with
        {
            Devices = (cache.Devices ?? new Dictionary<string, CachedDevice>())
                .Where(d => d.Value is { Percent: >= 0 and <= 100 })
                .ToDictionary(d => d.Key, d => string.IsNullOrWhiteSpace(d.Value.Name) ? d.Value with { Name = d.Key } : d.Value),
        };
    }

    /// <summary>Takes the snapshot inside the lock, so concurrent saves cannot write an older snapshot last.</summary>
    public void Save(Func<DeviceCache> snapshot)
    {
        lock (_gate) JsonFile.Save(path, snapshot(), StoreJsonContext.Default.DeviceCache);
    }
}
