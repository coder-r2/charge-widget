using System.Text;
using Windows.Win32;
using Windows.Win32.Devices.DeviceAndDriverInstallation;
using Windows.Win32.Devices.Properties;
using Windows.Win32.Foundation;

namespace ChargeWidget.Platform.Devices;

/// <summary>Minimal CfgMgr32 access: list device instance ids and read device-node properties.</summary>
internal static class DevNode
{
    /// <summary>Instance ids of <b>present</b> device nodes created by <paramref name="enumerator"/> (e.g. "BTHLE").</summary>
    public static unsafe IReadOnlyList<string> GetPresentInstanceIds(string enumerator)
    {
        uint flags = PInvoke.CM_GETIDLIST_FILTER_ENUMERATOR | PInvoke.CM_GETIDLIST_FILTER_PRESENT;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            var cr = PInvoke.CM_Get_Device_ID_List_Size(out uint length, enumerator, flags);
            if (cr == CONFIGRET.CR_NO_SUCH_VALUE || cr == CONFIGRET.CR_INVALID_DATA) return [];
            if (cr != CONFIGRET.CR_SUCCESS) throw new InvalidOperationException($"CM_Get_Device_ID_List_Size({enumerator}) failed: {cr}");
            if (length <= 1) return [];

            var buffer = new char[length];
            fixed (char* p = buffer)
            {
                cr = PInvoke.CM_Get_Device_ID_List(enumerator, new PZZWSTR(p), length, flags);
            }
            if (cr == CONFIGRET.CR_BUFFER_SMALL) continue;
            if (cr == CONFIGRET.CR_NO_SUCH_VALUE || cr == CONFIGRET.CR_INVALID_DATA) return [];
            if (cr != CONFIGRET.CR_SUCCESS) throw new InvalidOperationException($"CM_Get_Device_ID_List({enumerator}) failed: {cr}");
            return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }
        throw new InvalidOperationException($"Device list for {enumerator} kept changing.");
    }

    /// <summary>CM_Get_DevNode_Status flags (e.g. <c>DN_DEVICE_DISCONNECTED</c>), or null if the node can't be located.</summary>
    public static CM_DEVNODE_STATUS_FLAGS? GetStatus(string instanceId)
    {
        if (!TryLocate(instanceId, out uint devInst)) return null;
        return PInvoke.CM_Get_DevNode_Status(out var status, out _, devInst, 0) == CONFIGRET.CR_SUCCESS ? status : null;
    }

    public static byte? GetByte(string instanceId, in DEVPROPKEY key) =>
        Read(instanceId, key, DEVPROPTYPE.DEVPROP_TYPE_BYTE) is { Length: 1 } b ? b[0] : null;

    public static bool? GetBool(string instanceId, in DEVPROPKEY key) =>
        Read(instanceId, key, DEVPROPTYPE.DEVPROP_TYPE_BOOLEAN) is { Length: 1 } b ? b[0] != 0 : null; // DEVPROP_TRUE = 0xFF

    public static uint? GetUInt32(string instanceId, in DEVPROPKEY key) =>
        Read(instanceId, key, DEVPROPTYPE.DEVPROP_TYPE_UINT32) is { Length: 4 } b ? BitConverter.ToUInt32(b) : null;

    public static string? GetString(string instanceId, in DEVPROPKEY key) =>
        Read(instanceId, key, DEVPROPTYPE.DEVPROP_TYPE_STRING) is byte[] b ? Encoding.Unicode.GetString(b).TrimEnd('\0') : null;

    public static IReadOnlyList<string>? GetStringList(string instanceId, in DEVPROPKEY key) =>
        Read(instanceId, key, DEVPROPTYPE.DEVPROP_TYPE_STRING_LIST) is byte[] b
            ? Encoding.Unicode.GetString(b).Split('\0', StringSplitOptions.RemoveEmptyEntries)
            : null;

    /// <summary>Raw property bytes, or null if the node/property is absent or not of <paramref name="expected"/> type.</summary>
    private static byte[]? Read(string instanceId, in DEVPROPKEY key, DEVPROPTYPE expected)
    {
        if (!TryLocate(instanceId, out uint devInst)) return null;

        uint size = 0;
        var cr = PInvoke.CM_Get_DevNode_Property(devInst, key, out DEVPROPTYPE type, default, ref size, 0);
        if (cr != CONFIGRET.CR_BUFFER_SMALL || type != expected || size == 0) return null;

        var buffer = new byte[size];
        cr = PInvoke.CM_Get_DevNode_Property(devInst, key, out type, buffer, ref size, 0);
        return cr == CONFIGRET.CR_SUCCESS && type == expected ? buffer[..(int)size] : null;
    }

    private static unsafe bool TryLocate(string instanceId, out uint devInst)
    {
        fixed (char* p = instanceId)
        {
            return PInvoke.CM_Locate_DevNode(out devInst, new PWSTR(p), CM_LOCATE_DEVNODE_FLAGS.CM_LOCATE_DEVNODE_NORMAL) == CONFIGRET.CR_SUCCESS;
        }
    }
}
