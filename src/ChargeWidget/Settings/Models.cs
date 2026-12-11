using System.Text.Json;
using System.Text.Json.Serialization;
using ChargeWidget.Core;

namespace ChargeWidget.Settings;

// File models (SPEC §7.1). Properties use "set", not "init": source-generated System.Text.Json resets
// init-only properties missing from the file to default(T) instead of keeping the initializer.
// Treat instances as immutable and change them with "with".

/// <summary>Contents of <c>settings.json</c>: what the user chose.</summary>
internal sealed record AppSettings
{
    public const int MinThreshold = 5;
    public const int MaxThreshold = 50;
    public const int DefaultThreshold = 20;

    public int Version { get; set; } = 1;

    public int LowBatteryThreshold { get; set; } = DefaultThreshold;

    public bool NotificationsEnabled { get; set; } = true;

    /// <summary>Per-device choices by device id. Devices with no choices have no entry.</summary>
    public IReadOnlyDictionary<string, DevicePrefs> Devices { get; set; } = new Dictionary<string, DevicePrefs>();

    public DevicePrefs PrefsFor(string deviceId) => Devices.TryGetValue(deviceId, out var prefs) ? prefs : DevicePrefs.None;
}

internal sealed record DevicePrefs
{
    public static DevicePrefs None { get; } = new();

    public bool Hidden { get; set; }

    public string? CustomName { get; set; }
}

/// <summary>Contents of <c>cache.json</c>: what the app last saw.</summary>
internal sealed record DeviceCache
{
    public int Version { get; set; } = 1;

    public IReadOnlyDictionary<string, CachedDevice> Devices { get; set; } = new Dictionary<string, CachedDevice>();
}

internal sealed record CachedDevice
{
    public string Name { get; set; } = "";

    public DeviceKind Kind { get; set; }

    public int? Percent { get; set; }

    public bool? Charging { get; set; }

    /// <summary>When the device was last seen connected.</summary>
    public DateTimeOffset LastSeen { get; set; }

    /// <summary>False = the low-battery alert already fired and has not re-armed (SPEC §4.6).</summary>
    public bool AlertArmed { get; set; } = true;
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    WriteIndented = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(DeviceCache))]
internal sealed partial class StoreJsonContext : JsonSerializerContext;
