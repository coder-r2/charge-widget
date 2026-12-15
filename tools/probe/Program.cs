// Diagnostic probes (SPEC §6.4). Not shipped.
using Probe;

const string Usage = """
    usage: probe <command> [options]

    HID (PLAN Phase 1):
      hid-list   [VID:PID | --all]               describe HID collections (default 03F0:0D93)
      hid-listen [VID:PID] [--seconds N]         passively log input reports from every collection
      hyperx     [--repeat N] [--interval S]     query Stinger 2 battery + charging (allow-listed commands only)
      hyperx     --request <02|03> [--wait MS]   send one allow-listed command, dump every report for MS ms
      hyperx     --watch [--seconds N] [--interval S] [--verbose]
                                                 run the app's HyperX provider: reads on poll + change events

    Bluetooth (PLAN Phase 3):
      bt                                         merged device table (what the app will see)
      bt --raw                                   every present Bluetooth node, unmerged, with what it carries
      bt --watch [--seconds N] [--interval S]    log changes with timestamps (latency measurement)

    Whole engine, no UI (PLAN Phase 2):
      monitor [--seconds N] [--threshold P] [--data DIR] [--verbose]
    """;

try
{
    return args.FirstOrDefault() switch
    {
        "hid-list" => HidCommands.List(args[1..]),
        "hid-listen" => await HidCommands.ListenAsync(args[1..]),
        "hyperx" => await HyperXCommands.RunAsync(args[1..]),
        "bt" => await BtCommands.RunAsync(args[1..]),
        "monitor" => await MonitorCommands.RunAsync(args[1..]),
        null or "-h" or "--help" => Help(0),
        var other => Help(2, $"unknown command: {other}"),
    };
}
catch (ArgumentException ex)
{
    return Help(2, ex.Message);
}

static int Help(int code, string? error = null)
{
    if (error is not null) Console.Error.WriteLine(error);
    Console.WriteLine(Usage);
    return code;
}
