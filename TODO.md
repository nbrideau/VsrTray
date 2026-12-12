# TODO

## Beta release (v0.3.0)

Decided 2026-12-06: this is a small convenience app, so the hardware testing done so far (test plan parts 0–9, causal test 18/18, every result matching the NVIDIA app) is enough for a public beta. The public beta stands in for the private beta on other hardware. Everything that was a "release blocker" and isn't on this list moved to "After the beta".

- [x] Name: **VSR Tray** (decided 2026-12-06). Identifiers use `VsrTray` (exe, namespace, registry, log folder, repo URL). The `RtxVideo` library keeps its name for now.
- [x] README: beta note, Known limitations section; "NVIDIA app updates" wording confirmed by the user.
- [x] CHANGELOG "0.3.0 beta"; `Version` 0.3.0.
- [x] Rename the GitHub repository to `VsrTray` (done 2026-12-06) (`gh repo rename VsrTray`; GitHub redirects the old URL). The update check and README already point at the new name.
- [x] Make the repository public (done 2026-12-06): `gh repo edit --visibility public --accept-visibility-change-consequences`.
- [x] Tag and push `v0.3.0`. Published 2026-12-06 as "VSR Tray v0.3.0 beta". The release workflow makes a draft; check the exe and hash, then publish it as a normal release, **not** a prerelease (the update check reads `/releases/latest`, which skips prereleases). Put "beta" in the title, not the tag: `v0.3.0-beta.1` parses as 0.3.0, so the final 0.3.0 would not show as an update.
- [x] Smoke test (passed 2026-12-06): download the exe from the release, run it, and click "Check for updates" (should say it's up to date).

## v0.3.1 (NVIDIA app 11.0.9.603)

- [x] NVIDIA app updated to 11.0.9.603 on 2026-12-12 (`NvCpl.dll` `dbc1c18a…`, driver unchanged). `probe.py` passed and the user's toggle test passed, so the hash went into `TestedBuilds` (test plan 8.8 records the update itself).
- [x] Tag and push `v0.3.1`; published 2026-12-12 as "VSR Tray v0.3.1 beta", a normal release. The downloaded exe's SHA-256 matched the attached `.sha256`.
- [x] Smoke test (passed 2026-12-12): the release exe started on 11.0.9.603 with no untested warning, and "Check for updates" said it was up to date. From 0.3.0, "Check for updates" opened the v0.3.1 release page (test plan 7.6 and 7.7).

## After the beta (optional)

Do these if beta feedback calls for them, not before.

- Fix what beta users report; add their `NvCpl.dll` hashes to `TestedBuilds` once checked.
- Remaining test plan items waiting on outside events: 2.12 (Frida), 7.8–7.9, 8.6 (driver update), 9.4 ([docs/TEST-PLAN.md](docs/TEST-PLAN.md)).
- Input-resolution sweep (VSR 144p–2160p, RTX HDR limits, Chrome, Edge windowed, Media Player) to put measured limits in the README. The table format and setup are in git history (TODO.md before 2026-12-06).
- `write_test.py`: wait for `0x316` to settle after a write.
- Mark `0x315` dword 2 observed or corrected in `docs/NVCPL-API.md` (add it to `watch_flags.py`).
- Whole-codebase review. Noted so far: the unreachable "remembered for next time" branch in `TrayApp.SetVsrQualityAsync` (test 2.4); static initializer order like the update-check crash (`040ce29`).

## Planned features

- [ ] **Show whether each feature is active, not only on.** A feature can be on but not processing anything; the NVIDIA app shows this as status text next to the setting. VSR Tray must show the same distinction, and it must agree with the NVIDIA app's text.
  - Already there (unverified): the flyout's status labels ("Status: Active" / "On, inactive", `SettingsForm.cs`) and the "– active" suffix in the menu and tooltip (`TrayApp.cs`), both from `0x316` (VSR) and `0x319` (HDR), treating nonzero as active. The tray icon shows on/off only.
  - 2026-12-06 (test plan 4.1–4.3): for VSR, the NVIDIA app shows "Status: Inactive" and "Status: Active", and "Active" lines up exactly with `0x316` nonzero; the flyout, menu and tooltip agreed with it throughout. RTX HDR (4.4): "Active" lines up with `0x319` = 1, and all locations agreed. What's left for this feature: the wording and the icon decision below.
  - Record the NVIDIA app's exact status strings (screenshot) for VSR and RTX HDR: off, on with no video, on and processing, and any other state it shows (for example not supported, or an HDR display error).
  - During a ≥720p playback, compare the NVIDIA app's text with `0x316` and `0x319` (`watch_flags.py`) at each change. If they don't line up, find the setting the NVIDIA app reads for that text (Frida, see `docs/REVERSE-ENGINEERING.md`). Shares its tests with the `0x316`/`0x319` open questions below and release blocker section 2.
  - Then match the wording in the flyout, menu and tooltip to the NVIDIA app's, and decide whether the tray icon should show "active" too (for example a brighter or filled variant).
  - Mark `0x316`/`0x319` observed in `docs/NVCPL-API.md` only once the comparison has been done.

## Open questions

- [x] **VSR turns on but never engages** (2026-11-29). It engages with a 720p input (2026-12-02); see "Release blockers" above. The causal test (step f) is still open. With VSR on, the status stays "Inactive" during playback. This happens from the NVIDIA app with VSR Tray not running as well, so it is probably not caused by VSR Tray. It was noticed after the driver update to 32.0.16.2140 (NVIDIA app 11.0.9.585, `NvCpl.dll` unchanged, RTX 4070 SUPER). VSR was never confirmed engaging on this machine before, so it may not be the update. `probe.py` reads every setting fine; RTX HDR works. Still to try:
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
- [ ] **In-place update** (phase 2 of the update check): "Update now" downloads the release's `VsrTray.exe` to a temp file, checks it against the SHA-256 in the release, renames the running exe to `VsrTray.old.exe` (Windows allows renaming a running exe), moves the new one in, starts it and exits; the new instance waits for the single-instance mutex and deletes the `.old.exe`. Also update the Run-key path if the exe moved. The hash comes from the same release, so it catches a broken download but not a compromised GitHub account; only Authenticode signing covers that, and signing was decided against (2026-12-02). Revisit that decision before doing this.
- [x] Startup self-check that warns when the NVIDIA app version differs from the tested 11.0.9.585 (`CompatibilityCheck.cs`)

## Maintenance

- [ ] After each NVIDIA app update, run `research/probes/probe.py`; if anything looks wrong, follow "Re-deriving after an NVIDIA app update" in `docs/REVERSE-ENGINEERING.md`.
- [x] Choose a license before sharing the repo: BSD 3-Clause (`LICENSE`).
