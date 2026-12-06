# Hardware test plan

A walkthrough of every setting and feature, done together at the machine: the user does the clicking (the NVIDIA app, RtxVideoTray, the browser) and reports what the NVIDIA app shows; Claude reads the settings with `research/probes/probe.py` and records the results here. This plan covers release blocker section 3 in `TODO.md` and the causal test of section 1 (step f). The input-resolution sweep is section 2 of `TODO.md` and is not repeated here.

Work through the parts in order: each part sets up the next. Stop at the first result that doesn't match and find out why before going on.

## How to record

- Fill in the `Result:` line of each test: what was seen, and **pass**, **fail** or **n/a** (with the reason).
- "NVIDIA app agrees" means the NVIDIA app's Video page shows the same value. The NVIDIA app may not refresh on its own: switch to another page and back before reading it.
- "probe" means run `python research\probes\probe.py` and compare the values named in the test.
- "Within one poll" means within 3 s.
- When a test confirms an **inferred** fact in `docs/NVCPL-API.md`, mark it **observed** there with the date (see the rule in `CLAUDE.md`).

## Session

| | |
| --- | --- |
| Date | 2026-12-06 |
| Driver | 621.47 (32.0.16.2147) |
| NVIDIA app | 11.0.9.585 |
| `NvCpl.dll` SHA-256 | `a7703de4…` (tested) |
| GPU, display, Windows HDR | RTX 4070 SUPER; one active display, a new TV (its picture settings are still being adjusted, so the peak brightness range may change between sessions); Windows HDR on |
| RtxVideoTray build (commit) | `374065f` |
| Test video (URL, ≥720p available) | |

---

## Part 0. Setup and baseline (read only)

- [x] **0.1 Versions.** Fill in the session table. RtxVideoTray "Copy diagnostics" gives most of it, or probe plus `nvidia-smi`. Result: **pass**, tested build.
- [x] **0.2 Baseline.** With RtxVideoTray not running, run probe and save the output below. Write down what the NVIDIA app shows for every video setting: VSR on/off and quality, both "Show status indicator" boxes, RTX HDR on/off, peak brightness, middle grey, contrast, saturation. This is what "Restore original settings" must bring back in part 6. Result: **pass**. NVIDIA app: VSR Off, Quality Auto, GPU priority High, VSR status indicator ticked, "Status: Inactive"; RTX HDR Off, peak brightness 800 (of 1000), middle grey 50, contrast 0, saturation 0, HDR status indicator ticked, "Status: Inactive". All match the probe below. Note: the NVIDIA app shows Quality Auto while `0x317` = 0, so it keeps the quality to turn on with somewhere else.
- [x] **0.3 No backup yet.** `reg query HKCU\Software\RtxVideoTray` shows no `OriginalSettings` value (checked 2026-12-06: none). If one exists, record its date: the restore test then restores that older snapshot, not this baseline. Result: **pass**, no backup.
- [x] **0.4 Build and start.** `dotnet build -c Release`, then start `src\RtxVideoTray\bin\Release\net10.0-windows\win-x64\RtxVideoTray.exe`. Expected: no compatibility prompt (tested `NvCpl.dll`), tray icon shows the baseline state, log in `%LOCALAPPDATA%\RtxVideoTray` has the startup lines (versions, hash, GPU, compatibility result). Result: **pass after a fix.** No compatibility prompt, icon, tooltip and flyout match the baseline, startup lines logged. But 30 s after start the first automatic update check crashed with an unexpected-error dialog (the app kept running): `NullReferenceException` in the `UpdateCheck` static constructor, because `Http = CreateClient()` was declared before `Current`, which `CreateClient` reads. Every later use of `UpdateCheck` would have thrown too. Fixed by declaring `Current` first; after a rebuild the check ran at 30 s with no error (GitHub 404, no release yet; `LastUpdateCheck` written, nothing logged).

Baseline probe output (2026-12-06):

```
0x315 rc=0 [1, 0, 0, 0, 0]
0x316 rc=0 [0]
0x317 rc=0 [0]
0x318 rc=0 [1, 0, 0, 0, 800, 50, 100, 100, 1000, 400, 0, 0]
0x319 rc=0 [0]
0x32f rc=0 [2]
0x330 rc=0 [257]
```

## Part 1. NVIDIA app → RtxVideoTray (reads)

The user changes each setting **in the NVIDIA app** with the settings flyout open. Expected each time: the flyout, the tray menu and the tooltip follow within one poll; probe shows the listed value. This confirms each setting's name-to-ID mapping.

- [ ] **1.1 VSR off.** probe: `0x317` = 0, `0x315[1]` = 0. Flyout toggle off, status "Off". Result:
- [ ] **1.2 VSR on, Auto.** `0x317` = 5. Flyout toggle on, "Auto" selected. Result:
- [ ] **1.3 VSR quality 1, 2, 3, 4.** `0x317` = 1, 2, 3, 4 in turn; flyout selects the same button and names it (Very low, Low, Medium, High). Result:
- [ ] **1.4 VSR "Show status indicator" off and on.** `0x330` bit `0x100` follows; no other bit of `0x330` changes. Flyout checkbox follows. Result:
- [ ] **1.5 RTX HDR off and on** (Windows HDR on). `0x318[1]` = 0 / 1; dwords 4–7 unchanged. Result:
- [ ] **1.6 Peak brightness** at its min and max. `0x318[4]` follows; the slider range matches `0x318[9]`–`0x318[8]`. Result:
- [ ] **1.7 Middle grey** at 10, 100 and a middle value. `0x318[5]` follows. Result:
- [ ] **1.8 Contrast** at −100, 0, 100. `0x318[6]` = shown value + 100. Result:
- [ ] **1.9 Saturation** at −100, 0, 100. `0x318[7]` = shown value + 100. Result:
- [ ] **1.10 HDR "Show status indicator" off and on.** `0x330` bit `0x001` follows; no other bit changes. Result:
- [ ] **1.11 GPU priority** (seen on the NVIDIA app's VSR panel, 2026-12-06; was High with `0x32F` = 2). Set Low, Medium, High: does `0x32F` read 0, 1, 2? This would replace the inferred "GPU utilization" name in `docs/NVCPL-API.md`. Note whether RtxVideoTray should show or carry this setting. Result:
- [ ] **1.12 Other NVIDIA app video options.** If the NVIDIA app shows "disable on game launch" (or similar) options, toggle each while `research\probes\watch_flags.py` runs and record which `0x330` bit changes. Result:

Leave the settings at the baseline values from 0.2 before part 2.

## Part 2. RtxVideoTray flyout → NVIDIA app (writes)

**Changes live settings.** Each control in the settings flyout. Expected each time: the NVIDIA app agrees, probe reads it back, the log has the write with before and after values and return codes, and nothing else in probe changes.

- [ ] **2.1 First write makes the backup.** Make any change (2.2 will do). Expected: `HKCU\Software\RtxVideoTray` now has `OriginalSettings` holding the baseline values from 0.2, plus `OriginalSettingsSavedAt`. Result:
- [ ] **2.2 VSR toggle off and on.** `0x317` = 0, then back to the quality it had. Result:
- [ ] **2.3 VSR quality buttons** Auto, 1, 2, 3, 4. `0x317` = 5, 1, 2, 3, 4; NVIDIA app agrees each time. Result:
- [ ] **2.4 Quality while VSR is off.** Turn VSR off, click quality 2, turn VSR on. Expected: no write while off (log); VSR comes on at quality 2. Result:
- [ ] **2.5 VSR status indicator checkbox** off and on. Only bit `0x100` of `0x330` changes; with a video playing (part 5) the overlay appears and disappears. Result:
- [ ] **2.6 HDR toggle** off and on. `0x318[1]` follows; dwords 4–7 unchanged. Result:
- [ ] **2.7 Peak brightness slider** at min, max and one middle value. `0x318[4]` follows; dwords 5–7 unchanged. Result:
- [ ] **2.8 Middle grey slider** at 10, 100, 50. `0x318[5]`. Result:
- [ ] **2.9 Contrast slider** at −100, 0, 100. `0x318[6]` = value + 100. Result:
- [ ] **2.10 Saturation slider** at −100, 0, 100. `0x318[7]` = value + 100. Result:
- [ ] **2.11 HDR status indicator checkbox** off and on. Only bit `0x001` of `0x330` changes. Result:
- [ ] **2.12 Slider bytes match the NVIDIA app's.** Frida capture of one HDR slider change made in the NVIDIA app, compared with what `SetHdrLevels` sends for the same value (see `docs/REVERSE-ENGINEERING.md`). Result:

## Part 3. Tray menu and icon

- [ ] **3.1 Menu VSR toggle** off and on. `0x317` follows; turning it on restores the last quality (set quality 3 in the flyout first, then toggle from the menu). Result:
- [ ] **3.2 Menu HDR toggle** off and on. `0x318[1]` follows; dwords 4–7 unchanged. Result:
- [ ] **3.3 Icon and tooltip** for all four combinations of VSR and HDR on/off: the icon matches, and the tooltip names both states and the quality. Result:
- [ ] **3.4 Remembered quality after restart.** Set quality 2, turn VSR off from the menu, exit, start again, turn VSR on from the menu. Record which quality comes back (in-memory only, so probably Auto: decide whether that is acceptable). Result:
- [ ] **3.5 Poll doesn't undo an edit.** Hold a slider mid-drag for more than 3 s, then release; click a toggle and the quality buttons quickly in a row. Expected: no control jumps back. Result:

## Part 4. Active status (planned feature, TODO "Planned features")

Needs a ≥720p video full screen in Edge (see the test video in the session table).

- [ ] **4.1 NVIDIA app status text.** Seen so far (2026-12-06): "Status: Inactive" for both features while off. Screenshot the NVIDIA app's status text for VSR and RTX HDR in each state: off; on, no video; on and processing. Record the exact strings here. Result:
- [ ] **4.2 VSR active.** VSR on (Auto), video playing: `0x316` nonzero, `0x315[2]` the same value, the NVIDIA app says active; flyout "Status: Active (…)", menu and tooltip "– active". Pause or close the video: all return to inactive within one poll. Result:
- [ ] **4.3 `0x316` vs quality.** While playing, set quality 1, 2, 3, 4: does `0x316` equal the quality set? (Settles the inferred "level in use".) Result:
- [ ] **4.4 HDR active.** RTX HDR on, VSR off, video playing: record `0x319`, the NVIDIA app's text and the flyout's. Then both on: do both read active? Result:
- [ ] **4.5 Status overlays.** With the video playing, each "Show status indicator" checkbox in the flyout makes its overlay appear and disappear. Result:

## Part 5. Causal test (TODO section 1, step f)

**Changes live settings** (restored at the end). Exit RtxVideoTray first, then with the ≥720p video still playing full screen:

- [ ] **5.1 Scripted.** `python research\probes\write_test.py --yes`. Expected: after every write, readback matches and VSR engages again (`0x316` nonzero); starting values written back at the end. Keep the `write_test_<time>.jsonl` path here. Result:
- [ ] **5.2 From the app.** Start RtxVideoTray and repeat a short version by hand: VSR off/on, one quality change, HDR off/on, one slider, both indicator boxes; check VSR still engages after each. Result:
- [ ] **5.3 Record** the outcome in `TODO.md` section 1 and `CHANGELOG.md`. Result:

## Part 6. Restore original settings

- [ ] **6.1 "No" changes nothing.** Change some settings, then "Restore original settings…" and answer No. probe unchanged. Result:
- [ ] **6.2 "Yes" restores.** Same, answer Yes. probe and the NVIDIA app match the baseline from 0.2 (VSR value, `0x318` dwords 1 and 4–7, both `0x330` indicator bits). Result:
- [ ] **6.3 Backup kept.** The backup is not overwritten by later writes (`OriginalSettingsSavedAt` unchanged). Result:

## Part 7. App features

- [ ] **7.1 Refresh.** Change a setting in the NVIDIA app, then use Refresh straight away: the menu shows it without waiting for the poll. Result:
- [ ] **7.2 Start with Windows** on: Run-key entry `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` points at the exe; sign out and in: the app starts. Off: the entry is gone. Result:
- [ ] **7.3 Single instance.** Start the exe a second time: no second icon. Result:
- [ ] **7.4 Exit.** Exit quits, the icon goes away, the log shows no writes during exit, probe unchanged. Result:
- [ ] **7.5 Copy diagnostics.** Paste it here (or in a scratch file): every field filled in, the current setting values match probe, the log tail is present, and no user-profile path appears. Result:
- [ ] **7.6 Check for updates, no release.** Until the repository is public with a release, the API returns 404: record what the app shows. When a release exists: balloon "You have the latest version". Result:
- [ ] **7.7 Check for updates, newer release.** Build with a lower `<Version>` (needs a published release): the release page opens. Result:
- [ ] **7.8 Check for updates, offline.** Network off: balloon, then the Releases page opens. Result:
- [ ] **7.9 Automatic check.** Note 2026-12-06: a check that finds no release (404) writes `LastUpdateCheck` but logs nothing, so "one request in the log" can't be seen that way; check `LastUpdateCheck` in the registry instead, or decide whether to log every check. About 30 s after start: at most one request in the log per day. A newer release shows one balloon (not again after a restart) and the "Update available" menu item; clicking the balloon opens the release page. Unticking "Check for updates automatically" stops requests. Offline: one warning in the log, not one per hour. Result:

## Part 8. Failure paths

- [ ] **8.1 Windows HDR off.** Turn HDR off in Windows display settings. Expected: flyout warning "HDR is off. Turn it on in Windows display settings."; probe `0x318[2]` = 2 (confirms the inferred error code). Turn Windows HDR back on. Result:
- [ ] **8.2 Untested `NvCpl.dll`.** Needs a debug-only way to fake an untested hash (to be added before this test). Prompt shown; "No" keeps writes blocked; "Yes" allows them and is remembered for that hash only; with a newer release published, the dialog mentions it. Result:
- [ ] **8.3 Self-test failure.** Needs a debug-only way to fake a bad readback. Writes blocked, no way to override. Result:
- [ ] **8.4 Read error.** Needs a debug-only way to point at a missing `NvCpl.dll`. Error item shown in the menu, no write attempted. Result:
- [ ] **8.5 Unexpected-error dialog.** Partly seen 2026-12-06 (the update-check crash in 0.4): the dialog appeared, the app kept running, and the log had the full stack trace. Needs a debug-only way to throw from the poll. The dialog appears once, not once per poll; the log has the stack trace. Result:
- [ ] **8.6 Driver updated while running.** At the next driver update, leave the app running: the compatibility check runs again. Result:
- [ ] **8.7 NVIDIA app closed.** Quit the NVIDIA app (only the service left): reads work; try one write and record what happens. Result:

## Part 9. Remaining inferred API facts

- [ ] **9.1 `SetSetting` stages until `Execute`.** Needs a one-off script: set `0x317` without Execute, read back, then Execute and read back. **Changes live settings.** Result:
- [ ] **9.2 `0x318` dword 3.** Watch it across parts 4 and 8; record any nonzero value. Result:
- [ ] **9.3 `0x32F`.** Watch it across parts 2–5; record its values and what was happening. Result:
- [ ] **9.4 Global target.** With a second display (if one is available): does the all-zero target apply to both? Otherwise n/a. Result:
- [ ] **9.5 Surround** (`0x318[2]` = 3): n/a unless a Surround setup is available. Result:

---

## Afterwards

- Update `docs/NVCPL-API.md` (observed or corrected), `TODO.md` (tick section 3 and step f), `CHANGELOG.md`, and the README's known limitations for anything learned.
- Check the settings are back at the baseline from 0.2.
