using System.Diagnostics;
using System.Windows.Threading;
using ChargeWidget.Core;
using ChargeWidget.Platform;
using ChargeWidget.Platform.Tray;
using ChargeWidget.Settings;

namespace ChargeWidget.UI;

/// <summary>
/// Opens, closes and feeds the flyout (SPEC §4.2): cached values at once, then a refresh; a click on the tray
/// icon toggles it. UI thread only.
/// </summary>
internal sealed class FlyoutController
{
    /// <summary>A tray click this soon after the flyout closed is the click that closed it: don't reopen.</summary>
    public static readonly TimeSpan ReopenGuard = TimeSpan.FromMilliseconds(400);

    private readonly DeviceMonitor _monitor;
    private readonly SettingsStore _settings;
    private readonly TrayIcon _tray;
    private readonly ThemeWatcher _theme;
    private readonly DispatcherTimer _clock;
    private FlyoutWindow? _window;
    private FlyoutViewModel? _model;
    private long _closedAt;

    public FlyoutController(DeviceMonitor monitor, SettingsStore settings, TrayIcon tray, ThemeWatcher theme)
    {
        _monitor = monitor;
        _settings = settings;
        _tray = tray;
        _theme = theme;
        // Keeps "last seen X ago" current while the flyout is open.
        _clock = new DispatcherTimer(TimeSpan.FromSeconds(30), DispatcherPriority.Background, (_, _) => Sync(), Dispatcher.CurrentDispatcher);
        _clock.Stop();
    }

    public bool IsOpen => _window is not null;

    /// <summary>Tray icon click (SPEC §4.1, §4.2 dismissal).</summary>
    public void Toggle()
    {
        if (_window is not null)
        {
            _window.Close();
            return;
        }
        if (_closedAt != 0 && Stopwatch.GetElapsedTime(_closedAt) < ReopenGuard) return;
        Open();
    }

    public void Open()
    {
        if (_window is not null)
        {
            _window.Activate();
            return;
        }

        var opened = Stopwatch.GetTimestamp();
        _model = new FlyoutViewModel();
        Sync(); // cached values, instantly
        _window = new FlyoutWindow(_model, _monitor.RefreshNow, Anchor, _theme);
        _window.Closed += OnClosed;
        _window.Show();
        _window.Activate();
        _clock.Start();
        _monitor.RefreshNow(); // fresh readings update the rows in place
        Log.Debug($"Flyout opened in {Stopwatch.GetElapsedTime(opened).TotalMilliseconds:0} ms");
    }

    public void Close() => _window?.Close();

    /// <summary>Devices or settings changed: update the open flyout's rows in place.</summary>
    public void Sync() => _model?.Sync(_monitor.Registry.Visible, _settings.Current.LowBatteryThreshold, DateTimeOffset.Now);

    public void OnThemeChanged() => _window?.ApplyTheme();

    private PixelRect Anchor() => _tray.Bounds() ?? Screen.CursorRect();

    private void OnClosed(object? sender, EventArgs e)
    {
        _clock.Stop();
        _window = null;
        _model = null; // the window and its rows are released (NF2)
        _closedAt = Stopwatch.GetTimestamp();
    }
}
