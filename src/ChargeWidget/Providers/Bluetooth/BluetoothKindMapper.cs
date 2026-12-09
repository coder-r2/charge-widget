using ChargeWidget.Core;

namespace ChargeWidget.Providers.Bluetooth;

/// <summary>Maps Windows device-container categories and Bluetooth Class-of-Device to <see cref="DeviceKind"/> (SPEC §5.1).</summary>
internal static class BluetoothKindMapper
{
    /// <summary>Container categories such as "Input.Mouse", "Audio.Headphone". Generic if none match.</summary>
    public static DeviceKind FromCategories(IEnumerable<string>? categories)
    {
        foreach (var raw in categories ?? [])
        {
            var c = raw.ToLowerInvariant();
            if (c.Contains("mouse")) return DeviceKind.Mouse;
            if (c.Contains("keyboard")) return DeviceKind.Keyboard;
            if (c.Contains("gaming") || c.Contains("gamepad") || c.Contains("joystick")) return DeviceKind.Gamepad;
            if (c.Contains("headphone") || c.Contains("headset") || c.Contains("earbud")) return DeviceKind.Headset;
            if (c.Contains("speaker")) return DeviceKind.Speaker;
            if (c.Contains("phone")) return DeviceKind.Phone;
        }
        return DeviceKind.Generic;
    }

    /// <summary>Full 24-bit Class of Device: major class in bits 12–8, minor class in bits 7–2.</summary>
    public static DeviceKind FromClassOfDevice(uint cod)
    {
        int major = (int)(cod >> 8) & 0x1F;
        int minor = (int)(cod >> 2) & 0x3F;
        return major switch
        {
            2 => DeviceKind.Phone,
            4 => minor switch
            {
                1 or 2 or 6 => DeviceKind.Headset, // wearable headset, hands-free, headphones
                5 or 7 or 8 or 10 => DeviceKind.Speaker, // loudspeaker, portable audio, car audio, HiFi
                _ => DeviceKind.Generic,
            },
            5 => Peripheral(minor),
            _ => DeviceKind.Generic,
        };
    }

    private static DeviceKind Peripheral(int minor)
    {
        // Peripheral minor = 2 bits keyboard/pointing + 4 bits sub-type.
        if ((minor & 0x0F) is 1 or 2) return DeviceKind.Gamepad; // joystick, gamepad
        return (minor >> 4) switch
        {
            1 or 3 => DeviceKind.Keyboard, // keyboard, combo
            2 => DeviceKind.Mouse,
            _ => DeviceKind.Generic,
        };
    }
}
