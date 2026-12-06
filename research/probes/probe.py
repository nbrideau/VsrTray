"""Read-only probe of the RTX Video settings through the NVIDIA app's NvCpl.dll.

Changes nothing. Run with a normal (non-isolated) 64-bit Python:
    python research/probes/probe.py
"""
import ctypes
import os
import sys
from ctypes import c_int32, c_uint32, c_void_p, create_string_buffer

NVCPL_DIR = r"C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl"

SETTINGS = [
    (0x315, 20, "VSR info      [0]=supported [1]=value"),
    (0x316, 4,  "VSR status    0=not processing, else level in use (observed)"),
    (0x317, 4,  "VSR value     0=off 1-4=quality 5=auto"),
    (0x318, 48, "HDR info      [0]=supported [1]=enabled [4]=peak [5]=mid gray [6]=contrast [7]=saturation [8]/[9]=peak max/min"),
    (0x319, 4,  "HDR status    1=processing video (observed)"),
    (0x32F, 4,  "GPU priority  0=low 1=medium 2=high"),
    (0x330, 4,  "VSR/HDR flags 0x100=VSR indicator 0x001=HDR indicator"),
]


def main() -> int:
    os.add_dll_directory(NVCPL_DIR)
    dll = ctypes.WinDLL(os.path.join(NVCPL_DIR, "NvCpl.dll"))
    dll.NvCplApiIsUxdServiceRunning.argtypes = [c_void_p]
    dll.NvCplApiInit.argtypes = [c_void_p] * 4
    dll.NvCplApiGetSetting.argtypes = [c_uint32, c_void_p, c_uint32, c_void_p, c_uint32]
    dll.NvCplApiClose.argtypes = [c_void_p]
    for f in (dll.NvCplApiIsUxdServiceRunning, dll.NvCplApiInit, dll.NvCplApiGetSetting, dll.NvCplApiClose):
        f.restype = c_int32

    flag = create_string_buffer(64)
    rc = dll.NvCplApiIsUxdServiceRunning(flag)
    print(f"IsUxdServiceRunning -> rc={rc} running={flag.raw[0]}")

    rc = dll.NvCplApiInit(None, None, create_string_buffer(64), None)
    print(f"Init -> rc={rc}")
    if rc != 0:
        return 1

    target = create_string_buffer(64)  # all zero = global target
    try:
        for sid, size, name in SETTINGS:
            buf = create_string_buffer(64)
            rc = dll.NvCplApiGetSetting(1, target, sid, buf, size)
            dwords = [int.from_bytes(buf.raw[i:i + 4], "little") for i in range(0, size, 4)]
            print(f"0x{sid:03x} rc={rc} {dwords}  {name}")
    finally:
        print(f"Close -> rc={dll.NvCplApiClose(None)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
