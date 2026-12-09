using ChargeWidget.Core;
using ChargeWidget.Providers.Bluetooth;

namespace Probe;

/// <summary>PLAN P3.7: show what the Bluetooth provider sees, and measure change-detection latency.</summary>
internal static class BtCommands
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (Args.Flag(args, "--raw")) return await RawAsync();

        using var provider = new BluetoothProvider();
        if (!Args.Flag(args, "--watch"))
        {
            Print(await provider.ReadAllAsync(CancellationToken.None));
            return 0;
        }

        int seconds = Args.Int(args, "--seconds", 300);
        var poll = TimeSpan.FromSeconds(Args.Double(args, "--interval", 10));
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };

        var changed = new SemaphoreSlim(0);
        provider.DevicesChanged += (_, _) =>
        {
            Console.WriteLine($"[{Args.Now()}] event: DevicesChanged");
            changed.Release();
        };

        string? last = null;
        Console.WriteLine($"[{Args.Now()}] watching for {seconds}s, polling every {poll.TotalSeconds}s (Ctrl+C to stop)");
        while (!stop.IsCancellationRequested)
        {
            var readings = await provider.ReadAllAsync(stop.Token);
            var summary = string.Join("  |  ", readings.OrderBy(r => r.DefaultName).Select(Short));
            if (summary != last) Console.WriteLine($"[{Args.Now()}] {summary}");
            last = summary;
            try { await changed.WaitAsync(poll, stop.Token); }
            catch (OperationCanceledException) { break; }
        }
        return 0;
    }

    private static void Print(IReadOnlyList<DeviceReading> readings)
    {
        Console.WriteLine($"{"id",-17} {"name",-22} {"kind",-9} {"connected",-9} {"battery",7}");
        foreach (var r in readings.OrderByDescending(r => r.IsConnected).ThenBy(r => r.DefaultName))
            Console.WriteLine($"{r.Id,-17} {r.DefaultName,-22} {r.Kind,-9} {(r.IsConnected ? "yes" : "no"),-9} {(r.Percent is int p ? $"{p}%" : "—"),7}");
    }

    private static string Short(DeviceReading r) =>
        $"{r.DefaultName}: {(r.IsConnected ? "on" : "off")} {(r.Percent is int p ? $"{p}%" : "—")}";

    /// <summary>Unmerged view: every present Bluetooth node and what it carries.</summary>
    private static Task<int> RawAsync()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var nodes = BluetoothNodeReader.ReadAll();
        Console.WriteLine($"{nodes.Count} Bluetooth node(s) read in {sw.ElapsedMilliseconds} ms");
        foreach (var n in nodes.OrderBy(n => n.Mac).ThenByDescending(n => n.IsDeviceNode))
        {
            Console.WriteLine($"  {n.Mac} {(n.IsDeviceNode ? "DEVICE " : "service")} connected={n.IsConnected?.ToString() ?? "-",-5} battery={(n.Battery is int b ? $"{b}%" : "-"),-4} " +
                              $"cod={(n.ClassOfDevice is uint c ? $"0x{c:X6}" : "-")} cat=[{string.Join(",", n.Categories ?? [])}] name=\"{n.Name}\"");
            Console.WriteLine($"      {n.InstanceId}");
        }
        return Task.FromResult(0);
    }
}
