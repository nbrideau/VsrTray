# Hardware test plan

A walkthrough of every setting and feature, done together at the machine: the user does the clicking (the NVIDIA app, VSR Tray, the browser) and reports what the NVIDIA app shows; Claude reads the settings with `research/probes/probe.py` and records the results here. This plan covers release blocker section 3 in `TODO.md` and the causal test of section 1 (step f). The input-resolution sweep is section 2 of `TODO.md` and is not repeated here.

Work through the parts in order: each part sets up the next. Stop at the first result that doesn't match and find out why before going on.

## Resume here

Paused 2026-12-06 after parts 8 and 9 (third session of the day). Settings left at the baseline: VSR off, RTX HDR off, peak brightness 800, middle grey 50, contrast 0, saturation 0, both status indicators on, GPU priority High. Automatic update check: turned off by an accidental click at 12:46:45 (just before part 5); a re-tick at the end of the session did not reach the app (no log line, registry still 0). Check it is ticked before 7.9. The backup (`OriginalSettings`, 2026-12-06 10:32) holds the baseline.

Done: parts 0–6, 7.1–7.7, 8.1–8.5, 8.7, 8.8, 9.1–9.3 and 9.5 (n/a). Open: 2.12 (Frida, deferred), 7.8–7.9 (need going offline, or a day of running), 8.6 (next driver update) and 9.4 (deferred: multi-monitor).

To resume:

1. Run probe and compare with the line above. If the TV's settings changed the peak brightness range (`0x318[8]`), note it.
2. Build and start VSR Tray.
3. Start `python -u research\probes\watch_flags.py` in the background: it logs every change to the settings, `0x318` included.
4. Nothing left that can run now: 7.8–7.9 and 8.6 wait on outside events (going offline, a day of running, the next driver update), 9.4 on a second display, 2.12 on Frida. The Debug build's failure switches are in `src/VsrTray/DebugSwitches.cs` if part 8 needs a rerun.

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
| VSR Tray build (commit) | `374065f` |
| Test video (URL, ≥720p available) | |

---

## Part 0. Setup and baseline (read only)

- [x] **0.1 Versions.** Fill in the session table. VSR Tray "Copy diagnostics" gives most of it, or probe plus `nvidia-smi`. Result: **pass**, tested build.
- [x] **0.2 Baseline.** With VSR Tray not running, run probe and save the output below. Write down what the NVIDIA app shows for every video setting: VSR on/off and quality, both "Show status indicator" boxes, RTX HDR on/off, peak brightness, middle grey, contrast, saturation. This is what "Restore original settings" must bring back in part 6. Result: **pass**. NVIDIA app: VSR Off, Quality Auto, GPU priority High, VSR status indicator ticked, "Status: Inactive"; RTX HDR Off, peak brightness 800 (of 1000), middle grey 50, contrast 0, saturation 0, HDR status indicator ticked, "Status: Inactive". All match the probe below. Note: the NVIDIA app shows Quality Auto while `0x317` = 0, so it keeps the quality to turn on with somewhere else.
- [x] **0.3 No backup yet.** `reg query HKCU\Software\VsrTray` shows no `OriginalSettings` value (checked 2026-12-06: none). If one exists, record its date: the restore test then restores that older snapshot, not this baseline. Result: **pass**, no backup.
- [x] **0.4 Build and start.** `dotnet build -c Release`, then start `src\VsrTray\bin\Release\net10.0-windows\win-x64\VsrTray.exe`. Expected: no compatibility prompt (tested `NvCpl.dll`), tray icon shows the baseline state, log in `%LOCALAPPDATA%\VsrTray` has the startup lines (versions, hash, GPU, compatibility result). Result: **pass after a fix.** No compatibility prompt, icon, tooltip and flyout match the baseline, startup lines logged. But 30 s after start the first automatic update check crashed with an unexpected-error dialog (the app kept running): `NullReferenceException` in the `UpdateCheck` static constructor, because `Http = CreateClient()` was declared before `Current`, which `CreateClient` reads. Every later use of `UpdateCheck` would have thrown too. Fixed by declaring `Current` first; after a rebuild the check ran at 30 s with no error (GitHub 404, no release yet; `LastUpdateCheck` written, nothing logged).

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

## Part 1. NVIDIA app → VSR Tray (reads)

The user changes each setting **in the NVIDIA app** with the settings flyout open. Expected each time: the flyout, the tray menu and the tooltip follow within one poll; probe shows the listed value. This confirms each setting's name-to-ID mapping.

- [x] **1.1 VSR off.** probe: `0x317` = 0, `0x315[1]` = 0. Flyout toggle off, status "Off". Result: **pass** 2026-12-06: `0x317` 5 → 0, `0x315[1]` = 0; flyout followed.
- [x] **1.2 VSR on, Auto.** `0x317` = 5. Flyout toggle on, "Auto" selected. Result: **pass** 2026-12-06: `0x317` = 5, `0x315[1]` = 5, nothing else changed, no writes in the log; flyout toggle on, Auto selected.
- [x] **1.3 VSR quality 1, 2, 3, 4.** `0x317` = 1, 2, 3, 4 in turn; flyout selects the same button and names it (Very low, Low, Medium, High). Result: **pass** 2026-12-06: `watch_flags.py` saw `0x317` = 1, 2, 1, 2, 3, 4, 1, 5 as the user moved between them; the flyout matched each.
- [x] **1.4 VSR "Show status indicator" off and on.** `0x330` bit `0x100` follows; no other bit of `0x330` changes. Flyout checkbox follows. Result: **pass** 2026-12-06: `0x330` 0x101 → 0x001 → 0x101; only bit `0x100` changed; flyout checkbox followed.
- [x] **1.5 RTX HDR off and on** (Windows HDR on). `0x318[1]` = 0 / 1; dwords 4–7 unchanged. Result: **pass** 2026-12-06: `0x318[1]` 0 → 1 → 0; dwords 4–7 unchanged by the toggle; flyout followed.
- [x] **1.6 Peak brightness** at its min and max. `0x318[4]` follows; the slider range matches `0x318[9]`–`0x318[8]`. Result: **pass**: `0x318[4]` = 400 and 1000, the same as `[9]` and `[8]`; flyout followed.
- [x] **1.7 Middle grey** at 10, 100 and a middle value. `0x318[5]` follows. Result: **pass**: `0x318[5]` = 10, 100, 50.
- [x] **1.8 Contrast** at −100, 0, 100. `0x318[6]` = shown value + 100. Result: **pass**: `0x318[6]` = 200 at +100 and 0 at −100. Dragging back to 0 wrote the passing values (36, 102, 110, 105, 101, 99, 100): the NVIDIA app applies HDR slider changes while dragging, not only on release.
- [x] **1.9 Saturation** at −100, 0, 100. `0x318[7]` = shown value + 100. Result: **pass**: `0x318[7]` = 0, 200, 100.
- [x] **1.10 HDR "Show status indicator" off and on.** `0x330` bit `0x001` follows; no other bit changes. Result: **pass**: `0x330` 0x101 → 0x100 → 0x101; only bit `0x001` changed.
- [x] **1.11 GPU priority** (seen on the NVIDIA app's VSR panel, 2026-12-06; was High with `0x32F` = 2). Set Low, Medium, High: does `0x32F` read 0, 1, 2? This would replace the inferred "GPU utilization" name in `docs/NVCPL-API.md`. Note whether VSR Tray should show or carry this setting. Result: **pass** 2026-12-06: Low = 0, Medium = 1, High = 2 (**observed**; `docs/NVCPL-API.md` updated). Turning VSR off left it unchanged. VSR Tray doesn't show it and never writes it; whether it should is an open question.
- [x] **1.12 Other NVIDIA app video options.** If the NVIDIA app shows "disable on game launch" (or similar) options, toggle each while `research\probes\watch_flags.py` runs and record which `0x330` bit changes. Result: **n/a** 2026-12-06: the NVIDIA app's Video page shows no other options (no "disable on game launch") in 11.0.9.585.

Leave the settings at the baseline values from 0.2 before part 2.

## Part 2. VSR Tray flyout → NVIDIA app (writes)

**Changes live settings.** Each control in the settings flyout. Expected each time: the NVIDIA app agrees, probe reads it back, the log has the write with before and after values and return codes, and nothing else in probe changes.

- [x] **2.1 First write makes the backup.** Make any change (2.2 will do). Expected: `HKCU\Software\VsrTray` now has `OriginalSettings` holding the baseline values from 0.2, plus `OriginalSettingsSavedAt`. Result: **pass** 2026-12-06 10:32: `OriginalSettings` = VSR 0, VSR indicator on, HDR off, 800/50/0/0, HDR indicator on (the baseline exactly), saved in the same millisecond as the first write and before it. GPU priority (`0x32F`) is not in the backup; VSR Tray never writes it.
- [x] **2.2 VSR toggle off and on.** `0x317` = 0, then back to the quality it had. Result: **pass**: `Set 0x317: [5] -> [0]`, then `[0] -> [5]`, rc=0 and Execute rc=0 each; the NVIDIA app agreed.
- [x] **2.3 VSR quality buttons** Auto, 1, 2, 3, 4. `0x317` = 5, 1, 2, 3, 4; NVIDIA app agrees each time. Result: **pass**: `0x317` = 1, 2, 3, 4, 5, one write each; the NVIDIA app agreed.
- [x] **2.4 Quality while VSR is off.** Turn VSR off, click quality 2, turn VSR on. Expected: no write while off (log); VSR comes on at quality 2. Result: **n/a**: the quality buttons are disabled while VSR is off (like the NVIDIA app), so nothing can be clicked and nothing was written. Consequence: the "remembered for the next time VSR is turned on" branch of `TrayApp.SetVsrQualityAsync` is unreachable from the UI; look at it in the code review (section 5).
- [x] **2.5 VSR status indicator checkbox** off and on. Only bit `0x100` of `0x330` changes; with a video playing (part 5) the overlay appears and disappears. Result: **pass** for the bits: `Set 0x330: [257] -> [1]`, then `[1] -> [257]`; the NVIDIA app agreed. The overlay part is test 4.5.
- [x] **2.6 HDR toggle** off and on. `0x318[1]` follows; dwords 4–7 unchanged. Result: **pass** 2026-12-06: `0x318[1]` 0 → 1 (and → 0 at the end), dwords 4–7 carried over; the NVIDIA app agreed.
- [x] **2.7 Peak brightness slider** at min, max and one middle value. `0x318[4]` follows; dwords 5–7 unchanged. Result: **pass**: 400, 1000, 699, each one write on release, dwords 5–7 carried over.
- [x] **2.8 Middle grey slider** at 10, 100, 50. `0x318[5]`. Result: **pass**: 10, 100, 50.
- [x] **2.9 Contrast slider** at −100, 0, 100. `0x318[6]` = value + 100. Result: **pass**: `0x318[6]` = 0, 200, 100.
- [x] **2.10 Saturation slider** at −100, 0, 100. `0x318[7]` = value + 100. Result: **pass**: `0x318[7]` = 0, 200, 100.
- [x] **2.11 HDR status indicator checkbox** off and on. Only bit `0x001` of `0x330` changes. Result: **pass**: `Set 0x330: [257] -> [256]`, then `[256] -> [257]`. Every `0x318` write sent dwords 0, 8 and 9 as 0, as the NVIDIA app does. Peak brightness was left at 801 (800 exactly is hard to hit by dragging); 6.2 restores 800. The sliders also take Left/Right (±1), PageUp/PageDown and Home/End once clicked; try the keyboard in 3.5.
- [ ] **2.12 Slider bytes match the NVIDIA app's.** Frida capture of one HDR slider change made in the NVIDIA app, compared with what `SetHdrLevels` sends for the same value (see `docs/REVERSE-ENGINEERING.md`). Result:

## Part 3. Tray menu and icon

- [x] **3.1 Menu VSR toggle** off and on. `0x317` follows; turning it on restores the last quality (set quality 3 in the flyout first, then toggle from the menu). Result: **pass** 2026-12-06: with quality 3 set in the flyout, the menu toggle wrote `[3] -> [0]` and `[0] -> [3]` (twice).
- [x] **3.2 Menu HDR toggle** off and on. `0x318[1]` follows; dwords 4–7 unchanged. Result: **pass** 2026-12-06: `0x318[1]` on and off from the menu, dwords 4–7 carried over.
- [x] **3.3 Icon and tooltip** for all four combinations of VSR and HDR on/off: the icon matches, and the tooltip names both states and the quality. Result: **pass**: all four combinations seen (10:46–10:49); the user saw the icon, tooltip, flyout and NVIDIA app agree each time.
- [x] **3.4 Remembered quality after restart.** Set quality 2, turn VSR off from the menu, exit, start again, turn VSR on from the menu. Record which quality comes back (in-memory only, so probably Auto: decide whether that is acceptable). Result: Seen 2026-12-06: after a restart, VSR came back at Auto (not 3, the last quality used). Behaves as designed (in memory only); The user decided it should be kept: now saved as `VsrQuality` in `HKCU\Software\VsrTray`, also when the quality is chosen in the NVIDIA app. **Retest:** set quality 3, turn VSR off, exit, start, turn VSR on from the menu: expect 3. Also check a quality picked in the NVIDIA app is kept. **Retest 2026-12-06: pass**: quality 3 set in the flyout, VSR off, exit: `VsrQuality` = 3; after a restart the menu turned VSR on at 3 (`0x317` [0] -> [3]). Then quality 1 picked in the NVIDIA app and VSR turned off there: the poll saved `VsrQuality` = 1; after a restart VSR came on at 1.
- [x] **3.5 Poll doesn't undo an edit.** Hold a slider mid-drag for more than 3 s, then release; click a toggle and the quality buttons quickly in a row. Expected: no control jumps back. Result: Slider part **pass** 2026-12-06: peak brightness held mid-drag for more than 3 s with no jump; one write per release; keyboard worked (Home 400, End 1000, PageUp/PageDown, arrow keys ±1). Peak brightness ended at 800 (the baseline). Quick clicks **pass** on the second try (the first left VSR off, so the quality buttons were disabled): quality 2, 4, Auto, 3 clicked fast gave one write each in order (`0x317` 1 → 2 → 4 → 5 → 3, 12:29:17–12:29:20), and the flyout ended on 3. A fast VSR toggle (on, then off 0.4 s later, 12:27:56) also wrote once each. Nothing jumped back.

## Part 4. Active status (planned feature, TODO "Planned features")

Needs a ≥720p video full screen in **Firefox** (see the test video in the session table). The user's decision (2026-12-06): test in Firefox only, the browser they use; VSR already engaged in Edge on 2026-12-02 (TODO section 1a), and what works in Firefox is taken to work in Edge. Firefox needs version 130+ and hardware video decoding: if VSR never engages, check `about:support` ("HARDWARE_VIDEO_DECODING") before suspecting the app.

- [x] **4.1 NVIDIA app status text.** Seen so far (2026-12-06): "Status: Inactive" for both features while off. Screenshot the NVIDIA app's status text for VSR and RTX HDR in each state: off; on, no video; on and processing. Record the exact strings here. Result: **pass** 2026-12-06 (VSR only): the NVIDIA app showed "Status: Inactive" with VSR on and no video, and "Status: Active" while a 1080p video played in Firefox, full screen and windowed; the flyout, menu and tooltip agreed each time. RTX HDR states: see 4.4.
- [x] **4.2 VSR active.** VSR on (Auto), video playing: `0x316` nonzero, `0x315[2]` the same value, the NVIDIA app says active; flyout "Status: Active (…)", menu and tooltip "– active". Pause or close the video: all return to inactive within one poll. Result: **pass** 2026-12-06: Firefox, 1080p, full screen and windowed, quality 3. `0x316` went 0 → 3 when playing and back to 0 within seconds of pausing (three rounds, 12:32:14–12:33:14); all three status locations followed. Windowed playback also engaged VSR (TODO section 1 asked about this for Edge).
- [x] **4.3 `0x316` vs quality.** While playing, set quality 1, 2, 3, 4: does `0x316` equal the quality set? (Settles the inferred "level in use".) Result: **pass** 2026-12-06, settled: `0x316` is the level in use. Firefox, 1080p, quality set from the flyout while playing: `0x316` followed each change within a second (1 → 1, 2 → 2, 4 → 4, 3 → 3); under Auto it read 4, the level Auto picked (the same as the 720p Edge run on 2026-12-02). `docs/NVCPL-API.md` updated to observed.
- [x] **4.4 HDR active.** RTX HDR on, VSR off, video playing: record `0x319`, the NVIDIA app's text and the flyout's. Then both on: do both read active? Result: **pass** 2026-12-06: RTX HDR on, VSR off, 1080p in Firefox: `0x319` = 1 (and `0x318[3]` = 1) from the moment RTX HDR was turned on with the video on screen, 0 when turned off; with no video (10:27 this morning) it stayed 0. The NVIDIA app's text, the flyout, menu and tooltip agreed. Both on (12:43:02–12:43:15): `0x316` = 3 and `0x319` = 1 together, both shown active. VSR did not engage in a tiny Firefox window (nothing to upscale when the output is small); it did at larger sizes.
- [x] **4.5 Status overlays.** With the video playing, each "Show status indicator" checkbox in the flyout makes its overlay appear and disappear. Result: VSR overlay **pass** 2026-12-06: with the video playing, unticking the flyout's VSR box (`0x330` 257 → 1) hid the overlay and ticking it (→ 257) brought it back. HDR overlay **pass** too: unticking the HDR box (`0x330` 257 → 256) hid it, ticking it brought it back (12:42:04–12:42:08).

## Part 5. Causal test (TODO section 1, step f)

**Changes live settings** (restored at the end). Exit VSR Tray first, then with the ≥720p video still playing full screen:

- [x] **5.1 Scripted.** `python research\probes\write_test.py --yes`. Expected: after every write, readback matches and VSR engages again (`0x316` nonzero); starting values written back at the end. Keep the `write_test_<time>.jsonl` path here. Result: **pass** 2026-12-06 12:47, 1080p in Firefox: 18 of 18 steps passed, every readback matched, each indicator write changed only its own bit, HDR writes kept the sliders, and the starting settings were written back ("restored: yes"). Log: `research/captures/write_test_20261206_124741.jsonl` (local only: `.gitignore` excludes `write_test_*.jsonl`). Limit: after most writes the script read `0x316` straight away and found it still nonzero ("seconds": 0.0), so it shows VSR kept processing, not that it re-engaged; `0x316` still read 4 after quality 1–3 were written, because it lags the change by up to a second (4.3 showed it follows). The VSR-off step does show the drop to 0 and the re-engagement (0.5 s each).
- [x] **5.2 From the app.** Start VSR Tray and repeat a short version by hand: VSR off/on, one quality change, HDR off/on, one slider, both indicator boxes; check VSR still engages after each. Result: **pass** 2026-12-06 12:49, 1080p in Firefox: VSR on/off/on from the flyout, quality 2, then off/on from the menu (came back at 2), RTX HDR on, peak brightness slider moved (728, 1000), both indicator bits off and on. `0x316` was nonzero (3, then 2, matching the quality) every time VSR was on, and dropped to 0 only when VSR was off. RTX HDR was left on at peak 1000 for part 6.
- [x] **5.3 Record** the outcome in `TODO.md` section 1 and `CHANGELOG.md`. Result: **done**: `TODO.md` section 1 step f and `CHANGELOG.md` updated.

## Part 6. Restore original settings

- [x] **6.1 "No" changes nothing.** Change some settings, then "Restore original settings…" and answer No. probe unchanged. Result: **pass** 2026-12-06: starting from VSR 2, RTX HDR on at peak 1000; after "No" the watcher saw no change (12:50:15–12:51:12).
- [x] **6.2 "Yes" restores.** Same, answer Yes. probe and the NVIDIA app match the baseline from 0.2 (VSR value, `0x318` dwords 1 and 4–7, both `0x330` indicator bits). Result: **pass**: at 12:51:12 `0x317` → 0 and `0x318` → `[1, 0, 0, 0, 800, 50, 100, 100, …]`, `0x330` stayed 257; probe matches the 0.2 baseline exactly (peak back to 800). The NVIDIA app agreed.
- [x] **6.3 Backup kept.** The backup is not overwritten by later writes (`OriginalSettingsSavedAt` unchanged). Result: **pass**: `OriginalSettingsSavedAt` still 2026-12-06 10:32 after dozens of writes from the app.

## Part 7. App features

- [x] **7.1 Refresh.** Change a setting in the NVIDIA app, then use Refresh straight away: the menu shows it without waiting for the poll. Result: **pass** 2026-12-06 (the user's report): VSR turned on in the NVIDIA app at 12:52:45 showed in the menu straight after Refresh.
- [x] **7.2 Start with Windows** on: Run-key entry `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` points at the exe; sign out and in: the app starts. Off: the entry is gone. Result: **pass** for on and off: ticking it wrote the Run value `VsrTray` = the quoted exe path and logged "Start with Windows: on"; unticking removed the value ("off"). Not done: signing out and in to see it start.
- [x] **7.3 Single instance.** Start the exe a second time: no second icon. Result: **pass**: a second start left one process and one icon.
- [x] **7.4 Exit.** Exit quits, the icon goes away, the log shows no writes during exit, probe unchanged. Result: **pass** 2026-12-06 (an accidental Exit during part 3): `NvCplApiClose`, then "VSR Tray exited", no writes after the last click; probe unchanged.
- [x] **7.5 Copy diagnostics.** Paste it here (or in a scratch file): every field filled in, the current setting values match probe, the log tail is present, and no user-profile path appears. Result: **pass** (12:54:42): every field filled in (version with commit, Windows, .NET, GPU, driver, NVIDIA app, `NvCpl.dll` path and hash, compatibility, backup, update-check state); the raw settings matched probe and the watcher (VSR at Auto then); the log tail was present; the log path is written as `%LOCALAPPDATA%`, and no user-profile path appears. Note: the version shows the last commit (`01922eb`) even though the build had uncommitted changes; consider marking a dirty build.
- [x] **7.6 Check for updates, no release.** Until the repository is public with a release, the API returns 404: record what the app shows. When a release exists: balloon "You have the latest version". Result: Seen 2026-12-06 12:55: the manual check reached GitHub (404, `LastUpdateCheck` updated to 16:55 UTC, `LatestReleaseTag` empty); the user reported it behaved as expected (the exact text shown was not recorded). Final check when a release exists. **Pass** 2026-12-12: the v0.3.1 release exe, checking against the published v0.3.1, said it was up to date (user report, smoke test).
- [x] **7.7 Check for updates, newer release.** Build with a lower `<Version>` (needs a published release): the release page opens. Result: **pass** 2026-12-12: no special build needed; with v0.3.1 published, the user ran "Check for updates" in the released 0.3.0 and it opened the v0.3.1 release page.
- [ ] **7.8 Check for updates, offline.** Network off: balloon, then the Releases page opens. Result:
- [ ] **7.9 Automatic check.** Note 2026-12-06: a check that finds no release (404) writes `LastUpdateCheck` but logs nothing, so "one request in the log" can't be seen that way; check `LastUpdateCheck` in the registry instead, or decide whether to log every check. About 30 s after start: at most one request in the log per day. A newer release shows one balloon (not again after a restart) and the "Update available" menu item; clicking the balloon opens the release page. Unticking "Check for updates automatically" stops requests. Offline: one warning in the log, not one per hour. Result:

## Part 8. Failure paths

- [x] **8.1 Windows HDR off.** Turn HDR off in Windows display settings. Expected: flyout warning "HDR is off. Turn it on in Windows display settings."; probe `0x318[2]` = 2 (confirms the inferred error code). Turn Windows HDR back on. Result: **pass** 2026-12-06: warning shown while Windows HDR was off and gone after it was back on; watcher: `0x318[2]` 0 → 2 at 13:20:26, back to 0 at 13:21:24. `0x318[8]` (peak max) also dropped 1000 → 800 while Windows HDR was off, and went back to 1000.
- [x] **8.2 Untested `NvCpl.dll`.** Debug build with `--fake-untested`. Prompt shown; "No" keeps writes blocked; "Yes" allows them and is remembered for that hash only; with a newer release published, the dialog mentions it. Result: **pass** 2026-12-06 (`--fake-untested`, three starts): A, dialog shown, "No" logged as "did not allow changes", no writes; B, dialog shown again (No is not remembered), "Yes" logged, then VSR 0 → 5 → 0 and RTX HDR on and off all rc=0, dwords 4–7 carried over; C, still Untested but no dialog, a VSR toggle went through. Watcher saw every write. Not testable yet: "for that hash only" (needs a second `NvCpl.dll` build) and the newer-release mention (nothing published). `AcceptedFingerprint` now holds the real, tested build: harmless.
- [x] **8.3 Self-test failure.** Debug build with `--fake-selftest-fail`. Writes blocked, no way to override. Result: **pass** 2026-12-06: "compatibility check failed" dialog shown (OK only); flyout and menu showed the real state; toggles did nothing; the menus compatibility item reopened the dialog. Log: "Compatibility: Failed ... self-test: Faked by the debug switch", no Set or Execute; watcher saw no change. No "Changes are disabled" balloon appeared (not investigated; the user is fine without it).
- [x] **8.4 Read error.** Debug build with `--nvcpl-dir` pointing at an empty folder. Error item shown in the menu, no write attempted. Result: **pass** 2026-12-06: "NvCpl.dll not found at ...\empty\NvCpl.dll" shown in the menu and the flyout; flyout controls inactive (tried); log: the switch line, then one "Reading the settings failed" warning, no Set or Execute; watcher saw no change. (The build was labelled `ab5ac19` though it held the uncommitted switches: same dirty-build gap as in 7.5.)
- [x] **8.5 Unexpected-error dialog.** Partly seen 2026-12-06 (the update-check crash in 0.4): the dialog appeared, the app kept running, and the log had the full stack trace. Debug build with `--throw-in-poll` (throws after every poll). The dialog appears once, not once per poll; the log has the stack trace. Result: **partial** 2026-12-06 (`--throw-in-poll`): one dialog at a time (none stacked while it was open), app kept running, log has the stack trace (`TrayApp.cs:141`), Exit worked with a dialog open. **Fails** "once, not once per poll": after each OK the next poll brought it back (6 dialogs, 13:35:31–13:36:10), and each repeat logs about 10 lines (a fault on every poll would add about 290,000 lines a day). Fixed the same day (user's decision): `Program.ReportCrash` shows each distinct error (type and message) once per run and logs repeats as one line; fatal errors always show. **Retest pass** 13:38: one dialog, none after OK; log has one full stack trace, then "repeat #2" to "#8" one line each. A fault on every poll still logs a line every 3 s (about 29,000 a day), down from about 290,000.
- [ ] **8.6 Driver updated while running.** At the next driver update, leave the app running: the compatibility check runs again. Result:
- [x] **8.7 NVIDIA app closed.** Quit the NVIDIA app (only the service left): reads work; try one write and record what happens. Result: **pass** 2026-12-06: with `NVIDIA App.exe` closed (restarted 13:23:12; the NVIDIA Overlay processes kept running), the flyout still read the state, and the HDR status indicator off and on wrote `0x330` 257 → 256 → 257 at 13:23:01 and 13:23:04, every call rc=0; the watcher saw both. VSR Tray doesn't need the NVIDIA app running.
- [x] **8.8 NVIDIA app updated while running.** Not planned in advance; seen at the NVIDIA app update to 11.0.9.603 on 2026-12-12, VSR Tray left running. Result: **observed** 2026-12-12: at 13:08:29 a read failed with NvCpl error 1 (`0x315`), then every 3 s poll failed with error 5 (`0x317`); the icon went red on both sides and stayed red until VSR Tray was restarted at 13:09:01. No write was attempted. The compatibility check did not run again, because it re-runs only on a driver change (`TrayApp.cs`) and the old `NvCpl.dll` stayed loaded. After the restart: "Untested", NVIDIA app 11.0.9.603, `NvCpl.dll` `dbc1c18a…`; the user allowed changes, and VSR off → Auto → off, RTX HDR on and off and peak brightness 800 → 1000 all gave rc=0 with dwords 4–7 carried over; `probe.py` read every setting with the old layout. Safe (fails closed), but it doesn't recover by itself; a README troubleshooting line now says to restart. Re-checking when the NVIDIA app version changes would be a new feature (not planned).

## Part 9. Remaining inferred API facts

- [x] **9.1 `SetSetting` stages until `Execute`.** Needs a one-off script: set `0x317` without Execute, read back, then Execute and read back. **Changes live settings.** Result: **done, staging not seen** 2026-12-06 (`research/probes/stage_test.py`, user said go; VSR off → Auto → off, no video playing): after SetSetting `0x317` = 5 with no Execute, the script's own read gave 5 (and `0x315[1]` = 5), and the watcher, in a separate process with its own session, saw 5 at 13:44:04, six seconds before Execute at 13:44:10. Execute changed nothing visible. Restored to 0 at 13:44:16, all rc=0. SetSetting takes effect for reads at once; whether VSR would engage on a playing video before Execute is untested. The library keeps calling Execute, as the NVIDIA app does.
- [x] **9.2 `0x318` dword 3.** Watch it across parts 4 and 8; record any nonzero value. Result: **done** 2026-12-06: 1 while RTX HDR processed video, else 0, always equal to `0x319` (part 4); stayed 0 through part 8. Recorded as observed in `NVCPL-API.md`.
- [x] **9.3 `0x32F`.** Watch it across parts 2–5; record its values and what was happening. Result: **done** 2026-12-06: identified as the VSR panel's GPU priority (0 Low, 1 Medium, 2 High; see part 1). Stayed 2 (High) through parts 2–8; VSR Tray never wrote it.
- [ ] **9.4 Global target.** With a second display (if one is available): does the all-zero target apply to both? Otherwise n/a. Result: deferred 2026-12-06 (multi-monitor tests set aside by the user for now).
- [x] **9.5 Surround** (`0x318[2]` = 3): n/a unless a Surround setup is available. Result: **n/a** 2026-12-06: no Surround setup; code 3 stays inferred.

---

## Afterwards

- Update `docs/NVCPL-API.md` (observed or corrected), `TODO.md` (tick section 3 and step f), `CHANGELOG.md`, and the README's known limitations for anything learned.
- Check the settings are back at the baseline from 0.2.
