using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Devices.DeviceAndDriverInstallation;
using Windows.Win32.Devices.HumanInterfaceDevice;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace ChargeWidget.Platform.Hid;

/// <summary>Enumerates present HID collections via CfgMgr32 and describes them with HidD/HidP.</summary>
internal static partial class HidEnumerator
{
    public static IReadOnlyList<HidDeviceInfo> Enumerate(ushort? vendorId = null, ushort? productId = null)
    {
        var result = new List<HidDeviceInfo>();
        foreach (var path in GetInterfacePaths())
        {
            // Cheap pre-filter on the path before opening anything.
            if (vendorId is ushort v && !path.Contains($"vid_{v:x4}", StringComparison.OrdinalIgnoreCase)) continue;
            if (productId is ushort p && !path.Contains($"pid_{p:x4}", StringComparison.OrdinalIgnoreCase)) continue;

            var info = TryDescribe(path);
            if (info is null) continue;
            if (vendorId is ushort v2 && info.VendorId != v2) continue;
            if (productId is ushort p2 && info.ProductId != p2) continue;
            result.Add(info);
        }
        return result;
    }

    public static unsafe IReadOnlyList<string> GetInterfacePaths()
    {
        PInvoke.HidD_GetHidGuid(out Guid hidGuid);
        const CM_GET_DEVICE_INTERFACE_LIST_FLAGS present = CM_GET_DEVICE_INTERFACE_LIST_FLAGS.CM_GET_DEVICE_INTERFACE_LIST_PRESENT;

        for (int attempt = 0; attempt < 5; attempt++)
        {
            var cr = PInvoke.CM_Get_Device_Interface_List_Size(out uint length, hidGuid, default, present);
            if (cr != CONFIGRET.CR_SUCCESS) throw new InvalidOperationException($"CM_Get_Device_Interface_List_Size failed: {cr}");

            var buffer = new char[length];
            fixed (char* p = buffer)
            {
                cr = PInvoke.CM_Get_Device_Interface_List(hidGuid, default, new PZZWSTR(p), length, present);
            }
            if (cr == CONFIGRET.CR_BUFFER_SMALL) continue; // a device arrived between the two calls
            if (cr != CONFIGRET.CR_SUCCESS) throw new InvalidOperationException($"CM_Get_Device_Interface_List failed: {cr}");

            return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }
        throw new InvalidOperationException("HID interface list kept changing during enumeration.");
    }

    /// <summary>Opens the collection with zero access rights (query only) and reads its descriptors.</summary>
    public static HidDeviceInfo? TryDescribe(string path)
    {
        using var handle = OpenForQuery(path);
        if (handle.IsInvalid) return null;

        if (!PInvoke.HidD_GetAttributes(handle, out var attributes)) return null;
        if (!PInvoke.HidD_GetPreparsedData(handle, out var preparsed)) return null;

        using (preparsed)
        {
            var ppd = (PHIDP_PREPARSED_DATA)preparsed.DangerousGetHandle();
            if (PInvoke.HidP_GetCaps(ppd, out var caps) != NTSTATUS.HIDP_STATUS_SUCCESS) return null;

            return new HidDeviceInfo(
                Path: path,
                VendorId: attributes.VendorID,
                ProductId: attributes.ProductID,
                VersionNumber: attributes.VersionNumber,
                InterfaceNumber: ParseHex(InterfaceRegex().Match(path)),
                Collection: ParseHex(CollectionRegex().Match(path)),
                UsagePage: caps.UsagePage,
                Usage: caps.Usage,
                InputReportLength: caps.InputReportByteLength,
                OutputReportLength: caps.OutputReportByteLength,
                FeatureReportLength: caps.FeatureReportByteLength,
                InputReportIds: ReportIds(ppd, HIDP_REPORT_TYPE.HidP_Input, caps.NumberInputValueCaps, caps.NumberInputButtonCaps),
                OutputReportIds: ReportIds(ppd, HIDP_REPORT_TYPE.HidP_Output, caps.NumberOutputValueCaps, caps.NumberOutputButtonCaps),
                FeatureReportIds: ReportIds(ppd, HIDP_REPORT_TYPE.HidP_Feature, caps.NumberFeatureValueCaps, caps.NumberFeatureButtonCaps),
                Manufacturer: ReadString(handle, static (h, b) => PInvoke.HidD_GetManufacturerString(h, b)),
                Product: ReadString(handle, static (h, b) => PInvoke.HidD_GetProductString(h, b)));
        }
    }

    internal static SafeFileHandle OpenForQuery(string path) =>
        PInvoke.CreateFile(path, 0,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null, FILE_CREATION_DISPOSITION.OPEN_EXISTING, 0, null);

    private static byte[] ReportIds(PHIDP_PREPARSED_DATA ppd, HIDP_REPORT_TYPE type, ushort valueCapCount, ushort buttonCapCount)
    {
        var ids = new SortedSet<byte>();
        if (valueCapCount > 0)
        {
            var caps = new HIDP_VALUE_CAPS[valueCapCount];
            ushort n = valueCapCount;
            if (PInvoke.HidP_GetValueCaps(type, caps, ref n, ppd) == NTSTATUS.HIDP_STATUS_SUCCESS)
                for (int i = 0; i < n; i++) ids.Add(caps[i].ReportID);
        }
        if (buttonCapCount > 0)
        {
            var caps = new HIDP_BUTTON_CAPS[buttonCapCount];
            ushort n = buttonCapCount;
            if (PInvoke.HidP_GetButtonCaps(type, caps, ref n, ppd) == NTSTATUS.HIDP_STATUS_SUCCESS)
                for (int i = 0; i < n; i++) ids.Add(caps[i].ReportID);
        }
        return [.. ids];
    }

    private static string? ReadString(SafeFileHandle handle, Func<SafeFileHandle, Span<byte>, BOOLEAN> read)
    {
        Span<byte> buffer = stackalloc byte[256]; // HID strings are at most 126 UTF-16 chars + NUL
        buffer.Clear();
        if (!read(handle, buffer)) return null;
        var text = Encoding.Unicode.GetString(buffer);
        int nul = text.IndexOf('\0');
        text = nul >= 0 ? text[..nul] : text;
        return text.Length == 0 ? null : text;
    }

    private static int? ParseHex(Match m) =>
        m.Success ? Convert.ToInt32(m.Groups[1].Value, 16) : null;

    [GeneratedRegex(@"[#&]mi_([0-9a-f]{2})", RegexOptions.IgnoreCase)]
    private static partial Regex InterfaceRegex();

    [GeneratedRegex(@"[#&]col([0-9a-f]{2})", RegexOptions.IgnoreCase)]
    private static partial Regex CollectionRegex();
}
