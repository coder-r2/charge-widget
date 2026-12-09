using ChargeWidget.Providers.Bluetooth;

namespace ChargeWidget.Tests.Bluetooth;

/// <summary>PLAN P3.2. Instance ids are real ones recorded on the dev machine (SPEC §2, §5.1) unless marked synthetic.</summary>
public class BluetoothAddressTests
{
    [Theory]
    // Epic M1 (LE) device node, as PowerShell reports it and as CfgMgr32 returns it.
    [InlineData(@"BTHLE\DEV_E40357DEB97B\7&2C9D9FB9&1&E40357DEB97B", "E40357DEB97B", true)]
    [InlineData(@"BTHLE\Dev_e40357deb97b\7&2c9d9fb9&1&e40357deb97b", "E40357DEB97B", true)]
    // Epic M1 GATT service child node.
    [InlineData(@"BTHLEDEVICE\{0000180F-0000-1000-8000-00805F9B34FB}_DEV_VID&0232C2_PID&6621_REV&0001_E40357DEB97B\8&AB1ED8F&0&0017", "E40357DEB97B", false)]
    // Bullets Z2 (Classic) Hands-Free AG service node: carries the battery.
    [InlineData(@"BTHENUM\{0000111E-0000-1000-8000-00805F9B34FB}_HCIBYPASS_VID&000105D6_PID&000A\7&37474B9A&1&1320B1674267_C00000000", "1320B1674267", false)]
    // Classic device node (synthetic, standard Windows shape).
    [InlineData(@"BTHENUM\Dev_1320B1674267\7&37474b9a&0&BluetoothDevice_1320B1674267", "1320B1674267", true)]
    public void FromInstanceId_ExtractsMac(string instanceId, string mac, bool isDeviceNode)
    {
        Assert.Equal(mac, BluetoothAddress.FromInstanceId(instanceId));
        Assert.Equal(isDeviceNode, BluetoothAddress.IsDeviceNode(instanceId));
    }

    [Theory]
    [InlineData(@"BTH\MS_BTHLE\6&2512db18&0&3")] // radio enumerator, not a device
    [InlineData(@"USB\VID_8087&PID_0033\5&5BE006F&0&10")]
    [InlineData("")]
    public void FromInstanceId_ReturnsNull_ForNonDeviceIds(string instanceId) =>
        Assert.Null(BluetoothAddress.FromInstanceId(instanceId));

    [Theory]
    [InlineData("e4:03:57:de:b9:7b", "E40357DEB97B")]
    [InlineData("E4-03-57-DE-B9-7B", "E40357DEB97B")]
    [InlineData("e40357deb97b", "E40357DEB97B")]
    [InlineData("e4:03:57", null)]
    [InlineData(null, null)]
    public void Normalize(string? input, string? expected) =>
        Assert.Equal(expected, BluetoothAddress.Normalize(input));
}
