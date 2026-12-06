# TODO

## Release blockers

Nothing goes public until all of these are done.

### 1. Prove RtxVideoTray did not break VSR

VSR did not engage on the dev machine (details under "Open questions"). If RtxVideoTray caused it, it doesn't ship.

What RtxVideoTray and the research scripts have ever written: `0x317` (VSR value), `0x318` (HDR, sliders carried over), and single bits of `0x330` (status indicators), each followed by the same `Execute` the NVIDIA app sends. All three are settings the NVIDIA app itself rewrites on every Apply. Nothing in the repo writes `0x32F`, the registry outside `HKCU\Software\RtxVideoTray` and the Run key, or any other ID.

Findings on 2026-12-02 (read-only):

- Firefox was the browser running. VSR in Firefox needs version 130+ and hardware video decoding; Chrome and Edge are the better-known test.
- RtxVideoTray was not running and is not in the Run key.
- `0x32F` still read 2. Nothing in the repo writes it, so something else set it.

Test plan, in order, each step done by the user (stop at the first one where VSR engages):

- [x] a. **VSR engages (2026-12-02, driver 32.0.16.2147 / 621.47, NVIDIA app 11.0.9.585, 3840×2160 display, Edge full screen, VSR turned on to Auto in the NVIDIA app, RtxVideoTray not running).** At 144p it stayed inactive: `0x316` = 0, GPU about 12 W. Switching the same video to 720p engaged it: indicator shown, `0x316` = 4, `0x315` dword 2 = 4, GPU 40% at about 44 W and 1500 MHz. Cause of the earlier failures: test videos below VSR's input range (NVIDIA documents 360p–1440p; the earlier test videos' resolutions weren't recorded). Steps b–e are not needed.
- [x] f. **Causal test, required even though step a fixed it:** with VSR engaging from the NVIDIA app, start RtxVideoTray, toggle VSR off and on and change the quality from the tray menu and the flyout, then check that VSR still engages. Then do the same for HDR on/off, the HDR sliders and both indicator checkboxes, and check VSR again after each. **Passed 2026-12-06** (test plan part 5, 1080p in Firefox): `write_test.py` 18/18, and the same writes by hand from the flyout and menu; VSR kept engaging after every write.
- [x] Record the result here and in `CHANGELOG.md`. If step f breaks VSR, find which write did it before anything else.

### 2. When VSR and RTX HDR engage: input resolution

On 2026-12-02 VSR stayed inactive with a 144p video and engaged with 720p. The real limits go in the README's known limitations, so measure them properly. The NVIDIA app turns the features on in parts A to D, so these runs test the driver, not RtxVideoTray; part D repeats a few runs with RtxVideoTray.

Setup for every run:

- Display 3840×2160. Note the driver and NVIDIA app versions at the start of the session.
- Use one test video that offers every quality from 144p to 2160p (a YouTube video is fine). Note its URL here so later runs use the same one.
- Edge, hardware acceleration on, full screen unless the run says otherwise. Note whether "Enhance videos in Microsoft Edge" is on, and keep it the same throughout.
- Leave the video at the chosen resolution for 15 s before reading, so the player has switched, and check the player still shows that resolution.
- Close other GPU-heavy apps first (`nvidia-smi` under about 10% before the video starts): heavy GPU load can stop VSR from engaging.
- Read with `research/probes/probe.py` (`0x316`, `0x315` dword 2, `0x319`) and `nvidia-smi --query-gpu=utilization.gpu,power.draw,clocks.gr --format=csv -l 1` (5 samples), and ask the user whether the indicator overlay shows.

Record every run in a table like this:

| Date | Feature | Input | Quality | Browser, window | Indicator | `0x316` / `0x319` | `0x315[2]` | GPU % / W / MHz during |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-12-02 | VSR | 144p | Auto | Edge, full screen | no | 0 | 0 | ~30 / 12 / 400 |
| 2026-12-02 | VSR | 720p | Auto | Edge, full screen | yes | 4 | 4 | 40 / 44 / 1500 |

A. VSR input-resolution sweep, quality Auto:

- [ ] 144p, 240p, 360p, 480p, 720p, 1080p, 1440p, 2160p. Expected from NVIDIA's documentation: engaged 360p–1440p, not below 360p, and nothing to upscale at 2160p on this display. Find the real lower and upper cut-offs.
- [ ] Repeat the boundary resolutions (the last one that fails and the first one that works) twice more, so the cut-off is not a one-off.

B. VSR quality levels:

- [x] At 720p and at 1080p, set quality 1, 2, 3 and 4 in the NVIDIA app. Does `0x316` equal the quality set? This settles whether `0x316` is "the level in use". **Settled 2026-12-06** (test plan 4.3): yes, at 1080p in Firefox, quality set from the flyout; Auto read 4. 720p not repeated.
- [ ] Record what Auto picks at each resolution from part A (the `0x316` column). Does it depend on the input resolution?
- [ ] Does GPU power rise with the quality level?

C. Other conditions, 720p and 1080p, Auto:

- [ ] Edge windowed at about half the screen (Firefox windowed engaged VSR, 2026-12-06, test plan 4.2; a tiny Firefox window did not, as there is nothing to upscale), and in a small window (about 640×360): does VSR engage, and does `0x316` change?
- [ ] Chrome, full screen.
- [x] Firefox (version 130 or later), full screen. Engaged at 1080p, 2026-12-06 (test plan 4.2). The user tests in Firefox from now on and takes Edge as covered.
- [ ] Edge with "Enhance videos in Microsoft Edge" switched to the other setting.
- [ ] A local file in the Windows Media Player app (VSR's support outside browsers is unknown; record the result either way).

D. RTX HDR, and both together:

- [ ] RTX HDR on (Windows HDR on), VSR off, at 144p, 360p, 1080p and 2160p. Record `0x319` and the indicator. Does RTX HDR have an input-resolution limit?
- [ ] VSR and RTX HDR both on, at 720p and 1080p. Do both engage at once?
- [ ] Repeat the 720p VSR run and the 1080p RTX HDR run with the features turned on from RtxVideoTray instead of the NVIDIA app: results must match.

E. Write-up:

- [ ] Add the measured limits (resolution range, browsers) to the README's known limitations.
- [ ] Mark `0x316`, `0x319` and `0x315` dword 2 observed or corrected in `docs/NVCPL-API.md`. `0x316` and `0x319` done 2026-12-06; `0x315` dword 2 not watched yet (add it to `watch_flags.py`).

### 3. Verify every feature and setting by hand

Some facts in [docs/NVCPL-API.md](docs/NVCPL-API.md) are inferred, and some app features have only been tried once. The step-by-step checklist, with a result line for each test, is [docs/TEST-PLAN.md](docs/TEST-PLAN.md) (written 2026-12-06; it also covers step f of section 1). Done with the user at the machine, using the NVIDIA app as the reference and `probe.py` for readback.

- [ ] Every test in `docs/TEST-PLAN.md` passed or marked n/a with a reason. Progress 2026-12-06: parts 0–6 and 7.1–7.5 passed; every result matched the NVIDIA app. `0x316` and `0x319` are now observed, and the causal test (section 1 step f) passed. Found and fixed: the update check crashed 30 s after start (`040ce29`); VSR quality now kept across restarts (decided after 3.4). Part 8 passed except 8.6 (waits for a driver update); 8.5 found that a repeating error reopened its dialog after every OK (fixed). 9.1–9.3 done (9.1: SetSetting is readable before Execute, so it does not stage), 9.5 n/a. Open, all waiting on outside events: 2.12 (Frida), 7.6–7.9, 8.6, 9.4 (deferred).
- [x] The debug-only switches parts 8.2–8.5 need: `--fake-untested`, `--fake-selftest-fail`, `--nvcpl-dir`, `--throw-in-poll` in `DebugSwitches.cs` (2026-12-06). Release builds ignore the command line.

### 4. Release engineering

Dozens of people may use this, on hardware other than the dev machine. Each item is needed for that.

- [x] **Retarget from .NET 9 to .NET 10 (LTS).** .NET 9 is a short-term-support release and is past its end of support (check the exact date on Microsoft's .NET support policy page when doing this). Update `RtxVideoTray.csproj`, the README requirements and `CLAUDE.md`. Done 2026-12-02: .NET 9 support ended 2026-11-10; .NET 10 SDK 10.0.404 installed, builds with no warnings.
- [x] **Ship a self-contained single-file exe**, so users need no .NET runtime. Check the publish settings into the repo (this replaces "Single-file publish profile" under "Possible features"). Done 2026-12-02: `Properties/PublishProfiles/win-x64.pubxml`, 49 MB exe, starts and passes the compatibility check.
- [x] **Log file** in `%LOCALAPPDATA%\RtxVideoTray`: at startup the app, driver and NVIDIA app versions, the `NvCpl.dll` hash, the GPU and the compatibility result; for every write the setting ID, the value before and after, and each return code. Cap its size (for example keep the last 1 MB). Done 2026-12-02 (`Log.cs`); rotates at 1 MB to `RtxVideoTray.old.log`.
- [x] **"Copy diagnostics" menu item**: copies the versions, the current value of every known setting (as `probe.py` prints them) and the end of the log, for pasting into an issue. Done 2026-12-02 (`Diagnostics.cs`). Not yet clicked on hardware.
- [x] **Unhandled-exception handler** in `Program.cs` (`Application.ThreadException`, `AppDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`): log it and show a short dialog instead of vanishing. A native crash inside `NvCpl.dll` can't be caught, so the log must be written before each call. Done 2026-12-02.
- [x] **"Restore settings"**: on the first run, save the VSR value, the `0x318` HDR fields and `0x330`; offer one menu item that writes them back (after a confirmation). Covers "RtxVideoTray changed my settings". Done 2026-12-02 (`SettingsBackup.cs`): saved just before the first write rather than at first run, so a run that never changes anything saves nothing. **Restore not yet tried on hardware** (listed in section 3).
- [ ] **Automate the causal test (release blocker 1, step f)**: a script that, with the user's OK, makes each write RtxVideoTray can make, checks each readback, checks `0x316` while a ≥720p video plays, and restores the starting values at the end. The user only starts the video and confirms the indicator once. Written 2026-12-02: `research/probes/write_test.py --yes`. **Run 2026-12-06: 18 of 18 passed** (test plan 5.1; the log is local only, ignored by git). It doesn't wait for `0x316` to settle after a write; a short wait before the check would make the quality steps show the new level.
- [x] **Find the NVIDIA app's install path from the registry** instead of assuming the default under Program Files (`NvCplApi.DefaultPath`). Keep the default as a fallback. Done 2026-12-02: `FullPath` under `HKLM\SOFTWARE\NVIDIA Corporation\Global\NvApp`.
- [ ] **Private beta on other hardware** before going public: at least a laptop with Optimus (NVIDIA GPU behind an Intel or AMD display), an RTX 20 or 30 series card, and a multi-display desktop. Each tester sends `probe.py` output and the diagnostics from the menu item.
- [ ] **Release builds on GitHub Actions**: build from a tag, attach the exe to a GitHub Release, and publish its SHA-256 in the release notes. Decide whether to pay for code signing (without it, SmartScreen warns on first run and some antivirus may flag it). Workflows written 2026-12-02 (`.github/workflows/build.yml`, `release.yml`; the release is created as a draft). **Not run on GitHub yet**: they run on the first push. Code signing: decided 2026-12-02, not doing it (limited audience); the README warns about SmartScreen.
- [ ] **NVIDIA app update process**: write down how fast a new NVIDIA app build gets checked and its `NvCpl.dll` hash added, and say in the README what users see until then (read-only, with the option to allow changes). README section written 2026-12-02 ("as time allows, no guaranteed turnaround"); the user to confirm the wording.
- [x] **"Check for updates"** menu item that opens the GitHub Releases page (no automatic download). Done 2026-12-02.
- [x] **Automatic update check (notify only)**: daily and after a failed or untested compatibility check, via the GitHub Releases API; opt-out menu item. Done 2026-12-03 (`UpdateCheck.cs`). Not tried on hardware, and it can't find a release until the repository is public and has one (the API returned 404 on 2026-12-03).
- [x] **GitHub issue templates** (bug report asking for the diagnostics, NVIDIA-update-broke-it report). Done 2026-12-02 (`.github/ISSUE_TEMPLATE/`).
- [x] **README "Uninstall" section**: turn off Start with Windows, delete `HKCU\Software\RtxVideoTray`, delete the exe and the log folder; and use "Restore settings" first if wanted. Done 2026-12-02.
- [ ] **Decide on the name.** "RTX" is an NVIDIA trademark. Community tools often use it, but it is a possible reason for a takedown.

Decided (2026-12-02): `research/` stays public, frida hooks and raw captures included.

### 5. Full code review

Reviews so far only covered individual changes; nobody has read the whole codebase in one pass. The user takes part as sanity checker.

- [ ] Review every file in one pass: `src/RtxVideo/*` (`NvCplApi.cs`, `NvidiaVersions.cs`, `TestedBuilds.cs`), `CompatibilityCheck.cs`, `TrayApp.cs`, `SettingsForm.cs`, `Program.cs`, `Ui/*`, and the scripts under `research/` (especially anything that writes).
- [ ] Focus areas: native call safety (buffer sizes, every return code checked, nothing written before `SelfTest` passes), thread safety around `_apiGate`, what happens when the NVIDIA service stops or restarts mid-call, every path that can write a setting, registry handling, resource leaks (icons, GDI handles, timers), and startup and exit order.
- [ ] Process: Claude reviews one file at a time and lists findings with the line, the failure scenario and a proposed fix. The user checks each finding and decides fix, skip or discuss before any change is made. Record the decisions here.
- [ ] Do the review after the release-engineering changes in section 4, so it covers the code that ships.
- Noted for the review (from the test plan):
  - `TrayApp.SetVsrQualityAsync` has a "remembered for the next time VSR is turned on" branch that the UI can't reach: the flyout disables the quality buttons while VSR is off and the menu has no quality items (test 2.4).
  - The update-check crash (`040ce29`) came from static initializer order; look for the same pattern elsewhere.

## Planned features

- [ ] **Show whether each feature is active, not only on.** A feature can be on but not processing anything; the NVIDIA app shows this as status text next to the setting. RtxVideoTray must show the same distinction, and it must agree with the NVIDIA app's text.
  - Already there (unverified): the flyout's status labels ("Status: Active" / "On, inactive", `SettingsForm.cs`) and the "– active" suffix in the menu and tooltip (`TrayApp.cs`), both from `0x316` (VSR) and `0x319` (HDR), treating nonzero as active. The tray icon shows on/off only.
  - 2026-12-06 (test plan 4.1–4.3): for VSR, the NVIDIA app shows "Status: Inactive" and "Status: Active", and "Active" lines up exactly with `0x316` nonzero; the flyout, menu and tooltip agreed with it throughout. RTX HDR (4.4): "Active" lines up with `0x319` = 1, and all locations agreed. What's left for this feature: the wording and the icon decision below.
  - Record the NVIDIA app's exact status strings (screenshot) for VSR and RTX HDR: off, on with no video, on and processing, and any other state it shows (for example not supported, or an HDR display error).
  - During a ≥720p playback, compare the NVIDIA app's text with `0x316` and `0x319` (`watch_flags.py`) at each change. If they don't line up, find the setting the NVIDIA app reads for that text (Frida, see `docs/REVERSE-ENGINEERING.md`). Shares its tests with the `0x316`/`0x319` open questions below and release blocker section 2.
  - Then match the wording in the flyout, menu and tooltip to the NVIDIA app's, and decide whether the tray icon should show "active" too (for example a brighter or filled variant).
  - Mark `0x316`/`0x319` observed in `docs/NVCPL-API.md` only once the comparison has been done.

## Open questions

- [x] **VSR turns on but never engages** (2026-11-29). It engages with a 720p input (2026-12-02); see "Release blockers" above. The causal test (step f) is still open. With VSR on, the status stays "Inactive" during playback. This happens from the NVIDIA app with RtxVideoTray not running as well, so it is probably not caused by RtxVideoTray. It was noticed after the driver update to 32.0.16.2140 (NVIDIA app 11.0.9.585, `NvCpl.dll` unchanged, RTX 4070 SUPER). VSR was never confirmed engaging on this machine before, so it may not be the update. `probe.py` reads every setting fine; RTX HDR works. Still to try:
  - restart the browser or reboot, then play a video below the display resolution in Chrome or Edge with hardware acceleration on, watching for the indicator overlay
  - run `research/probes/watch_flags.py` during playback to see whether `0x316` ever leaves 0
  - reset the NVIDIA app's video settings to defaults, then turn VSR on again
  - clean-install or roll back the driver
  - 2026-12-02: driver updated to 32.0.16.2147 (NVIDIA app still 11.0.9.585, `NvCplDisplayPlugin.dll` and `NvCpl.dll` hashes unchanged). `probe.py` passes. VSR engagement not retested on this driver yet.
- [x] `0x32F` read 2 after the driver update, where only 0 had been seen before (UI enum: Low 0, Medium 1, High 2). Unknown whether the update or the user's own changes set it. Still 2 on 32.0.16.2147. Resolved 2026-12-06: `0x32F` is the VSR panel's "GPU priority" (0 Low, 1 Medium, 2 High, observed); it was set to High in the NVIDIA app.
- [x] Confirm what `0x316` (VSR status) and `0x319` (HDR status) report during video playback. `0x316` settled 2026-12-06: 0 when not processing, else the level in use (1–4). `0x319` settled the same day: 1 while RTX HDR processes video, else 0.
- [x] Confirm dword 2 of `0x318` is the HDR error code. Done 2026-12-06 (test plan 8.1): 2 while Windows HDR was off, else 0. Codes 1 and 3 not seen.
- [ ] Test middle grey, contrast and saturation writes from the settings window (peak brightness is confirmed).
- [ ] Capture an RTX HDR slider change in the NVIDIA app and compare it with what `SetHdrLevels` writes.
- [ ] Find the "disable on game launch" bits of `0x330` (the status indicator bits are known: `0x100` VSR, `0x001` HDR). `research/probes/watch_flags.py` shows them changing.
- [x] Confirm `0x32F` is GPU utilization, and its value range. Done 2026-12-06: it is "GPU priority", 0–2 (test plan 1.11).
- [ ] Check behaviour when the NVIDIA app is not running (only the service). Reads work: on 2026-12-02 `probe.py` returned rc=0 for Init, every setting and Close with only `NVIDIA Overlay` processes running. Writes untested.
- [ ] Check multi-GPU / multi-display systems. Only the global target (zero bytes) is used.

## Possible features (not planned)

- [ ] Global hotkeys for each toggle
- [ ] **In-place update** (phase 2 of the update check): "Update now" downloads the release's `RtxVideoTray.exe` to a temp file, checks it against the SHA-256 in the release, renames the running exe to `RtxVideoTray.old.exe` (Windows allows renaming a running exe), moves the new one in, starts it and exits; the new instance waits for the single-instance mutex and deletes the `.old.exe`. Also update the Run-key path if the exe moved. The hash comes from the same release, so it catches a broken download but not a compromised GitHub account; only Authenticode signing covers that, and signing was decided against (2026-12-02). Revisit that decision before doing this.
- [x] Startup self-check that warns when the NVIDIA app version differs from the tested 11.0.9.585 (`CompatibilityCheck.cs`)

## Maintenance

- [ ] After each NVIDIA app update, run `research/probes/probe.py`; if anything looks wrong, follow "Re-deriving after an NVIDIA app update" in `docs/REVERSE-ENGINEERING.md`.
- [x] Choose a license before sharing the repo: BSD 3-Clause (`LICENSE`).
