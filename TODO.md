# TODO

## Open questions

- [ ] Confirm what `0x316` (VSR status) and `0x319` (HDR status) report during video playback. The "– active" label assumes nonzero means processing; the UI's enum suggests `0x316` holds the level in use (1–4).
- [ ] Confirm dword 2 of `0x318` is the HDR error code (for example by turning Windows HDR off and running `probe.py`).
- [ ] Test middle grey, contrast and saturation writes from the settings window (peak brightness is confirmed).
- [ ] Capture an RTX HDR slider change in the NVIDIA app and compare it with what `SetHdrLevels` writes.
- [ ] Find the "disable on game launch" bits of `0x330` (the status indicator bits are known: `0x100` VSR, `0x001` HDR). `research/probes/watch_flags.py` shows them changing.
- [ ] Confirm `0x32F` is GPU utilization, and its value range.
- [ ] Check behaviour when the NVIDIA app is not running (only the service). Untested.
- [ ] Check multi-GPU / multi-display systems. Only the global target (zero bytes) is used.

## Possible features (not planned)

- [ ] Global hotkeys for each toggle
- [ ] Single-file publish profile checked into the repo
- [ ] Startup self-check that warns when the NVIDIA app version differs from the tested 11.0.9.585

## Maintenance

- [ ] After each NVIDIA app update, run `research/probes/probe.py`; if anything looks wrong, follow "Re-deriving after an NVIDIA app update" in `docs/REVERSE-ENGINEERING.md`.
- [ ] Choose a license before sharing the repo.
