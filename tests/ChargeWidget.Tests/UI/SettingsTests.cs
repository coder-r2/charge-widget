using System.Windows;
using ChargeWidget.Core;
using ChargeWidget.Platform;
using ChargeWidget.Settings;
using ChargeWidget.Tests.Core;
using ChargeWidget.UI;
using Microsoft.Win32;

namespace ChargeWidget.Tests.UI;

/// <summary>PLAN P6.3: the Run entry (SPEC §7.2, acceptance 11), against a throwaway HKCU key.</summary>
public sealed class StartupManagerTests : IDisposable
{
    private const string Exe = @"C:\Tools\ChargeWidget.exe";
    private readonly string _base = $@"Software\ChargeWidget.Tests\{Guid.NewGuid():N}";
    private string RunPath => _base + @"\Run";
    private string ApprovedPath => _base + @"\StartupApproved";

    private StartupManager New(string exe = Exe) => new(Registry.CurrentUser, RunPath, ApprovedPath, exe);

    private string? RunValue()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunPath);
        return key?.GetValue(StartupManager.ValueName) as string;
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_base, throwOnMissingSubKey: false);
        using var parent = Registry.CurrentUser.OpenSubKey(@"Software\ChargeWidget.Tests");
        if (parent is { SubKeyCount: 0, ValueCount: 0 }) Registry.CurrentUser.DeleteSubKey(@"Software\ChargeWidget.Tests", throwOnMissingSubKey: false);
    }

    [Fact]
    public void OffByDefault() => Assert.False(New().IsEnabled);

    [Fact]
    public void Enable_WritesQuotedPathWithBackground_DisableRemovesIt()
    {
        var startup = New();
        int changes = 0;
        startup.Changed += (_, _) => changes++;

        startup.SetEnabled(true);
        Assert.True(startup.IsEnabled);
        Assert.Equal("\"C:\\Tools\\ChargeWidget.exe\" --background", RunValue());

        startup.SetEnabled(false);
        Assert.False(startup.IsEnabled);
        Assert.Null(RunValue());
        Assert.Equal(2, changes);
    }

    [Fact]
    public void MovedExe_IsRepointedAtLaunch() // acceptance 11
    {
        New(@"C:\Old place\ChargeWidget.exe").SetEnabled(true);

        Assert.True(New().FixUpPath());
        Assert.Equal("\"C:\\Tools\\ChargeWidget.exe\" --background", RunValue());
        Assert.False(New().FixUpPath()); // already right
    }

    [Fact]
    public void FixUp_DoesNotCreateAnEntry()
    {
        Assert.False(New().FixUpPath());
        Assert.Null(RunValue());
    }

    [Fact]
    public void FixUp_IgnoresCaseOfThePath()
    {
        New(Exe.ToUpperInvariant()).SetEnabled(true);
        Assert.False(New().FixUpPath());
    }

    [Fact]
    public void DisabledInTaskManager_CountsAsOff_AndEnablingClearsIt()
    {
        var startup = New();
        startup.SetEnabled(true);
        using (var approved = Registry.CurrentUser.CreateSubKey(ApprovedPath))
            approved.SetValue(StartupManager.ValueName, new byte[] { 0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);

        Assert.False(startup.IsEnabled);
        startup.SetEnabled(true);
        Assert.True(startup.IsEnabled);
    }

    [Theory]
    [InlineData("\"C:\\A B\\x.exe\" --background", @"C:\A B\x.exe")]
    [InlineData(@"C:\x.exe --background", @"C:\x.exe")]
    [InlineData(@"C:\x.exe", @"C:\x.exe")]
    [InlineData("", null)]
    [InlineData("\"", null)]
    public void ExePathOf(string command, string? expected) => Assert.Equal(expected, StartupManager.ExePathOf(command));
}

/// <summary>PLAN P6.1: the Settings window's logic (SPEC §4.5, acceptance 9) against a real registry and settings store.</summary>
public sealed class SettingsViewModelTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly SettingsStore _settings;
    private readonly DeviceRegistry _registry;
    private readonly FakeStartup _startup = new();
    private readonly SettingsViewModel _model;

    public SettingsViewModelTests()
    {
        _settings = new SettingsStore(_dir.File("settings.json"));
        _registry = new DeviceRegistry(new DeviceCache(), _settings);
        _registry.Apply("p", [Make.Reading("bt:1", 92, name: "Epic M1"), Make.Reading("hx:1", 87, name: "Stinger")]);
        _model = new SettingsViewModel(_registry, _settings, _registry.Forget, _startup, a => a());
    }

    public void Dispose()
    {
        _model.Dispose();
        _registry.Dispose();
        _dir.Dispose();
    }

    private SettingsDeviceViewModel Row(string id) => _model.Devices.Single(d => d.Id == id);

    [Fact]
    public void ListsEveryDevice_WithStatus()
    {
        Assert.Equal(["Epic M1", "Stinger"], _model.Devices.Select(d => d.DisplayName));
        Assert.Equal("Connected · 92%", Row("bt:1").StatusText);
        Assert.Equal(Visibility.Collapsed, _model.EmptyVisibility);
    }

    [Fact]
    public void Rename_AppliesImmediately_AndPersists() // acceptance 9
    {
        Row("bt:1").DisplayName = "  Mouse ";

        Assert.Equal("Mouse", _registry.All.Single(d => d.Id == "bt:1").DisplayName);
        Assert.Equal("Mouse", new SettingsStore(_dir.File("settings.json")).Current.PrefsFor("bt:1").CustomName);
        Assert.True(Row("bt:1").CanReset);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Epic M1")] // typing the device's own name is a reset too
    public void BlankOrDefaultName_ResetsToTheDevicesOwnName(string typed)
    {
        Row("bt:1").DisplayName = "Mouse";
        Row("bt:1").DisplayName = typed;

        Assert.Null(_settings.Current.PrefsFor("bt:1").CustomName);
        Assert.Equal("Epic M1", Row("bt:1").DisplayName);
        Assert.False(Row("bt:1").CanReset);
    }

    [Fact]
    public void ResetButton_ClearsTheCustomName()
    {
        Row("bt:1").DisplayName = "Mouse";
        Row("bt:1").ResetName.Execute(null);
        Assert.Equal("Epic M1", Row("bt:1").DisplayName);
    }

    [Fact]
    public void Hide_RemovesFromTheFlyout_ButKeepsTheSettingsRow() // acceptance 9
    {
        Row("hx:1").IsVisible = false;

        Assert.DoesNotContain(_registry.Visible, d => d.Id == "hx:1");
        Assert.True(_settings.Current.PrefsFor("hx:1").Hidden);
        Assert.False(Row("hx:1").IsVisible);
    }

    [Fact]
    public void Forget_OnlyForDisconnectedDevices_AndKeepsTheirChoices()
    {
        Row("bt:1").DisplayName = "Mouse";
        Assert.False(Row("bt:1").CanForget);

        _registry.Apply("p", [Make.Reading("bt:1", null, connected: false, name: "Epic M1"), Make.Reading("hx:1", 87, name: "Stinger")]);
        Assert.True(Row("bt:1").CanForget);
        Assert.StartsWith("Disconnected · 92% · last seen", Row("bt:1").StatusText);

        Row("bt:1").Forget.Execute(null);
        Assert.DoesNotContain(_model.Devices, d => d.Id == "bt:1");
        Assert.Equal("Mouse", _settings.Current.PrefsFor("bt:1").CustomName); // SPEC §4.5: choices are kept
    }

    [Fact]
    public void ThresholdAndNotifications_ApplyImmediately()
    {
        _model.Threshold = 35;
        _model.NotificationsEnabled = false;

        Assert.Equal((35, false), (_settings.Current.LowBatteryThreshold, _settings.Current.NotificationsEnabled));
        Assert.Equal("35%", _model.ThresholdText);
    }

    [Fact]
    public void StartWithWindows_IsMirroredBothWays()
    {
        _model.StartWithWindows = true;
        Assert.True(_startup.IsEnabled);

        _startup.SetEnabled(false); // e.g. from the context menu
        Assert.False(_model.StartWithWindows);
    }

    [Fact]
    public void Empty()
    {
        using var registry = new DeviceRegistry(new DeviceCache(), _settings);
        using var model = new SettingsViewModel(registry, _settings, registry.Forget, _startup, a => a());
        Assert.Equal(Visibility.Visible, model.EmptyVisibility);
    }

    private sealed class FakeStartup : IStartupSetting
    {
        public bool IsEnabled { get; private set; }

        public event EventHandler? Changed;

        public void SetEnabled(bool enabled)
        {
            IsEnabled = enabled;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
