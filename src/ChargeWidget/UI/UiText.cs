using ChargeWidget.Core;

namespace ChargeWidget.UI;

/// <summary>Battery bar colour band (SPEC §4.2).</summary>
internal enum BatteryLevel
{
    Good,
    Caution,
    Critical,
}

/// <summary>Everything the UI says, as pure functions (SPEC §4.1, §4.2, NF9).</summary>
internal static class UiText
{
    public const string AppName = "Charge Widget";
    public const string EmptyText = "No wireless devices found.";

    /// <summary>Windows tooltip limit (SPEC §4.1).</summary>
    public const int TooltipMax = 127;

    /// <summary>Long names are shortened in the tooltip so that one name cannot push out every other device.</summary>
    public const int TooltipNameMax = 28;

    public static string Percent(int? percent) => percent is int p ? $"{p}%" : "—";

    /// <summary>Red at or below the threshold, amber up to threshold + 20, otherwise green (SPEC §4.2, STATUS D-047).</summary>
    public static BatteryLevel Level(int percent, int threshold) =>
        percent <= threshold ? BatteryLevel.Critical
        : percent <= threshold + 20 ? BatteryLevel.Caution
        : BatteryLevel.Good;

    public static string Ago(TimeSpan ago)
    {
        if (ago < TimeSpan.FromMinutes(1)) return "just now";
        if (ago < TimeSpan.FromHours(1)) return $"{(int)ago.TotalMinutes} min ago";
        if (ago < TimeSpan.FromDays(1)) return $"{(int)ago.TotalHours} h ago";
        int days = (int)ago.TotalDays;
        return days == 1 ? "1 day ago" : $"{days} days ago";
    }

    public static string LastSeen(DateTimeOffset lastSeen, DateTimeOffset now) =>
        "last seen " + Ago(now > lastSeen ? now - lastSeen : TimeSpan.Zero);

    /// <summary>Screen-reader name of a row, e.g. "Epic M1, 93 percent, connected" (SPEC NF9).</summary>
    public static string AutomationName(DeviceState d, DateTimeOffset now)
    {
        var battery = d.Percent is int p ? $"{p} percent" : "battery unknown";
        return d.IsConnected
            ? $"{d.DisplayName}, {battery}, connected{(d.IsCharging ? ", charging" : "")}"
            : $"{d.DisplayName}, {battery}, disconnected, {LastSeen(d.LastSeen, now)}";
    }

    /// <summary>Segoe Fluent Icons glyph per device kind (SPEC §4.2: no bundled image assets).</summary>
    public static string Glyph(DeviceKind kind) => kind switch
    {
        DeviceKind.Headset => "",  // Headphone
        DeviceKind.Mouse => "",    // Mouse
        DeviceKind.Keyboard => "", // KeyboardClassic
        DeviceKind.Gamepad => "",  // Game
        DeviceKind.Phone => "",    // CellPhone
        DeviceKind.Speaker => "",  // Speakers
        _ => "",                   // Devices
    };

    public const string ChargingGlyph = ""; // LightningBolt
    public const string RefreshGlyph = "";  // Refresh

    /// <summary>
    /// Tray tooltip (SPEC §4.1): the app name, then one line per visible device in flyout order.
    /// Whole lines are dropped, and "…" marks the cut, if the text would exceed <see cref="TooltipMax"/>.
    /// </summary>
    public static string Tooltip(IReadOnlyList<DeviceState> visible)
    {
        var lines = visible.Count == 0 ? [EmptyText] : visible.Select(TooltipLine).ToList();
        var text = AppName;
        for (int i = 0; i < lines.Count; i++)
        {
            bool last = i == lines.Count - 1;
            var next = text + "\n" + lines[i];
            if (next.Length <= (last ? TooltipMax : TooltipMax - 2)) // keep room for "\n…"
            {
                text = next;
                continue;
            }
            return text + "\n…";
        }
        return text;
    }

    private static string TooltipLine(DeviceState d) =>
        $"{Shorten(d.DisplayName, TooltipNameMax)} — {Percent(d.Percent)}{(d.IsCharging ? " ⚡" : "")}{(d.IsConnected ? "" : " (off)")}";

    public static string Shorten(string text, int max) =>
        text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";
}
