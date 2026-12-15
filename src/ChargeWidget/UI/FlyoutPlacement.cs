namespace ChargeWidget.UI;

/// <summary>Screen edge the taskbar is docked to.</summary>
internal enum TaskbarEdge
{
    Left = 0,   // ABE_LEFT
    Top = 1,    // ABE_TOP
    Right = 2,  // ABE_RIGHT
    Bottom = 3, // ABE_BOTTOM
}

/// <summary>A rectangle in physical screen pixels.</summary>
internal readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public int CenterX => Left + Width / 2;

    public int CenterY => Top + Height / 2;
}

/// <summary>
/// Where the flyout goes (SPEC §4.2): next to the taskbar, a margin away from it, centred on the tray icon
/// and kept inside the usable area of the icon's monitor. Works in physical pixels, so DPI is the caller's
/// only concern (it converts the margin and the window size).
/// </summary>
internal static class FlyoutPlacement
{
    /// <summary>Gap to the taskbar and the screen edges, as in the native Windows 11 flyouts.</summary>
    public const double MarginDip = 12;

    /// <param name="anchor">The tray icon (or, if unknown, the cursor).</param>
    /// <param name="area">The monitor's work area with the taskbar excluded.</param>
    public static (int X, int Y) Place(PixelRect anchor, PixelRect area, TaskbarEdge edge, int width, int height, int margin)
    {
        int x = Clamp(anchor.CenterX - width / 2, area.Left + margin, area.Right - margin - width);
        int y = Clamp(anchor.CenterY - height / 2, area.Top + margin, area.Bottom - margin - height);
        return edge switch
        {
            TaskbarEdge.Top => (x, area.Top + margin),
            TaskbarEdge.Left => (area.Left + margin, y),
            TaskbarEdge.Right => (area.Right - margin - width, y),
            _ => (x, area.Bottom - margin - height),
        };
    }

    /// <summary>The work area minus the taskbar, for an auto-hiding taskbar that the work area does not exclude.</summary>
    public static PixelRect UsableArea(PixelRect workArea, PixelRect taskbar, TaskbarEdge edge)
    {
        bool overlaps = taskbar.Left < workArea.Right && taskbar.Right > workArea.Left && taskbar.Top < workArea.Bottom && taskbar.Bottom > workArea.Top;
        if (!overlaps) return workArea;
        return edge switch
        {
            TaskbarEdge.Top => workArea with { Top = Math.Max(workArea.Top, taskbar.Bottom) },
            TaskbarEdge.Left => workArea with { Left = Math.Max(workArea.Left, taskbar.Right) },
            TaskbarEdge.Right => workArea with { Right = Math.Min(workArea.Right, taskbar.Left) },
            _ => workArea with { Bottom = Math.Min(workArea.Bottom, taskbar.Top) },
        };
    }

    private static int Clamp(int value, int min, int max) => max < min ? min : Math.Clamp(value, min, max);
}
