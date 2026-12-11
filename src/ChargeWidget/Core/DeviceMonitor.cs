using ChargeWidget.Settings;

namespace ChargeWidget.Core;

/// <summary>
/// The app minus its UI: providers → scheduler → registry → alerts, with the last-known cache kept on disk
/// (SPEC §6.1). Owns the providers it is given.
/// </summary>
internal sealed class DeviceMonitor : IDisposable
{
    /// <summary>Delay before saving a change, so a burst becomes one write.</summary>
    public static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(2);

    /// <summary>How stale "last seen" may get on disk while nothing else changes.</summary>
    public static readonly TimeSpan LastSeenSaveInterval = TimeSpan.FromMinutes(10);

    private readonly IReadOnlyList<IBatteryProvider> _providers;
    private readonly CacheStore _cacheStore;
    private readonly AlertService _alerts;
    private readonly RefreshScheduler _scheduler;
    private readonly TimeProvider _time;
    private readonly ITimer _saveTimer;
    private readonly object _saveGate = new();
    private bool _savePending;
    private long _lastSave;
    private bool _disposed;

    public DeviceMonitor(
        IReadOnlyList<IBatteryProvider> providers,
        SettingsStore settings,
        CacheStore cacheStore,
        INotificationSink notifications,
        TimeProvider? time = null)
    {
        _providers = providers;
        _cacheStore = cacheStore;
        _time = time ?? TimeProvider.System;
        _lastSave = _time.GetTimestamp();
        _saveTimer = _time.CreateTimer(_ => OnSaveTimer(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        var cache = cacheStore.Load();
        Registry = new DeviceRegistry(cache, settings);
        Registry.Changed += (_, _) => RequestSave();
        _alerts = new AlertService(settings, notifications);
        _alerts.Restore(cache);
        _scheduler = new RefreshScheduler(providers, OnRead, p => Registry.MarkUnavailable(p.Name), _time);
    }

    public DeviceRegistry Registry { get; }

    public void Start() => _scheduler.Start();

    /// <inheritdoc cref="RefreshScheduler.RefreshNow"/>
    public void RefreshNow() => _scheduler.RefreshNow();

    /// <inheritdoc cref="DeviceRegistry.Forget"/>
    public bool Forget(string deviceId)
    {
        if (!Registry.Forget(deviceId)) return false;
        _alerts.Forget(deviceId);
        return true;
    }

    private void OnRead(IBatteryProvider provider, IReadOnlyList<DeviceReading> readings)
    {
        if (Log.IsVerbose)
            foreach (var r in readings) Log.Debug($"{provider.Name}: {r}");

        Registry.Apply(provider.Name, readings);

        var ids = readings.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        bool alertsChanged = _alerts.Process(Registry.All.Where(d => ids.Contains(d.Id)));
        if (alertsChanged || _time.GetElapsedTime(_lastSave) >= LastSeenSaveInterval) RequestSave();
    }

    private void RequestSave()
    {
        lock (_saveGate)
        {
            if (_savePending || _disposed) return;
            _savePending = true;
            _saveTimer.Change(SaveDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnSaveTimer()
    {
        lock (_saveGate)
        {
            if (_disposed) return;
            _savePending = false;
            _lastSave = _time.GetTimestamp();
        }
        SaveCache();
    }

    private void SaveCache() => _cacheStore.Save(() => Registry.ExportCache(_alerts.IsArmed));

    public void Dispose()
    {
        lock (_saveGate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        _scheduler.Dispose();
        _saveTimer.Dispose();
        SaveCache();
        Registry.Dispose();
        foreach (var provider in _providers) provider.Dispose();
    }
}
