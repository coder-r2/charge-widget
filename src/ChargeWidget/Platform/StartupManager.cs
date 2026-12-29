using System.IO;
using System.Security;
using ChargeWidget.Core;
using Microsoft.Win32;

namespace ChargeWidget.Platform;

/// <summary>"Start with Windows", shared by the context menu and the Settings window (SPEC §4.4, §4.5, §7.2).</summary>
internal interface IStartupSetting
{
    bool IsEnabled { get; }

    void SetEnabled(bool enabled);

    /// <summary>Raised after <see cref="SetEnabled"/>, on the calling thread.</summary>
    event EventHandler? Changed;
}

/// <summary>
/// The <c>HKCU\...\Run\ChargeWidget = "&lt;exe&gt;" --background</c> entry (SPEC §7.2): no admin rights, off by default,
/// re-pointed at launch if the exe moved. An entry the user disabled in Task Manager's "Startup apps"
/// (<c>StartupApproved\Run</c>) counts as off, and enabling clears that block (STATUS D-057).
/// </summary>
internal sealed class StartupManager : IStartupSetting
{
    public const string ValueName = "ChargeWidget";
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private readonly RegistryKey _root;
    private readonly string _runPath;
    private readonly string _approvedPath;
    private readonly string _exePath;

    public StartupManager(string exePath)
        : this(Registry.CurrentUser, RunKeyPath, ApprovedKeyPath, exePath)
    {
    }

    internal StartupManager(RegistryKey root, string runPath, string approvedPath, string exePath)
    {
        _root = root;
        _runPath = runPath;
        _approvedPath = approvedPath;
        _exePath = exePath;
    }

    public event EventHandler? Changed;

    public static string Command(string exePath) => $"\"{exePath}\" --background";

    /// <summary>The program path of a Run command line: quoted, or up to the first space.</summary>
    internal static string? ExePathOf(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        var c = command.Trim();
        if (c[0] == '"')
        {
            int end = c.IndexOf('"', 1);
            return end > 1 ? c[1..end] : null;
        }
        int space = c.IndexOf(' ');
        return space < 0 ? c : c[..space];
    }

    public bool IsEnabled => Try(() => ReadCommand() is not null && !DisabledInTaskManager(), fallback: false);

    public void SetEnabled(bool enabled)
    {
        Try(() =>
        {
            using var run = _root.CreateSubKey(_runPath, writable: true);
            if (enabled)
            {
                run.SetValue(ValueName, Command(_exePath), RegistryValueKind.String);
                using var approved = _root.OpenSubKey(_approvedPath, writable: true);
                approved?.DeleteValue(ValueName, throwOnMissingValue: false); // no entry = enabled
            }
            else
            {
                run.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            Log.Info($"Start with Windows {(enabled ? "enabled" : "disabled")}");
            return true;
        }, fallback: false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>At launch: an existing entry that points elsewhere (the exe was moved) is re-pointed here. True if it was.</summary>
    public bool FixUpPath() => Try(() =>
    {
        var command = ReadCommand();
        if (command is null || SamePath(ExePathOf(command), _exePath)) return false;
        using var run = _root.CreateSubKey(_runPath, writable: true);
        run.SetValue(ValueName, Command(_exePath), RegistryValueKind.String);
        Log.Info($"Start with Windows re-pointed from \"{ExePathOf(command)}\" to \"{_exePath}\"");
        return true;
    }, fallback: false);

    private string? ReadCommand()
    {
        using var run = _root.OpenSubKey(_runPath);
        return run?.GetValue(ValueName) as string;
    }

    /// <summary>Task Manager stores 12 bytes; an odd first byte (e.g. 0x03) means disabled.</summary>
    private bool DisabledInTaskManager()
    {
        using var approved = _root.OpenSubKey(_approvedPath);
        return approved?.GetValue(ValueName) is byte[] { Length: > 0 } b && (b[0] & 1) == 1;
    }

    private static bool SamePath(string? a, string b)
    {
        if (a is null) return false;
        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static T Try<T>(Func<T> action, T fallback)
    {
        try
        {
            return action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            Log.Error("Cannot access the Start with Windows registry entry", ex);
            return fallback;
        }
    }
}
