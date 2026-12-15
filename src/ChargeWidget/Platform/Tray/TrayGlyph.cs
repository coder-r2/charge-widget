using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ChargeWidget.Platform.Tray;

/// <summary>
/// Draws the static tray icon (SPEC §4.1): a battery glyph from Segoe Fluent Icons, white on a dark taskbar and
/// black on a light one, at the exact small-icon size for the primary monitor's DPI. No image files are bundled.
/// Must run on a WPF (STA) thread.
/// </summary>
internal static class TrayGlyph
{
    public const string BatteryGlyph = ""; // Battery10 (full)
    public const string IconFonts = "Segoe Fluent Icons, Segoe MDL2 Assets";

    /// <summary>Small-icon size in pixels for the taskbar (primary monitor).</summary>
    public static int CurrentSize()
    {
        var primary = PInvoke.MonitorFromPoint(default, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        uint dpi = PInvoke.GetDpiForMonitor(primary, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint x, out _).Succeeded ? x : 96;
        return PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXSMICON, dpi);
    }

    public static DestroyIconSafeHandle Create(bool lightTaskbar, int size)
    {
        var pixels = Render(lightTaskbar ? Colors.Black : Colors.White, size);
        return ToIcon(pixels, size);
    }

    /// <summary>Straight-alpha BGRA, top-down.</summary>
    private static byte[] Render(Color color, int size)
    {
        var text = new FormattedText(BatteryGlyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily(IconFonts), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            emSize: size, new SolidColorBrush(color), pixelsPerDip: 1.0);
        var geometry = text.BuildGeometry(new Point(0, 0));
        var ink = geometry.Bounds;

        // Fit the glyph's ink (not its em box) to the icon, centred, so it is as large and sharp as possible.
        double scale = ink.IsEmpty ? 1 : size * 0.94 / Math.Max(ink.Width, ink.Height);
        var transform = new TransformGroup();
        transform.Children.Add(new TranslateTransform(-ink.X - ink.Width / 2, -ink.Y - ink.Height / 2));
        transform.Children.Add(new ScaleTransform(scale, scale));
        transform.Children.Add(new TranslateTransform(size / 2.0, size / 2.0));
        geometry.Transform = transform;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) dc.DrawGeometry(new SolidColorBrush(color), null, geometry);

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var straight = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0); // icons use straight alpha
        var pixels = new byte[size * size * 4];
        straight.CopyPixels(pixels, size * 4, 0);
        return pixels;
    }

    private static unsafe DestroyIconSafeHandle ToIcon(byte[] bgra, int size)
    {
        var info = new BITMAPINFO();
        info.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
        info.bmiHeader.biWidth = size;
        info.bmiHeader.biHeight = -size; // top-down
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        info.bmiHeader.biCompression = 0; // BI_RGB

        using var color = PInvoke.CreateDIBSection(default, &info, DIB_USAGE.DIB_RGB_COLORS, out void* bits, null, 0);
        if (color.IsInvalid) throw new InvalidOperationException("CreateDIBSection failed.");
        bgra.CopyTo(new Span<byte>(bits, bgra.Length));

        var mask = PInvoke.CreateBitmap(size, size, 1, 1, null); // all-zero mask: the alpha channel decides
        try
        {
            var iconInfo = new ICONINFO { fIcon = true, hbmMask = mask, hbmColor = (HBITMAP)color.DangerousGetHandle() };
            var icon = PInvoke.CreateIconIndirect(iconInfo);
            if (icon.IsInvalid) throw new InvalidOperationException("CreateIconIndirect failed.");
            return icon;
        }
        finally
        {
            PInvoke.DeleteObject(mask);
        }
    }
}
