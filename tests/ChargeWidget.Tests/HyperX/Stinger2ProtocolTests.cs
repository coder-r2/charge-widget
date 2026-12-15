using ChargeWidget.Platform.Hid;
using ChargeWidget.Providers.HyperX;
using static ChargeWidget.Providers.HyperX.Stinger2Protocol;

namespace ChargeWidget.Tests.HyperX;

/// <summary>
/// PLAN P4.5: parser tests on frames recorded from the real dongle
/// (docs/captures/2026-12-09-state-test/ and the 2026-12-15 provider run).
/// </summary>
public class Stinger2ProtocolTests
{
    internal static byte[] Hex(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    private static Frame Parse(string hex)
    {
        Assert.True(TryParseFrame(Hex(hex), out var frame), hex);
        return frame;
    }

    [Theory]
    [InlineData("06 FF BB 02 00 0E B3 23 00 00 00 00 00 00 00 00 00 00 00 00", 35, 3763)] // 2026-12-09 15:46:37
    [InlineData("06 FF BB 02 00 0E BD 23 00 00 00 00 00 00 00 00 00 7F 00 00", 35, 3773)] // b17 = 7F: ignored
    [InlineData("06 FF BB 02 00 0F B4 5A 00 00 00 00 00 00 00 00 00 7F 00 00", 90, 4020)] // 2026-12-15
    public void BatteryReply_Byte7IsPercent(string hex, int percent, int millivolts)
    {
        var f = Parse(hex);
        Assert.Equal((byte)Command.Battery, f.Command);
        Assert.Equal(percent, BatteryPercent(f));
        Assert.Equal(millivolts, f.Raw5 << 8 | f.Raw6); // informational only
    }

    [Fact]
    public void BatteryByteAbove100_IsUnknown() =>
        Assert.Null(BatteryPercent(Parse("06 FF BB 02 00 0F B4 C8 00 00 00 00 00 00 00 00 00 00 00 00")));

    [Theory]
    [InlineData("06 FF BB 03 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", false)] // verified
    [InlineData("06 FF BB 03 00 00 00 00 00 00 00 00 00 00 00 00 00 7F 00 00", false)] // verified
    [InlineData("06 FF BB 03 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", true)]  // prior art (Q6)
    [InlineData("06 FF BB 03 02 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", false)] // "full": never inferred (D-030)
    [InlineData("06 FF BB 03 03 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", false)] // "error"
    public void ChargingReply_OnlyByte4Equal1IsCharging(string hex, bool charging)
    {
        var f = Parse(hex);
        Assert.Equal((byte)Command.Charging, f.Command);
        Assert.Equal(charging, IsCharging(f.Byte4));
    }

    [Theory]
    [InlineData("06 FF BB 01 03 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", false)] // headset powered off
    [InlineData("06 FF BB 01 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", true)]  // powered on
    [InlineData("06 FF BB 01 04 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", true)]  // link up after dongle re-plug
    [InlineData("06 FF BB 01 07 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", null)]  // unknown value
    public void ConnectionPush(string hex, bool? connected)
    {
        var f = Parse(hex);
        Assert.Equal(ConnectionStatePush, f.Command);
        Assert.Equal(connected, IsConnectedState(f.Byte4));
    }

    [Theory]
    [InlineData("64 03")] // COL02 mirror report
    [InlineData("06 FF BB")] // too short
    [InlineData("06 FF BC 02 00 0E B3 23 00 00 00 00 00 00 00 00 00 00 00 00")] // wrong header
    [InlineData("01 00 00 00 00")] // COL01 consumer report
    public void NonFrames_AreRejected(string hex) => Assert.False(TryParseFrame(Hex(hex), out _));

    [Theory]
    [InlineData("06 FF BB 20 01 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00")]
    [InlineData("06 FF BB 06 00 00 00 00 00 00 00 00 00 00 00 00 00 7F 00 00")]
    [InlineData("06 FF BB 0B E7 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00")]
    [InlineData("06 FF BB 07 14 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00")]
    public void OtherFrames_ParseButAreNeitherRepliesNorPushes(string hex)
    {
        var f = Parse(hex);
        Assert.NotEqual(ConnectionStatePush, f.Command);
        Assert.False(Enum.IsDefined((Command)f.Command));
    }

    [Fact]
    public void Requests_AreOnlyTheAllowList()
    {
        Assert.Equal(Hex("06 FF BB 02"), BuildRequest(Command.Battery));
        Assert.Equal(Hex("06 FF BB 03"), BuildRequest(Command.Charging));
        Assert.Equal([0x02, 0x03], Enum.GetValues<Command>().Select(c => (byte)c));
        Assert.Throws<ArgumentOutOfRangeException>(() => BuildRequest((Command)ConnectionStatePush)); // 0x01 resets the headset
    }

    [Fact]
    public void ControlCollection_IsInterface3WithOutputReport6()
    {
        static HidDeviceInfo Col(int mi, byte[] outIds, ushort pid = ProductId) =>
            new($@"\\?\hid#vid_03f0&pid_{pid:x4}&mi_{mi:x2}&col03#x", VendorId, pid, 0x100C, mi, 3, 0xFF90, 0x0303,
                20, 20, 0, [0x06], outIds, [], "HP", "HyperX Cloud Stinger 2 Wireless");

        Assert.True(IsControlCollection(Col(3, [0x06])));
        Assert.False(IsControlCollection(Col(3, [0x90, 0xC4]))); // COL04, the firmware channel
        Assert.False(IsControlCollection(Col(2, [0x06])));
        Assert.False(IsControlCollection(Col(3, [0x06], pid: 0x0D92)));
    }

    [Theory]
    [InlineData(@"\\?\HID#VID_03F0&PID_0D93&MI_03&Col03#8&2a3b&0&0002#{4d1e55b2-f16f-11cf-88cb-001111000030}", true)]
    [InlineData(@"\\?\hid#vid_046d&pid_c52b&mi_02&col01#8&1&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", false)]
    public void DonglePath(string path, bool expected) => Assert.Equal(expected, IsDonglePath(path));
}
