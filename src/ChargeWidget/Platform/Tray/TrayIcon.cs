using System.Runtime.InteropServices;
using System.Windows.Interop;
using ChargeWidget.Core;
using ChargeWidget.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ChargeWidget.Platform.Tray;

/// <summary>
/// The notification-area icon (SPEC §4.1) through <c>Shell_NotifyIconW</c>, owned by a hidden top-level window
/// (top-level, not message-only, so it receives the <c>TaskbarCreated</c> and setting-change broadcasts).
/// Also the low-battery notification sink: a balloon, which Windows 11 shows as a toast (SPEC §4.6).
/// Create and use on the UI thread; <see cref="Show"/> may be called from any thread.
/// </summary>
internal sealed class TrayIcon : IDisposable, INotificationSink
{
    private const uint IconId = 1;
    private const uint NinKeySelect = PInvoke.NIN_SELECT | 0x1; // NINF_KEY
    private const int WsPopup = unchecked((int)0x80000000);
    private static readonly uint CallbackMessage = PInvoke.WM_APP + 1;

    private readonly HwndSource _window;
    private readonly HWND _hwnd; // cached: Show() runs on pool threads, HwndSource is thread-bound
    private readonly uint _taskbarCreated;
    private readonly object _gate = new();
    private DestroyIconSafeHandle? _icon;
    private (bool Light, int Size) _iconKey;
    private string _tooltip = UiText.AppName;
    private bool _disposed;

    public TrayIcon()
    {
        _window = new HwndSource(new HwndSourceParameters("ChargeWidget.Tray") { WindowStyle = WsPopup, Width = 0, Height = 0 });
        _window.AddHook(WndProc);
        _hwnd = (HWND)_window.Handle;
        _taskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");
        Add();
    }

    /// <summary>Left click or keyboard selection.</summary>
    public event Action? Clicked;

    /// <summary>Right click or the menu key; the point is in physical screen pixels.</summary>
    public event Action<System.Drawing.Point>? MenuRequested;

    public HWND Handle => _hwnd;

    /// <summary>The icon's screen rectangle; null if Windows cannot tell (e.g. while it is in the overflow area).</summary>
    public PixelRect? Bounds()
    {
        var id = new NOTIFYICONIDENTIFIER { cbSize = (uint)Marshal.SizeOf<NOTIFYICONIDENTIFIER>(), hWnd = Handle, uID = IconId };
        return PInvoke.Shell_NotifyIconGetRect(id, out var rect).Succeeded ? Screen.FromRect(rect) : null;
    }

    public void SetTooltip(string text)
    {
        lock (_gate)
        {
            _tooltip = text;
            var data = Data(NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP);
            Copy(text, data.szTip.AsSpan());
            PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data);
        }
    }

    /// <summary>Low-battery notification (SPEC §4.6). Respects Windows quiet hours / Do not disturb.</summary>
    public void Show(string message)
    {
        lock (_gate)
        {
            if (_disposed) return;
            var data = Data(NOTIFY_ICON_DATA_FLAGS.NIF_INFO);
            Copy(message, data.szInfo.AsSpan());
            data.dwInfoFlags = NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING | NOTIFY_ICON_INFOTIP_FLAGS.NIIF_RESPECT_QUIET_TIME;
            if (!PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data))
                Log.Warn($"Could not show notification: {message}");
        }
    }

    /// <summary>(Re-)adds the icon: at start and whenever Explorer restarts (SPEC NF8).</summary>
    private void Add()
    {
        lock (_gate)
        {
            UpdateIcon(force: true);
            var data = Data(NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP);
            data.uCallbackMessage = CallbackMessage;
            data.hIcon = (HICON)_icon!.DangerousGetHandle();
            Copy(_tooltip, data.szTip.AsSpan());

            // Explorer may not be up yet (early autostart): TaskbarCreated will bring us back here.
            if (!PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, data) && !PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data))
            {
                Log.Warn("Could not add the tray icon (taskbar not ready?)");
                return;
            }
            data.uVersion = PInvoke.NOTIFYICON_VERSION_4;
            PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, data);
        }
    }

    /// <summary>Redraws the glyph if the taskbar mode or icon size changed (theme switch, DPI change).</summary>
    private void UpdateIcon(bool force)
    {
        var key = (ThemeWatcher.IsTaskbarLight(), TrayGlyph.CurrentSize());
        if (!force && key == _iconKey && _icon is not null) return;

        var old = _icon;
        _icon = TrayGlyph.Create(key.Item1, key.Item2);
        _iconKey = key;
        if (!force)
        {
            var data = Data(NOTIFY_ICON_DATA_FLAGS.NIF_ICON);
            data.hIcon = (HICON)_icon.DangerousGetHandle();
            PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data);
        }
        old?.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        uint m = (uint)msg;
        if (m == CallbackMessage)
        {
            // NOTIFYICON_VERSION_4: low word of lParam = event, wParam = anchor point.
            uint evt = (uint)(lParam.ToInt64() & 0xFFFF);
            if (evt is PInvoke.NIN_SELECT or NinKeySelect)
            {
                Clicked?.Invoke();
            }
            else if (evt == PInvoke.WM_CONTEXTMENU)
            {
                long w = wParam.ToInt64();
                MenuRequested?.Invoke(new System.Drawing.Point((short)(w & 0xFFFF), (short)((w >> 16) & 0xFFFF)));
            }
            handled = true;
        }
        else if (m == _taskbarCreated)
        {
            Log.Info("Taskbar re-created: re-adding the tray icon");
            Add();
        }
        else if (m is PInvoke.WM_SETTINGCHANGE or PInvoke.WM_DISPLAYCHANGE or PInvoke.WM_DPICHANGED)
        {
            lock (_gate) UpdateIcon(force: false);
        }
        return IntPtr.Zero;
    }

    private unsafe NOTIFYICONDATAW Data(NOTIFY_ICON_DATA_FLAGS flags) =>
        new() { cbSize = (uint)sizeof(NOTIFYICONDATAW), hWnd = Handle, uID = IconId, uFlags = flags };

    /// <summary>Copies into a fixed, NUL-terminated buffer, truncating if needed.</summary>
    private static void Copy(string text, Span<char> buffer)
    {
        var s = text.Length < buffer.Length ? text : text[..(buffer.Length - 1)];
        s.AsSpan().CopyTo(buffer);
        buffer[s.Length] = '\0';
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, Data(0));
            _icon?.Dispose();
        }
        _window.Dispose();
    }
}
