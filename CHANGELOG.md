# Changelog

## Unreleased

- Settings window: left-click the tray icon to open a flyout with Super Resolution (on/off, quality Auto/1–4, status) and RTX HDR (on/off, peak brightness, middle grey, contrast, saturation, status) side by side
- Right-click still opens the menu, which gains a **Settings…** item
- RTX HDR sliders write dwords 4–7 of `0x318` and keep the on/off state; values are clamped to the NVIDIA app's own slider limits
- Shows the RTX HDR error reason (no HDR display, Windows HDR off, Surround on) when dword 2 of `0x318` is nonzero

## 0.1.0 (2026-11-29)

First version.

- Tray icon showing RTX Video Super Resolution and RTX HDR state (green on, grey off, red on error)
- Right-click / left-click menu to toggle each feature, Refresh, Start with Windows, Exit
- Re-reads the state every 3 seconds and when the menu opens
- Turning VSR back on restores its previous quality level; toggling HDR keeps the slider values
- Tested against NVIDIA app 11.0.9.585
