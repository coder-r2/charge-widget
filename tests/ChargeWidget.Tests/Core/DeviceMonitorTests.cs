using ChargeWidget.Core;
using ChargeWidget.Settings;
using Microsoft.Extensions.Time.Testing;

namespace ChargeWidget.Tests.Core;

/// <summary>PLAN Phase 2 exit criterion: fake providers drive scheduler, registry, alerts and cache end to end.</summary>
public sealed class DeviceMonitorTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly FakeTimeProvider _time = new(Make.T0);
    private readonly RecordingSink _sink = new();
    private readonly SettingsStore _settings;
    private readonly FakeProvider _bluetooth = new("bluetooth");
    private readonly FakeProvider _headset = new("headset");
    private DeviceMonitor _monitor;

    public DeviceMonitorTests()
    {
        _settings = new SettingsStore(_dir.File("settings.json"));
        _monitor = NewMonitor();
    }

    private DeviceMonitor NewMonitor() =>
        new([_bluetooth, _headset], _settings, new CacheStore(_dir.File("cache.json")), _sink, _time);

    public void Dispose()
    {
        _monitor.Dispose();
        _dir.Dispose();
    }

    private Task Shows(params string[] expected) => Eventually.True(
        () => Describe().SequenceEqual(expected), $"[{string.Join(", ", expected)}], have [{string.Join(", ", Describe())}]");

    private IEnumerable<string> Describe() =>
        _monitor.Registry.Visible.Select(d => $"{d.DisplayName} {(d.IsConnected ? "on" : "off")} {d.Percent?.ToString() ?? "—"}");

    private async Task Poll()
    {
        await Eventually.Settle();
        _time.Advance(RefreshScheduler.PollInterval);
    }

    [Fact]
    public async Task ADayInTheLife()
    {
        _bluetooth.Returns(Make.Reading("bt:1", 22, name: "Epic M1"));
        _headset.Returns(Make.Reading("hx:1", 60, name: "Stinger 2"));
        _monitor.Start();
        await Shows("Epic M1 on 22", "Stinger 2 on 60");
        Assert.Empty(_sink.Messages);

        // The mouse drops below the threshold: exactly one alert.
        _bluetooth.Returns(Make.Reading("bt:1", 19, name: "Epic M1"));
        await Poll();
        await Shows("Epic M1 on 19", "Stinger 2 on 60");
        await Poll();
        await Eventually.Settle();
        Assert.Equal(["Epic M1 battery low — 19%"], _sink.Messages);

        // It falls asleep: a provider event updates it without waiting for the poll.
        _bluetooth.Returns(Make.Reading("bt:1", null, connected: false, name: "Epic M1"));
        _time.Advance(TimeSpan.FromSeconds(1));
        _bluetooth.RaiseChanged();
        await Shows("Stinger 2 on 60", "Epic M1 off 19");

        // The user renames the headset.
        _settings.SetCustomName("hx:1", "Headphones");
        await Shows("Headphones on 60", "Epic M1 off 19");

        // Restart: last-known values are there at once, greyed, and the old alert does not repeat.
        _monitor.Dispose();
        Assert.True(_bluetooth.Disposed && _headset.Disposed);
        _monitor = NewMonitor();
        await Shows("Epic M1 off 19", "Headphones off 60");
        _bluetooth.Returns(Make.Reading("bt:1", 18, name: "Epic M1"));
        _monitor.Start();
        await Shows("Epic M1 on 18", "Headphones on 60");
        await Eventually.Settle();
        Assert.Single(_sink.Messages);
    }

    [Fact]
    public async Task OneBrokenProvider_LeavesTheOtherWorking()
    {
        _bluetooth.Returns(Make.Reading("bt:1", 80));
        _headset.Returns(Make.Reading("hx:1", 60));
        _monitor.Start();
        await Shows("bt:1 on 80", "hx:1 on 60");

        _headset.Throws("dongle on fire");
        for (int i = 0; i < 3; i++) await Poll();

        await Shows("bt:1 on 80", "hx:1 off 60");
    }

    [Fact]
    public async Task ChangesReachTheDisk_WithoutACleanExit()
    {
        _bluetooth.Returns(Make.Reading("bt:1", 80));
        _monitor.Start();
        await Shows("bt:1 on 80");

        _time.Advance(DeviceMonitor.SaveDelay);

        Assert.Equal(80, new CacheStore(_dir.File("cache.json")).Load().Devices["bt:1"].Percent);
    }

    [Fact]
    public async Task UnchangedReadings_AreNotRewrittenEveryPoll()
    {
        _bluetooth.Returns(Make.Reading("bt:1", 80));
        _monitor.Start();
        await Shows("bt:1 on 80");
        _time.Advance(DeviceMonitor.SaveDelay);
        File.Delete(_dir.File("cache.json"));

        for (int i = 0; i < 5; i++) await Poll();
        await Eventually.Settle();
        Assert.False(File.Exists(_dir.File("cache.json")));

        for (int i = 0; i < 6; i++) await Poll(); // past LastSeenSaveInterval
        await Eventually.Settle();
        _time.Advance(DeviceMonitor.SaveDelay);
        Assert.True(File.Exists(_dir.File("cache.json")));
    }

    [Fact]
    public async Task Forget_RemovesADisconnectedDevice()
    {
        _bluetooth.Returns(Make.Reading("bt:1", 80));
        _monitor.Start();
        await Shows("bt:1 on 80");
        Assert.False(_monitor.Forget("bt:1"));

        _bluetooth.Returns();
        await Poll();
        await Shows("bt:1 off 80");
        Assert.True(_monitor.Forget("bt:1"));
        Assert.Empty(_monitor.Registry.All);
    }
}
