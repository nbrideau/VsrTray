# TODO

## Open questions

- [ ] Confirm what `0x316` (VSR status) and `0x319` (HDR status) report during video playback. The "– active" label assumes nonzero means processing.
- [ ] Decode the bits of `0x330` (seen as 0x100 and 0x101): probably "disable on game launch" and the status indicator.
- [ ] Confirm `0x32F` is GPU utilization, and its value range.
- [ ] Check behaviour when the NVIDIA app is not running (only the service). Untested.
- [ ] Check multi-GPU / multi-display systems. Only the global target (zero bytes) is used.

## Possible features (not planned)

- [ ] Super Resolution quality submenu (Auto, 1–4)
- [ ] Global hotkeys for each toggle
- [ ] Single-file publish profile checked into the repo
- [ ] Startup self-check that warns when the NVIDIA app version differs from the tested 11.0.9.585

## Maintenance

- [ ] After each NVIDIA app update, run `research/probes/probe.py`; if anything looks wrong, follow "Re-deriving after an NVIDIA app update" in `docs/REVERSE-ENGINEERING.md`.
- [ ] Choose a license before sharing the repo.
