using System.IO;

namespace ChargeWidget.Settings;

/// <summary>Where the app keeps its files (SPEC §7.1). Tests and probes pass their own root.</summary>
internal sealed record AppPaths(string Root)
{
    public static AppPaths Default { get; } =
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ChargeWidget"));

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string CacheFile => Path.Combine(Root, "cache.json");

    public string LogDirectory => Path.Combine(Root, "logs");
}
