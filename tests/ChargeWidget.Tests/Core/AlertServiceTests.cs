using ChargeWidget.Core;
using ChargeWidget.Settings;

namespace ChargeWidget.Tests.Core;

/// <summary>PLAN P2.6: low-battery alert rules (SPEC §4.6, acceptance 8). Default threshold 20, re-arm above 25.</summary>
public sealed class AlertServiceTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly RecordingSink _sink = new();
    private readonly SettingsStore _settings;
    private readonly AlertService _alerts;

    public AlertServiceTests()
    {
        _settings = new SettingsStore(_dir.File("settings.json"));
        _alerts = new AlertService(_settings, _sink);
    }

    public void Dispose() => _dir.Dispose();

    private void See(params int?[] percents)
    {
        foreach (var p in percents) _alerts.Process([Make.State(p)]);
    }

    [Fact]
    public void FiresOnce_WithTheSpecifiedText()
    {
        See(22, 21, 20, 19, 5);
        Assert.Equal(["a battery low — 20%"], _sink.Messages);
    }

    [Fact]
    public void FlappingTenPercentSteps_DoNotRepeat()
    {
        _settings.SetThreshold(25);
        See(30, 20, 30, 20, 30, 20); // 30 is not above 25 + 5
        Assert.Single(_sink.Messages);
    }

    [Fact]
    public void ReArms_OnlyAboveThresholdPlusFive()
    {
        See(20, 25, 20);
        Assert.Single(_sink.Messages);

        See(26, 20);
        Assert.Equal(2, _sink.Messages.Count);
    }

    [Fact]
    public void Charging_ReArms_ButNeverFires()
    {
        See(15);
        for (int i = 0; i < 3; i++) _alerts.Process([Make.State(15, charging: true)]);
        Assert.Single(_sink.Messages);

        See(16); // unplugged while still low
        Assert.Equal(2, _sink.Messages.Count);
    }

    [Fact]
    public void DisconnectedOrUnknown_NeverFires_AndKeepsState()
    {
        _alerts.Process([Make.State(5, connected: false)]);
        See(null, null);
        Assert.Empty(_sink.Messages);

        See(10);
        _alerts.Process([Make.State(90, connected: false)]); // must not re-arm either
        See(10);
        Assert.Single(_sink.Messages);
    }

    [Fact]
    public void HiddenOrDisabled_DoesNotFire_UntilAllowedAgain()
    {
        _alerts.Process([Make.State(10, hidden: true)]);
        _settings.SetNotificationsEnabled(false);
        See(10);
        Assert.Empty(_sink.Messages);

        _settings.SetNotificationsEnabled(true);
        See(10);
        Assert.Single(_sink.Messages);
    }

    [Fact]
    public void DevicesAreIndependent()
    {
        _alerts.Process([Make.State(10, id: "a"), Make.State(50, id: "b")]);
        _alerts.Process([Make.State(10, id: "a"), Make.State(12, id: "b")]);
        Assert.Equal(["a battery low — 10%", "b battery low — 12%"], _sink.Messages);
    }

    [Theory]
    [InlineData(15, false, 0)] // alerted in the previous run
    [InlineData(15, true, 0)]  // already low at exit, even though its alert never fired
    [InlineData(22, false, 0)] // alerted earlier, not recovered past 25 yet
    [InlineData(22, true, 1)]  // fine at exit, dropped while the app was closed
    public void AfterRestart_AlreadyLowDevice_StaysQuiet(int percentAtExit, bool armedAtExit, int expectedAlerts)
    {
        _alerts.Restore(new DeviceCache
        {
            Devices = new Dictionary<string, CachedDevice> { ["a"] = new() { Percent = percentAtExit, AlertArmed = armedAtExit } },
        });

        See(14, 13);

        Assert.Equal(expectedAlerts, _sink.Messages.Count);
    }

    [Fact]
    public void Process_ReportsWhetherStateChanged()
    {
        Assert.False(_alerts.Process([Make.State(50)]));
        Assert.True(_alerts.Process([Make.State(10)]));
        Assert.False(_alerts.IsArmed("a"));
        Assert.False(_alerts.Process([Make.State(9)]));
        Assert.True(_alerts.Process([Make.State(60)]));
        Assert.True(_alerts.IsArmed("a"));
    }

    [Fact]
    public void BrokenSink_DoesNotBreakProcessing()
    {
        var alerts = new AlertService(_settings, new ThrowingSink());
        Assert.True(alerts.Process([Make.State(10)]));
    }

    private sealed class ThrowingSink : INotificationSink
    {
        public void Show(string message) => throw new InvalidOperationException("no tray");
    }
}
