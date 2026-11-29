"""Set test: VSR On (Auto) -> commit -> read back -> Off -> commit -> read back."""
import ctypes, os, time
from ctypes import c_int32, c_uint32, c_void_p, create_string_buffer

NVCPL_DIR = r"C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl"
os.add_dll_directory(NVCPL_DIR)
dll = ctypes.WinDLL(os.path.join(NVCPL_DIR, "NvCpl.dll"))
dll.NvCplApiInit.argtypes = [c_void_p] * 4
dll.NvCplApiGetSetting.argtypes = [c_uint32, c_void_p, c_uint32, c_void_p, c_uint32]
dll.NvCplApiSetSetting.argtypes = [c_uint32, c_void_p, c_uint32, c_void_p, c_uint32]
dll.NvCplApiExecute.argtypes = [c_uint32, c_uint32, c_uint32, c_uint32]
dll.NvCplApiClose.argtypes = [c_void_p]
for f in (dll.NvCplApiInit, dll.NvCplApiGetSetting, dll.NvCplApiSetSetting, dll.NvCplApiExecute, dll.NvCplApiClose):
    f.restype = c_int32

print("Init ->", dll.NvCplApiInit(None, None, create_string_buffer(64), None))
target = create_string_buffer(64)

def read():
    info = create_string_buffer(64); val = create_string_buffer(64)
    r1 = dll.NvCplApiGetSetting(1, target, 0x315, info, 20)
    r2 = dll.NvCplApiGetSetting(1, target, 0x317, val, 4)
    return r1, [int.from_bytes(info.raw[i:i+4], 'little') for i in range(0, 20, 4)], r2, int.from_bytes(val.raw[:4], 'little')

def set_value(v):
    buf = create_string_buffer(v.to_bytes(4, 'little') + b'\0' * 60)
    rs = dll.NvCplApiSetSetting(1, target, 0x317, buf, 4)
    re_ = dll.NvCplApiExecute(0x10000, 0, 0xFFFFFFFF, 0x181)
    return rs, re_

print("before:", read())
for v in (5, 0):
    print(f"set {v}: SetSetting/Execute ->", set_value(v))
    time.sleep(1.5)
    print("   read back:", read())
print("Close ->", dll.NvCplApiClose(None))
