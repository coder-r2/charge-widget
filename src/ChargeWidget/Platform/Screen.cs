using ChargeWidget.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Shell;

namespace ChargeWidget.Platform;

/// <summary>Monitor, taskbar and DPI facts needed to place the flyout (SPEC §4.2: taskbar edge, multi-monitor DPI).</summary>
internal static class Screen
{
    public readonly record struct Facts(PixelRect UsableArea, TaskbarEdge Edge, double Scale);

    /// <summary>Facts for the monitor that contains <paramref name="anchor"/>.</summary>
    public static Facts Around(PixelRect anchor)
    {
        var monitor = PInvoke.MonitorFromRect(ToRect(anchor), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);

        var info = new MONITORINFO { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
        var work = PInvoke.GetMonitorInfo(monitor, ref info) ? FromRect(info.rcWork) : anchor;

        double scale = PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint dpi, out _).Succeeded ? dpi / 96.0 : 1.0;

        var bar = new APPBARDATA { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<APPBARDATA>() };
        if (PInvoke.SHAppBarMessage(PInvoke.ABM_GETTASKBARPOS, ref bar) == 0)
            return new Facts(work, TaskbarEdge.Bottom, scale);

        var edge = bar.uEdge <= 3 ? (TaskbarEdge)bar.uEdge : TaskbarEdge.Bottom;
        return new Facts(FlyoutPlacement.UsableArea(work, FromRect(bar.rc), edge), edge, scale);
    }

    public static PixelRect CursorRect()
    {
        PInvoke.GetCursorPos(out var p);
        return new PixelRect(p.X, p.Y, p.X + 1, p.Y + 1);
    }

    public static PixelRect FromRect(RECT r) => new(r.left, r.top, r.right, r.bottom);

    private static RECT ToRect(PixelRect r) => new() { left = r.Left, top = r.Top, right = r.Right, bottom = r.Bottom };
}
