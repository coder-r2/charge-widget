using ChargeWidget.Platform.Hid;
using ChargeWidget.Providers.HyperX;

namespace Probe;

/// <summary>PLAN P1.1 (hid-list) and P1.2 (hid-listen).</summary>
internal static class HidCommands
{
    public static int List(string[] args)
    {
        (ushort Vid, ushort Pid)? filter = Args.Flag(args, "--all") ? null : Args.VidPid(args) ?? (Stinger2Protocol.VendorId, Stinger2Protocol.ProductId);
        var devices = HidEnumerator.Enumerate(filter?.Vid, filter?.Pid);

        Console.WriteLine($"{devices.Count} HID collection(s){(filter is { } f ? $" for {f.Vid:X4}:{f.Pid:X4}" : "")}");
        foreach (var d in devices.OrderBy(d => d.Path, StringComparer.OrdinalIgnoreCase))
        {
            Console.WriteLine();
            Console.WriteLine($"{d.VendorId:X4}:{d.ProductId:X4} v{d.VersionNumber:X4}  {d.Label}  \"{d.Manufacturer}\" / \"{d.Product}\"");
            Console.WriteLine($"  usage page 0x{d.UsagePage:X4}, usage 0x{d.Usage:X4}{(d.IsVendorDefined ? "  (vendor-defined)" : "")}");
            Console.WriteLine($"  input   len {d.InputReportLength,3}  ids [{Ids(d.InputReportIds)}]");
            Console.WriteLine($"  output  len {d.OutputReportLength,3}  ids [{Ids(d.OutputReportIds)}]");
            Console.WriteLine($"  feature len {d.FeatureReportLength,3}  ids [{Ids(d.FeatureReportIds)}]");
            Console.WriteLine($"  path {d.Path}");
        }
        return 0;
    }

    public static async Task<int> ListenAsync(string[] args)
    {
        var (vid, pid) = Args.VidPid(args) ?? (Stinger2Protocol.VendorId, Stinger2Protocol.ProductId);
        var seconds = Args.Int(args, "--seconds", 120);
        var devices = HidEnumerator.Enumerate(vid, pid).Where(d => d.InputReportLength > 0).ToList();

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };

        var tasks = new List<Task>();
        foreach (var d in devices)
        {
            HidConnection conn;
            try { conn = HidConnection.Open(d); }
            catch (Exception ex) { Console.WriteLine($"[{Args.Now()}] {d.Label}: cannot open ({ex.Message})"); continue; }

            Console.WriteLine($"[{Args.Now()}] {d.Label}: listening (page 0x{d.UsagePage:X4}, input len {d.InputReportLength})");
            tasks.Add(Task.Run(async () =>
            {
                using (conn)
                {
                    while (!stop.IsCancellationRequested)
                    {
                        byte[]? report;
                        try { report = await conn.ReadInputReportAsync(TimeSpan.FromSeconds(1), stop.Token); }
                        catch (OperationCanceledException) { break; }
                        catch (Exception ex) { Console.WriteLine($"[{Args.Now()}] {d.Label}: read failed ({ex.Message})"); break; }
                        if (report is not null) Console.WriteLine($"[{Args.Now()}] {d.Label}: {Args.Hex(report)}");
                    }
                }
            }));
        }

        Console.WriteLine($"[{Args.Now()}] listening for {seconds}s (Ctrl+C to stop)...");
        await Task.WhenAll(tasks);
        Console.WriteLine($"[{Args.Now()}] done");
        return 0;
    }

    private static string Ids(IReadOnlyList<byte> ids) => string.Join(", ", ids.Select(i => $"0x{i:X2}"));
}
