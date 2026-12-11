using System.Globalization;
using System.IO;
using System.Text;

namespace ChargeWidget.Core;

/// <summary>
/// App-wide log (SPEC §7.5). A no-op until <see cref="Initialize"/> is called, and it never throws:
/// logging must not be able to break the app.
/// </summary>
internal static class Log
{
    private static volatile RollingFileLog? _file;

    /// <summary>True with <c>--verbose</c>. Check before building expensive debug text (e.g. HID hex dumps).</summary>
    public static bool IsVerbose { get; private set; }

    public static void Initialize(string directory, bool verbose)
    {
        IsVerbose = verbose;
        _file = new RollingFileLog(directory);
    }

    public static void Debug(string message)
    {
        if (IsVerbose) _file?.Write("DEBUG", message);
    }

    public static void Info(string message) => _file?.Write("INFO", message);

    public static void Warn(string message, Exception? ex = null) => _file?.Write("WARN", message, ex);

    public static void Error(string message, Exception? ex = null) => _file?.Write("ERROR", message, ex);
}

/// <summary>Text log capped at two files: the current one and the previous one (SPEC §6.3: 1 MB × 2).</summary>
internal sealed class RollingFileLog(string directory, long maxBytes = 1024 * 1024)
{
    public const string CurrentName = "chargewidget.log";
    public const string PreviousName = "chargewidget.1.log";

    private readonly object _gate = new();

    public void Write(string level, string message, Exception? ex = null)
    {
        try
        {
            var stamp = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture);
            var line = $"{stamp} {level,-5} {message}{(ex is null ? "" : Environment.NewLine + ex)}{Environment.NewLine}";

            lock (_gate)
            {
                Directory.CreateDirectory(directory);
                var current = new FileInfo(Path.Combine(directory, CurrentName));
                if (current.Exists && current.Length + Encoding.UTF8.GetByteCount(line) > maxBytes)
                    File.Move(current.FullName, Path.Combine(directory, PreviousName), overwrite: true);
                File.AppendAllText(current.FullName, line);
            }
        }
        catch (Exception)
        {
            // Disk full, locked file, no permission: losing a log line is the right outcome.
        }
    }
}
