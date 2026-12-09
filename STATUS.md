# Charge Widget — Status

> **Last updated:** 2026-12-09
> Tracks progress against [`PLAN.md`](PLAN.md) and conformance to [`SPEC.md`](SPEC.md). Holds the **complete decision log**.
> Update this file whenever a step changes state, a decision is made, or a blocker appears.

---

## 1. Snapshot

| | |
|---|---|
| **Current phase** | Pre-implementation. SPEC v1.1 and PLAN v1.0 written. **No code yet.** |
| **Next milestone** | M0 — Headset readable |
| **Next actions** | P0.1 install .NET 10 SDK → P0.2 git init → P0.3–P0.6 skeleton → P1.1 HID enumeration |
| **Spec conformance** | N/A (no code) |
| **Open blockers** | None blocking. See §4 for prerequisites. |

## 2. Milestones

| Milestone | Status | Date | Evidence |
|---|---|---|---|
| M0 — Headset readable | ⬜ Not started | | |
| M1 — Bluetooth readable | ⬜ Not started | | |
| M2 — Usable tray app | ⬜ Not started | | |
| M3 — Feature complete | ⬜ Not started | | |
| M4 — v1.0 release | ⬜ Not started | | |

## 3. Step Tracker

Legend: ⬜ Not started · 🔄 In progress · ✅ Done · ⛔ Blocked · ⏭ Skipped (cite decision)

### Phase 0 — Foundations
| Step | State | Notes / evidence |
|---|---|---|
| P0.1 Install .NET 10 SDK | ⬜ | Only SDK 8.0.301 present |
| P0.2 git init + .gitignore | ⬜ | Folder is not a git repo yet |
| P0.3 Solution layout | ⬜ | |
| P0.4 Directory.Build.props + CsWin32 | ⬜ | |
| P0.5 build.ps1 | ⬜ | |
| P0.6 Baseline size / RAM | ⬜ | |

### Phase 1 — Headset protocol discovery
| Step | State | Notes / evidence |
|---|---|---|
| P1.1 `probe hid-list` | ⬜ | |
| P1.2 `probe hid-listen` | ⬜ | |
| P1.3 Literature review | ⬜ | |
| P1.4 USBPcap capture of NGENUITY | ⬜ | Needs USBPcap + Wireshark installed |
| P1.5 Replay requests | ⬜ | |
| P1.6 Validate vs NGENUITY | ⬜ | |
| P1.7 `docs/stinger2-protocol.md` | ⬜ | |
| P1.8 Decision gate | ⬜ | |

### Phase 1B — NGENUITY fallback (conditional)
| Step | State | Notes / evidence |
|---|---|---|
| P1B.1–P1B.4 | ⬜ | Runs only if the P1.8 gate says direct HID is infeasible |

### Phase 2 — Core model & infrastructure
| Step | State | Notes / evidence |
|---|---|---|
| P2.1 Model + interfaces | ⬜ | |
| P2.2 Logger | ⬜ | |
| P2.3 Settings/Cache stores | ⬜ | |
| P2.4 DeviceRegistry | ⬜ | |
| P2.5 Scheduler | ⬜ | |
| P2.6 AlertService | ⬜ | |
| P2.7 Unit tests | ⬜ | |

### Phase 3 — Bluetooth provider
| Step | State | Notes / evidence |
|---|---|---|
| P3.1 CfgMgr32 enumeration + battery | ⬜ | |
| P3.2 MAC parsing + tests | ⬜ | |
| P3.3 Group by MAC | ⬜ | |
| P3.4 Connection state | ⬜ | |
| P3.5 DeviceKind mapping | ⬜ | |
| P3.6 DeviceWatcher | ⬜ | |
| P3.7 `probe bt` + validation | ⬜ | |

### Phase 4 — HyperX provider
| Step | State | Notes / evidence |
|---|---|---|
| P4.1 Read implementation | ⬜ | |
| P4.2 Dongle hot-plug | ⬜ | |
| P4.3 Unsolicited listener | ⬜ | |
| P4.4 Three-state mapping | ⬜ | |
| P4.5 Parser tests | ⬜ | |
| P4.6 1 h coexistence soak | ⬜ | |

### Phase 5 — Tray & flyout UI
| Step | State | Notes / evidence |
|---|---|---|
| P5.1 Bootstrap + single instance | ⬜ | |
| P5.2 Tray icon + tooltip | ⬜ | |
| P5.3 Flyout window + positioning | ⬜ | |
| P5.4 Device row | ⬜ | |
| P5.5 List behaviour | ⬜ | |
| P5.6 Dismissal | ⬜ | |
| P5.7 Theming | ⬜ | |
| P5.8 Accessibility | ⬜ | |
| P5.9 Context menu | ⬜ | |

### Phase 6 — Settings, alerts & startup
| Step | State | Notes / evidence |
|---|---|---|
| P6.1 Settings window | ⬜ | |
| P6.2 Notification sink | ⬜ | |
| P6.3 StartupManager | ⬜ | |
| P6.4 Context menu wiring | ⬜ | |

### Phase 7 — Hardening & release
| Step | State | Notes / evidence |
|---|---|---|
| P7.1 Performance pass | ⬜ | |
| P7.2 Robustness matrix | ⬜ | |
| P7.3 Publish tuning | ⬜ | |
| P7.4 Clean-machine test | ⬜ | Needs a VM or second PC (Home edition has no Sandbox) |
| P7.5 Network audit | ⬜ | |
| P7.6 README | ⬜ | |
| P7.7 Full acceptance run | ⬜ | |

## 4. Environment & Prerequisites

| Item | State |
|---|---|
| .NET SDK | 8.0.301 installed. **10.x required** (P0.1) |
| Git | Installed. Repo not yet initialised (P0.2) |
| USBPcap + Wireshark | Not installed. Needed for P1.4 |
| Python 3.13 / Node 24 | Installed, not used by the project |
| Test hardware | Epic M1 (BLE), Bullets Z2 (Classic BT), HyperX Cloud Stinger 2 Wireless + dongle (`03F0:0D93`), NGENUITY 5.39.0.0 |
| Clean test machine (no .NET) | Not arranged yet. Needed for P7.4 |

## 5. Acceptance Criteria Tracker (SPEC §9)

| # | Criterion (short) | State | Evidence |
|---|---|---|---|
| 1 | Clean-machine launch, no prompts/elevation | ⬜ | |
| 2 | BT % matches Settings | ⬜ | |
| 3 | Bullets Z2 is one row | ⬜ | |
| 4 | Headset % matches NGENUITY ±5%, ⚡ when charging | ⬜ | |
| 5 | Headset off → greyed ≤ 60 s; dongle out → ≤ 5 s | ⬜ | |
| 6 | BT device off/on → greyed/live ≤ 5 s | ⬜ | |
| 7 | 1 h alongside NGENUITY, no errors/dropouts | ⬜ | |
| 8 | Alert fires once, re-arms after recharge | ⬜ | |
| 9 | Rename/hide immediate and persistent | ⬜ | |
| 10 | Live light/dark switch | ⬜ | |
| 11 | Start with Windows survives exe move | ⬜ | |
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

## 7. Open Questions

| # | Question | Resolved by |
|---|---|---|
| Q1 | Stinger 2 battery protocol: report IDs, layout, unsolicited reports? | P1.1–P1.8 |
| Q2 | Which BT connection-state property is reliable for both LE and Classic? | P3.4 |
| Q3 | Battery bar colour: fixed green or system accent? | P5.7 |
| Q4 | Publish settings (compression / ReadyToRun) trade-off | P7.3 |

## 8. Change Log

| Date | Change |
|---|---|
| 2026-12-09 | SPEC.md v1.0 drafted from `spec.original.md` + clarification Q&A. |
| 2026-12-09 | SPEC.md v1.1: moved milestones to PLAN.md and the decision log to STATUS.md (D-018). Removed plan/environment-state details from the spec. PLAN.md v1.0 and STATUS.md created. |
