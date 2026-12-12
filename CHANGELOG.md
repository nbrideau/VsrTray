# Changelog

## Unreleased

- Application icon for the exe: "VSR" in green on the settings window's dark grey, with rounded corners (drawn by `research/tools/AppIcon`). The tray icon is unchanged

## 0.3.1 beta (2026-12-12)

- NVIDIA app 11.0.9.603 (`NvCpl.dll` `dbc1c18a…`) added to the tested builds, so it no longer shows the untested-version warning. Checked on hardware on 2026-12-12 (driver 32.0.16.2147): `probe.py` read every setting with the same layout, and VSR on and off, RTX HDR on and off and a peak brightness change all worked from VSR Tray
- README: troubleshooting line for a red icon during an NVIDIA app update (restart VSR Tray afterwards)

## 0.3.0 beta (2026-12-06)

First public release.

- Renamed from RtxVideoTray to **VSR Tray** ("RTX" is an NVIDIA trademark). The exe is `VsrTray.exe`, its settings are in `HKCU\Software\VsrTray` and its log in `%LOCALAPPDATA%\VsrTray`. Settings saved by earlier builds under the old name are not carried over
- README: beta note and a Known limitations section
- The last VSR quality level is remembered across restarts (`VsrQuality` in `HKCU\Software\VsrTray`), so turning VSR back on after a restart restores it instead of Auto. A quality chosen in the NVIDIA app counts too
- Causal test passed (2026-12-06, 1080p in Firefox): no write VSR Tray makes stops VSR from engaging, checked by `write_test.py` (18 of 18) and by hand from the app
- `NvCplApiSetSetting` does not stage until Execute, as had been assumed: a write is readable from another process at once (test plan 9.1, `research/probes/stage_test.py`). Execute is still sent after every write, as the NVIDIA app does
- An unexpected error that repeats (for example on every 3 s poll) shows its dialog once per run instead of again after every OK, and its repeats are logged as one line each instead of a full stack trace (found by test plan 8.5)
- Debug builds take switches that fake failures, for testing the failure paths: `--fake-untested`, `--fake-selftest-fail`, `--nvcpl-dir <folder>`, `--throw-in-poll`. Release builds ignore them
- `0x318` dword 2 observed as the HDR error code: 2 while Windows HDR is off, else 0 (test plan 8.1). Codes 1 (no HDR display) and 3 (Surround on) stay inferred
- Hardware test plan in `docs/TEST-PLAN.md`; parts 0–5 done on 2026-12-06 (one display, driver 621.47, NVIDIA app 11.0.9.585). Every setting read and written so far matched the NVIDIA app
- The status settings are now observed, not inferred: `0x316` is 0 when VSR isn't processing video, else the quality level in use (under Auto, the level Auto picked); `0x319` (and `0x318` dword 3) is 1 while RTX HDR processes video. The NVIDIA app's "Status: Active" lines up with both, and VSR Tray's active labels agreed with it in every test (Firefox, 1080p)
- `0x32F` identified: the VSR panel's "GPU priority" (0 Low, 1 Medium, 2 High). VSR Tray doesn't read or write it
- The NVIDIA calls are now a separate class library, `RtxVideo` (`src/RtxVideo`), so other programs can control VSR and RTX HDR without the tray app. It contains `NvCplApi`, `NvidiaVersions` (driver, NVIDIA app and `NvCpl.dll` versions) and `TestedBuilds`, with XML docs and a README; `dotnet pack src/RtxVideo` builds a NuGet package. The tray app moved to `src/VsrTray` and references it. No change in behaviour
- Build: the solution file is `VsrTray.slnx`; publish the exe with `dotnet publish src/VsrTray -c Release -p:PublishProfile=win-x64` (still writes `bin\publish\VsrTray.exe`)

- Targets .NET 10 (LTS, supported to November 2028) instead of .NET 9, whose support ended on 2026-11-10
- Release build is one self-contained `VsrTray.exe` (about 50 MB) that needs no .NET install: `dotnet publish -c Release -p:PublishProfile=win-x64`
- Log file in `%LOCALAPPDATA%\VsrTray`: startup checks, every setting write with its value before and after and each return code, and errors. Lines are written before each native call, so the log shows the last call if `NvCpl.dll` crashes the process
- **Restore original settings…** menu item: the VSR value, RTX HDR on/off and sliders, and both status indicators are saved once, just before VSR Tray's first change, and can be written back
- **Copy diagnostics** menu item: versions, raw setting values and the end of the log, for bug reports
- **Check for updates** menu item: asks GitHub for the latest release and opens its page if it is newer (opens the Releases page if GitHub can't be reached)
- Automatic update check, notify only: once a day (first 30 s after start), and right away when the compatibility check finds an untested `NvCpl.dll` or the self-test fails, VSR Tray asks the GitHub API for the latest release. A newer one shows a notification (once per release) and an **Update available** menu item; the compatibility dialogs mention it. Nothing is downloaded. Turn it off with **Check for updates automatically** in the tray menu. "Copy diagnostics" includes the update-check state
- Unhandled errors are logged and shown in a dialog instead of closing the app silently
- Finds `NvCpl.dll` through the NVIDIA app's registry entry (`HKLM\SOFTWARE\NVIDIA Corporation\Global\NvApp`), falling back to the default folder
- GitHub Actions: build on every push, and a draft release with the exe and its SHA-256 for each `v*` tag
- Issue templates for bug reports and NVIDIA-update breakage
- README: Install, NVIDIA app updates and Uninstall sections
- `research/probes/write_test.py`: automated causal test that every VSR Tray write leaves VSR able to engage (changes settings; needs `--yes`)
- Licensed under BSD 3-Clause
- README: bold warning about the undocumented NVIDIA API, and an as-is / no-liability disclaimer
- Startup compatibility check. Before allowing any change, VSR Tray reads the NVIDIA driver version, the NVIDIA app version and the `NvCpl.dll` hash, and runs a read-only self-test of the setting layouts. It repeats this if the driver changes while it runs.
  - Tested `NvCpl.dll`, versions changed since the last run: a balloon names the change, and changes stay allowed
  - Untested `NvCpl.dll`: read-only until the user accepts a warning (remembered per `NvCpl.dll` + driver)
  - Self-test failure: read-only, with a dialog explaining why
  - The menu shows a ⚠ item while on an untested or failed version; the settings window greys out its controls

## 0.2.0 (2026-11-29)

- Settings window: left-click the tray icon to open a flyout with Super Resolution (on/off, quality Auto/1–4, status) and RTX HDR (on/off, peak brightness, middle grey, contrast, saturation, status) side by side
- Right-click still opens the menu, which gains a **Settings…** item
- RTX HDR sliders write dwords 4–7 of `0x318` and keep the on/off state; values are clamped to the NVIDIA app's own slider limits
- "Show status indicator of video" checkbox for each feature (bits `0x100` and `0x001` of `0x330`); other bits of that setting are kept
- `research/probes/watch_flags.py`: read-only watcher that prints the known 4-byte settings whenever they change
- Shows the RTX HDR error reason (no HDR display, Windows HDR off, Surround on) when dword 2 of `0x318` is nonzero
- Tested against NVIDIA app 11.0.9.585. Peak brightness writes are confirmed on hardware; the middle grey, contrast and saturation writes and the indicator checkboxes are not yet

## 0.1.0 (2026-11-29)

First version.

- Tray icon showing RTX Video Super Resolution and RTX HDR state (green on, grey off, red on error)
- Right-click / left-click menu to toggle each feature, Refresh, Start with Windows, Exit
- Re-reads the state every 3 seconds and when the menu opens
- Turning VSR back on restores its previous quality level; toggling HDR keeps the slider values
- Tested against NVIDIA app 11.0.9.585
