using Windows.Win32.Foundation;

namespace ChargeWidget.Providers.Bluetooth;

/// <summary>Device-node property keys used by the Bluetooth provider (SPEC §5.1).</summary>
internal static class BluetoothKeys
{
    /// <summary>DEVPKEY_Bluetooth_Battery (BYTE 0–100). The value Settings shows.</summary>
    public static readonly DEVPROPKEY Battery = Key("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);


    /// <summary>DEVPKEY_Device_FriendlyName (STRING).</summary>
    public static readonly DEVPROPKEY FriendlyName = Key("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);

    /// <summary>DEVPKEY_Device_DeviceDesc (STRING), fallback name.</summary>
    public static readonly DEVPROPKEY DeviceDesc = Key("A45C254E-DF1C-4EFD-8020-67D146A850E0", 2);

    /// <summary>DEVPKEY_DeviceContainer_Category (STRING_LIST), e.g. "Input.Mouse".</summary>
    public static readonly DEVPROPKEY ContainerCategory = Key("78C34FC8-104A-4ACA-9EA4-524D52996E57", 90);

    /// <summary>DEVPKEY_Bluetooth_ClassOfDevice (UINT32, Classic devices).</summary>
    public static readonly DEVPROPKEY ClassOfDevice = Key("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A", 10);

    private static DEVPROPKEY Key(string fmtid, uint pid) => new() { fmtid = new Guid(fmtid), pid = pid };
}
