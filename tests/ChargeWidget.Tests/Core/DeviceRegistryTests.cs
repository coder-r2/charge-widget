using ChargeWidget.Core;
using ChargeWidget.Settings;

namespace ChargeWidget.Tests.Core;

/// <summary>PLAN P2.4: merge, last-known values, hide/rename, ordering (SPEC §4.2, §4.5, §5.1, §7.5).</summary>
public sealed class DeviceRegistryTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly SettingsStore _settings;
    private readonly List<DeviceChange> _changes = [];

    public DeviceRegistryTests() => _settings = new SettingsStore(_dir.File("settings.json"));

    public void Dispose() => _dir.Dispose();

    private DeviceRegistry New(DeviceCache? cache = null)
    {
        var registry = new DeviceRegistry(cache ?? new DeviceCache(), _settings);
        registry.Changed += (_, changes) => _changes.AddRange(changes);
        return registry;
    }

    private static DeviceCache Cache(string id, int percent, bool? charging = null) => new()
    {
        Devices = new Dictionary<string, CachedDevice>
        {
            [id] = new() { Name = "Cached " + id, Kind = DeviceKind.Headset, Percent = percent, Charging = charging, LastSeen = Make.T0 },
        },
    };

    [Fact]
    public void ConnectedDevice_ShowsLiveValue()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", 80, charging: true)]);

        var d = Assert.Single(registry.Visible);
        Assert.True(d.IsConnected);
        Assert.Equal(80, d.Percent);
        Assert.True(d.IsCharging);
    }

    [Fact]
    public void Disconnected_KeepsLastKnownValue_AndLastSeen_ButNeverCharging()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", 80, charging: true)]);
        registry.Apply("p", [Make.Reading("a", null, connected: false, at: Make.T0.AddHours(2))]);

        var d = Assert.Single(registry.Visible);
        Assert.False(d.IsConnected);
        Assert.Equal(80, d.Percent);
        Assert.False(d.IsCharging);
        Assert.Equal(Make.T0, d.LastSeen);
    }

    [Fact]
    public void ConnectedWithUnknownBattery_ShowsUnknown_ThenLastKnownAgainWhenDisconnected()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", 80)]);

        registry.Apply("p", [Make.Reading("a", null)]);
        Assert.Null(Assert.Single(registry.All).Percent);

        registry.Apply("p", [Make.Reading("a", null, connected: false)]);
        Assert.Equal(80, Assert.Single(registry.All).Percent);
    }

    [Fact]
    public void DeviceThatNeverReportedABattery_IsNotShown()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", null), Make.Reading("b", null, connected: false)]);
        Assert.Empty(registry.All);
        Assert.Empty(_changes);
    }

    [Fact]
    public void DeviceMissingFromResult_BecomesDisconnected_ButOnlyForThatProvider()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", 80)]);
        registry.Apply("q", [Make.Reading("b", 70)]);

        registry.Apply("p", []);

        Assert.False(registry.All.Single(d => d.Id == "a").IsConnected);
        Assert.True(registry.All.Single(d => d.Id == "b").IsConnected);
    }

    [Fact]
    public void UnavailableProvider_GreysItsDevices_AndRecovers()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", 80)]);

        registry.MarkUnavailable("p");
        Assert.False(registry.All[0].IsConnected);
        Assert.Equal(80, registry.All[0].Percent);

        registry.Apply("p", [Make.Reading("a", 79)]);
        Assert.True(registry.All[0].IsConnected);
        Assert.Equal(79, registry.All[0].Percent);
    }

    [Fact]
    public void Order_ConnectedByName_ThenDisconnectedByMostRecentlySeen()
    {
        var registry = New();
        registry.Apply("p",
        [
            Make.Reading("1", 50, name: "old", at: Make.T0.AddHours(-5)),
            Make.Reading("2", 50, name: "recent", at: Make.T0.AddHours(-1)),
        ]);
        registry.Apply("p", []);
        registry.Apply("q", [Make.Reading("3", 50, name: "Zed"), Make.Reading("4", 50, name: "alpha")]);

        Assert.Equal(["alpha", "Zed", "recent", "old"], registry.All.Select(d => d.DisplayName));
    }

    [Fact]
    public void Rename_And_Hide_ApplyImmediately()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", 80, name: "Epic M1")]);
        _changes.Clear();

        _settings.SetCustomName("a", "Mouse");
        Assert.Equal("Mouse", registry.Visible[0].DisplayName);
        Assert.Equal("Epic M1", registry.Visible[0].DefaultName);

        _settings.SetHidden("a", true);
        Assert.Empty(registry.Visible);
        Assert.Single(registry.All);

        Assert.Equal(2, _changes.Count);
    }

    [Fact]
    public void Changes_AreRaisedPerDevice_AndNotForIdenticalReadings()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", 80), Make.Reading("b", 70)]);
        Assert.Equal(2, _changes.Count);
        Assert.All(_changes, c => Assert.Null(c.Before));
        _changes.Clear();

        // Same values a minute later: LastSeen moves, but that alone is not a change.
        registry.Apply("p", [Make.Reading("a", 80, at: Make.T0.AddMinutes(1)), Make.Reading("b", 70, at: Make.T0.AddMinutes(1))]);
        Assert.Empty(_changes);
        Assert.Equal(Make.T0.AddMinutes(1), registry.All[0].LastSeen);

        registry.Apply("p", [Make.Reading("a", 79), Make.Reading("b", 70)]);
        var change = Assert.Single(_changes);
        Assert.Equal((80, 79), (change.Before!.Percent, change.After!.Percent));
    }

    [Fact]
    public void Cache_DevicesStartDisconnected_WithLastKnownValue()
    {
        var d = Assert.Single(New(Cache("a", 42, charging: true)).Visible);

        Assert.Equal(("Cached a", DeviceKind.Headset, 42), (d.DisplayName, d.Kind, d.Percent));
        Assert.False(d.IsConnected);
        Assert.False(d.IsCharging);
    }

    [Fact]
    public void ExportedCache_RoundTrips()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", 80, charging: false)]);

        var d = Assert.Single(registry.ExportCache(_ => false).Devices).Value;

        Assert.Equal(("a", DeviceKind.Mouse, (int?)80, (bool?)false, Make.T0, false), (d.Name, d.Kind, d.Percent, d.Charging, d.LastSeen, d.AlertArmed));
    }

    [Fact]
    public void Forget_OnlyDisconnectedDevices_AndTheyStayGoneUntilTheyReconnect()
    {
        var registry = New();
        registry.Apply("p", [Make.Reading("a", 80)]);
        Assert.False(registry.Forget("a"));
        Assert.False(registry.Forget("nope"));

        registry.Apply("p", [Make.Reading("a", null, connected: false)]);
        _changes.Clear();
        Assert.True(registry.Forget("a"));
        Assert.Null(Assert.Single(_changes).After);

        registry.Apply("p", [Make.Reading("a", null, connected: false)]); // still paired, still off
        Assert.Empty(registry.All);

        registry.Apply("p", [Make.Reading("a", 75)]);
        Assert.Single(registry.All);
    }
}
