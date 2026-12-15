using ChargeWidget.Core;
using ChargeWidget.Providers.Bluetooth;

namespace ChargeWidget.Tests.Bluetooth;

/// <summary>PLAN P3.3/P3.4: grouping by MAC, battery source selection, connected rule (SPEC §5.1, acceptance 3).</summary>
public class BluetoothProviderMergeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 16, 30, 0, TimeSpan.FromHours(5.5));

    private static BluetoothNode Device(string mac, string name, bool connected, int? battery = null,
        string[]? categories = null, uint? cod = null) =>
        new($@"BTHLE\DEV_{mac}\x", mac, IsDeviceNode: true, name, connected, battery, categories, cod);

    private static BluetoothNode Service(string mac, int? battery) =>
        new($@"BTHENUM\{{0000111E-0000-1000-8000-00805F9B34FB}}_X\7&1&{mac}_C00000000", mac, IsDeviceNode: false,
            Name: null, IsConnected: null, battery, Categories: null, ClassOfDevice: null);

    [Fact]
    public void LeDevice_Connected_UsesDeviceNodeBattery()
    {
        var r = Assert.Single(BluetoothProvider.Merge([Device("E40357DEB97B", "Epic M1", true, 93, ["Input.Mouse"])], Now));

        Assert.Equal("bt:E40357DEB97B", r.Id);
        Assert.Equal("Epic M1", r.DefaultName);
        Assert.Equal(DeviceKind.Mouse, r.Kind);
        Assert.True(r.IsConnected);
        Assert.Equal(93, r.Percent);
        Assert.Null(r.IsCharging);
        Assert.Equal("bluetooth", r.Source);
    }

    [Fact]
    public void Disconnected_ReportsNoBattery_EvenIfNodeStillHasOne()
    {
        var r = Assert.Single(BluetoothProvider.Merge([Device("E40357DEB97B", "Epic M1", false, 93)], Now));

        Assert.False(r.IsConnected);
        Assert.Null(r.Percent); // last-known value is the registry's job (SPEC §4.2)
    }

    [Fact]
    public void ClassicDevice_WithBatteryOnServiceNode_IsOneRow() // SPEC acceptance 3
    {
        var nodes = new[]
        {
            Device("1320B1674267", "Bullets Z2", true, battery: null, cod: 0x240404),
            Service("1320B1674267", battery: 90),
            Service("1320B1674267", battery: null),
        };

        var r = Assert.Single(BluetoothProvider.Merge(nodes, Now));
        Assert.Equal("Bullets Z2", r.DefaultName);
        Assert.Equal(90, r.Percent);
        Assert.Equal(DeviceKind.Headset, r.Kind);
    }

    [Fact]
    public void LeDevice_WithBatteryOnlyOnServiceNode_UsesIt_ButDeviceNodeWins()
    {
        static BluetoothNode LeService(int? battery) =>
            new(@"BTHLEDEVICE\{0000180F-0000-1000-8000-00805F9B34FB}_DEV_VID&0232C2_PID&6621_REV&0001_E40357DEB97B\8&1&0017",
                "E40357DEB97B", IsDeviceNode: false, Name: null, IsConnected: null, battery, Categories: null, ClassOfDevice: null);

        // Reader order: device nodes (BTHLE) before LE service nodes (BTHLEDEVICE).
        Assert.Equal(40, Assert.Single(BluetoothProvider.Merge([Device("E40357DEB97B", "Epic M1", true), LeService(40)], Now)).Percent);
        Assert.Equal(93, Assert.Single(BluetoothProvider.Merge([Device("E40357DEB97B", "Epic M1", true, 93), LeService(40)], Now)).Percent);
    }

    [Fact]
    public void ServiceNodesWithoutDeviceNode_AreIgnored() =>
        Assert.Empty(BluetoothProvider.Merge([Service("1320B1674267", 90)], Now));

    [Fact]
    public void DevicesAreKeptApart_ByMac()
    {
        var readings = BluetoothProvider.Merge(
            [Device("E40357DEB97B", "Epic M1", true, 93), Device("1320B1674267", "Bullets Z2", false)], Now);

        Assert.Equal(2, readings.Count);
    }

    [Fact]
    public void MissingName_FallsBackToMac()
    {
        var r = Assert.Single(BluetoothProvider.Merge([Device("E40357DEB97B", "", true, 50)], Now));
        Assert.Equal("E40357DEB97B", r.DefaultName);
    }
}
