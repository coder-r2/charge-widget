using System.Globalization;

namespace Probe;

internal static class Args
{
    public static bool Flag(string[] args, string name) => args.Contains(name);

    public static string? Value(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        if (i < 0) return null;
        if (i + 1 >= args.Length) throw new ArgumentException($"{name} needs a value");
        return args[i + 1];
    }

    public static int Int(string[] args, string name, int fallback) =>
        Value(args, name) is string s ? int.Parse(s, CultureInfo.InvariantCulture) : fallback;

    public static double Double(string[] args, string name, double fallback) =>
        Value(args, name) is string s ? double.Parse(s, CultureInfo.InvariantCulture) : fallback;

    /// <summary>First positional "VVVV:PPPP" argument, if any.</summary>
    public static (ushort Vid, ushort Pid)? VidPid(string[] args)
    {
        var s = args.FirstOrDefault(a => a.Length == 9 && a[4] == ':');
        if (s is null) return null;
        return (Convert.ToUInt16(s[..4], 16), Convert.ToUInt16(s[5..], 16));
    }

    public static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes) is var h
        ? string.Join(' ', Enumerable.Range(0, h.Length / 2).Select(i => h.Substring(i * 2, 2)))
        : "";

    public static string Now() => DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
}
