# Charge Widget — Status

> **Last updated:** 2026-12-31 (v1.0.0 released; Phase 7 checks skipped by the owner, D-060)
> Tracks progress against [`PLAN.md`](PLAN.md) and conformance to [`SPEC.md`](SPEC.md). Holds the **complete decision log**.
> Update this file whenever a step changes state, a decision is made, or a blocker appears.

---

## 1. Snapshot

| | |
|---|---|
| **Current phase** | **v1.0.0 released** (M4, D-060). Phase 7's measurement and test steps were skipped by the owner; only P7.6 README was done. Unverified: acceptance 1, 3, 4 (⚡), 7, 8, 12 and NF1–NF8. |
| **Next milestone** | None planned. |
| **Next actions** | None. If work resumes: the skipped Phase 7 steps, the real low-battery alert (D-059), Q5, Q6. |
| **Spec conformance** | ✅ Conforms to SPEC v1.10 and `docs/stinger2-protocol.md` v1.1. Core engine, both providers and the tray/flyout UI per §4.1–§4.4, §4.6, §5, §6.2, §7. NF2 at risk (Q5). **187 unit tests pass.** |
| **Open blockers** | None. Q5 and Q6 left open (D-060). |
| **Baselines (P0.6)** | Empty headless WPF app, compressed single-file: **exe 64.9 MB**, **private WS 61.9 MB** (private bytes 64.6 MB, WS 138.6 MB), 0 ms CPU over 30 s idle, ~1.5 s launch-to-idle (first run). Uncompressed comparison: exe 150.1 MB, private WS 7.8 MB, ~1.1 s. |

## 2. Milestones

| Milestone | Status | Date | Evidence |
|---|---|---|---|
| M0 — Headset readable | ✅ Reached (2 deferred checks) | 2026-12-09 | `probe hyperx` reads % (matched NGENUITY), not-charging, connected/off/absent. Deferred: charging=1/2 values (Q6), P1.6 range points (D-031). |
| M1 — Bluetooth readable | ✅ Reached | 2026-12-09 | `probe bt`: Epic M1 · Mouse · 93% (matches Settings). Connect and disconnect detected in < 1 s. 37 unit tests pass. |
| M2 — Usable tray app | ✅ Reached (2 deferred checks) | 2026-12-15 | Real app: flyout, tooltip, menu, dismissal, live theme switch (10), headset/mouse rows grey and recover (5, 6), Epic M1 % as in Settings (2), headset 88% = NGENUITY 88% (4, %). Deferred: ⚡ while charging (Q6, needs a cable), Classic multi-node device on hardware (3, D-032). |
| M3 — Feature complete | ✅ Reached (1 deferred check) | 2026-12-31 | Real app: Settings window (rename, hide, threshold, notifications) live and persistent (9); Start with Windows autostarted the moved exe after sign-in (11). Deferred: a real low-battery alert (8, D-059; unit tests ✅). |
| M4 — v1.0 release | ✅ Released without the full acceptance run (D-060) | 2026-12-31 | `build.ps1 publish` → `artifacts/ChargeWidget.exe`, tagged `v1.0.0` and attached to the GitHub release. |

## 3. Step Tracker

Legend: ⬜ Not started · 🔄 In progress · ✅ Done · ⛔ Blocked · ⏭ Skipped (cite decision)

### Phase 0 — Foundations
| Step | State | Notes / evidence |
|---|---|---|
| P0.1 Install .NET 10 SDK | ✅ | SDK 10.0.405 via winget. `dotnet --version` → 10.0.405 |
| P0.2 git init + .gitignore | ✅ | Branch `main`. Docs committed in `d0f423e`. `.gitattributes` added (D-019). |
| P0.3 Solution layout | ✅ | `ChargeWidget.sln` with `src/ChargeWidget` (WPF WinExe), `tests/ChargeWidget.Tests` (xUnit), `tools/probe` (console, assembly `probe`) (D-019, D-024, D-025) |
| P0.4 Directory.Build.props + CsWin32 | ✅ | TFM `net10.0-windows10.0.22621.0`, min OS 10.0.19041 (D-020), win-x64, nullable, warnings-as-errors, unsafe allowed. CsWin32 0.3.371 + empty `NativeMethods.txt` (D-022). |
| P0.5 build.ps1 | ✅ | Targets `build`/`test`/`publish`/`clean`. Works on Windows PowerShell 5.1. `publish` fails if output is not exactly one exe. `test`: 1/1 passed. |
| P0.6 Baseline size / RAM | ✅ | See Snapshot → Baselines. Raised Q5 (NF2 vs NF5). |

### Phase 1 — Headset protocol discovery
| Step | State | Notes / evidence |
|---|---|---|
| P1.1 `probe hid-list` | ✅ | 4 collections on MI_03: COL01 consumer (0x000C), COL02 vendor 0xFFC0 (in ids 0x64/0x65), **COL03 vendor 0xFF90: report 0x06, in 20 / out 20 = control channel**, COL04 vendor 0xFF00 (ids 0x90/0xC4/0xE2/0xFF, likely firmware channel, never written). |
| P1.2 `probe hid-listen` | ✅ | 5-min guided state test (`docs/captures/2026-12-09-state-test/`). Pushes: `BB 01 03` headset off (~4.5 s), `BB 01 01` on (~4.2 s), `BB 01 04` after dongle re-plug. COL02 mirrors as `64 03`/`64 01`. **Battery is never pushed.** Charging steps skipped (no cable available). |
| P1.3 Literature review | ✅ | Two independent sources agree (`06 FF BB <cmd>`, battery = reply byte 7, charging = reply byte 4): esdedev/nogenuity `docs/PROTOCOL.md` and LennardKittner/HyperXCloudIIWireless `src/devices/cloud_ii_wireless_dts.rs` (lists PID 0x0D93). Cmd 0x01 reported to reset headset state, so it is excluded (D-026). |
| P1.4 USBPcap capture of NGENUITY | ⏭ | Skipped (D-027): replay already verified the protocol. |
| P1.5 Replay requests | ✅ | `06 FF BB 02` → byte 7 = % (36%). Bytes 5–6 ≈ mV (3739–3773). `06 FF BB 03` → byte 4 = 0 not charging. ~35–40 ms round trip. Headset off → **no reply** (1 s timeout). Dongle out → `IOException` "device is not connected". |
| P1.6 Validate vs NGENUITY | 🔄 | Point 1 (2026-12-09 15:42): probe **36%** = NGENUITY **36%** ✅. Point 2 (2026-12-15 16:04, engine): **88%** = NGENUITY **88%** ✅. Need ≥ 3 more points across the range (D-031: may close during later phases). |
| P1.7 `docs/stinger2-protocol.md` | ✅ | v1.0: layout, frame format, allowlist, pushes, state machine, latencies, open items |
| P1.8 Decision gate | ✅ | **Direct HID feasible** (D-028). Phase 1B skipped. |

### Phase 1B — NGENUITY fallback (conditional)
| Step | State | Notes / evidence |
|---|---|---|
| P1B.1–P1B.4 | ⏭ | Skipped: gate passed (D-028) |

### Phase 2 — Core model & infrastructure
| Step | State | Notes / evidence |
|---|---|---|
| P2.1 Model + interfaces | ✅ | `Core/DeviceReading.cs`: `DeviceKind`, `DeviceReading`, `IBatteryProvider` exactly per SPEC §6.2. Pulled into Phase 3 (D-033). |
| P2.2 Logger | ✅ | `Core/Log.cs`: two files, 1 MB each, never throws. `--verbose` supported; the app's command-line switch is wired in P5.1. |
| P2.3 Settings/Cache stores | ✅ | `Settings/`: atomic writes, corrupt file → `.bak` + defaults. Checked with really corrupted files via `probe monitor`. |
| P2.4 DeviceRegistry | ✅ | `Core/DeviceRegistry.cs`: merge, last-known values, hide/rename, ordering, forget, per-device change events |
| P2.5 Scheduler | ✅ | `Core/RefreshScheduler.cs`: 60 s poll, ≥ 2 s manual spacing, 250 ms event coalescing, 5 s timeout, full isolation (a provider that throws, hangs or blocks its thread). Resume trigger: `Platform/ResumeNotifier.cs`, real sleep test in P7.2. |
| P2.6 AlertService | ✅ | `Core/AlertService.cs`: rule is a pure function. Armed state persists through the cache. |
| P2.7 Unit tests | ✅ | 54 new tests (**91 total**), stable over 15 runs. 8 deliberate bugs injected, all caught. End-to-end harness: `DeviceMonitorTests`. |

### Phase 3 — Bluetooth provider
| Step | State | Notes / evidence |
|---|---|---|
| P3.1 CfgMgr32 enumeration + battery | ✅ | `Platform/Devices/DevNode.cs`, `BluetoothNodeReader`. All BT nodes read in **9 ms**. Epic M1 battery 93% from `BTHLE\DEV_…` node. 2026-12-15: LE service nodes (`BTHLEDEVICE`) now enumerated too, per SPEC §5.1. Epic M1 = 1 device + 7 service nodes, read in 35–40 ms (cold process), still one row with the device node's battery. |
| P3.2 MAC parsing + tests | ✅ | `BluetoothAddress` + `BluetoothAddressTests` (real Epic M1 and Bullets Z2 ids). The Classic id shape was corrected: the MAC ends the *instance* segment. |
| P3.3 Group by MAC | ✅ | `BluetoothProvider.Merge` + `BluetoothProviderMergeTests`. Bullets Z2's device + Hands-Free service nodes → **one row** with 90% (acceptance 3, unit level). |
| P3.4 Connection state | ✅ | **`DN_DEVICE_DISCONNECTED`** via `CM_Get_DevNode_Status` (D-034). Rejected: AEP `IsConnected` (30–60 s queries), flag `{83DA6326…} 15` (lags 7–13 s, missed a 3 s sleep). |
| P3.5 DeviceKind mapping | ✅ | `DEVPKEY_DeviceContainer_Category` (Epic M1 = `Input.Mouse`), fallback Class-of-Device (D-035). `BluetoothKindMapperTests`. |
| P3.6 DeviceWatcher | ✅ | Device-kind watcher on `BTH*\DEV_` nodes, watching DevNodeStatus + battery. Initial burst suppressed. Recreated if it stops. |
| P3.7 `probe bt` + validation | ✅ | Mouse power-cycle with 120 s polling (so only events could update): **off detected < 1 s, on detected < 1 s** (`docs/captures/2026-12-09-bt-latency/`). |

### Phase 4 — HyperX provider
| Step | State | Notes / evidence |
|---|---|---|
| P4.1 Read implementation | ✅ | `Providers/HyperX/HyperXStinger2Provider.cs`, `Stinger2Session.cs`: one shared handle, continuous read loop, one request at a time, 1 s reply timeout, battery retried once (D-044). Hardware: 90% = earlier probe 90%, a full read (battery + charging) takes ~80 ms, with NGENUITY running. |
| P4.2 Dongle hot-plug | ✅ | `Platform/Devices/DeviceInterfaceNotifier.cs` (`CM_Register_Notification` on the HID interface class, filtered to `VID_03F0&PID_0D93`). Hardware 2026-12-15: re-plug noticed at 15:58:34.9, before the next 60 s poll (due 15:58:58). The first open, mid-enumeration, failed with "device does not exist" and was treated as absent; the next notification opened it. Unplug: read loop got "device is not connected" and the row greyed 7 ms later. |
| P4.3 Unsolicited listener | ✅ | `01 <state>` pushes raise `DevicesChanged`; the re-read confirms. Hardware: on-push → live in 110 ms; off-push → greyed in 2 s (two 1 s timeouts). Frames `20`/`21`/`06`/`0B`/`07` arrived and were ignored. |
| P4.4 Three-state mapping | ✅ | Absent → no reading; two unanswered battery queries → disconnected; reply → connected. `IsCharging` only from the charging reply (D-030). Non-I/O loop errors are provider failures. Hardware (engine level, `probe monitor`): off → greyed 89% at 15:55:58; on → live 15:56:49; dongle out → greyed 15:57:51; dongle in + headset link → live 15:58:41. Also tracked a 4 s link drop (15:57:36–40) correctly. |
| P4.5 Parser tests | ✅ | `Stinger2ProtocolTests` (fixtures from `docs/captures/2026-12-09-state-test/` + 2026-12-15 frames) and `HyperXStinger2ProviderTests` (fake dongle + fake clock): **38 new tests, 130 total**, stable over 5 runs. 3 deliberate bugs injected (no retry, any frame treated as a push, reply matched without command byte), all caught. |
| P4.6 1 h coexistence soak | ✅ (46 min, D-054) | 2026-12-15 15:43–16:29, `probe monitor` (whole engine, 60 s polling) alongside NGENUITY with audio playing; included the headset off/on and dongle out/in steps. **0 warnings or errors; only allow-listed requests** (59 × `02`, 50 × `03`). All 8 unanswered battery queries fall in the off, link-drop and pre-link moments. Owner: **no NGENUITY errors, no audio dropouts.** NGENUITY's "lost range/off/dead" message and the headset leaving its list on power-off/unplug are NGENUITY's own reactions. Evidence: `docs/captures/2026-12-15-hyperx-provider/`. |

### Phase 5 — Tray & flyout UI
| Step | State | Notes / evidence |
|---|---|---|
| P5.1 Bootstrap + single instance | ✅ | `App.xaml.cs`, `Platform/SingleInstance.cs` (named mutex + event; second launch opens the running flyout), `--background`/`--verbose` (D-050), `app.manifest` (PerMonitorV2, asInvoker). Owner 2026-12-15: launch opens the flyout. |
| P5.2 Tray icon + tooltip | ✅ | `Platform/Tray/TrayIcon.cs`, `TrayGlyph.cs` (D-046), tooltip `UiText.Tooltip` (D-049, unit-tested). Owner: icon and tooltip with both devices OK on the Windhawk-styled taskbar. `TaskbarCreated` re-add is checked in P7.2. |
| P5.3 Flyout window + positioning | ✅ | `UI/FlyoutWindow.xaml(.cs)`, `FlyoutPlacement` (D-048, 8 tests), `Platform/Screen.cs`. Owner: placed correctly above the auto-hide taskbar. Fixed after the owner's check: DWM drew a ✕ caption button under ⟳ (window kept `WS_SYSMENU`) → system-menu styles removed. Other edges/monitors in P7.2. |
| P5.4 Device row | ✅ | Glyph, name, %/—, bar (D-047), ⚡, greyed + "last seen". `FlyoutViewModelTests`, `UiTextTests`. Owner: Epic M1 92% and headset ~87% shown with green bars. |
| P5.5 List behaviour | ✅ | Registry order, empty state, ⟳, cached values then refresh on open, rows updated in place (tests). |
| P5.6 Dismissal | ✅ | Deactivate, Esc, second tray click (400 ms re-open guard). Window closed, not hidden (D-052). Owner: all three work. |
| P5.7 Theming | ✅ | `ThemeWatcher` (UISettings), `ThemePalette`, Acrylic (D-052), Q3 → green (D-047). Owner: live light ↔ dark switch works. High Contrast and text size are checked in P7.2/P7.7. |
| P5.8 Accessibility | ✅ | Row names per NF9 (unit-tested), keyboard: Tab to ⟳/rows, arrows, Esc. Fixed after the owner's check: WPF's dotted focus box on open → none; rows/⟳ use the rounded ring. Owner confirmed the fix. Manual Narrator pass waived (D-055). |
| P5.9 Context menu | ✅ | `Platform/Tray/TrayMenu.cs`: Refresh now, Settings… (greyed), Start with Windows (greyed), Exit (D-046). Owner: OK. |

### Phase 6 — Settings, alerts & startup
| Step | State | Notes / evidence |
|---|---|---|
| P6.1 Settings window | ✅ | `UI/SettingsWindow.xaml(.cs)`, `SettingsViewModel.cs`: devices (visibility, rename + reset, forget), threshold slider 5–50, notifications, Start with Windows; all live (D-056, D-058). `SettingsViewModelTests` (10). Fixed after the owner's check: the window didn't open (slider limits given as `int`, XAML parse error); now `double`, and `WindowLoadTests` load both windows. Owner: rename, hide, threshold all work and persist. |
| P6.2 Notification sink | ✅ (1 deferred check) | Done in Phase 5 (D-051): `TrayIcon.Show` balloon with the SPEC §4.6 text. A real low-battery alert is checked when a device next drops below the threshold, at the latest in P7.7 (D-059). |
| P6.3 StartupManager | ✅ | `Platform/StartupManager.cs`: HKCU Run `"<exe>" --background`, fix-up at launch, Task Manager block handled (D-057). `StartupManagerTests` (12, throwaway HKCU key). Owner toggled it on/off. Moved-exe test 2026-12-31: copy launched from `%LOCALAPPDATA%` re-pointed the Run entry (log), and after a restart it started by itself ~75 s after boot. Its icon landed in the hidden-icons (^) area: Windows keeps the show/hide choice per exe path, so a new path starts hidden. Entry pointed back afterwards and the copy deleted. |
| P6.4 Context menu wiring | ✅ | Settings… opens or re-activates the one Settings window; Start with Windows ✓ toggles and the Settings checkbox follows. Owner: OK. |

### Phase 7 — Hardening & release
| Step | State | Notes / evidence |
|---|---|---|
| P7.1 Performance pass | ⏭ | Skipped by the owner (D-060). |
| P7.2 Robustness matrix | ⏭ | Skipped by the owner (D-060). |
| P7.3 Publish tuning | ⏭ | Skipped by the owner (D-060). Shipped with the existing publish settings (compressed single file). |
| P7.4 Clean-machine test | ⏭ | Skipped by the owner (D-060). |
| P7.5 Network audit | ⏭ | Skipped by the owner (D-060). |
| P7.6 README | ✅ | `README.md`: what it does, supported devices, download/run, hidden-icon tip, limitations, `--verbose` troubleshooting, build steps, and a note that it's a personal project. |
| P7.7 Full acceptance run | ⏭ | Skipped by the owner (D-060). Tag `v1.0.0` created. |

## 4. Environment & Prerequisites

| Item | State |
|---|---|
| .NET SDK | 10.0.405 (also 8.0.301) ✅ |
| Git | Repo initialised, branch `main` ✅ |
| USBPcap + Wireshark | Not needed (P1.4 skipped, D-027) |
| Headset charging cable | **Not available.** Needed to verify charging values (Q6) |
| Python 3.13 / Node 24 | Installed, not used by the project |
| Test hardware | **Epic M1** (BLE mouse, idles off) and **HyperX Cloud Stinger 2 Wireless** + dongle (`03F0:0D93`), NGENUITY 5.39.0.0. Bullets Z2 is no longer paired; no Classic BT device is available (D-032). |
| Taskbar (dev machine) | **Customised and auto-hiding**: Windhawk "Windows 11 Taskbar Styler" mod with the WindowGlass theme; the taskbar shows only on hover. Screenshots of the tray area are therefore useless: UI checks are done by the owner by hand. Covers the auto-hide case of SPEC §4.2 / NF8 (P7.2). |
| Clean test machine (no .NET) | Not arranged yet. Needed for P7.4 |

## 5. Acceptance Criteria Tracker (SPEC §9)

| # | Criterion (short) | State | Evidence |
|---|---|---|---|
| 1 | Clean-machine launch, no prompts/elevation | ⬜ | |
| 2 | BT % matches Settings | ✅ | Probe 93% = Settings 93% (Epic M1, 2026-12-09); the flyout shows the provider's value (92% on 2026-12-15). |
| 3 | Multi-node Classic device is one row | 🔄 | Unit test ✅ (recorded Bullets Z2 ids). Hardware check whenever a Classic device is next paired (D-032). |
| 4 | Headset % matches NGENUITY ±5%, ⚡ when charging | 🔄 | % ✅: 36% = 36% (probe), 88% = 88% (engine). ⚡ pending a charging cable (Q6). |
| 5 | Headset off → greyed ≤ 60 s; dongle out → ≤ 5 s | ✅ | Engine: off → greyed ~2 s after the push (~6.5 s after power-off); dongle out → greyed 7 ms after the I/O error. Flyout: owner saw the row grey correctly (2026-12-15). |
| 6 | BT device off/on → greyed/live ≤ 5 s | ✅ | Data level < 1 s both ways (event-driven). Flyout: owner saw the mouse row grey and return (2026-12-15). |
| 7 | 1 h alongside NGENUITY, no errors/dropouts | 🔄 | 46-min soak clean (P4.6, D-054): no errors in either app, no dropouts. The full 1 h run is repeated with the real app in P7.7. |
| 8 | Alert fires once, re-arms after recharge | 🔄 | Unit tests ✅ (`AlertServiceTests`, `DeviceMonitorTests`). App-level check deferred until a device drops below the threshold, at the latest P7.7 (D-059). |
| 9 | Rename/hide immediate and persistent | ✅ | Unit tests ✅. Owner 2026-12-29: headset renamed, mouse hidden, both applied at once and kept across restarts (`settings.json`). |
| 10 | Live light/dark switch | ✅ | Owner 2026-12-15: the open flyout switched light ↔ dark without restart. |
| 11 | Start with Windows survives exe move | ✅ | 2026-12-31: moved copy re-pointed the Run entry on launch and autostarted after a restart (P6.3). |
| 12 | NF1–NF8 met | ⬜ | |

## 6. Decision Log

Every decision made on the project, newest last. **By:** *User* = decided by the project owner; *Dev* = engineering decision by Claude, open to the owner's override. **Spec ref** = where the outcome is reflected in SPEC.md.

| ID | Date | Decision | Rationale | By | Spec ref |
|---|---|---|---|---|---|
| D-001 | 2026-12-09 | Form factor is a **system tray icon + flyout**. No floating desktop panel, no Windows Widgets board. | Zero desktop footprint. The Widgets board would need MSIX + a COM provider. | User | §3, §4 |
| D-002 | 2026-12-09 | Headset is read via **direct HID first; NGENUITY only as fallback**. | Removes the dependency on NGENUITY running. The fallback covers protocol risk. | User | §5.2 |
| D-003 | 2026-12-09 | Rows show a **type icon, battery bar, charging indicator**. **Low-battery notifications** included. | Owner's selection | User | §4.2, §4.6 |
| D-004 | 2026-12-09 | Distribution is a **portable single self-contained .exe**. | No installer, no runtime prerequisite | User | §8 NF5 |
| D-005 | 2026-12-09 | Tray icon is **static**. The tooltip lists devices. | Owner's selection | User | §4.1 |
| D-006 | 2026-12-09 | Disconnected devices are **shown greyed with last known % and time**. | Owner's selection | User | §4.2 |
| D-007 | 2026-12-09 | Low-battery threshold is **configurable**, default 20%, range 5–50%. | Owner chose configurable. Default and range picked by Dev. | User/Dev | §4.5, §4.6 |
| D-008 | 2026-12-09 | v1 extras: **hide devices, rename devices, theme follows Windows**. Adjustable refresh rate **excluded**. | Owner's selection | User | §3, §4.3, §4.5 |
| D-009 | 2026-12-09 | Stack is **C# / .NET 10 LTS / WPF**, with **CsWin32** for interop and minimal third-party deps. | .NET 8 is out of support (Nov 2026). WPF is mature and unpackaged-friendly. WinUI 3 was rejected for size and single-file deploy complexity. | Dev | §6.3 |
| D-010 | 2026-12-09 | Notifications use **`Shell_NotifyIcon` balloons** (rendered as Win11 toasts), not AUMID-registered toasts. | Keeps the app portable: no Start-menu shortcut or AUMID registration needed | Dev | §4.6 |
| D-011 | 2026-12-09 | Alerts re-arm at **> threshold + 5%** or when charging is seen. They never fire on startup for an already-notified device. | Avoids flapping with coarse 10% HFP readings | Dev | §4.6 |
| D-012 | 2026-12-09 | Settings and cache live in **`%APPDATA%\ChargeWidget\`**, not next to the exe. | Survives moving or replacing the exe | Dev | §7.1 |
| D-013 | 2026-12-09 | **Start with Windows is off by default**, via an HKCU `Run` key with path fix-up. | No silent autostart. No admin needed. | Dev | §7.2 |
| D-014 | 2026-12-09 | **Fixed 60 s polling** plus event-driven refreshes | Low resource use. Battery values have no change events. | Dev | §7.4 |
| D-015 | 2026-12-09 | **~60–75 MB exe size accepted** | Cost of self-contained WPF in a single file (D-004) | Dev | §8 NF5, §10 |
| D-016 | 2026-12-09 | Paired BT devices that **never reported a battery are hidden**. | Nothing useful to show | Dev | §5.1 |
| D-017 | 2026-12-09 | The app only sends headset HID requests **observed from NGENUITY or documented** for the device family. | Hardware safety: never risk DFU/config writes | Dev | §5.2 |
| D-018 | 2026-12-09 | **Documentation structure:** SPEC.md = what; PLAN.md = phases/steps/milestones; STATUS.md = progress + all decisions. SPEC carries outcomes only, no plan or decision log. Decisions that change the product must update SPEC in the same change. | Owner's instruction. Keeps the spec uncluttered while keeping an auditable trail. | User | Header |
| D-019 | 2026-12-09 | **Repo conventions:** classic `.sln` format (not the .NET 10 default `.slnx`), `.gitattributes` with `text=auto`, `artifacts/` and `*.pcapng` git-ignored. | Matches PLAN P0.3 and has the widest tooling support. Consistent line endings on Windows. Keeps USB captures (which may hold device identifiers) out of git. | Dev | — |
| D-020 | 2026-12-09 | Compile against Windows SDK **10.0.22621**, but declare **min supported OS 10.0.19041**. | SPEC §2 targets Win11 but says not to break Win10 on purpose. The platform analyzer then forces guards around Win11-only APIs (e.g. Mica). | Dev | §2 (consistent) |
| D-021 | 2026-12-09 | Self-contained, single-file, compression and `DebugType=none` apply **only when publishing** (`_IsPublishing`). Dev builds stay framework-dependent. | Fast inner loop. The release artifact still meets NF5. | Dev | §8 NF5 (consistent) |
| D-022 | 2026-12-09 | Dependencies: **CsWin32 0.3.371** (only prerelease builds exist, build-time only, `PrivateAssets=all`). Test stack is **xUnit 2.9.3** + VSTest. Dropped `coverlet.collector` from the template. | Minimal dependency rule (SPEC §6.3). Coverage isn't a requirement. | Dev | §6.3 (consistent) |
| D-023 | 2026-12-09 | **English-only** satellite resources (`SatelliteResourceLanguages=en`). The UI is English only in v1. | Smaller exe (NF5). No localization requirement exists. | Dev | §3.2 (added) |
| D-024 | 2026-12-09 | `tools/probe` **references the app project** and reuses its providers/interop rather than duplicating code. | Probes then exercise the exact code that ships | Dev | §6.4 (consistent) |
| D-025 | 2026-12-09 | Tests reference the app (WinExe) project directly. **No separate Core library.** | Keeps the SPEC §6.4 layout. `InternalsVisibleTo` exposes internals to tests and the probe. Revisit only if it causes build problems. | Dev | §6.4 (consistent) |
| D-026 | 2026-12-09 | Headset command allowlist is **`0x02` battery and `0x03` charging only**. `0x01` (wireless status) is **excluded** because LennardKittner's code notes it "works but causes state to reset e.g. unmutes the headset". Collection `COL04` is never written. Enforced in code (`Stinger2Protocol.Command`). | Hardware-safety rule (SPEC §5.2, D-017). Connection state must be inferred another way (P1.5). | Dev | §5.2 (consistent) |
| D-027 | 2026-12-09 | **P1.4 (USBPcap capture of NGENUITY) skipped.** Captured logs from the probes are kept in `docs/captures/` (they contain no device serials or user data). | Literature (P1.3) plus live replay (P1.5) verified the protocol, so installing a kernel capture driver isn't justified. Revisit only if the charging decode fails (Q6). | Dev | — |
| D-028 | 2026-12-09 | **P1.8 gate: direct HID is feasible.** The NGENUITY fallback (Phase 1B) is not built. | Battery % read directly matched NGENUITY (36% = 36%). Connected / off / absent states are all observable. | Dev | §5.2 (primary path confirmed) |
| D-029 | 2026-12-09 | Headset **connection state comes from unsolicited `06 FF BB 01 <state>` pushes (1/4 = connected, 3 = off) and from 1 s battery-query timeouts**. Battery and charging are **polled** because they are never pushed. | Only safe way to get connection state without command `0x01` (D-026). Measured latency ~4.5 s. | Dev | §5.2 (updated, v1.3) |
| D-030 | 2026-12-09 | ⚡ is shown **only when the charging reply byte 4 == 1**. Values 2 (full) and 3 (error) are treated as not charging until verified. | SPEC §4.2: never infer charging. Value meanings come from prior art and are unverified (Q6). | Dev | §4.2 (consistent) |
| D-031 | 2026-12-09 | **M0 declared reached** with two deferred checks: (a) the remaining P1.6 comparison points, collected opportunistically while later phases proceed; (b) charging-value verification when a cable is available (Q6). Both must be closed before M4. | Feasibility, the main risk of Phase 1, is resolved. Waiting for a full discharge cycle or a cable shouldn't block Phases 2–3. | Dev | — |
| D-032 | 2026-12-09 | **Test hardware narrowed to Epic M1 (BLE) + Stinger 2.** Bullets Z2 is no longer used. The Bluetooth provider stays **generic**: any paired device whose battery Windows reports is shown. Only real-hardware validation narrows. Classic-device handling (battery on a service child node, merged by MAC) is verified by unit tests on the recorded Bullets Z2 instance IDs, and on hardware when a Classic device is next paired. | Owner no longer uses Bullets Z2 and wants to focus on mouse + headset. Keeping the code generic costs nothing and keeps future devices working. | User | §2, §9 acceptance 2–3 (updated, v1.4) |
| D-033 | 2026-12-09 | **Phase order changed: Phase 3 runs before Phase 2.** P2.1 (core model types) is pulled into Phase 3 because the provider returns `DeviceReading`. P2.2–P2.7 follow after Phase 3. | Owner's request | User | — |
| D-034 | 2026-12-09 | **The Bluetooth provider uses device nodes only.** Paired devices = present `BTHLE\DEV_*` / `BTHENUM\DEV_*` nodes. Connection = **`DN_DEVICE_DISCONNECTED`** (`CM_Get_DevNode_Status`). Change detection = **Device-kind `DeviceWatcher`** on those nodes, watching DevNodeStatus + battery. Association-endpoint (AEP) queries are **not used**. | AEP `FindAllAsync` took 30–60 s per call (it triggers radio discovery), unusable for refresh-on-open. Device nodes read in 9 ms. `DN_DEVICE_DISCONNECTED` is documented and flipped immediately, whereas the undocumented flag `{83DA6326…} 15` lagged 7–13 s and missed a 3 s sleep. Watcher measured < 1 s both ways. | Dev | §5.1 (rewritten, v1.5) |
| D-035 | 2026-12-09 | Row icon kind comes from **`DEVPKEY_DeviceContainer_Category`**, falling back to **Class of Device**. LE GAP Appearance is not used. | The container category is present on the device node and human-readable (`Input.Mouse`). Appearance was only reachable through the rejected AEP path. | Dev | §5.1 |
| D-036 | 2026-12-09 | The Bluetooth provider reports battery **only for connected devices**. The node's (possibly stale) value is ignored while disconnected; the registry supplies the last known value. | The node keeps its last battery byte after disconnect (seen: 93% while disconnected), which would look live. SPEC §4.2 wants greyed last-known instead. | Dev | §5.1 |
| D-037 | 2026-12-11 | Alert details: a **charging device never alerts** (charging only re-arms). Hidden or notifications-off **holds the alert back** rather than using it up. Alerts are evaluated **only on fresh readings**. | Without the first rule, "re-arm when charging" would re-alert on every poll while a low device charges. The third stops alerts firing while the threshold slider is dragged. | Dev | §4.6 (updated, v1.6) |
| D-038 | 2026-12-11 | A provider counts as failing "repeatedly" after **3 consecutive failures** (about 3 min when polling). | One hiccup shouldn't grey a working device | Dev | §7.5 (updated, v1.6) |
| D-039 | 2026-12-11 | A device is listed (flyout **and** Settings) only once it has reported a battery **to this app**. Forgetting a device keeps its name/visibility choices. | Makes "ever seen" precise. Consequence: on the very first run, a sleeping mouse appears only after it wakes. | Dev | §4.5, §5.1 (updated, v1.6) |
| D-040 | 2026-12-11 | Cache is written ~2 s after a change, on exit, and at most every 10 min otherwise. | Avoids a disk write every poll just to update "last seen" | Dev | §7.1 (updated, v1.6) |
| D-041 | 2026-12-11 | Test-only dependency **Microsoft.Extensions.TimeProvider.Testing 11.1.0** (fake clock). Not shipped. | Tests 60 s polls and 5 s timeouts in milliseconds | Dev | — |
| D-042 | 2026-12-15 | Bluetooth display name falls back **FriendlyName → DeviceDesc → MAC**, all read from the device node. | Already the Phase 3 behaviour but missing from the spec (found in the conformance audit). DeviceDesc is a better fallback than a bare MAC and still comes from the device node, not a service node. | Dev | §5.1 (v1.7) |
| D-043 | 2026-12-15 | The headset's default name is the dongle's **HID product string** ("HyperX Cloud Stinger 2 Wireless"), falling back to that constant. | Matches SPEC §4.2 "Windows friendly name" for a non-Bluetooth device. The user can shorten it by renaming. | Dev | §5.2 (v1.8) |
| D-044 | 2026-12-15 | An unanswered battery query is **retried once** before the headset counts as off. When it is off, a read takes 2 s instead of 1 s. | The 2026-12-09 capture shows one lost battery reply in 35 polls while the headset was on. Without a retry, that would grey the headset for a whole poll interval. | Dev | protocol doc §3, §5 (v1.1) |
| D-045 | 2026-12-15 | `HidConnection` stays on an **unbuffered `FileStream`** and now also offers a wait-forever read. `RandomAccess` was tried and rejected. | The provider keeps a read pending while it writes requests. `RandomAccess`'s public API throws `NotSupportedException` for unseekable handles such as HID. The unbuffered FileStream was verified on the dongle with a read pending during writes. | Dev | — |
| D-046 | 2026-12-15 | **Tray: direct `Shell_NotifyIconW`** (`NOTIFYICON_VERSION_4`) on a hidden top-level window, **native popup context menu**, and a tray glyph **drawn at runtime** from Segoe Fluent Icons (battery), white or black to match the taskbar's mode. H.NotifyIcon not used. | No dependency (SPEC §6.3). A top-level window (not message-only) receives `TaskbarCreated`. The native menu brings keyboard and screen-reader support for free. A runtime glyph needs no image assets and stays sharp at any DPI. | Dev | §4.1, §4.4, §6.3 (v1.9) |
| D-047 | 2026-12-15 | **Q3 resolved: the battery bar's normal colour is a fixed green**, not the system accent. Windows 11 Fluent values: green/amber/red per light or dark mode; Windows' highlight colour in High Contrast. | A traffic light reads instantly. An accent colour can itself be red or orange and would clash with the warning colours. | Dev | §4.2 (v1.9) |
| D-048 | 2026-12-15 | Flyout **centred on the tray icon, 12 px (DPI-scaled) from the taskbar, clamped 12 px inside the icon's monitor**; cursor position if the icon rect is unknown. Positioned in physical pixels with `SetWindowPos` and re-placed on DPI or size changes. Height capped to the screen; the list scrolls. | Matches the native flyouts' spacing and keeps the flyout next to the icon that opened it, on any edge and monitor. | Dev | §4.2 (v1.9) |
| D-049 | 2026-12-15 | Tooltip: disconnected devices are listed with **" (off)"**. Names over 28 chars are shortened. Lines that don't fit 127 chars are **dropped whole** and a final "…" line marks the cut. | "Lists all visible devices" (SPEC §4.1) includes greyed ones, and they must not look live. Cutting whole lines never leaves a half-written percentage. | Dev | §4.1 (v1.9) |
| D-050 | 2026-12-15 | **A launch without `--background` opens the flyout** once the app is up; `--background` starts tray-only. | Starting the exe by hand visibly does something; autostart stays silent. | Dev | §7.3 (v1.9) |
| D-051 | 2026-12-15 | **P6.2 (notification sink) done in Phase 5**: `TrayIcon` is the `INotificationSink` (balloon, `NIIF_WARNING | NIIF_RESPECT_QUIET_TIME`). | The tray icon owns the balloon. Without a real sink, the alert service would mark alerts as delivered while showing nothing, and that state persists in the cache. | Dev | — (PLAN v1.2) |
| D-052 | 2026-12-15 | Flyout look: **Acrylic** (`DWMSBT_TRANSIENTWINDOW`) on Windows 11 22H2+, solid Fluent flyout colour otherwise. High Contrast uses Windows' colours, no backdrop and full opacity for disconnected rows. Windows **text size** (`UISettings.TextScaleFactor`) scales the whole flyout. The flyout is a new window per opening and is closed (not hidden) on dismissal. | Acrylic is what Windows' own flyouts use. Scaling the whole layout keeps proportions at 225% text. Closing releases the UI's memory (NF2). | Dev | §4.3 (v1.9) |
| D-053 | 2026-12-15 | **Owner reconfirmed the form factor:** no app window or taskbar button; a **static** notification-area icon, a tooltip on hover, and the popup list on click. Live % numbers drawn in the icon(s) were offered and declined. | Owner's answer when asked whether "a taskbar indicator" meant something other than the current plan. Reaffirms D-001 and D-005. | User | §4 intro (v1.9) |
| D-054 | 2026-12-15 | **P4.6 accepted on a 46-min soak** (owner stopped it at 16:30 to close the laptop); Phase 4 closed. The full **1 h** coexistence run (acceptance 7) is **deferred to P7.7**, with the real app. | 46 min covered every state transition plus steady audio with NGENUITY open, with zero errors. Another hour adds little before the app ships, and P7.7 repeats it anyway. | User/Dev | — |
| D-055 | 2026-12-15 | **The manual Narrator pass is waived.** NF9's screen-reader names stay implemented and unit-tested (`UiTextTests.AutomationNames`); keyboard navigation was checked by the owner. | The owner doesn't use a screen reader and doesn't need the manual check. | User | — (NF9 unchanged) |
| D-056 | 2026-12-29 | The Settings window uses **WPF's built-in Fluent theme** (`Window.ThemeMode = System`, .NET 10; its `WPF0001` evaluation warning is suppressed at that one line). | Native Windows 11 controls with live light/dark, High Contrast and Mica, no third-party package and no hand-styled controls. The API is marked for evaluation; if it changes, the window falls back to classic WPF controls, which still work. | Dev | §4.5 (v1.10) |
| D-057 | 2026-12-29 | An entry disabled in Task Manager's **Startup apps** (`StartupApproved\Run`, odd first byte) counts as **off**; enabling **deletes that block**. | Otherwise the menu's ✓ would show "on" while Windows never starts the app. | Dev | §7.2 (v1.10) |
| D-058 | 2026-12-29 | Renames **commit on Enter or focus loss**, Esc reverts; an empty name or the device's own name clears the custom name. | Committing per keystroke would save the file and redraw the tray on every letter, and a half-typed empty name would flash the default name into the box. | Dev | §4.5 (v1.10) |
| D-059 | 2026-12-31 | **Phase 6 closed and M3 reached with the real low-battery alert (acceptance 8) deferred.** It is checked when a device next drops below the threshold, at the latest in P7.7. | Both devices are above 90% and the threshold tops out at 50%, so the alert can't be triggered on demand. The alert logic is covered by `AlertServiceTests` and `DeviceMonitorTests`, and the balloon itself works (D-051). | Dev | — |
| D-060 | 2026-12-31 | **Phase 7's checks are skipped and v1.0.0 is released as is.** Only the README (P7.6) is done. The release uses the existing publish settings (compressed single file), so Q5 (NF2 vs NF5) stays open and NF2 is likely missed. The code is pushed to a public GitHub repo (commit emails rewritten to the GitHub noreply address), the exe is attached to release `v1.0.0`, and the exe is installed on the owner's PC. | Owner's instruction: wants a working copy and the code on GitHub, not further testing. The README states it is a personal project that may not work elsewhere. | User | — |

## 7. Open Questions

| # | Question | Resolved by |
|---|---|---|
| Q1 | ~~Stinger 2 battery protocol: report IDs, layout, unsolicited reports?~~ **Resolved:** `docs/stinger2-protocol.md` | P1.1–P1.8 ✅ |
| Q2 | ~~Which BT connection-state property is reliable for both LE and Classic?~~ **Resolved by D-034** for LE; Classic still unverified on hardware (D-032). | P3.4 ✅ |
| Q3 | ~~Battery bar colour: fixed green or system accent?~~ **Resolved by D-047:** fixed green. | P5.7 ✅ |
| Q4 | Publish settings (compression / ReadyToRun) trade-off | P7.3 |
| Q5 | **NF2 vs NF5 conflict.** The compressed single-file build (64.9 MB) uses ~62 MB private WS even when empty, over the ≤ 60 MB target, because assemblies are decompressed into private memory. Uncompressed builds use ~8 MB but the exe is ~150 MB. Options: (a) keep compression and relax NF2; (b) drop compression and relax the NF5 size estimate; (c) find a middle path (e.g. working-set trimming), re-measured with the real UI. **Owner decision needed.** | P7.3 |
| Q6 | Charging reply values `1` (charging) / `2` (full) and byte-7 behaviour while charging are **unverified** (no cable during the test). Until verified, ⚡ shows only for value `1` (D-030). | Re-run charging steps of the state test when a cable is available. Required before M4 (acceptance 4). |
| Q7 | ~~**Bluetooth AEP queries are too slow.**~~ **Resolved by D-034.** `DeviceInformation.FindAllAsync` on paired Bluetooth association endpoints takes **30–60 s** per call on this machine (classic-only 30 s, LE-only 30 s, any-protocol 60 s), with or without extra properties. Candidate replacement: device-node properties via CfgMgr32 (instant). They include `{83DA6326-97A6-4088-9453-A1923F573B29} 15` (suspected "is connected"), `DEVPKEY_Bluetooth_DeviceAddress` and `DEVPKEY_DeviceContainer_Category`. | Mouse idle test (P3.4); then a decision and a SPEC §5.1 update |

## 8. Change Log

| Date | Change |
|---|---|
| 2026-12-09 | SPEC.md v1.0 drafted from `spec.original.md` + clarification Q&A. |
| 2026-12-09 | SPEC.md v1.1: moved milestones to PLAN.md and the decision log to STATUS.md (D-018). Removed plan/environment-state details from the spec. PLAN.md v1.0 and STATUS.md created. |
| 2026-12-09 | **Phase 0 complete.** SPEC.md v1.2: English-only UI added to §3.2 (D-023). PLAN.md P7.3 now explicitly covers the measured NF2/NF5 trade-off (Q5). Decisions D-019 to D-025 logged. |
| 2026-12-09 | **Phase 1 gate passed (M0).** `docs/stinger2-protocol.md` v1.0 written. SPEC.md v1.3: §5.2 now states how connection state is derived and points to the protocol doc as established (D-029). P1.4 and Phase 1B skipped (D-027, D-028). Decisions D-026 to D-031 logged. |
| 2026-12-09 | Phase 3 started ahead of Phase 2 (D-033). SPEC.md v1.4: test hardware is now Epic M1 + Stinger 2, and acceptance 2–3 are generalised (D-032). PLAN order of work updated. |
| 2026-12-09 | **Phase 3 complete (M1).** SPEC.md v1.5: §5.1 rewritten for the device-node design (D-034 to D-036), and the glossary's AEP entry replaced by "device node". PLAN P3.4/P3.6/exit criteria aligned. Evidence in `docs/captures/2026-12-09-bt-latency/`. |
| 2026-12-11 | **Phase 2 complete.** SPEC.md v1.6: alert, failure, listing and cache-saving details made precise (D-037 to D-040). New diagnostic `probe monitor` runs the whole engine without UI. |
| 2026-12-15 | **Conformance audit (docs ↔ code).** Code: `BluetoothNodeReader` now also reads LE service nodes (`BTHLEDEVICE`), which SPEC §5.1 groups by MAC but the reader never listed; new merge test (device node's battery wins), **92 tests**. Removed the unused `HidConnection.GetInputReport` (HID GET_REPORT): not an allow-listed request (SPEC §5.2, protocol doc §2–3). Probe help text no longer mentions AEP "endpoints". SPEC.md v1.7: §2 headset HID row states the discovered control channel (D-028 outcome); §5.1 lists the enumerated node kinds, device-node-first battery order and the name fallback (D-042); §7.1 "timestamp" → "last-seen time". PLAN.md v1.1: P3.1, P3.2, P3.5 aligned with the Phase 3 outcome (D-035). |
| 2026-12-15 | **Phase 4 started.** HyperX provider, hot-plug notifier, probe `hyperx --watch`, and `probe monitor` now runs both providers. SPEC.md v1.8: §5.2 display name (D-043). `docs/stinger2-protocol.md` v1.1: lost-reply retry and refined state table (D-044). D-045 logged. |

| 2026-12-15 | **Phase 4 closed** (D-054). **Phase 5 built**: tray icon, flyout, theme, accessibility, menu; P6.2 pulled in (D-051). SPEC.md v1.9 (D-046 to D-050, D-052, D-053), PLAN.md v1.2. Q3 resolved (D-047). |
| 2026-12-15 | **Phase 5 closed, M2 reached** (2 deferred checks: ⚡ needs a cable (Q6), Classic device on hardware (D-032)). Owner checks passed after 2 fixes (caption button, focus box). Acceptance 2, 5, 6, 10 ✅. Narrator pass waived (D-055). |
| 2026-12-29 | **Phase 6 built**: Settings window, StartupManager, menu wiring. SPEC.md v1.10 (D-056 to D-058). |
| 2026-12-31 | **Phase 6 closed, M3 reached** (1 deferred check: real low-battery alert, D-059). Settings window fixed after the owner's check (slider limits). Acceptance 9, 11 ✅. |
| 2026-12-31 | **v1.0.0 released** (D-060): README added, Phase 7 checks skipped, pushed to GitHub with the exe as a release asset. |
