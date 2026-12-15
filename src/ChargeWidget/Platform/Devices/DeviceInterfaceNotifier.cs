using ChargeWidget.Core;
using Windows.Win32;
using Windows.Win32.Devices.DeviceAndDriverInstallation;

namespace ChargeWidget.Platform.Devices;

/// <summary>
/// Reports arrival and removal of device interfaces of one class (e.g. every HID collection) through
/// <c>CM_Register_Notification</c>: event-driven, no polling and no window needed (SPEC §5.2 dongle hot-plug).
/// </summary>
internal sealed unsafe class DeviceInterfaceNotifier : IDisposable
{
    private readonly Action<string, bool> _onChange;

    // The native side holds a pointer to this delegate: it must stay alive as long as the registration.
    private readonly PCM_NOTIFY_CALLBACK _callback;
    private readonly CM_Unregister_NotificationSafeHandle _registration;

    /// <param name="onChange">Called on a system thread with the interface's symbolic link and true = arrived, false = removed.</param>
    public DeviceInterfaceNotifier(Guid interfaceClass, Action<string, bool> onChange)
    {
        _onChange = onChange;
        _callback = OnNotify;

        var filter = new CM_NOTIFY_FILTER
        {
            cbSize = (uint)sizeof(CM_NOTIFY_FILTER),
            FilterType = CM_NOTIFY_FILTER_TYPE.CM_NOTIFY_FILTER_TYPE_DEVICEINTERFACE,
        };
        filter.u.DeviceInterface.ClassGuid = interfaceClass;

        var cr = PInvoke.CM_Register_Notification(filter, null, _callback, out _registration);
        if (cr != CONFIGRET.CR_SUCCESS)
        {
            _registration.Dispose();
            throw new InvalidOperationException($"CM_Register_Notification failed: {cr}");
        }
    }

    private uint OnNotify(HCMNOTIFICATION notify, void* context, CM_NOTIFY_ACTION action, CM_NOTIFY_EVENT_DATA* data, uint size)
    {
        try
        {
            bool? arrived = action switch
            {
                CM_NOTIFY_ACTION.CM_NOTIFY_ACTION_DEVICEINTERFACEARRIVAL => true,
                CM_NOTIFY_ACTION.CM_NOTIFY_ACTION_DEVICEINTERFACEREMOVAL => false,
                _ => null,
            };
            if (arrived is bool a && data is not null)
                _onChange(new string((char*)&data->u.DeviceInterface.SymbolicLink), a);
        }
        catch (Exception ex)
        {
            // An exception must never unwind into CfgMgr32.
            Log.Error("Device-interface notification handler failed", ex);
        }
        return 0; // ERROR_SUCCESS
    }

    /// <summary>Unregisters; waits for a callback that is already running to finish.</summary>
    public void Dispose()
    {
        _registration.Dispose();
        GC.KeepAlive(_callback);
    }
}
