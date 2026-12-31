import ctypes
from pathlib import Path

folder = Path(__file__).resolve().parent.parent / "src/ScreenSeam.Window/Glass"
source = (folder / "glass.hlsl").read_bytes()


class Blob(ctypes.Structure):
    _fields_ = [("methods", ctypes.POINTER(ctypes.c_void_p))]


def content(blob):
    methods = blob.contents.methods
    pointer = ctypes.WINFUNCTYPE(ctypes.c_void_p, ctypes.c_void_p)(methods[3])
    size = ctypes.WINFUNCTYPE(ctypes.c_size_t, ctypes.c_void_p)(methods[4])
    return ctypes.string_at(pointer(blob), size(blob))


code, errors = ctypes.POINTER(Blob)(), ctypes.POINTER(Blob)()
result = ctypes.WinDLL("d3dcompiler_47.dll").D3DCompile(
    source, ctypes.c_size_t(len(source)), b"glass.hlsl", None, None, b"main", b"ps_3_0", 1 << 15, 0,
    ctypes.byref(code), ctypes.byref(errors))
if errors:
    print(content(errors).decode())
if result != 0:
    raise SystemExit("The shader did not compile.")
(folder / "glass.ps").write_bytes(content(code))
print("glass.ps", len(content(code)), "bytes")
