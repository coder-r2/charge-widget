using System.Diagnostics;
using ChargeWidget.Core;
using ChargeWidget.Platform.Hid;
using System.IO;
using ChargeWidget.Providers.HyperX;
using static ChargeWidget.Providers.HyperX.Stinger2Protocol;

namespace Probe;

/// <summary>PLAN P1.5/P1.6: replay allow-listed Stinger 2 requests and decode replies. P4: run the real provider.</summary>
internal static class HyperXCommands
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (Args.Flag(args, "--watch")) return await WatchAsync(args);

        if (Args.Value(args, "--request") is string raw)
        {
            var cmd = (Command)Convert.ToByte(raw, 16);
            if (!Enum.IsDefined(cmd)) throw new ArgumentException($"command 0x{raw} is not allow-listed (SPEC §5.2). Allowed: 02, 03.");
            using var conn = OpenControl();
            if (conn is null) return 1;
            await SendAsync(conn, cmd);
            await DumpAsync(conn, TimeSpan.FromMilliseconds(Args.Int(args, "--wait", 1500)));
            return 0;
        }

        // Repeated polling. Survives dongle unplug/replug by re-opening the collection.
        int repeat = Args.Int(args, "--repeat", 1);
        var interval = TimeSpan.FromSeconds(Args.Double(args, "--interval", 30));
        HidConnection? connection = null;
        try
        {
            for (int i = 0; i < repeat; i++)
            {
                if (i > 0) await Task.Delay(interval);
                connection ??= OpenControl();
                if (connection is null) continue;
                try
                {
                    var battery = await QueryAsync(connection, Command.Battery);
                    var charging = await QueryAsync(connection, Command.Charging);
                    Console.WriteLine($"[{Args.Now()}] battery: {(battery is { } b ? $"{b.Byte7}% (byte4={b.Byte4}, mV?={b.Raw5 << 8 | b.Raw6})" : "no reply")}" +
                                      $"  charging: {(charging is { } c ? $"byte4={c.Byte4} ({ChargingText(c.Byte4)})" : "no reply")}");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
                {
                    Console.WriteLine($"[{Args.Now()}] I/O error: {ex.GetType().Name}: {ex.Message}");
                    connection.Dispose();
                    connection = null;
                }
            }
        }
        finally
        {
            connection?.Dispose();
        }
        return 0;
    }

    private static HidConnection? OpenControl()
    {
        var control = HidEnumerator.Enumerate(VendorId, ProductId).FirstOrDefault(IsControlCollection);
        if (control is null)
        {
            Console.WriteLine($"[{Args.Now()}] control collection not found (dongle unplugged?)");
            return null;
        }
        Console.WriteLine($"[{Args.Now()}] opened {control.Label} (page 0x{control.UsagePage:X4}, in {control.InputReportLength}, out {control.OutputReportLength})");
        return HidConnection.Open(control);
    }

    private static async Task SendAsync(HidConnection conn, Command cmd)
    {
        var request = BuildRequest(cmd);
        Console.WriteLine($"[{Args.Now()}] >> {Args.Hex(request)}  ({cmd})");
        await conn.WriteOutputReportAsync(request);
    }

    /// <summary>Sends one request and waits up to 1 s for the matching 06 FF BB &lt;cmd&gt; frame, printing anything else seen.</summary>
    private static async Task<Frame?> QueryAsync(HidConnection conn, Command cmd)
    {
        await SendAsync(conn, cmd);
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(1);
        while (DateTime.UtcNow < deadline)
        {
            var report = await conn.ReadInputReportAsync(deadline - DateTime.UtcNow);
            if (report is null) break;
            Console.WriteLine($"[{Args.Now()}] << {Args.Hex(report)}");
            if (TryParseFrame(report, out var frame) && frame.Command == (byte)cmd) return frame;
        }
        return null;
    }

    private static async Task DumpAsync(HidConnection conn, TimeSpan duration)
    {
        var deadline = DateTime.UtcNow + duration;
        while (DateTime.UtcNow < deadline)
        {
            var report = await conn.ReadInputReportAsync(deadline - DateTime.UtcNow);
            if (report is null) break;
            Console.WriteLine($"[{Args.Now()}] << {Args.Hex(report)}");
        }
    }

    /// <summary>
    /// PLAN P4.4/P4.6: the shipping provider, read every <c>--interval</c> seconds and on every change event
    /// (connection push, dongle plug/unplug). Prints each reading with its read time; for state tests and the soak.
    /// </summary>
    private static async Task<int> WatchAsync(string[] args)
    {
        int seconds = Args.Int(args, "--seconds", 300);
        var poll = TimeSpan.FromSeconds(Args.Double(args, "--interval", 60));
        var logs = Path.Combine(Path.GetTempPath(), "ChargeWidget-probe", "logs");
        Log.Initialize(logs, Args.Flag(args, "--verbose"));

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };

        using var provider = new HyperXStinger2Provider();
        var changed = new SemaphoreSlim(0);
        provider.DevicesChanged += (_, _) =>
        {
            Console.WriteLine($"[{Args.Now()}] event: DevicesChanged");
            changed.Release();
        };

        Console.WriteLine($"[{Args.Now()}] watching for {seconds}s, polling every {poll.TotalSeconds}s (Ctrl+C to stop); log: {logs}");
        int reads = 0, failures = 0;
        while (!stop.IsCancellationRequested)
        {
            var clock = Stopwatch.StartNew();
            try
            {
                var readings = await provider.ReadAllAsync(stop.Token);
                reads++;
                var text = readings.Count == 0 ? "dongle absent" : string.Join("  |  ", readings.Select(Describe));
                Console.WriteLine($"[{Args.Now()}] {text}  ({clock.ElapsedMilliseconds} ms)");
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine($"[{Args.Now()}] READ FAILED: {ex.GetType().Name}: {ex.Message}");
            }

            try
            {
                await changed.WaitAsync(poll, stop.Token);
                await Task.Delay(250, stop.Token); // coalesce event bursts, like the app's scheduler
                while (changed.CurrentCount > 0) changed.Wait(0);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
        Console.WriteLine($"[{Args.Now()}] done: {reads} reads, {failures} failures");
        return failures == 0 ? 0 : 1;
    }

    private static string Describe(DeviceReading r) =>
        $"{r.DefaultName}: {(r.IsConnected ? "connected" : "headset off")} {(r.Percent is int p ? $"{p}%" : "—")}" +
        $" charging={r.IsCharging?.ToString() ?? "?"}";

    private static string ChargingText(byte b) => b switch
    {
        0 => "not charging",
        1 => "charging",
        2 => "full",
        3 => "error",
        _ => "unknown",
    };
}
