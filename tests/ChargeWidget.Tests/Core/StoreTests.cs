using ChargeWidget.Core;
using ChargeWidget.Settings;

namespace ChargeWidget.Tests.Core;

/// <summary>PLAN P2.2/P2.3: log rolling, settings and cache files (SPEC §7.1, §7.5).</summary>
public sealed class StoreTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private string SettingsPath => _dir.File("settings.json");

    private string CachePath => _dir.File("cache.json");

    [Fact]
    public void Settings_MissingFile_GivesDefaults()
    {
        var s = new SettingsStore(SettingsPath).Current;

        Assert.Equal(20, s.LowBatteryThreshold);
        Assert.True(s.NotificationsEnabled);
        Assert.Empty(s.Devices);
    }

    [Fact]
    public void Settings_SurviveRestart()
    {
        var store = new SettingsStore(_dir.File(@"not\yet\created\settings.json"));
        store.SetThreshold(35);
        store.SetNotificationsEnabled(false);
        store.SetCustomName("bt:1", "  Mausi 🐭 ");
        store.SetHidden("bt:2", true);

        var s = new SettingsStore(_dir.File(@"not\yet\created\settings.json")).Current;

        Assert.Equal(35, s.LowBatteryThreshold);
        Assert.False(s.NotificationsEnabled);
        Assert.Equal("Mausi 🐭", s.PrefsFor("bt:1").CustomName);
        Assert.True(s.PrefsFor("bt:2").Hidden);
        Assert.False(File.Exists(_dir.File(@"not\yet\created\settings.json.tmp")));
    }

    [Fact]
    public void Settings_ReadsTheFormatInTheSpec_AndKeepsDefaultsForMissingValues()
    {
        File.WriteAllText(SettingsPath, """{ "version": 1, "devices": { "bt:1320B1674267": { "hidden": false, "customName": "Neckband" } } }""");

        var s = new SettingsStore(SettingsPath).Current;

        Assert.Equal("Neckband", s.PrefsFor("bt:1320B1674267").CustomName);
        Assert.Equal(20, s.LowBatteryThreshold);
        Assert.True(s.NotificationsEnabled);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{ "lowBatteryThreshold": "lots" }""")]
    public void Settings_CorruptFile_BecomesBak_AndDefaultsApply(string content)
    {
        File.WriteAllText(SettingsPath, content);

        Assert.Equal(20, new SettingsStore(SettingsPath).Current.LowBatteryThreshold);
        Assert.False(File.Exists(SettingsPath));
        Assert.Equal(content, File.ReadAllText(SettingsPath + ".bak"));
    }

    [Fact]
    public void Settings_HandEditedOddities_AreRepaired()
    {
        File.WriteAllText(SettingsPath,
            """
            // a comment, an out-of-range threshold, null and blank entries, and a trailing comma
            { "lowBatteryThreshold": 99, "devices": { "a": null, "b": { "customName": "  " } }, }
            """,
            System.Text.Encoding.UTF8); // with BOM

        var s = new SettingsStore(SettingsPath).Current;

        Assert.Equal(50, s.LowBatteryThreshold);
        Assert.Null(s.PrefsFor("a").CustomName);
        Assert.Null(s.PrefsFor("b").CustomName);
    }

    [Fact]
    public void Settings_NullDevices_IsRepaired()
    {
        File.WriteAllText(SettingsPath, """{ "devices": null }""");
        Assert.Empty(new SettingsStore(SettingsPath).Current.Devices);
    }

    [Fact]
    public void Settings_ChangedFires_OnlyOnRealChanges()
    {
        var store = new SettingsStore(SettingsPath);
        int fired = 0;
        store.Changed += (_, _) => fired++;

        store.SetThreshold(20);          // already 20
        store.SetHidden("a", false);     // already visible
        store.SetCustomName("a", "   "); // blank = no custom name
        Assert.Equal(0, fired);

        store.SetThreshold(3);           // clamped to 5
        store.SetCustomName("a", "X");
        store.SetCustomName("a", null);  // reset: the entry goes away
        Assert.Equal(3, fired);
        Assert.Equal(5, store.Current.LowBatteryThreshold);
        Assert.Empty(store.Current.Devices);
    }

    [Fact]
    public void Settings_UnwritableLocation_StillAppliesInMemory()
    {
        File.WriteAllText(_dir.File("blocker"), "a file where a folder is needed");
        var store = new SettingsStore(_dir.File(@"blocker\settings.json"));

        store.SetThreshold(30);

        Assert.Equal(30, store.Current.LowBatteryThreshold);
    }

    [Fact]
    public void Cache_SurvivesRestart()
    {
        var device = new CachedDevice
        {
            Name = "Epic M1", Kind = DeviceKind.Mouse, Percent = 93, Charging = false, LastSeen = Make.T0, AlertArmed = false,
        };
        new CacheStore(CachePath).Save(() => new DeviceCache { Devices = new Dictionary<string, CachedDevice> { ["bt:1"] = device } });

        Assert.Equal(device, new CacheStore(CachePath).Load().Devices["bt:1"]);
    }

    [Fact]
    public void Cache_BadEntries_AreDropped_AndCorruptFileIsQuarantined()
    {
        File.WriteAllText(CachePath, """{ "devices": { "a": null, "b": { "percent": 300 }, "c": { "percent": 50 }, "d": {} } }""");
        var only = Assert.Single(new CacheStore(CachePath).Load().Devices);
        Assert.Equal("c", only.Key);
        Assert.Equal("c", only.Value.Name);   // nameless: falls back to the id
        Assert.True(only.Value.AlertArmed);   // missing: keeps the default

        File.WriteAllText(CachePath, "garbage");
        Assert.Empty(new CacheStore(CachePath).Load().Devices);
        Assert.True(File.Exists(CachePath + ".bak"));
    }

    [Fact]
    public void Log_RollsAtTheLimit_AndKeepsTwoFiles()
    {
        var log = new RollingFileLog(_dir.Path, maxBytes: 1000);
        for (int i = 0; i < 100; i++) log.Write("INFO", $"message {i}");

        var files = Directory.GetFiles(_dir.Path).Select(Path.GetFileName).Order();
        Assert.Equal([RollingFileLog.PreviousName, RollingFileLog.CurrentName], files);
        Assert.All(Directory.GetFiles(_dir.Path), f => Assert.True(new FileInfo(f).Length <= 1000));
        Assert.Contains("message 99", File.ReadAllText(_dir.File(RollingFileLog.CurrentName)));
    }

    [Fact]
    public void Log_NeverThrows()
    {
        File.WriteAllText(_dir.File("blocker"), "");
        new RollingFileLog(_dir.File(@"blocker\logs")).Write("ERROR", "nowhere to go", new InvalidOperationException("x"));
    }
}
