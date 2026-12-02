# TODO

## Open questions

- [ ] **VSR turns on but never engages** (2026-11-29). With VSR on, the status stays "Inactive" during playback. This happens from the NVIDIA app with RtxVideoTray not running as well, so it is probably not caused by RtxVideoTray. It was noticed after the driver update to 32.0.16.2140 (NVIDIA app 11.0.9.585, `NvCpl.dll` unchanged, RTX 4070 SUPER). VSR was never confirmed engaging on this machine before, so it may not be the update. `probe.py` reads every setting fine; RTX HDR works. Still to try:
  - restart the browser or reboot, then play a video below the display resolution in Chrome or Edge with hardware acceleration on, watching for the indicator overlay
  - run `research/probes/watch_flags.py` during playback to see whether `0x316` ever leaves 0
  - reset the NVIDIA app's video settings to defaults, then turn VSR on again
  - clean-install or roll back the driver
  - 2026-12-02: driver updated to 32.0.16.2147 (NVIDIA app still 11.0.9.585, `NvCplDisplayPlugin.dll` and `NvCpl.dll` hashes unchanged). `probe.py` passes. VSR engagement not retested on this driver yet.
- [ ] `0x32F` read 2 after the driver update, where only 0 had been seen before (UI enum: Low 0, Medium 1, High 2). Unknown whether the update or the user's own changes set it. Still 2 on 32.0.16.2147.
- [ ] Confirm what `0x316` (VSR status) and `0x319` (HDR status) report during video playback. The "– active" label assumes nonzero means processing; the UI's enum suggests `0x316` holds the level in use (1–4).
- [ ] Confirm dword 2 of `0x318` is the HDR error code (for example by turning Windows HDR off and running `probe.py`).
- [ ] Test middle grey, contrast and saturation writes from the settings window (peak brightness is confirmed).
- [ ] Capture an RTX HDR slider change in the NVIDIA app and compare it with what `SetHdrLevels` writes.
- [ ] Find the "disable on game launch" bits of `0x330` (the status indicator bits are known: `0x100` VSR, `0x001` HDR). `research/probes/watch_flags.py` shows them changing.
- [ ] Confirm `0x32F` is GPU utilization, and its value range.
- [ ] Check behaviour when the NVIDIA app is not running (only the service). Reads work: on 2026-12-02 `probe.py` returned rc=0 for Init, every setting and Close with only `NVIDIA Overlay` processes running. Writes untested.
- [ ] Check multi-GPU / multi-display systems. Only the global target (zero bytes) is used.

## Possible features (not planned)

- [ ] Global hotkeys for each toggle
- [ ] Single-file publish profile checked into the repo
- [x] Startup self-check that warns when the NVIDIA app version differs from the tested 11.0.9.585 (`CompatibilityCheck.cs`)

## Maintenance

- [ ] After each NVIDIA app update, run `research/probes/probe.py`; if anything looks wrong, follow "Re-deriving after an NVIDIA app update" in `docs/REVERSE-ENGINEERING.md`.
- [x] Choose a license before sharing the repo: BSD 3-Clause (`LICENSE`).
