namespace ChargeWidget.Platform.Hid;

/// <summary>Static description of one HID top-level collection (one Windows HID device interface).</summary>
internal sealed record HidDeviceInfo(
    string Path,
    ushort VendorId,
    ushort ProductId,
    ushort VersionNumber,
    int? InterfaceNumber,
    int? Collection,
    ushort UsagePage,
    ushort Usage,
    int InputReportLength,
    int OutputReportLength,
    int FeatureReportLength,
    IReadOnlyList<byte> InputReportIds,
    IReadOnlyList<byte> OutputReportIds,
    IReadOnlyList<byte> FeatureReportIds,
    string? Manufacturer,
    string? Product)
{
    /// <summary>Usage pages 0xFF00–0xFFFF are vendor-defined.</summary>
    public bool IsVendorDefined => UsagePage >= 0xFF00;

    /// <summary>Short label such as "MI_03 COL03".</summary>
    public string Label =>
        $"{(InterfaceNumber is int mi ? $"MI_{mi:X2}" : "MI_--")} {(Collection is int col ? $"COL{col:X2}" : "COL--")}";
}
