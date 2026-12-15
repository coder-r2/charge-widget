using ChargeWidget.Platform.Hid;

namespace ChargeWidget.Providers.HyperX;

/// <summary>
/// Wire protocol of the HyperX Cloud Stinger 2 Wireless dongle (03F0:0D93).
/// The normative reference is <c>docs/stinger2-protocol.md</c> (SPEC §5.2).
/// </summary>
internal static class Stinger2Protocol
{
    public const ushort VendorId = 0x03F0;
    public const ushort ProductId = 0x0D93;
    public const int ControlInterface = 3;

    public const byte ReportId = 0x06;
    public const byte Header1 = 0xFF;
    public const byte Header2 = 0xBB;

    /// <summary>A connected headset answers in ~40 ms; one that is off never answers (protocol doc §3).</summary>
    public static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The control collection: interface 3, output report 0x06 (protocol doc §1). Matched on its
    /// properties, not on "COL03", which is a Windows numbering detail.
    /// </summary>
    public static bool IsControlCollection(HidDeviceInfo d) =>
        d.VendorId == VendorId && d.ProductId == ProductId && d.InterfaceNumber == ControlInterface && d.OutputReportIds.Contains(ReportId);

    /// <summary>Cheap test on a device-interface path (e.g. from an arrival notification): is it this dongle?</summary>
    public static bool IsDonglePath(string path) =>
        path.Contains($"vid_{VendorId:x4}&pid_{ProductId:x4}", StringComparison.OrdinalIgnoreCase);

    /// <summary>Battery reply byte 7 = percent. Null if out of range.</summary>
    public static int? BatteryPercent(Frame batteryReply) => batteryReply.Byte7 <= 100 ? batteryReply.Byte7 : null;

    /// <summary>
    /// The only commands this app may send (SPEC §5.2 hardware-safety rule).
    /// 0x01 (wireless status) is deliberately absent: it is reported to reset headset state (e.g. un-mute).
    /// </summary>
    public enum Command : byte
    {
        Battery = 0x02,
        Charging = 0x03,
    }

    public static byte[] BuildRequest(Command command)
    {
        if (!Enum.IsDefined(command)) throw new ArgumentOutOfRangeException(nameof(command));
        return [ReportId, Header1, Header2, (byte)command];
    }

    /// <summary>Unsolicited connection-state push: <c>06 FF BB 01 &lt;state&gt;</c> (docs/stinger2-protocol.md §4). Receive-only: never sent.</summary>
    public const byte ConnectionStatePush = 0x01;

    /// <summary>Maps the byte-4 value of a <see cref="ConnectionStatePush"/> frame. Null = unknown value.</summary>
    public static bool? IsConnectedState(byte state) => state switch
    {
        1 or 4 => true,
        3 => false,
        _ => null,
    };

    /// <summary>Charging reply byte 4: 1 = charging (prior art; see protocol doc §7). Everything else is "not charging".</summary>
    public static bool IsCharging(byte chargingState) => chargingState == 1;

    /// <summary>A report that carries the <c>06 FF BB</c> header.</summary>
    public readonly record struct Frame(byte Command, byte Byte4, byte Raw5, byte Raw6, byte Byte7);

    public static bool TryParseFrame(ReadOnlySpan<byte> report, out Frame frame)
    {
        frame = default;
        if (report.Length < 8 || report[0] != ReportId || report[1] != Header1 || report[2] != Header2) return false;
        frame = new Frame(report[3], report[4], report[5], report[6], report[7]);
        return true;
    }
}
