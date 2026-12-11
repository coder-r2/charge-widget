using ChargeWidget.Settings;

namespace ChargeWidget.Core;

/// <summary>A device as the UI should show it: live data, last-known data and user choices combined.</summary>
/// <param name="Percent">Connected: the live value (null = show "—"). Disconnected: the last known value.</param>
/// <param name="IsCharging">True only if connected and the provider positively reports charging (SPEC §4.2).</param>
/// <param name="LastSeen">When the device was last seen connected.</param>
internal sealed record DeviceState(
    string Id,
    string DisplayName,
    string DefaultName,
    DeviceKind Kind,
    bool IsConnected,
    int? Percent,
    bool IsCharging,
    DateTimeOffset LastSeen,
    bool IsHidden);

/// <summary>One device's change. <c>Before</c> is null for a new device, <c>After</c> for a forgotten one.</summary>
internal sealed record DeviceChange(DeviceState? Before, DeviceState? After);

/// <summary>
/// Every device that has ever reported a battery (SPEC §4.2, §4.5, §5.1). Merges provider readings with the
/// last-known cache and the user's hide/rename choices. Thread-safe; events are raised outside the lock.
/// </summary>
internal sealed class DeviceRegistry : IDisposable
{
    /// <param name="Provider">Provider that last reported the device; null until one does in this run.</param>
    private sealed record Entry(
        string Name,
        DeviceKind Kind,
        bool IsConnected,
        int? LivePercent,
        int LastPercent,
        bool? Charging,
        DateTimeOffset LastSeen,
        string? Provider);

    private readonly object _gate = new();
    private readonly SettingsStore _settings;
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private IReadOnlyList<DeviceState> _all;

    public DeviceRegistry(DeviceCache cache, SettingsStore settings)
    {
        _settings = settings;
        foreach (var (id, d) in cache.Devices)
        {
            if (d.Percent is not int percent) continue;
            _entries[id] = new Entry(d.Name, d.Kind, IsConnected: false, LivePercent: null, percent, d.Charging, d.LastSeen, Provider: null);
        }
        _all = Build();
        _settings.Changed += OnSettingsChanged;
    }

    /// <summary>Raised with only the devices whose state changed. A newer <c>LastSeen</c> alone is not a change.</summary>
    public event EventHandler<IReadOnlyList<DeviceChange>>? Changed;

    /// <summary>Every known device including hidden ones, in display order.</summary>
    public IReadOnlyList<DeviceState> All
    {
        get { lock (_gate) return _all; }
    }

    /// <summary>The devices to show, in display order.</summary>
    public IReadOnlyList<DeviceState> Visible => [.. All.Where(d => !d.IsHidden)];

    /// <summary>Takes one provider's complete result. Its devices that are missing from it become disconnected.</summary>
    public void Apply(string provider, IReadOnlyList<DeviceReading> readings) => Mutate(() =>
    {
        var reported = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in readings)
        {
            reported.Add(r.Id);
            bool known = _entries.TryGetValue(r.Id, out var old);
            if (!known && r.Percent is null) continue; // never reported a battery: not shown (SPEC §5.1)

            _entries[r.Id] = new Entry(
                r.DefaultName,
                r.Kind,
                r.IsConnected,
                LivePercent: r.IsConnected ? r.Percent : null,
                LastPercent: r.Percent ?? old!.LastPercent,
                Charging: r.IsConnected ? r.IsCharging : old?.Charging,
                LastSeen: r.IsConnected || old is null ? r.Timestamp : old.LastSeen,
                provider);
        }
        DisconnectWhere(id => !reported.Contains(id), provider);
        return true;
    });

    /// <summary>The provider keeps failing: its devices fall back to their last known values, greyed (SPEC §7.5).</summary>
    public void MarkUnavailable(string provider) => Mutate(() =>
    {
        DisconnectWhere(_ => true, provider);
        return true;
    });

    /// <summary>Drops a disconnected device (SPEC §4.5). It returns by itself if it connects again.</summary>
    public bool Forget(string id) => Mutate(() =>
        _entries.TryGetValue(id, out var entry) && !entry.IsConnected && _entries.Remove(id));

    public DeviceCache ExportCache(Func<string, bool> isAlertArmed)
    {
        lock (_gate)
        {
            return new DeviceCache
            {
                Devices = _entries.ToDictionary(e => e.Key, e => new CachedDevice
                {
                    Name = e.Value.Name,
                    Kind = e.Value.Kind,
                    Percent = e.Value.LastPercent,
                    Charging = e.Value.Charging,
                    LastSeen = e.Value.LastSeen,
                    AlertArmed = isAlertArmed(e.Key),
                }),
            };
        }
    }

    public void Dispose() => _settings.Changed -= OnSettingsChanged;

    private void OnSettingsChanged(object? sender, EventArgs e) => Mutate(() => true);

    private void DisconnectWhere(Func<string, bool> match, string provider)
    {
        foreach (var (id, entry) in _entries.ToList())
        {
            if (entry.Provider == provider && entry.IsConnected && match(id))
                _entries[id] = entry with { IsConnected = false, LivePercent = null };
        }
    }

    private bool Mutate(Func<bool> change)
    {
        List<DeviceChange> changes;
        bool result;
        lock (_gate)
        {
            result = change();
            var before = _all;
            _all = Build();
            changes = Diff(before, _all);
        }
        if (changes.Count > 0) Changed?.Invoke(this, changes);
        return result;
    }

    private IReadOnlyList<DeviceState> Build()
    {
        var settings = _settings.Current;
        var states = _entries.Select(e =>
        {
            var (id, entry) = e;
            var prefs = settings.PrefsFor(id);
            return new DeviceState(
                id,
                prefs.CustomName ?? entry.Name,
                entry.Name,
                entry.Kind,
                entry.IsConnected,
                entry.IsConnected ? entry.LivePercent : entry.LastPercent,
                entry.IsConnected && entry.Charging == true,
                entry.LastSeen,
                prefs.Hidden);
        }).ToList();

        // Connected A→Z, then disconnected with the most recently seen first (SPEC §4.2).
        return
        [
            .. states.Where(s => s.IsConnected)
                .OrderBy(s => s.DisplayName, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.Id, StringComparer.Ordinal),
            .. states.Where(s => !s.IsConnected)
                .OrderByDescending(s => s.LastSeen).ThenBy(s => s.DisplayName, StringComparer.CurrentCultureIgnoreCase),
        ];
    }

    private static List<DeviceChange> Diff(IReadOnlyList<DeviceState> before, IReadOnlyList<DeviceState> after)
    {
        var old = before.ToDictionary(s => s.Id, StringComparer.Ordinal);
        var changes = new List<DeviceChange>();
        foreach (var now in after)
        {
            old.Remove(now.Id, out var was);
            if (was is null || was with { LastSeen = now.LastSeen } != now) changes.Add(new DeviceChange(was, now));
        }
        changes.AddRange(old.Values.Select(gone => new DeviceChange(gone, null)));
        return changes;
    }
}
