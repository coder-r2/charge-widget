using System.Text.RegularExpressions;

namespace ChargeWidget.Providers.Bluetooth;

/// <summary>Normalises Bluetooth MAC addresses to 12 upper-case hex digits (SPEC §5.1 grouping key).</summary>
internal static partial class BluetoothAddress
{
    /// <summary>
    /// Extracts the MAC from a device instance id. Supported shapes:
    /// <list type="bullet">
    /// <item>LE device: <c>BTHLE\DEV_E40357DEB97B\7&amp;2C9D9FB9&amp;1&amp;E40357DEB97B</c></item>
    /// <item>LE service: <c>BTHLEDEVICE\{uuid}_DEV_VID&amp;0232C2_PID&amp;6621_REV&amp;0001_E40357DEB97B\8&amp;…</c></item>
    /// <item>Classic service: <c>BTHENUM\{uuid}_…\7&amp;37474B9A&amp;1&amp;1320B1674267_C00000000</c></item>
    /// <item>Classic device: <c>BTHENUM\DEV_1320B1674267\…</c></item>
    /// </list>
    /// </summary>
    public static string? FromInstanceId(string instanceId)
    {
        foreach (var regex in (ReadOnlySpan<Regex>)[DevRegex(), ClassicServiceRegex(), LeServiceRegex()])
        {
            var m = regex.Match(instanceId);
            if (m.Success) return m.Groups[1].Value.ToUpperInvariant();
        }
        return null;
    }

    /// <summary>True for the per-device node (<c>BTHLE\DEV_…</c>, <c>BTHENUM\DEV_…</c>), false for service child nodes.</summary>
    public static bool IsDeviceNode(string instanceId) => DevRegex().IsMatch(instanceId);

    /// <summary>Normalises "e4:03:57:de:b9:7b", "E4-03-57-DE-B9-7B" or "e40357deb97b". Null if not 12 hex digits.</summary>
    public static string? Normalize(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return null;
        var hex = string.Concat(address.Where(Uri.IsHexDigit)).ToUpperInvariant();
        return hex.Length == 12 ? hex : null;
    }

    // BTHLE\DEV_<mac>\…  and  BTHENUM\DEV_<mac>\…
    [GeneratedRegex(@"^BTH(?:LE|ENUM)\\DEV_([0-9A-F]{12})(?:\\|$)", RegexOptions.IgnoreCase)]
    private static partial Regex DevRegex();

    // BTHENUM\{uuid}_…\…&<mac>_C00000000  (the MAC ends the instance segment, before _Cxxxxxxxx)
    [GeneratedRegex(@"^BTHENUM\\.*[&_\\]([0-9A-F]{12})_C[0-9A-F]{8}$", RegexOptions.IgnoreCase)]
    private static partial Regex ClassicServiceRegex();

    // BTHLEDEVICE\{uuid}_DEV_VID&…_<mac>\…
    [GeneratedRegex(@"^BTHLEDEVICE\\\{[0-9A-F-]{36}\}_DEV_[^\\]*_([0-9A-F]{12})(?:\\|$)", RegexOptions.IgnoreCase)]
    private static partial Regex LeServiceRegex();
}
