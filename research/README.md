# research/

Scripts and raw data from reverse engineering the RTX Video settings API. The narrative is in [../docs/REVERSE-ENGINEERING.md](../docs/REVERSE-ENGINEERING.md).

| Path | What | Changes system state? |
| --- | --- | --- |
| `frida/settings_hook.js` | Hooks all `NvCplApi*` exports in a running NVIDIA app; logs setting IDs and values | No (observe only) |
| `frida/init_hook.js` | Hooks `NvCpl.dll` as soon as it loads; records the start-up sequence | No |
| `frida/run_hook.py` | Attach a script to a PID; write JSON lines | No |
| `frida/spawn_hook.py` | Launch an exe under Frida with a script | Launches the app |
| `probes/probe.py` | Read every known RTX Video setting through `NvCpl.dll` | No |
| `probes/settest_vsr.py` | Set VSR On (Auto), read back, then Off | **Yes**: leaves VSR Off |
| `probes/write_test.py` | Causal test: makes every write VSR Tray can make, one at a time, and checks VSR still engages during a playing video. Needs `--yes` | **Yes**: restores the starting values at the end |
| `probes/stage_test.py` | Test plan 9.1: sets `0x317` to Auto without Execute and reads back, then Executes and reads back, to see whether SetSetting only stages. Run `watch_flags.py` alongside | **Yes**: needs VSR Off to start, leaves it Off |
| `probes/watch_flags.py` | Prints the known 4-byte settings whenever one changes | No |
| `tools/ctx.py` | Print context around literal matches in huge single-line files | No |
| `tools/dllrefs.py` | Extract ASCII/UTF-16 strings matching a regex from a binary | No |
| `tools/decode_capture.py` | Turn a `settings_hook.js` capture into an ID/size/value timeline | No |
| `tools/summarize.py` | Raw dump of the non-getter records in a capture | No |
| `tools/ReadmeShots/` | Renders the README images in `docs/images` from the real UI code with mock states: `dotnet run -c Release --project research/tools/ReadmeShots -- docs/images` from the repository root. Update its `Menu()` when the tray menu changes | No (never loads `NvCpl.dll`) |
| `tools/AppIcon/` | Draws the exe icon `src/VsrTray/VsrTray.ico` ("VSR" in the accent green on the settings window grey) from `Theme.cs`: `dotnet run -c Release --project research/tools/AppIcon -- src/VsrTray/VsrTray.ico` from the repository root | No (never loads `NvCpl.dll`) |
| `captures/*.jsonl` | Original captures: VSR toggle, HDR toggle with a brightness change, app start-up | n/a |

Requirements: 64-bit Python 3.10+, and `pip install --user frida-tools` for `frida/`. Run with plain `python`, not `python -I`.
