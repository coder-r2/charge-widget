# HyperX Cloud Stinger 2 Wireless — Dongle Protocol

> **Normative reference for SPEC §5.2.** The `HyperXStinger2Provider` must implement exactly what is written here. Anything not marked ✅ *verified* is a hypothesis and must not be relied on without a fallback.
>
> **Status:** v1.1 · 2026-12-15 · established in PLAN Phase 1; §3 and §5 refined in Phase 4 (STATUS D-044).
> **Device:** USB dongle `VID 0x03F0` (HP Inc.) / `PID 0x0D93`, product string "HyperX Cloud Stinger 2 Wireless", device version `0x100C` (4108).
> **Evidence:** live replay with `probe hyperx` and passive capture with `probe hid-listen`. Raw logs are in [`captures/2026-12-09-state-test/`](captures/2026-12-09-state-test/).
> **Prior art (hypotheses, then verified here):** esdedev/nogenuity `docs/PROTOCOL.md`; LennardKittner/HyperXCloudIIWireless `src/devices/cloud_ii_wireless_dts.rs`.

---

## 1. HID layout (✅ verified, `probe hid-list`)

All collections are on USB interface **3** (`MI_03`).

| Collection | Usage page / usage | Input | Output | Feature | Role | Use by app |
|---|---|---|---|---|---|---|
| `COL01` | `0x000C` / `0x0001` (Consumer) | 5 B, id `0x01` | — | — | Media keys / volume | none |
| `COL02` | `0xFFC0` / `0x0001` | 2 B, ids `0x64`, `0x65` | — | — | Short status mirror (see §4) | optional (read-only) |
| **`COL03`** | **`0xFF90` / `0x0303`** | **20 B, id `0x06`** | **20 B, id `0x06`** | — | **Control channel** | **yes: read + write** |
| `COL04` | `0xFF00` / `0x0001` | 64 B, ids `0x90 0xC4 0xE2 0xFF` | 64 B, ids `0x90 0xC4` | 64 B, id `0xFF` | Probably the firmware/maintenance channel | **never written, never opened for write** |

**Locating the control collection:** enumerate HID interfaces for `03F0:0D93` and pick the one with `InterfaceNumber == 3` whose output report IDs include `0x06`. Don't hard-code `COL03`; collection numbering is a Windows detail.

**Access:** `GENERIC_READ | GENERIC_WRITE`, `FILE_SHARE_READ | FILE_SHARE_WRITE`, overlapped. Shared access coexists with NGENUITY. Input reports are delivered to **every** open handle, so the app also sees replies to NGENUITY's requests, and NGENUITY sees ours.

## 2. Frame format (✅ verified)

Every control frame, in both directions, is 20 bytes:

```
byte:  0    1    2    3     4    5    6    7    8 … 19
       06   FF   BB   cmd   b4   b5   b6   b7   (zero / unused)
```

- Byte 0 = report ID `0x06`. Bytes 1–2 = fixed header `FF BB`.
- **Requests** = `06 FF BB <cmd>`, zero-padded to 20 bytes, written as an output report (`WriteFile`).
- **Replies and pushes** arrive as **interrupt input reports** (`ReadFile`), not via GET_REPORT, with byte 3 echoing `cmd`.
- A report is a protocol frame only if bytes 0–2 are `06 FF BB`. Anything else is ignored.

## 3. Requests the app may send (allowlist)

| Cmd | Name | Request | Reply layout | Status |
|---|---|---|---|---|
| `0x02` | Battery | `06 FF BB 02` | **b7 = battery % (0–100)**. b5–b6 = big-endian value 3739–3773 during test, almost certainly cell voltage in mV (informational, unused). b4 = 0. | ✅ verified: 36% matched NGENUITY 36% |
| `0x03` | Charging | `06 FF BB 03` | **b4 = charging state**: `0` not charging ✅; `1` charging, `2` full, `3` error (from prior art, ⚠ not yet verified). b17 is sometimes `0x7F`; meaning unknown, ignore. | ⚠ partially verified: only `0` observed |

**Forbidden:**
- `0x01` (wireless status query). Prior art reports that it "works but causes state to reset, e.g. unmutes the headset". Connection state is instead taken from pushes (§4) and query timeouts (§5).
- Any other command byte.
- Any write to a collection other than the control collection.

Rationale: STATUS D-017, D-026.

**Timing (✅):**
- With the headset on, a reply arrives in **~35–40 ms**.
- With the headset off, **no reply at all**. The dongle stays silent; it doesn't send an error frame.
- Use a **1 s reply timeout**.
- Requests are sent one at a time. Wait for the matching reply (byte 3 == cmd) or the timeout before sending the next.
- **A reply is occasionally lost while the headset is on.** The 2026-12-09 state test has one battery request out of 35 with no reply (15:48:22), followed by a normal charging reply. So one unanswered battery query is retried once before the headset is taken as off (STATUS D-044).
- A pending read may stay outstanding on the same handle while a request is written (verified 2026-12-15 with an unbuffered `FileStream`).

## 4. Unsolicited pushes (✅ verified)

The dongle sends these **without being asked**:

| Frame (COL03) | Mirror (COL02) | Meaning | Observed |
|---|---|---|---|
| `06 FF BB 01 03 …` | `64 03` | **Headset disconnected** (powered off / out of range / not yet linked) | ~4.5 s after power-off. Also right after the dongle is plugged in, before the link is up. |
| `06 FF BB 01 01 …` | `64 01` | **Headset connected** | ~4.2 s after power-on |
| `06 FF BB 01 04 …` | — | **Headset connected** (seen when the link came up after dongle re-plug) | after dongle re-plug |
| `06 FF BB 20 01 01 …` | — | Unknown; accompanies (re)connection | ignore |
| `06 FF BB 21 00 01 …` | — | Unknown; accompanies (re)connection | ignore |

**Connection value mapping (cmd `0x01`, byte 4):** `1` or `4` = connected. `3` = disconnected. Any other value = unknown, so keep the previous state and confirm with a battery query.

Frames `06 FF BB 06 …`, `06 FF BB 0B E7 …` and `06 FF BB 07 14 …` were seen ~0.4 s after each reconnect. They are almost certainly **NGENUITY's own queries being answered** and broadcast to all handles; `07 14` plausibly means auto-off = 20 min. The app ignores them.

**Battery level is not pushed.** No `BB 02` frame ever arrived unrequested, and NGENUITY didn't poll it on this channel during the test window. The battery must be **polled**.

## 5. State machine for the provider

| Observation | Resulting state |
|---|---|
| No control collection for `03F0:0D93` present | **Absent.** Not listed, or greyed if previously seen (SPEC §5.2). |
| `IOException` "device is not connected" on read/write, or device-interface removal notification | **Absent.** Close the handle and wait for the arrival notification. |
| Push `01 03` (or any `01` push) | Re-read at once: the battery query below decides. |
| Battery query unanswered **twice** (2 × 1 s) | **Headset off.** Greyed, last known value (SPEC §4.2). The charging query is skipped. |
| Battery reply received | **Connected**, % = b7 (a value above 100 = unknown, shown as `—`). Then the charging query; no reply = charging unknown. |
| Read-loop error that is **not** an I/O error | A software fault: reported as a provider failure (SPEC §7.5), never as "absent". |

**On open (app start or dongle arrival):**
1. Start a continuous read loop on the control collection (it handles both pushes and replies).
2. Send a battery query. A reply means connected; two timeouts mean headset off.

A reply is matched by its command byte only, so a reply to the same request sent by NGENUITY is accepted too (same content). Replies to other commands, `0x20`/`0x21`/`0x06`/`0x0B`/`0x07` frames and non-frames are ignored.

**Polling:** battery + charging every 60 s while connected (SPEC §7.4). While headset-off, a cheap battery query every 60 s is harmless (it just times out) and catches a missed push.

## 6. Observed latencies (✅, 2026-12-09 state test)

| Event | Detected by | Latency |
|---|---|---|
| Headset power-off | push `01 03` | ~4.5 s |
| Headset power-on | push `01 01` | ~4.2 s |
| Dongle unplug | `IOException` on the pending read | < 2 s |
| Dongle re-plug | interface re-appears; pushes `01 03` → `01 04` | ~10 s until the link is up (includes Windows enumeration) |

All are well within SPEC acceptance 5 (≤ 60 s headset off, ≤ 5 s dongle out).

## 7. Open items

| Item | Needed for | Plan |
|---|---|---|
| Verify charging values `1` / `2` (and b7 behaviour while charging) | SPEC acceptance 4 (⚡ indicator) | Repeat the charging steps when a cable is available (STATUS). Until then the app shows ⚡ **only** for b4 == 1, as prior art describes. |
| Accuracy over the full range | SPEC acceptance 4 (±5%) | P1.6 discharge comparison points |
| Meaning of `0x7F` in b17 of some charging replies and of cmds `0x20`/`0x21` | none | Ignore |
