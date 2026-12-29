# Charge Widget — Specification

> **Version:** 1.10 · 2026-12-29
> **Source:** `spec.original.md` plus the clarification Q&A.
> This document is the **single source of truth** for *what* the product is and how it must behave. Code must conform to it. Any decision that changes the product is applied here in the same change, and logged in `STATUS.md`.
>
> - *How and in what order* it gets built: [`PLAN.md`](PLAN.md)
> - Current progress and the full **decision log**: [`STATUS.md`](STATUS.md)

---

## 1. Purpose

A **minimal, low-resource Windows 11 tray utility** that shows, in one place, the current battery level of:

1. every **Bluetooth** device connected to the laptop whose battery Windows can read (the same value shown in *Settings → Bluetooth & devices*), and
2. the **HyperX Cloud Stinger 2 Wireless** headset, which connects through a 2.4 GHz USB dongle and so never appears in the Bluetooth list. Today its battery is only visible in HyperX NGENUITY.

**One-line pitch:** click a tray icon and see every wireless gadget's charge.

## 2. Target Environment (observed on the dev machine)

| Item | Value |
|---|---|
| OS | Windows 11 Home, build 26300, x64 |
| Bluetooth radio | Intel Wireless Bluetooth |
| BT test device | **Epic M1** (Bluetooth LE mouse, battery reported: 93%). It drops its link when idle, which exercises the disconnected state. |
| BT (historical) | **Bullets Z2** (Classic BT, Hands-Free profile, 90%) was paired at project start and has since been removed. Its recorded instance IDs remain the reference for Classic-device handling. |
| Dongle headset | **HyperX Cloud Stinger 2 Wireless**, USB `VID_03F0 & PID_0D93` (HP-era HyperX) |
| Headset HID interface | `MI_03` with collections `COL01` (consumer control) and `COL02`–`COL04` (vendor-defined). **`COL03`** (usage page `0xFF90`) is the control channel that carries battery and charging; full layout in `docs/stinger2-protocol.md` §1. |
| NGENUITY | Installed, Store package `33C30B79.HyperXNGenuity` v5.39.0.0 |

The app targets **Windows 11 x64 only**. Windows 10 and ARM64 are not goals; they shouldn't be broken on purpose, but they won't be tested.

## 3. Scope

### 3.1 In scope (v1)
- Enumerating connected Bluetooth devices (Classic and LE) and reading their battery %.
- Reading the HyperX Cloud Stinger 2 Wireless battery % and charging state through its USB dongle.
- A tray icon with a flyout list of devices.
- Paired-but-disconnected devices shown **greyed out with their last known %**.
- Low-battery notifications with a configurable threshold.
- Hiding and renaming devices.
- Light/dark theme that follows Windows.
- An opt-in "Start with Windows" setting.
- Distribution as a **single portable `.exe`**.

### 3.2 Out of scope (v1)
- The Windows 11 Widgets board (Win+W). It needs MSIX packaging and a COM widget provider.
- A floating desktop panel or always-on-top window.
- Dynamic tray icon (showing a % in the icon).
- Other 2.4 GHz dongle devices (Logitech Unifying/Bolt, Razer, other HyperX models). The architecture must make them easy to add later (§6.1), but v1 ships only the Stinger 2 provider.
- The laptop's own battery (Windows already shows it).
- Wired USB devices.
- Adjustable polling rate (fixed in v1; see §7.4).
- Installer, auto-update, telemetry, cloud anything.
- Changing any device setting (sidetone, EQ, auto-off, etc.). The app is **read-only**.
- Localization. The UI is **English only** in v1.

## 4. User Experience

The app has **no main window and no taskbar button**. It runs in the background, and its only permanent UI is one icon in the taskbar's notification area. The flyout (§4.2) and the Settings window (§4.5) appear only on demand.

### 4.1 Tray icon
- **Static** app icon: a simple battery glyph (Segoe Fluent Icons, drawn at runtime: white on a dark taskbar, black on a light one).
- **Tooltip** (on hover) lists all visible devices, e.g.:
  ```
  Charge Widget
  Stinger 2 — 78% ⚡
  Epic M1 — 93%
  Bullets Z2 — 90%
  ```
  Disconnected devices end with " (off)" and an unknown battery shows `—`. Names longer than 28 characters are shortened with "…".
  (The Windows tooltip limit is 127 chars. Lines that don't fit are dropped whole and a final "…" line marks the cut.)
- **Left-click** toggles the flyout.
- **Right-click** opens the context menu (§4.4).

### 4.2 Flyout
Anchored to the tray area: 12 px (scaled for DPI) from the taskbar, centred on the tray icon, and kept 12 px inside the icon's monitor. If Windows can't report the icon's position, the cursor position is used. Taskbar position (bottom/top/left/right) and multi-monitor DPI must be handled. The list scrolls if the flyout would be taller than the screen.

```
┌──────────────────────────────────────┐
│  Charge Widget                   ⟳   │
├──────────────────────────────────────┤
│ 🎧  Stinger 2            ⚡  78%     │
│     ███████████████░░░░░             │
│ 🖱  Epic M1                  93%     │
│     ██████████████████░░             │
│ 🎧  Bullets Z2               90%     │
│     █████████████████░░░             │
│ ⌨  Keyboard (greyed)        64%     │
│     last seen 2h ago                 │
└──────────────────────────────────────┘
```

**Each row:**
| Element | Rule |
|---|---|
| Type icon | Derived from the device category: headphones/headset, mouse, keyboard, gamepad, phone, speaker, generic. Uses Segoe Fluent Icons glyphs (no bundled image assets). |
| Name | Custom name if the user renamed the device, otherwise the Windows friendly name. Ellipsize if too long. |
| Percent | Integer `0–100` followed by `%`. Show `—` if the device is connected but its battery is unknown. |
| Battery bar | Thin horizontal bar filled to the %. Colour: **red** if `% ≤ threshold`, **amber** if `% ≤ threshold + 20`, otherwise **green**. A fixed traffic light, not the system accent, which could itself be red or orange. Shown only for connected devices with a known %. |
| Charging ⚡ | Shown only when the provider positively reports charging. Never inferred. |
| Disconnected | Whole row at ~45% opacity, showing the last known % and "last seen X ago". Sorted below connected devices. |

**Ordering:** connected devices first, then by name (A→Z). Disconnected devices follow, ordered by most recently seen.
**Empty state:** "No wireless devices found."
**Refresh button (⟳):** forces an immediate re-read of all providers.
**Dismissal:** the flyout closes when it loses focus, on Esc, or on a second tray click.
**Opening the flyout** triggers a background refresh. Cached values appear instantly and update in place as fresh readings arrive.

### 4.3 Theme
- Follows Windows **app mode** (light/dark) live, with no restart needed.
- Windows 11 look: rounded corners, Acrylic backdrop through DWM (`DWMWA_SYSTEMBACKDROP_TYPE` = transient window, as the native flyouts use; Windows 11 22H2+), Segoe UI Variable font. Without backdrop support the flyout uses the solid Windows 11 flyout colour.
- Respects the Windows **High Contrast** setting (Windows' own colours, no backdrop, no reduced opacity) and **text size** setting (the whole flyout scales; layout doesn't break).

### 4.4 Context menu (right-click)
The standard Windows popup menu, with these items:
- Refresh now
- Settings…
- ✓ Start with Windows
- Exit

### 4.5 Settings window
A small single window, opened from the context menu, containing:
- **Devices list.** Every device that has ever reported a battery, with:
  - a **visibility** checkbox (unchecked = hidden from the flyout, the tooltip, and notifications), and
  - an editable **display name** with a "reset to default" option. A new name applies when the user presses Enter or leaves the box; Esc restores the stored name. An empty name, or the device's own name, means "no custom name".
  - It also has an option to **forget** a disconnected device, which removes it from the cache. Its name and visibility choices are kept, and it returns by itself if it connects again.
- **Low-battery threshold:** slider or number box, 5–50%, default **20%**.
- **Low-battery notifications:** on/off toggle, default **on**.
- **Start with Windows:** toggle, mirrored with the context menu.

Changes apply immediately. There is no Save button. The window uses the Windows 11 look (WPF's built-in Fluent theme) and follows light/dark and High Contrast like the flyout.

### 4.6 Low-battery notifications
- Fire **once per device** when a **connected**, non-hidden device's battery drops to `≤ threshold`.
- Re-arm when that device's battery rises to `> threshold + 5` (hysteresis, which avoids flapping on coarse 10% readings) or when it is seen charging. A charging device never alerts; one unplugged while still low alerts again.
- While a device is hidden or notifications are off, its alert is held back, not used up: it fires on the next reading once allowed, if the device is still low.
- Alerts are evaluated only when a fresh reading arrives, so dragging the threshold slider never triggers one.
- Never fire for disconnected devices or for unknown (`—`) readings.
- Never fire on app startup for a device that was already below threshold at the previous app exit. The "already notified" state persists in the cache.
- Text: **"{Name} battery low — {N}%"**.
- Delivery: a standard Windows notification from the tray icon (`Shell_NotifyIcon` balloon, which Windows 11 renders as a toast). This needs no AUMID registration or Start-menu shortcut, so the app stays portable.

## 5. Data Sources & Technical Approach

### 5.1 Bluetooth devices
**Battery source:** the PnP device property **`DEVPKEY_Bluetooth_Battery`** = `{104EA319-6EE2-4701-BD47-8DDBF425BBE5}, 2` (byte, 0–100). This is what *Settings → Bluetooth & devices* displays. Verified on the dev machine:

| Device | Node carrying the battery property |
|---|---|
| Epic M1 (LE) | `BTHLE\DEV_E40357DEB97B\...` (the device node itself) |
| Bullets Z2 (Classic) | `BTHENUM\{0000111E-...}_..._1320B1674267_...` (the **Hands-Free AG service child node**, not the parent device) |

**Requirements:**
- **All Bluetooth data comes from device-node properties read with CfgMgr32** (`CM_Get_Device_ID_List`, `CM_Get_DevNode_Property`, `CM_Get_DevNode_Status`), not by shelling out to PowerShell. The nodes read are the present `BTHLE\…`, `BTHENUM\…` and `BTHLEDEVICE\…` (LE service) nodes. A full read takes milliseconds.
- Bluetooth association-endpoint queries (`Windows.Devices.Enumeration` with the `AssociationEndpoint` kind) **must not be used**. They take 30–60 s per call because they trigger radio discovery.
- **Paired devices** = the present per-device nodes `BTHLE\DEV_<mac>\…` and `BTHENUM\DEV_<mac>\…`. Windows removes these nodes when a device is unpaired.
- **Group by Bluetooth MAC address,** parsed from the instance ID:
  - device nodes: `DEV_<12 hex>`;
  - Classic service nodes: the 12-hex token ending the instance segment before `_C<8 hex>`;
  - LE service nodes: the trailing 12-hex token.

  All nodes for one physical device collapse into **one row**. MACs without a device node are ignored. If several nodes report a battery, use the first non-null, with the device node first.
- **Friendly name:** take it from the device node (`DEVPKEY_Device_FriendlyName`), not the service node, which may be named e.g. "Bullets Z2 Hands-Free AG". Fall back to the device node's `DEVPKEY_Device_DeviceDesc`, then to the MAC.
- **Connection state:** the device node's `CM_Get_DevNode_Status` flag **`DN_DEVICE_DISCONNECTED`**. Set means disconnected. Verified on hardware: it flips within 1 s in both directions.
- Battery is taken only from **connected** devices. A disconnected device shows its last known value (§4.2).
- **Device category (for the icon):** `DEVPKEY_DeviceContainer_Category` on the device node (e.g. `Input.Mouse`). Fall back to `DEVPKEY_Bluetooth_ClassOfDevice` (Classic), then to "generic".
- **Change detection:** a `DeviceWatcher` of the **Device** kind (no radio discovery) on the Bluetooth device nodes. It watches `DEVPKEY_Device_DevNodeStatus` and `DEVPKEY_Bluetooth_Battery`, and signals add/remove/connect/disconnect immediately (measured < 1 s). Battery values are also **polled** (§7.4), because a change event for them isn't guaranteed.
- Devices that are paired but have never reported a battery **to this app** are **hidden** everywhere, including the Settings list: we can't show anything useful about them. Devices that reported once and are now disconnected follow the greyed-out rule.

**Known limitation (document in README):** many Classic BT headsets report battery in **10% steps** through the HFP AT command. The app shows what Windows reports.

### 5.2 HyperX Cloud Stinger 2 Wireless (dongle)
**Primary path: direct HID (no NGENUITY dependency).**
- Open the dongle's **vendor-defined HID collection** on `VID_03F0 PID_0D93 MI_03` with **shared** read/write access. The app must never take exclusive access or disrupt NGENUITY or audio.
- Send the battery/status request report and parse the response into `{ connected: bool, percent: 0–100, charging: bool }`.
- The protocol isn't officially documented. It was established by protocol discovery and is recorded in **`docs/stinger2-protocol.md`**: report IDs, byte offsets, value ranges, timing, and unsolicited reports. That document is the **normative reference** for this provider. Items it marks as unverified must not be relied on without a fallback.
- The app only ever sends request reports that were **observed from NGENUITY or documented for this device family**. It never sends anything resembling firmware-update or configuration commands.
- **Distinguish three states:**
  - dongle absent → the device is **not listed** (or greyed if previously seen),
  - dongle present but headset off/out of range → **disconnected (greyed)**,
  - headset connected → live %.
- **Connection state** comes from the dongle's unsolicited connection-state reports, which the app listens for continuously, and from battery-query timeouts. It is never obtained by sending the status query, which resets headset state. **Battery and charging** are polled, because the dongle doesn't push them. Details are in `docs/stinger2-protocol.md` §4–§5.
- **Detect dongle plug/unplug** through the device-interface arrival/removal notifications (`CM_Register_Notification`), not by polling.
- **Display name:** the dongle's HID product string ("HyperX Cloud Stinger 2 Wireless"), which is the name Windows shows for it. The user can rename it (§4.5).

**Fallback path: NGENUITY.** This is used only if protocol discovery concludes that direct HID is infeasible.
- Investigate whether NGENUITY exposes the battery through readable local state: logs, a local DB/JSON in its package `LocalState`, a local socket/IPC, or an accessible window/UIA element. Choose the least fragile option.
- In this mode the headset row shows an "NGENUITY required" hint when NGENUITY isn't running.
- The fallback is built **only if needed**. If it is, this section is updated with the chosen mechanism.

**Coexistence rule:** with NGENUITY running at the same time, the app must not cause NGENUITY errors, audio dropouts, or wrong readings in either app. This is verified as an acceptance test.

## 6. Architecture

### 6.1 Overview
```
┌───────────────────────────── ChargeWidget.exe ─────────────────────────────┐
│                                                                            │
│  Providers (IBatteryProvider)            Core                    UI        │
│  ┌──────────────────────────┐    ┌──────────────────────┐   ┌──────────┐   │
│  │ BluetoothProvider        │──▶│ DeviceRegistry        │──▶│ TrayIcon │   │
│  │  (CfgMgr32 + DeviceWatch)│    │  merge, dedupe,       │   │ Flyout   │   │
│  ├──────────────────────────┤    │  apply rename/hide,   │   │ Settings │   │
│  │ HyperXStinger2Provider   │──▶│  last-known cache     │   └──────────┘   │
│  │  (HID / fallback)        │    ├──────────────────────┤                   │
│  └──────────────────────────┘    │ AlertService          │──▶ notification  │
│                                   │ SettingsStore (JSON)  │                  │
│        Scheduler (poll timer + events)  StartupManager (HKCU Run)          │
└────────────────────────────────────────────────────────────────────────────┘
```

### 6.2 Core model
```csharp
record DeviceReading(
    string   Id,            // stable: "bt:E40357DEB97B", "hyperx:03F0:0D93"
    string   DefaultName,   // from OS / provider
    DeviceKind Kind,        // Headset, Mouse, Keyboard, Gamepad, Phone, Speaker, Generic
    bool     IsConnected,
    int?     Percent,       // null = unknown
    bool?    IsCharging,    // null = provider can't tell
    DateTimeOffset Timestamp,
    string   Source);       // "bluetooth" | "hyperx-hid" | "hyperx-ngenuity"

interface IBatteryProvider : IDisposable {
    string Name { get; }
    Task<IReadOnlyList<DeviceReading>> ReadAllAsync(CancellationToken ct);
    event EventHandler? DevicesChanged;   // hint to re-read immediately
}
```
- Providers are **isolated**. An exception or timeout in one never blocks or crashes the others (per-provider timeout: 5 s).
- **Adding a future dongle device** means adding one `IBatteryProvider` class and registering it. No other changes are needed.

### 6.3 Technology choices
| Concern | Choice | Rationale |
|---|---|---|
| Language/runtime | **C# on .NET 10 (LTS)** | Current LTS (.NET 8 support ended Nov 2026). First-class Win32/WinRT interop. Building requires the .NET 10 SDK. |
| UI | **WPF** | Mature, no extra runtime, easy Win11 styling with DWM backdrop. WinUI 3 / Windows App SDK was rejected because it adds bulk and complicates unpackaged single-file deploy. |
| Tray icon | Direct `Shell_NotifyIconW` P/Invoke (`NOTIFYICON_VERSION_4`) owned by a hidden top-level window; native popup menu | No WinForms dependency and no third-party package. |
| Win32 interop | **CsWin32** source generator | Typed P/Invoke for CfgMgr32, HID (`HidD_*`), and DWM. No hand-written signatures. |
| WinRT | `net10.0-windows10.0.22621.0` TFM | Gives `Windows.Devices.Enumeration` without extra packages. |
| Settings | `System.Text.Json` (source-generated) | No reflection, trim-friendly. |
| Logging | Minimal rolling text log (own ~50-line implementation, 1 MB × 2 files) | No logging framework dependency. |

**Third-party dependencies are kept to an absolute minimum.** Each one must be justified in this table.

### 6.4 Repository layout (planned)
```
Charge Widget/
├─ SPEC.md                    ← this file (what)
├─ PLAN.md                    (how / in what order)
├─ STATUS.md                  (progress + decision log)
├─ spec.original.md
├─ README.md                  (user-facing: install, usage, limitations)
├─ docs/
│  └─ stinger2-protocol.md    (protocol discovery findings; normative for §5.2)
├─ tools/
│  └─ probe/                  (diagnostic console probes: dump BT props, HID reports)
├─ src/ChargeWidget/
│  ├─ App.xaml(.cs)
│  ├─ Core/                   (DeviceReading, DeviceRegistry, AlertService, Scheduler)
│  ├─ Providers/
│  │  ├─ Bluetooth/
│  │  └─ HyperX/
│  ├─ Platform/               (Tray, Startup, Theme, Native interop)
│  ├─ Settings/
│  └─ UI/                     (Flyout, SettingsWindow, styles)
├─ tests/ChargeWidget.Tests/  (registry merge, alert logic, MAC parsing, HID parsing)
└─ build.ps1                  (one-command publish)
```

## 7. Behaviour Details

### 7.1 Persistence
Location: **`%APPDATA%\ChargeWidget\`**. The exe stays portable, and settings survive moving or replacing it.

`settings.json`:
```json
{
  "version": 1,
  "lowBatteryThreshold": 20,
  "notificationsEnabled": true,
  "devices": {
    "bt:1320B1674267": { "hidden": false, "customName": "Neckband" }
  }
}
```
`cache.json` holds the last known reading per device id (percent, charging, last-seen time, name, kind) and the alert "armed" flag.

- Writes are atomic (write temp file, then replace).
- Settings are saved on every change. The cache is saved ~2 s after a device's state changes, on exit, and otherwise at most every 10 min (to keep "last seen" fresh without constant disk writes).
- A corrupt or unreadable file is renamed to `*.bak` and replaced with defaults. The app never crashes because of it.

### 7.2 Start with Windows
- The toggle writes or removes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\ChargeWidget` = `"<full exe path>" --background`.
- On launch, if the entry exists but points to a different path (the exe was moved), update it to the current path.
- The setting is **off by default**. The user enables it.
- If the user disabled the entry in Task Manager's *Startup apps* (`…\Explorer\StartupApproved\Run`), the toggle shows it as off. Turning it on again clears that block, so the checkmark never lies.

### 7.3 Single instance
A named mutex. A second launch signals the running instance to open its flyout, then exits.

A launch without `--background` opens the flyout once the app is up, so starting it by hand visibly does something. `--background` (used by Start with Windows) starts in the tray only.

### 7.4 Refresh policy
| Trigger | Action |
|---|---|
| Timer | Poll all providers every **60 s** |
| Flyout opened / ⟳ clicked | Immediate poll (debounced, ≥ 2 s apart) |
| BT connect/disconnect event | Immediate BT re-read |
| Dongle plugged/unplugged | Immediate HyperX re-read |
| HID unsolicited status report | Update the headset reading in place |
| System resume from sleep | Immediate poll |

The flyout re-renders only the rows that changed.

### 7.5 Errors & diagnostics
- Provider failures are logged to `%APPDATA%\ChargeWidget\logs\` and never shown as dialogs.
- If a provider fails **3 times in a row**, its devices keep showing their last known values, greyed, until it works again.
- `--verbose` CLI flag: debug-level logging, including raw HID reports in hex. This helps protocol debugging.

## 8. Non-Functional Requirements

| # | Requirement | Target |
|---|---|---|
| NF1 | Idle CPU | ≈ 0% (< 0.1% averaged over 5 min) |
| NF2 | Memory | Private working set ≤ **60 MB** with the flyout closed. Trim UI resources after close. |
| NF3 | Startup | Tray icon visible < 1.5 s after launch. First readings < 3 s. |
| NF4 | Flyout latency | Opens with cached data in < 150 ms |
| NF5 | Distribution | **One** self-contained, single-file, compressed x64 `.exe`. No installer, no .NET runtime prerequisite, no admin rights. Expected size ~60–75 MB (the cost of bundling WPF and .NET; accepted). |
| NF6 | Permissions | Runs as a standard user. Never needs elevation. |
| NF7 | Network | **None.** The app makes no network calls of any kind. |
| NF8 | Robustness | Survives sleep/resume, dongle hot-plug, BT radio off/on, explorer.exe restart (re-adds the tray icon on `TaskbarCreated`), and DPI/monitor changes. |
| NF9 | Accessibility | Flyout keyboard-navigable. Screen-reader names on rows ("Epic M1, 93 percent, connected"). |

## 9. Acceptance Criteria (v1 "done")

1. Launching `ChargeWidget.exe` on a clean Windows 11 machine (no .NET installed) shows a tray icon with no prompts and no elevation.
2. With Epic M1 connected, the flyout shows the **same %** as *Settings → Bluetooth & devices* (within one poll interval). The same holds for any other paired Bluetooth device whose battery Windows reports.
3. A Classic BT device whose battery sits on a service child node (e.g. Bullets Z2's Hands-Free node) appears as **one** row, not one per BT service. Verified by unit tests on the recorded instance IDs, and on hardware whenever a Classic device is next paired.
4. With the Stinger 2 dongle plugged in and the headset on, the flyout shows its % matching NGENUITY (±5%), and ⚡ while charging.
5. Headset powered off with the dongle still in → the row turns greyed with last known % within 60 s. Dongle unplugged → same, within 5 s.
6. Turning a BT device off → its row greys out within 5 s. Turning it back on → live again.
7. Running alongside NGENUITY for 1 h produces no errors in either app and no audio dropouts.
8. Low-battery notification fires exactly once when a device crosses the threshold. It doesn't fire again until the device is recharged above threshold + 5%.
9. Rename and hide take effect immediately and survive app restart.
10. Switching Windows light ↔ dark updates the flyout without restart.
11. "Start with Windows" works and survives moving the exe.
12. NF1–NF8 are met, measured with Task Manager / Process Explorer.

## 10. Known Risks & Constraints

| Risk / constraint | Impact | Product-level mitigation |
|---|---|---|
| Stinger 2 vendor HID protocol can't be decoded, or the device won't answer while NGENUITY holds it | Headset battery unavailable through direct HID | NGENUITY fallback path is pre-approved (§5.2) |
| Querying the dongle interferes with NGENUITY or audio | User-visible glitches | Shared access only, 60 s poll rate, prefer passive listening to input reports. Acceptance test 7. |
| Firmware/NGENUITY updates change the protocol | Headset reading breaks | Fail soft (greyed, last known). Raw-report logging with `--verbose` (§7.5). |
| BT battery property absent for some devices | Those devices not shown | Documented limitation. This is the same data Windows Settings uses. |
| HFP reports in 10% steps | Coarse values | Documented. Hysteresis in alerts (§4.6). |
| WPF self-contained exe size (~60–75 MB) | Larger download than ideal | Accepted in exchange for a single-file, no-prerequisite install (NF5) |

## 11. Glossary
- **Provider:** a module that knows how to discover devices of one kind and read their battery.
- **Last known:** the most recent successful reading of a device that is now disconnected or unreadable.
- **Threshold:** the user-configured low-battery %, default 20.
- **Device node:** a Windows PnP device instance. A Bluetooth device has one device node plus service child nodes.
