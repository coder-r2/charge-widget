using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ChargeWidget.Platform.Tray;

/// <summary>The tray icon's right-click menu (SPEC §4.4): a native popup menu, so keyboard and screen readers work as usual.</summary>
internal static class TrayMenu
{
    public enum Choice
    {
        None = 0,
        Refresh = 1,
        Settings = 2,
        StartWithWindows = 3,
        Exit = 4,
    }

    /// <param name="settingsAvailable">False until the Settings window exists (PLAN P5.9 / P6.1): shown greyed.</param>
    /// <param name="startup">Null = not available yet (greyed); otherwise the current check state.</param>
    public static unsafe Choice Show(HWND owner, System.Drawing.Point at, bool settingsAvailable, bool? startup)
    {
        using var menu = new MenuHandle(PInvoke.CreatePopupMenu());
        if (menu.IsInvalid) return Choice.None;

        Append(menu, Choice.Refresh, "Refresh now", MENU_ITEM_FLAGS.MF_STRING);
        Append(menu, Choice.Settings, "Settings…", settingsAvailable ? MENU_ITEM_FLAGS.MF_STRING : MENU_ITEM_FLAGS.MF_GRAYED);
        Append(menu, Choice.StartWithWindows, "Start with Windows",
            (startup is null ? MENU_ITEM_FLAGS.MF_GRAYED : 0) | (startup == true ? MENU_ITEM_FLAGS.MF_CHECKED : 0));
        PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, null);
        Append(menu, Choice.Exit, "Exit", MENU_ITEM_FLAGS.MF_STRING);

        // Without the foreground, the menu would not close when the user clicks elsewhere.
        PInvoke.SetForegroundWindow(owner);
        var align = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_MENUDROPALIGNMENT) != 0
            ? TRACK_POPUP_MENU_FLAGS.TPM_RIGHTALIGN
            : TRACK_POPUP_MENU_FLAGS.TPM_LEFTALIGN;
        var flags = TRACK_POPUP_MENU_FLAGS.TPM_RETURNCMD | TRACK_POPUP_MENU_FLAGS.TPM_RIGHTBUTTON | TRACK_POPUP_MENU_FLAGS.TPM_BOTTOMALIGN | align;
        var result = PInvoke.TrackPopupMenuEx(menu, (uint)flags, at.X, at.Y, owner, null);
        PInvoke.PostMessage(owner, PInvoke.WM_NULL, default, default);
        return (Choice)(int)result.Value;
    }

    private static void Append(MenuHandle menu, Choice id, string text, MENU_ITEM_FLAGS flags) =>
        PInvoke.AppendMenu(menu, flags, (nuint)id, text);

    private sealed class MenuHandle : SafeHandle
    {
        public MenuHandle(HMENU menu)
            : base(IntPtr.Zero, ownsHandle: true) => SetHandle(menu);

        public override bool IsInvalid => handle == IntPtr.Zero;

        protected override bool ReleaseHandle() => PInvoke.DestroyMenu(new HMENU(handle));
    }
}
