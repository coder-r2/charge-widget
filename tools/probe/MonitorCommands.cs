using ChargeWidget.Core;
using ChargeWidget.Platform;
using ChargeWidget.Providers.Bluetooth;
using ChargeWidget.Providers.HyperX;
using ChargeWidget.Settings;

namespace Probe;

/// <summary>Runs the app's real engine (PLAN Phase 2) without its UI. Never touches the app's own files.</summary>
internal static class MonitorCommands
{
    public static async Task<int> RunAsync(string[] args)
    {
        var paths = new AppPaths(Args.Value(args, "--data") ?? Path.Combine(Path.GetTempPath(), "ChargeWidget-probe"));
        Log.Initialize(paths.LogDirectory, Args.Flag(args, "--verbose"));
        var settings = new SettingsStore(paths.SettingsFile);
        if (Args.Value(args, "--threshold") is not null) settings.SetThreshold(Args.Int(args, "--threshold", AppSettings.DefaultThreshold));

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(Args.Int(args, "--seconds", 10)));
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };

        Console.WriteLine($"data folder: {paths.Root}   threshold: {settings.Current.LowBatteryThreshold}%");
        using var monitor = new DeviceMonitor([new BluetoothProvider(), new HyperXStinger2Provider()], settings, new CacheStore(paths.CacheFile), new ConsoleSink());
        using var resume = new ResumeNotifier(monitor.RefreshNow);

        Console.WriteLine($"[{Args.Now()}] from cache:");
        foreach (var d in monitor.Registry.All) Console.WriteLine($"    {Text(d)}");

        monitor.Registry.Changed += (_, changes) =>
        {
            foreach (var c in changes) Console.WriteLine($"[{Args.Now()}] {Text(c.Before)}  ->  {Text(c.After)}");
        };
        monitor.Start();
        try { await Task.Delay(Timeout.Infinite, stop.Token); }
        catch (OperationCanceledException) { }
        return 0;
    }

    private static string Text(DeviceState? d) => d is null
        ? "(none)"
        : $"{d.DisplayName} [{d.Kind}] {(d.IsConnected ? "connected" : "disconnected")} {(d.Percent is int p ? $"{p}%" : "—")}" +
          $"{(d.IsCharging ? " charging" : "")}{(d.IsHidden ? " hidden" : "")} (last seen {d.LastSeen.ToLocalTime():HH:mm:ss})";

    private sealed class ConsoleSink : INotificationSink
    {
        public void Show(string message) => Console.WriteLine($"[{Args.Now()}] NOTIFICATION: {message}");
    }
}
