"""Read-only watcher: prints the known RTX Video settings whenever one changes.

Use it to find which bit of 0x330 a checkbox in the NVIDIA app controls, or which dword of 0x318 an HDR
slider moves: start it, then change the setting in the NVIDIA app. Changes nothing.
    python research/probes/watch_flags.py
"""
import ctypes
import os
import sys
import time
from ctypes import c_int32, c_uint32, c_void_p, create_string_buffer

NVCPL_DIR = r"C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl"
# id: (size in bytes, name)
IDS = {0x316: (4, "VSR status"), 0x317: (4, "VSR value"), 0x318: (48, "HDR info"), 0x319: (4, "HDR status"),
       0x324: (4, "unknown"), 0x32F: (4, "GPU priority"), 0x330: (4, "VSR/HDR flags")}


def main() -> int:
    os.add_dll_directory(NVCPL_DIR)
    dll = ctypes.WinDLL(os.path.join(NVCPL_DIR, "NvCpl.dll"))
    dll.NvCplApiInit.argtypes = [c_void_p] * 4
    dll.NvCplApiGetSetting.argtypes = [c_uint32, c_void_p, c_uint32, c_void_p, c_uint32]
    dll.NvCplApiClose.argtypes = [c_void_p]
    for f in (dll.NvCplApiInit, dll.NvCplApiGetSetting, dll.NvCplApiClose):
        f.restype = c_int32

    if (rc := dll.NvCplApiInit(None, None, create_string_buffer(64), None)) != 0:
        print(f"Init failed rc={rc}", flush=True)
        return 1

    target = create_string_buffer(64)
    last: dict[int, object] = {}
    try:
        while True:
            for sid, (size, name) in IDS.items():
                buf = create_string_buffer(64)
                rc = dll.NvCplApiGetSetting(1, target, sid, buf, size)
                if rc != 0:
                    value = None
                elif size == 4:
                    value = int.from_bytes(buf.raw[:4], "little")
                else:
                    value = [int.from_bytes(buf.raw[i:i + 4], "little") for i in range(0, size, 4)]
                if sid not in last or last[sid] != value:
                    if value is None:
                        shown = f"rc={rc}"
                    elif isinstance(value, int):
                        shown = f"0x{value:08x} ({value:032b})"
                    else:
                        shown = str(value)
                    print(f"{time.strftime('%H:%M:%S')} 0x{sid:03x} {name:14} {shown}", flush=True)
                    last[sid] = value
            time.sleep(0.5)
    except KeyboardInterrupt:
        pass
    finally:
        dll.NvCplApiClose(None)
    return 0


if __name__ == "__main__":
    sys.exit(main())
