"""Print a settings_hook.js capture as a timeline of setting IDs, sizes and dword values.

    python research/tools/decode_capture.py research/captures/hdr_toggle.jsonl

For NvCplApiGetSetting/SetSetting: r8 = setting ID, stack arg 5 = size, r9 = value buffer.
Dwords past the size are unrelated stack bytes; ignore them.
"""
import json
import sys


def dwords(hexstr, size=None):
    if not hexstr:
        return None
    n = len(hexstr) // 8 if size is None else min(size // 4, len(hexstr) // 8)
    return [int.from_bytes(bytes.fromhex(hexstr[i * 8:i * 8 + 8]), "little") for i in range(n)]


def main(path):
    recs = [json.loads(line) for line in open(path, encoding="utf-8") if line.strip()]
    if not recs:
        return
    t0 = recs[0]["ts"]
    sizes = {}
    for r in recs:
        kind = r.get("t")
        if kind in ("enter", "enter-q"):
            g = r["regs"]
            size = int.from_bytes(bytes.fromhex(g["stk5"]), "little") if g.get("stk5") else None
            is_setting = "Setting" in r["fn"]
            sizes[r["fn"]] = size if is_setting else None
            sid = f" id={g['r8']} size={size}" if is_setting else f" args={g['rcx']},{g['rdx']},{g['r8']},{g['r9']}"
            val = dwords(r.get("mem", {}).get("r9"), size) if is_setting else ""
            print(f"{r['ts'] - t0:7.2f} {kind:7} {r['fn']}{sid} value={val}")
        elif kind in ("leave", "leave-q"):
            size = sizes.get(r["fn"])
            val = dwords(r.get("memAfter", {}).get("r9"), size) if size else ""
            print(f"{r['ts'] - t0:7.2f} {kind:7} {r['fn']} ret={r['ret']} value={val}")


if __name__ == "__main__":
    main(sys.argv[1])
