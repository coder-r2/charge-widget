using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ChargeWidget.Platform;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ChargeWidget.UI;

/// <summary>
/// The flyout (SPEC §4.2, §4.3): borderless, rounded, Acrylic backdrop on Windows 11 22H2+ (solid colour otherwise
/// or in High Contrast), placed next to the tray icon in physical pixels so any taskbar edge and monitor DPI work.
/// It closes when it loses focus or on Esc; the owner creates a new one each time (resources are released, NF2).
/// </summary>
public partial class FlyoutWindow : Window
{
    private const int WsExToolWindow = 0x00000080; // not in Alt+Tab / taskbar
    private const int WsSysMenu = 0x00080000;
    private const int WsMinimizeBox = 0x00020000;
    private const int WsMaximizeBox = 0x00010000;

    private readonly Action _refresh;
    private readonly Func<PixelRect> _anchor;
    private readonly ThemeWatcher _theme;
    private bool _closing;

    internal FlyoutWindow(FlyoutViewModel model, Action refresh, Func<PixelRect> anchor, ThemeWatcher theme)
    {
        _refresh = refresh;
        _anchor = anchor;
        _theme = theme;
        DataContext = model;
        InitializeComponent();

        SourceInitialized += (_, _) => OnSourceInitialized();
        // Nothing is focused on open, so no focus ring appears for mouse users; Tab reaches ⟳ and the rows (NF9).
        Loaded += (_, _) => Reposition();
        SizeChanged += (_, _) => Reposition();
        DpiChanged += (_, _) => Reposition();
        Deactivated += (_, _) => CloseOnce();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) CloseOnce();
        };
        Closing += (_, _) => _closing = true;
    }

    private HWND Hwnd => (HWND)new WindowInteropHelper(this).Handle;

    private void OnSourceInitialized()
    {
        int ex = PInvoke.GetWindowLong(Hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        PInvoke.SetWindowLong(Hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, ex | WsExToolWindow);

        // The glass frame covers the whole window, so DWM would draw the caption buttons (✕) over our content.
        // Without a system menu there are none; the caption style itself stays for the rounded corners and shadow.
        int style = PInvoke.GetWindowLong(Hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        PInvoke.SetWindowLong(Hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE, style & ~(WsSysMenu | WsMinimizeBox | WsMaximizeBox));
        ApplyTheme();
    }

    /// <summary>Applies light/dark, High Contrast, backdrop and text size; called again on every Windows setting change.</summary>
    internal void ApplyTheme()
    {
        bool highContrast = ThemeWatcher.IsHighContrast;
        bool dark = _theme.IsDark;
        bool backdrop = !highContrast && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621);

        ThemePalette.Apply(Resources, dark, highContrast, backdrop);
        TextScale.ScaleX = TextScale.ScaleY = Math.Clamp(_theme.TextScale, 1.0, 2.25);

        if (PresentationSource.FromVisual(this) is HwndSource source)
            source.CompositionTarget.BackgroundColor = backdrop ? Colors.Transparent : ((System.Windows.Media.SolidColorBrush)Resources["FlyoutBackground"]).Color;

        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            SetDwm(DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, dark && !highContrast ? 1 : 0);
            SetDwm(DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, (int)DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND);
        }
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
        {
            SetDwm(DWMWINDOWATTRIBUTE.DWMWA_SYSTEMBACKDROP_TYPE,
                (int)(backdrop ? DWM_SYSTEMBACKDROP_TYPE.DWMSBT_TRANSIENTWINDOW : DWM_SYSTEMBACKDROP_TYPE.DWMSBT_NONE));
        }
    }

    private unsafe void SetDwm(DWMWINDOWATTRIBUTE attribute, int value)
    {
        if (Hwnd == HWND.Null) return;
        PInvoke.DwmSetWindowAttribute(Hwnd, attribute, &value, sizeof(int));
    }

    /// <summary>Next to the taskbar, centred on the tray icon, inside the icon's monitor (SPEC §4.2).</summary>
    private void Reposition()
    {
        if (Hwnd == HWND.Null || ActualWidth <= 0) return;

        var anchor = _anchor();
        var screen = Screen.Around(anchor);
        int margin = (int)Math.Round(FlyoutPlacement.MarginDip * screen.Scale);

        // Never taller than the screen: the list scrolls instead.
        double maxHeight = Math.Max(120, (screen.UsableArea.Height - 2 * margin) / screen.Scale);
        if (Math.Abs(MaxHeight - maxHeight) > 0.5) MaxHeight = maxHeight;

        int width = (int)Math.Ceiling(ActualWidth * screen.Scale);
        int height = (int)Math.Ceiling(ActualHeight * screen.Scale);
        var (x, y) = FlyoutPlacement.Place(anchor, screen.UsableArea, screen.Edge, width, height, margin);
        PInvoke.SetWindowPos(Hwnd, HWND.Null, x, y, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e) => _refresh();

    private void CloseOnce()
    {
        if (_closing) return;
        _closing = true;
        Close();
    }
}
