# Changelog

## Unreleased

- Licensed under BSD 3-Clause
- README: bold warning about the undocumented NVIDIA API, and an as-is / no-liability disclaimer
- Startup compatibility check. Before allowing any change, RtxVideoTray reads the NVIDIA driver version, the NVIDIA app version and the `NvCpl.dll` hash, and runs a read-only self-test of the setting layouts. It repeats this if the driver changes while it runs.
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
