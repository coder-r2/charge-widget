using System.Windows;
using ChargeWidget.Core;
using ChargeWidget.UI;

namespace ChargeWidget.Tests.UI;

internal static class Ui
{
    public static readonly DateTimeOffset Now = new(2026, 12, 15, 16, 0, 0, TimeSpan.Zero);

    public static DeviceState Device(string name, int? percent, bool connected = true, bool charging = false,
        DeviceKind kind = DeviceKind.Mouse, TimeSpan? seenAgo = null) =>
        new("id:" + name, name, name, kind, connected, percent, charging, Now - (seenAgo ?? TimeSpan.Zero), IsHidden: false);
}

/// <summary>PLAN P5.2/P5.4/P5.8: tooltip, row text, bar colour bands, screen-reader names.</summary>
public class UiTextTests
{
    [Fact]
    public void Tooltip_MatchesTheSpecExample()
    {
        var text = UiText.Tooltip(
        [
            Ui.Device("Stinger 2", 78, charging: true),
            Ui.Device("Epic M1", 93),
            Ui.Device("Bullets Z2", 90),
        ]);
        Assert.Equal("Charge Widget\nStinger 2 — 78% ⚡\nEpic M1 — 93%\nBullets Z2 — 90%", text);
    }

    [Fact]
    public void Tooltip_MarksDisconnectedAndUnknown() =>
        Assert.Equal("Charge Widget\nMouse — —\nHeadset — 60% (off)",
            UiText.Tooltip([Ui.Device("Mouse", null), Ui.Device("Headset", 60, connected: false)]));

    [Fact]
    public void Tooltip_Empty() => Assert.Equal("Charge Widget\nNo wireless devices found.", UiText.Tooltip([]));

    [Fact]
    public void Tooltip_NeverExceeds127_AndCutsAtALineWithEllipsis()
    {
        var many = Enumerable.Range(1, 12).Select(i => Ui.Device($"Device number {i}", 50)).ToList();
        var text = UiText.Tooltip(many);

        Assert.True(text.Length <= UiText.TooltipMax, $"{text.Length} chars");
        Assert.EndsWith("\n…", text);
        Assert.All(text.Split('\n')[1..^1], line => Assert.EndsWith("50%", line)); // only whole lines
    }

    [Fact]
    public void Tooltip_LongNamesAreShortened_SoOtherDevicesStillFit()
    {
        var text = UiText.Tooltip([Ui.Device(new string('x', 200), 50), Ui.Device("Epic M1", 93)]);
        Assert.Contains("Epic M1 — 93%", text);
        Assert.Contains("…", text.Split('\n')[1]);
    }

    [Theory]
    [InlineData(20, nameof(BatteryLevel.Critical))] // "% ≤ threshold" is red
    [InlineData(5, nameof(BatteryLevel.Critical))]
    [InlineData(21, nameof(BatteryLevel.Caution))]
    [InlineData(40, nameof(BatteryLevel.Caution))]  // "≤ threshold + 20" is amber
    [InlineData(41, nameof(BatteryLevel.Good))]
    [InlineData(100, nameof(BatteryLevel.Good))]
    public void Level_Threshold20(int percent, string expected) => Assert.Equal(Enum.Parse<BatteryLevel>(expected), UiText.Level(percent, 20));

    [Theory]
    [InlineData(0, "just now")]
    [InlineData(59, "just now")]
    [InlineData(60, "1 min ago")]
    [InlineData(59 * 60, "59 min ago")]
    [InlineData(2 * 3600 + 59 * 60, "2 h ago")]
    [InlineData(25 * 3600, "1 day ago")]
    [InlineData(3 * 86400, "3 days ago")]
    public void Ago(int seconds, string expected) => Assert.Equal(expected, UiText.Ago(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void LastSeen_InTheFuture_IsJustNow() => Assert.Equal("last seen just now", UiText.LastSeen(Ui.Now.AddMinutes(5), Ui.Now));

    [Fact]
    public void AutomationNames() // SPEC NF9: "Epic M1, 93 percent, connected"
    {
        Assert.Equal("Epic M1, 93 percent, connected", UiText.AutomationName(Ui.Device("Epic M1", 93), Ui.Now));
        Assert.Equal("Stinger 2, 78 percent, connected, charging", UiText.AutomationName(Ui.Device("Stinger 2", 78, charging: true), Ui.Now));
        Assert.Equal("Mouse, battery unknown, connected", UiText.AutomationName(Ui.Device("Mouse", null), Ui.Now));
        Assert.Equal("Keyboard, 64 percent, disconnected, last seen 2 h ago",
            UiText.AutomationName(Ui.Device("Keyboard", 64, connected: false, seenAgo: TimeSpan.FromHours(2)), Ui.Now));
    }

    [Fact]
    public void EveryKindHasADistinctGlyph() =>
        Assert.Equal(Enum.GetValues<DeviceKind>().Length, Enum.GetValues<DeviceKind>().Select(UiText.Glyph).Distinct().Count());
}

/// <summary>PLAN P5.3: placement for every taskbar edge, clamped to the screen.</summary>
public class FlyoutPlacementTests
{
    // 1920×1080 monitor, 48 px taskbar at the bottom, icon near the right.
    private static readonly PixelRect Work = new(0, 0, 1920, 1032);
    private static readonly PixelRect Icon = new(1700, 1040, 1724, 1064);

    [Fact]
    public void Bottom_CentredOnIcon_MarginAboveTaskbar() =>
        Assert.Equal((1712 - 170, 1032 - 12 - 300), FlyoutPlacement.Place(Icon, Work, TaskbarEdge.Bottom, 340, 300, 12));

    [Fact]
    public void Bottom_IconAtTheCorner_ClampedInsideTheScreen() =>
        Assert.Equal((1920 - 12 - 340, 1032 - 12 - 300),
            FlyoutPlacement.Place(new PixelRect(1890, 1040, 1914, 1064), Work, TaskbarEdge.Bottom, 340, 300, 12));

    [Fact]
    public void Top() =>
        Assert.Equal((1712 - 170, 48 + 12),
            FlyoutPlacement.Place(new PixelRect(1700, 12, 1724, 36), new PixelRect(0, 48, 1920, 1080), TaskbarEdge.Top, 340, 300, 12));

    [Fact]
    public void Left_VerticallyCentredOnIcon() =>
        Assert.Equal((48 + 12, 900 - 150),
            FlyoutPlacement.Place(new PixelRect(12, 888, 36, 912), new PixelRect(48, 0, 1920, 1080), TaskbarEdge.Left, 340, 300, 12));

    [Fact]
    public void Right_ClampedAtTheBottom() =>
        Assert.Equal((1872 - 12 - 340, 1080 - 12 - 300),
            FlyoutPlacement.Place(new PixelRect(1884, 1050, 1908, 1074), new PixelRect(0, 0, 1872, 1080), TaskbarEdge.Right, 340, 300, 12));

    [Fact]
    public void SecondMonitorWithNegativeCoordinates() =>
        Assert.Equal((-1920 + 12, 1032 - 12 - 300),
            FlyoutPlacement.Place(new PixelRect(-1915, 1040, -1891, 1064), new PixelRect(-1920, 0, 0, 1032), TaskbarEdge.Bottom, 340, 300, 12));

    [Fact]
    public void AutoHideTaskbar_IsExcludedFromTheArea() =>
        Assert.Equal(new PixelRect(0, 0, 1920, 1032),
            FlyoutPlacement.UsableArea(new PixelRect(0, 0, 1920, 1080), new PixelRect(0, 1032, 1920, 1080), TaskbarEdge.Bottom));

    [Fact]
    public void TaskbarOnAnotherMonitor_LeavesTheAreaAlone() =>
        Assert.Equal(Work, FlyoutPlacement.UsableArea(Work, new PixelRect(-1920, 1032, 0, 1080), TaskbarEdge.Bottom));
}

/// <summary>PLAN P5.4/P5.5: rows follow the registry's order and update in place.</summary>
public class FlyoutViewModelTests
{
    private readonly FlyoutViewModel _model = new();

    private void Sync(params DeviceState[] devices) => _model.Sync(devices, threshold: 20, Ui.Now);

    [Fact]
    public void Empty_ShowsTheEmptyText()
    {
        Sync();
        Assert.Equal(Visibility.Visible, _model.EmptyVisibility);
        Sync(Ui.Device("Epic M1", 93));
        Assert.Equal(Visibility.Collapsed, _model.EmptyVisibility);
    }

    [Fact]
    public void ConnectedRow_ShowsBarInItsBand()
    {
        Sync(Ui.Device("Epic M1", 30, charging: true));
        var row = Assert.Single(_model.Rows);

        Assert.Equal(("Epic M1", "30%", BatteryLevel.Caution), (row.Name, row.PercentText, row.Level));
        Assert.Equal((Visibility.Visible, Visibility.Collapsed, Visibility.Visible), (row.BarVisibility, row.LastSeenVisibility, row.ChargingVisibility));
        Assert.Equal((30.0, 70.0), (row.FillWidth.Value, row.RestWidth.Value));
        Assert.Equal(1.0, row.RowOpacity);
    }

    [Fact]
    public void UnknownBattery_ShowsDashAndNoBar()
    {
        Sync(Ui.Device("Epic M1", null));
        var row = Assert.Single(_model.Rows);
        Assert.Equal(("—", Visibility.Collapsed), (row.PercentText, row.BarVisibility));
    }

    [Fact]
    public void DisconnectedRow_IsGreyed_WithLastSeenInsteadOfBar()
    {
        Sync(Ui.Device("Keyboard", 64, connected: false, seenAgo: TimeSpan.FromHours(2)));
        var row = Assert.Single(_model.Rows);

        Assert.Equal(DeviceRowViewModel.DisconnectedOpacity, row.RowOpacity);
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (row.BarVisibility, row.LastSeenVisibility));
        Assert.Equal("last seen 2 h ago", row.LastSeenText);
        Assert.Equal("64%", row.PercentText);
    }

    [Fact]
    public void Rows_AreUpdatedInPlace_MovedAndRemoved()
    {
        Sync(Ui.Device("A", 50), Ui.Device("B", 60), Ui.Device("C", 70));
        var (a, b) = (_model.Rows[0], _model.Rows[1]);
        var changed = new List<string>();
        a.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

        Sync(Ui.Device("B", 60), Ui.Device("A", 49));

        Assert.Equal(["B", "A"], _model.Rows.Select(r => r.Name));
        Assert.Same(a, _model.Rows[1]);
        Assert.Same(b, _model.Rows[0]);
        Assert.Contains(nameof(DeviceRowViewModel.PercentText), changed);
        Assert.DoesNotContain(nameof(DeviceRowViewModel.Name), changed); // unchanged values raise nothing
    }

    [Fact]
    public void ThresholdChange_RecoloursBars()
    {
        _model.Sync([Ui.Device("A", 30)], threshold: 20, Ui.Now);
        Assert.Equal(BatteryLevel.Caution, _model.Rows[0].Level);
        _model.Sync([Ui.Device("A", 30)], threshold: 30, Ui.Now);
        Assert.Equal(BatteryLevel.Critical, _model.Rows[0].Level);
    }
}
