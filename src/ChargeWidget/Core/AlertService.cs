using ChargeWidget.Settings;

namespace ChargeWidget.Core;

/// <summary>Shows a notification to the user (SPEC §4.6).</summary>
internal interface INotificationSink
{
    void Show(string message);
}

/// <summary>
/// Low-battery alerts (SPEC §4.6). Each device is "armed" until its alert fires, and re-arms once it is
/// charging or clearly above the threshold. State survives restarts through the device cache.
/// </summary>
internal sealed class AlertService(SettingsStore settings, INotificationSink sink)
{
    /// <summary>Re-arm only this far above the threshold, so coarse 10% readings cannot flap.</summary>
    public const int Hysteresis = 5;

    private readonly object _gate = new();
    private readonly HashSet<string> _disarmed = new(StringComparer.Ordinal);

    /// <summary>Loads the state of the previous run. A device that was already low then must not alert again now.</summary>
    public void Restore(DeviceCache cache)
    {
        int threshold = settings.Current.LowBatteryThreshold;
        lock (_gate)
        {
            foreach (var (id, device) in cache.Devices)
                if (!device.AlertArmed || device.Percent <= threshold) _disarmed.Add(id);
        }
    }

    public bool IsArmed(string deviceId)
    {
        lock (_gate) return !_disarmed.Contains(deviceId);
    }

    public void Forget(string deviceId)
    {
        lock (_gate) _disarmed.Remove(deviceId);
    }

    /// <summary>Evaluates fresh readings. Returns true if any device's armed state changed (so it needs saving).</summary>
    public bool Process(IEnumerable<DeviceState> devices)
    {
        var current = settings.Current;
        var messages = new List<string>();
        bool changed = false;
        lock (_gate)
        {
            foreach (var d in devices)
            {
                bool armed = !_disarmed.Contains(d.Id);
                var (nowArmed, fire) = Evaluate(armed, d, current);
                if (fire) messages.Add($"{d.DisplayName} battery low — {d.Percent}%");
                if (nowArmed == armed) continue;
                changed = true;
                if (nowArmed) _disarmed.Remove(d.Id);
                else _disarmed.Add(d.Id);
            }
        }

        foreach (var message in messages)
        {
            try
            {
                sink.Show(message);
            }
            catch (Exception ex)
            {
                Log.Error("Cannot show a low-battery notification", ex);
            }
        }
        return changed;
    }

    /// <summary>The alert rule, as a pure function.</summary>
    internal static (bool Armed, bool Fire) Evaluate(bool armed, DeviceState device, AppSettings settings)
    {
        if (!device.IsConnected || device.Percent is not int percent) return (armed, false);
        if (device.IsCharging) return (true, false); // no point nagging on the charger; alert again after unplugging
        if (percent > settings.LowBatteryThreshold + Hysteresis) return (true, false);

        bool fire = armed && percent <= settings.LowBatteryThreshold && settings.NotificationsEnabled && !device.IsHidden;
        return (armed && !fire, fire);
    }
}
