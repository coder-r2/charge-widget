namespace ChargeWidget.Core;

/// <summary>Device category, used to pick the row icon (SPEC §4.2).</summary>
internal enum DeviceKind
{
    Generic,
    Headset,
    Mouse,
    Keyboard,
    Gamepad,
    Phone,
    Speaker,
}

/// <summary>One provider's view of one device at one moment (SPEC §6.2).</summary>
/// <param name="Id">Stable id, e.g. "bt:E40357DEB97B" or "hyperx:03F0:0D93".</param>
/// <param name="DefaultName">Name from the OS or provider (before user rename).</param>
/// <param name="Percent">0–100, or null when unknown.</param>
/// <param name="IsCharging">Null when the provider cannot tell.</param>
/// <param name="Source">"bluetooth" | "hyperx-hid" | "hyperx-ngenuity".</param>
internal sealed record DeviceReading(
    string Id,
    string DefaultName,
    DeviceKind Kind,
    bool IsConnected,
    int? Percent,
    bool? IsCharging,
    DateTimeOffset Timestamp,
    string Source);

/// <summary>Discovers devices of one kind and reads their battery (SPEC §6.2).</summary>
internal interface IBatteryProvider : IDisposable
{
    string Name { get; }

    Task<IReadOnlyList<DeviceReading>> ReadAllAsync(CancellationToken ct);

    /// <summary>Hint that the device set or a connection state changed; re-read soon.</summary>
    event EventHandler? DevicesChanged;
}
