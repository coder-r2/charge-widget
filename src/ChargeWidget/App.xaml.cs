using System.Windows;
using ChargeWidget.Core;
using ChargeWidget.Platform;
using ChargeWidget.Platform.Tray;
using ChargeWidget.Providers.Bluetooth;
using ChargeWidget.Providers.HyperX;
using ChargeWidget.Settings;
using ChargeWidget.UI;

namespace ChargeWidget;

/// <summary>
/// Application entry (SPEC §7.3, PLAN P5.1). No main window: a tray icon plus an on-demand flyout.
/// <list type="bullet">
/// <item><c>--background</c>: start in the tray only (used by Start with Windows). Otherwise the flyout opens once.</item>
/// <item><c>--verbose</c>: debug logging, including raw HID reports (SPEC §7.5).</item>
/// </list>
/// A second launch asks the running instance to open its flyout, then exits.
/// </summary>
public partial class App : Application
{
    private SingleInstance? _instance;
    private TrayIcon? _tray;
    private ThemeWatcher? _theme;
    private SettingsStore? _settings;
    private DeviceMonitor? _monitor;
    private FlyoutController? _flyout;
    private ResumeNotifier? _resume;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            SingleInstance.SignalRunningInstance();
            Shutdown();
            return;
        }

        bool background = e.Args.Contains("--background", StringComparer.OrdinalIgnoreCase);
        var paths = AppPaths.Default;
        Log.Initialize(paths.LogDirectory, verbose: e.Args.Contains("--verbose", StringComparer.OrdinalIgnoreCase));
        Log.Info($"Charge Widget {typeof(App).Assembly.GetName().Version} starting{(background ? " in the background" : "")}");

        // A tray utility must keep running: log and carry on.
        DispatcherUnhandledException += (_, ev) =>
        {
            Log.Error("Unhandled UI exception", ev.Exception);
            ev.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ev) => Log.Error("Unhandled exception", ev.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, ev) =>
        {
            Log.Warn("Unobserved task exception", ev.Exception);
            ev.SetObserved();
        };

        _tray = new TrayIcon(); // first, so the icon appears as early as possible (SPEC NF3)
        _theme = new ThemeWatcher();
        _settings = new SettingsStore(paths.SettingsFile);
        _monitor = new DeviceMonitor(
            [new BluetoothProvider(), new HyperXStinger2Provider()], _settings, new CacheStore(paths.CacheFile), notifications: _tray);
        _flyout = new FlyoutController(_monitor, _settings, _tray, _theme);

        _tray.Clicked += _flyout.Toggle;
        _tray.MenuRequested += ShowMenu;
        _monitor.Registry.Changed += (_, _) => Dispatcher.BeginInvoke(OnDevicesChanged);
        _settings.Changed += (_, _) => Dispatcher.BeginInvoke(OnDevicesChanged);
        _theme.Changed += () => Dispatcher.BeginInvoke(_flyout.OnThemeChanged);
        _instance.OnShowRequested(() => Dispatcher.BeginInvoke(_flyout.Open));
        _resume = new ResumeNotifier(_monitor.RefreshNow);

        OnDevicesChanged(); // tooltip from the cache, before the first reading
        _monitor.Start();
        if (!background) _flyout.Open();
    }

    private void OnDevicesChanged()
    {
        if (_monitor is null || _tray is null) return;
        _tray.SetTooltip(UiText.Tooltip(_monitor.Registry.Visible));
        _flyout?.Sync();
    }

    private void ShowMenu(System.Drawing.Point at)
    {
        _flyout?.Close();
        // Settings… and Start with Windows arrive in Phase 6 (PLAN P5.9): greyed until then.
        switch (TrayMenu.Show(_tray!.Handle, at, settingsAvailable: false, startup: null))
        {
            case TrayMenu.Choice.Refresh:
                _monitor?.RefreshNow();
                break;
            case TrayMenu.Choice.Exit:
                Shutdown();
                break;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _flyout?.Close();
        _resume?.Dispose();
        _monitor?.Dispose(); // saves the cache (SPEC §7.1)
        _tray?.Dispose();
        _theme?.Dispose();
        _instance?.Dispose();
        if (_monitor is not null) Log.Info("Charge Widget exited");
        base.OnExit(e);
    }
}
