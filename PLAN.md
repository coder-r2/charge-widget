# Charge Widget — Implementation Plan

> **Version:** 1.2 · 2026-12-15
> This document defines **how and in what order** the product in [`SPEC.md`](SPEC.md) is built.
>
> - It never redefines requirements. If a step here seems to conflict with SPEC.md, SPEC.md wins, and this plan is corrected.
> - Progress against this plan and all decisions are tracked in [`STATUS.md`](STATUS.md).

---

## 0. Working Rules (apply to every phase)

1. **Three documents, three jobs.**
   - `SPEC.md`: *what* the product is (requirements, behaviour, architecture). It contains no plan or status details.
   - `PLAN.md`: *how and when* it's built (phases, steps, milestones, exit criteria).
   - `STATUS.md`: *where we are* (step states, evidence, blockers, and the **decision log**).
2. **Code conforms to SPEC.md at all times.** If implementation shows the spec is wrong, incomplete, or infeasible:
   1. stop,
   2. record a decision in `STATUS.md` (next `D-xxx` id),
   3. update `SPEC.md` in the same change, citing the decision id in the commit message,
   4. then change the code.
3. **Every decision is logged in `STATUS.md`.** That includes choices between options, resolved unknowns, deviations, and accepted trade-offs. Decisions are *not* logged in SPEC.md, which only reflects their outcome.
4. **Plan changes** (new, removed, or re-ordered steps) are edited here and noted in the STATUS.md change log.
5. **Step lifecycle in STATUS.md:** `⬜ Not started` → `🔄 In progress` → `✅ Done` (with evidence: test name, measurement, screenshot note), or `⛔ Blocked` (with reason) / `⏭ Skipped` (with decision id).
6. **A phase is closed** only when every exit criterion is met and recorded in STATUS.md.
7. **Hardware safety (Phase 1 and 4):** only send HID requests that were observed from NGENUITY or documented for this device family. Never send anything that looks like firmware-update (DFU) or configuration-write traffic (SPEC §5.2).
8. Commits are small and reference step ids (e.g. `P3.2: parse BT MAC from instance id`).

## 1. Milestones

| Milestone | Reached when | Spec acceptance criteria proven |
|---|---|---|
| **M0 — Headset readable** | Phase 1 exit (or 1B exit) | Headset %, charging and connected state readable from a console probe |
| **M1 — Bluetooth readable** | Phase 3 exit | 2, 3, 6 (data level, via probe) |
| **M2 — Usable tray app** | Phase 5 exit | 2, 3, 4, 5, 6, 10 |
| **M3 — Feature complete** | Phase 6 exit | 8, 9, 11 |
| **M4 — v1.0 release** | Phase 7 exit | All of 1–12, NF1–NF9 |

## 2. Phase Overview & Dependencies

```
Phase 0  Foundations
   │
   ├──▶ Phase 1  Headset protocol discovery ──(gate)──▶ [1B NGENUITY fallback, only if needed]
   │         │                                                 │
   ├──▶ Phase 2  Core model & infrastructure                   │
   │         │                                                 │
   │         ├──▶ Phase 3  Bluetooth provider ──────────────────┤
   │         └──▶ Phase 4  HyperX provider  ◀─────────────────┘ (needs Phase 1/1B output)
   │                        │
   └────────────▶ Phase 5  Tray & flyout UI   (needs 2, 3, 4)
                            │
                  Phase 6  Settings, alerts, startup
                            │
                  Phase 7  Hardening & release
```

- **Order of work:** 0 → 1 → **3 → 2** → 4 → 5 → 6 → 7. Phase 3 was taken before Phase 2 at the owner's request; P2.1 is done inside Phase 3 (STATUS D-033). P6.2 (notification sink) is done inside Phase 5, where the tray icon that delivers it is built (STATUS D-051).
- Phase 1 goes first because it carries the highest project risk.
- Phases 2 and 3 have no dependency on Phase 1. They may start while Phase 1 waits on something (e.g. a long discharge test).

---

## Phase 0 — Foundations

**Goal:** a buildable, testable, publishable empty skeleton, plus early baselines for the size and memory budgets.

| Step | Action |
|---|---|
| P0.1 | Install the **.NET 10 SDK** (`winget install Microsoft.DotNet.SDK.10`) and confirm it with `dotnet --list-sdks`. |
| P0.2 | Initialise a git repo and add a `.gitignore` (VisualStudio/.NET template). The first commit holds the docs only. |
| P0.3 | Create the solution layout (SPEC §6.4): `ChargeWidget.sln`; `src/ChargeWidget` (WPF, `net10.0-windows10.0.22621.0`, `x64`); `tests/ChargeWidget.Tests` (xUnit); `tools/probe` (console app). |
| P0.4 | Add `Directory.Build.props`: nullable on, warnings as errors, latest LangVersion, `RuntimeIdentifier=win-x64`. Add the **CsWin32** package with an empty `NativeMethods.txt`. |
| P0.5 | Write `build.ps1` with `build`, `test`, `publish` targets. `publish` = self-contained, `PublishSingleFile`, `EnableCompressionInSingleFile`, `win-x64`, output to `artifacts/`. |
| P0.6 | Make the empty app a tray-less WPF app that only starts and stays alive, then publish it. Record the **baseline exe size and idle private working set** in STATUS.md. These are early warnings for NF2/NF5. |

**Exit criteria:**
- `./build.ps1 test` passes.
- The published single-file exe launches.
- Baselines are recorded in STATUS.md.

---

## Phase 1 — Headset Protocol Discovery (spike) → **M0**

**Goal:** know exactly how to read the Stinger 2's battery %, charging state, and connected state from its USB dongle (SPEC §5.2).

**Output:** `docs/stinger2-protocol.md`, plus a working `probe hyperx` command.

| Step | Action |
|---|---|
| P1.1 | **Enumerate.** Add `probe hid-list`: for every HID collection of `VID_03F0 PID_0D93`, print the device path, usage page/usage, input/output/feature report lengths (`HidP_GetCaps`), and report IDs (from value/button caps). |
| P1.2 | **Listen passively.** Add `probe hid-listen`: open each vendor collection with shared access, read input reports, and log timestamped hex. Run it while you (a) power the headset off/on, (b) plug/unplug the charging cable, (c) change volume, (d) let it idle 10+ min. Note whether battery/status reports arrive unsolicited. |
| P1.3 | **Literature review.** Survey open-source projects (e.g. HeadsetControl, related HyperX/HP-VID work) for the Stinger 2 Wireless or sibling HP-era HyperX wireless headsets. Collect candidate request/response formats as *hypotheses*. |
| P1.4 | **Capture NGENUITY traffic.** Install USBPcap + Wireshark. Capture NGENUITY's traffic while it starts, opens *Connected products → headset*, the headset charges and stops charging, and the headset turns off/on. Filter by device address and extract the output/feature reports and their responses. |
| P1.5 | **Replay.** Add `probe hyperx --request <hex>`. Replay only the captured or documented requests (Rule 7). Confirm which response bytes hold the %, the charging flag, and the connected flag. Check the value encoding (raw 0–100 or a lookup table). Repeat with NGENUITY **closed** and **open**. |
| P1.6 | **Validate.** Over one discharge/charge session, compare the probe against NGENUITY at ≥ 5 points (target ±5%, SPEC acceptance 4). Save the hex fixtures for unit tests (P4.5). |
| P1.7 | **Document** `docs/stinger2-protocol.md`: interface/collection, report IDs, request bytes, response layout, value mapping, unsolicited reports, timing/poll limits, and how the three states look on the wire (absent / headset off / connected). |
| P1.8 | **Decision gate.** Record in STATUS.md whether direct HID is feasible. If **yes**, skip Phase 1B. If **no**, go to Phase 1B. |

**Exit criteria:**
- `probe hyperx` prints the correct %, charging, and connected state in all three states.
- The protocol doc is complete.
- The gate decision is logged.

### Phase 1B — NGENUITY Fallback Investigation (conditional)

Runs only if the P1.8 gate says direct HID is infeasible.

| Step | Action |
|---|---|
| P1B.1 | Inspect NGENUITY's package data (`%LOCALAPPDATA%\Packages\33C30B79.HyperXNGenuity_*\LocalState`, logs, DB/JSON files) for battery values. |
| P1B.2 | Check for local IPC: listening ports/pipes owned by the NGENUITY processes. |
| P1B.3 | Check its UI Automation tree for a readable battery element. |
| P1B.4 | Pick the least fragile mechanism, log the decision, **update SPEC §5.2** with it, and document it in `docs/stinger2-protocol.md`. |

**Exit criteria:** same as Phase 1, via the fallback mechanism.

---

## Phase 2 — Core Model & Infrastructure

**Goal:** the provider-agnostic core from SPEC §6.1–6.2 and §7, fully unit-tested with fake providers.

| Step | Action |
|---|---|
| P2.1 | Define `DeviceReading`, `DeviceKind`, and `IBatteryProvider` exactly as in SPEC §6.2. |
| P2.2 | Write a minimal rolling file logger (`%APPDATA%\ChargeWidget\logs`, 1 MB × 2) with a `--verbose` switch (SPEC §7.5). |
| P2.3 | Build `SettingsStore` and `CacheStore` with source-generated System.Text.Json, atomic writes, and corrupt file → `.bak` + defaults (SPEC §7.1). |
| P2.4 | Build `DeviceRegistry`: merges provider results, keeps last-known values, applies hide/rename, computes connected/disconnected and the ordering rules (SPEC §4.2), and raises change notifications per device. |
| P2.5 | Build `Scheduler`: 60 s timer, debounced on-demand refresh (≥ 2 s), event-triggered re-reads, resume-from-sleep trigger, per-provider 5 s timeout, and isolation (SPEC §6.2, §7.4). |
| P2.6 | Build `AlertService` as a pure state machine: threshold, once per crossing, re-arm at > threshold + 5 or when charging, never for disconnected/unknown readings, armed-state persisted (SPEC §4.6). Output goes to an `INotificationSink` interface. |
| P2.7 | Write unit tests for registry merge/order/hide/rename, alert state machine edge cases (startup below threshold, flapping 10% steps, charging re-arm), settings corruption recovery, and scheduler timeout isolation. |

**Exit criteria:**
- All unit tests pass.
- A test harness with fake providers drives the registry and alerts end to end.

---

## Phase 3 — Bluetooth Provider → **M1**

**Goal:** a `BluetoothProvider` that matches *Settings → Bluetooth & devices* (SPEC §5.1).

| Step | Action |
|---|---|
| P3.1 | Enumerate present `BTHENUM\*`, `BTHLE\*` and `BTHLEDEVICE\*` dev nodes through CfgMgr32 and read `DEVPKEY_Bluetooth_Battery` (CsWin32 bindings). |
| P3.2 | Parse the MAC address from instance IDs (device nodes `DEV_<mac>`; Classic service nodes: the MAC ends the instance segment before `_C<8 hex>`; LE service nodes: trailing token). Write unit tests using the real IDs recorded in SPEC §5.1. |
| P3.3 | Group nodes by MAC into one physical device. Resolve the parent's friendly name and pick the battery-carrying node. |
| P3.4 | Determine connection state. Empirically confirm a reliable source (candidates were AEP `IsConnected`, device-node flags and `DN_DEVICE_DISCONNECTED`; outcome in STATUS D-034), log the decision, and update SPEC §5.1. Include paired-but-disconnected devices. Exclude devices that have never reported a battery. |
| P3.5 | Map `DEVPKEY_DeviceContainer_Category` to `DeviceKind`, falling back to Class of Device, then generic (STATUS D-035; LE Appearance is not used). |
| P3.6 | Add a Device-kind `DeviceWatcher` on Bluetooth device nodes (per SPEC §5.1) that raises `DevicesChanged` on connect/disconnect/add/remove. |
| P3.7 | Add `probe bt`: print a table (id, name, kind, connected, %). Compare it against Settings with devices on and off. Measure disconnect detection latency (target ≤ 5 s). |

**Exit criteria:**
- The probe output matches Settings for Epic M1.
- A multi-node Classic device (Bullets Z2's recorded IDs) shows as one entry (unit test, D-032).
- Turning a device off is detected in ≤ 5 s.
- Unit tests pass.

---

## Phase 4 — HyperX Stinger 2 Provider

**Goal:** a `HyperXStinger2Provider` built strictly to `docs/stinger2-protocol.md` (SPEC §5.2).

| Step | Action |
|---|---|
| P4.1 | Implement the request/response read (or the fallback mechanism from 1B) with shared HID access and timeouts. |
| P4.2 | Detect dongle arrival/removal via `CM_Register_Notification` and raise `DevicesChanged`. |
| P4.3 | Add an unsolicited input-report listener, if the protocol has one, that updates the reading in place. |
| P4.4 | Map the three states (absent / headset off / connected) to `DeviceReading` per SPEC §5.2. Set `IsCharging` only when the device positively reports it. |
| P4.5 | Write parser unit tests from the hex fixtures captured in P1.6. |
| P4.6 | **Coexistence soak:** run the provider in the probe for 1 h alongside NGENUITY while playing audio. Check for errors in either app and for audio dropouts (SPEC acceptance 7). |

**Exit criteria:**
- The probe matches NGENUITY within ±5%.
- State transitions behave per SPEC acceptance 5.
- The soak test is clean.
- Unit tests pass.

---

## Phase 5 — Tray & Flyout UI → **M2**

**Goal:** the user-facing app from SPEC §4.1–4.4, wired to the real core and providers.

| Step | Action |
|---|---|
| P5.1 | **App bootstrap.** No main window, explicit shutdown, single-instance mutex. A second launch signals the first instance to open its flyout (SPEC §7.3). Handle the `--background` and `--verbose` args. |
| P5.2 | **Tray icon** via `Shell_NotifyIconW`: static icon with light/dark variants, tooltip builder (127-char truncation, SPEC §4.1), re-add on `TaskbarCreated`. |
| P5.3 | **Flyout window.** Borderless, rounded corners, Mica/Acrylic via `DWMWA_SYSTEMBACKDROP_TYPE`. Positioned from the tray icon rect and taskbar edge (`Shell_NotifyIconGetRect`, `SHAppBarMessage`), per-monitor DPI aware. |
| P5.4 | **Device row control:** Fluent glyph per `DeviceKind`, name, %/`—`, coloured bar (thresholds per SPEC §4.2), ⚡, and a greyed state with "last seen X ago". |
| P5.5 | **List behaviour:** ordering rules, empty state, ⟳ button, refresh on open with cached values shown instantly, per-row in-place updates. |
| P5.6 | **Dismissal:** close on deactivate, Esc, or a second tray click. Release UI resources after close (toward NF2). |
| P5.7 | **Theming:** live light/dark switching (`UISettings.ColorValuesChanged`), High Contrast, text scaling. Choose the "green vs accent" bar colour, log the decision, and update SPEC §4.2. |
| P5.8 | **Accessibility:** keyboard navigation, `AutomationProperties.Name` per row (SPEC NF9). |
| P5.9 | **Context menu:** Refresh now, Settings…, Start with Windows, Exit. The Settings and Startup items are placeholders until Phase 6. |

**Exit criteria:** SPEC acceptance 2, 3, 4, 5, 6, 10 verified in the real app and recorded in STATUS.md.

---

## Phase 6 — Settings, Alerts & Startup → **M3**

**Goal:** the remaining features in SPEC §4.5, §4.6, §7.2.

| Step | Action |
|---|---|
| P6.1 | **Settings window** (SPEC §4.5): device list with visibility checkbox, editable name with reset, and "forget" for disconnected devices; threshold control (5–50, default 20); notifications toggle; startup toggle. All changes apply live. |
| P6.2 | **Notification sink:** implement `INotificationSink` with a `Shell_NotifyIcon` balloon (renders as a Win11 toast) and the text format from SPEC §4.6. |
| P6.3 | **StartupManager:** HKCU `Run` entry with `--background`, path fix-up on launch if the exe moved, off by default (SPEC §7.2). |
| P6.4 | Wire the context menu items (Settings…, Start with Windows ✓) and keep the startup toggle in sync between the menu and the Settings window. |

**Exit criteria:** SPEC acceptance 8, 9, 11 verified and recorded.

---

## Phase 7 — Hardening & Release → **M4**

**Goal:** meet every non-functional requirement and ship v1.0.

| Step | Action |
|---|---|
| P7.1 | **Performance pass:** measure NF1 (idle CPU over 5 min), NF2 (private WS with the flyout closed), NF3 (startup), and NF4 (flyout open latency). Fix any misses, e.g. lazy UI creation or trimming the working set after the flyout closes. Record the numbers. |
| P7.2 | **Robustness matrix (NF8):** sleep/resume, dongle hot-plug, BT radio off/on, `explorer.exe` restart, DPI change, monitor plug/unplug, taskbar on another edge. Log each result. |
| P7.3 | **Publish tuning:** compare compression and ReadyToRun settings for **exe size vs private memory vs startup time**. The Phase 0 baseline showed compression costs ~55 MB of private memory (STATUS Q5), so NF2 and NF5 conflict. Present the measured options to the owner, log the decision, and update SPEC NF2/NF5 accordingly. |
| P7.4 | **Clean-machine test (acceptance 1, NF5, NF6):** run the exe as a standard user on a Windows 11 machine or VM without .NET. Windows 11 Home has no Windows Sandbox, so use a VM or a second PC. |
| P7.5 | **Network audit (NF7):** confirm there are no outbound connections (Resource Monitor) and no networking APIs referenced. |
| P7.6 | **README.md:** what it does, download/run, Start with Windows, known limitations (10% HFP steps, BT devices without a battery report, headset protocol caveat), and troubleshooting with `--verbose`. |
| P7.7 | **Full acceptance run:** SPEC §9 criteria 1–12 plus NF1–NF9, each with evidence in STATUS.md. Tag `v1.0.0`. |

**Exit criteria:**
- All acceptance criteria and NFRs pass.
- `artifacts/ChargeWidget.exe` is produced by `build.ps1 publish`.
- The release is tagged.
