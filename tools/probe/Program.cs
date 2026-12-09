// Diagnostic probes (SPEC §6.4). Commands are added as PLAN phases need them:
//   hid-list, hid-listen, hyperx   (Phase 1)
//   bt                             (Phase 3)

const string Usage = """
    usage: probe <command> [options]

    commands:
      (none yet; see PLAN.md Phase 1 and Phase 3)
    """;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine(Usage);
    return 0;
}

Console.Error.WriteLine($"unknown command: {args[0]}");
Console.Error.WriteLine(Usage);
return 2;
