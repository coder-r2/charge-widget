using ChargeWidget.Platform.Devices;
using Windows.Win32.Devices.DeviceAndDriverInstallation;

namespace ChargeWidget.Providers.Bluetooth;

/// <summary>
/// Reads present Bluetooth device nodes via CfgMgr32 (SPEC §5.1): one <see cref="BluetoothNode"/> per node,
/// with whichever of battery / connected / name / category / class-of-device it carries.
/// </summary>
internal static class BluetoothNodeReader
{
    // Device nodes come first, so a device node's battery wins over a service node's ("first non-null", SPEC §5.1).
    // BTHLEDEVICE = LE service child nodes.
    private static readonly string[] Enumerators = ["BTHLE", "BTHENUM", "BTHLEDEVICE"];

    public static IReadOnlyList<BluetoothNode> ReadAll()
    {
        var result = new List<BluetoothNode>();
        foreach (var enumerator in Enumerators)
        {
            foreach (var id in DevNode.GetPresentInstanceIds(enumerator))
            {
                if (BluetoothAddress.FromInstanceId(id) is not string mac) continue;
                bool isDevice = BluetoothAddress.IsDeviceNode(id);
                result.Add(new BluetoothNode(
                    InstanceId: id,
                    Mac: mac,
                    IsDeviceNode: isDevice,
                    Name: isDevice ? DevNode.GetString(id, BluetoothKeys.FriendlyName) ?? DevNode.GetString(id, BluetoothKeys.DeviceDesc) : null,
                    IsConnected: isDevice ? IsConnected(id) : null,
                    Battery: DevNode.GetByte(id, BluetoothKeys.Battery) is byte b && b <= 100 ? b : null,
                    Categories: isDevice ? DevNode.GetStringList(id, BluetoothKeys.ContainerCategory) : null,
                    ClassOfDevice: isDevice ? DevNode.GetUInt32(id, BluetoothKeys.ClassOfDevice) : null));
            }
        }
        return result;
    }

    /// <summary>
    /// The Bluetooth stack sets <c>DN_DEVICE_DISCONNECTED</c> on a paired device's node while its link is down.
    /// Verified on hardware: it flips immediately when an LE mouse idles out / wakes (STATUS D-034).
    /// </summary>
    private static bool? IsConnected(string instanceId) =>
        DevNode.GetStatus(instanceId) is { } status ? !status.HasFlag(CM_DEVNODE_STATUS_FLAGS.DN_DEVICE_DISCONNECTED) : null;
}

/// <summary>
/// One Bluetooth device node. A physical device has one <i>device node</i>
/// (<c>BTHLE\DEV_…</c> / <c>BTHENUM\DEV_…</c>) plus service child nodes. Classic devices keep their
/// battery on a service node (e.g. Hands-Free AG), so all nodes are merged by MAC.
/// </summary>
internal sealed record BluetoothNode(
    string InstanceId,
    string Mac,
    bool IsDeviceNode,
    string? Name,
    bool? IsConnected,
    int? Battery,
    IReadOnlyList<string>? Categories,
    uint? ClassOfDevice);
