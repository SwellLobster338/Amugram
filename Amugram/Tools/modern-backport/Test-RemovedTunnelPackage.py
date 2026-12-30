"""Check WARP removal from the shipped bundle and unchanged remaining ARM32 DLLs."""
import io
import struct
import sys
import zipfile
from pathlib import Path

root = Path(__file__).resolve().parents[2] / 'Amugram/AppPackages'
def payload(version):
    path = root / f'Amugram_26.10.6012.{version}_Debug_Test/Amugram_26.10.6012.{version}_arm_Debug.appxbundle'
    with zipfile.ZipFile(path) as bundle:
        entry = next(n for n in bundle.namelist() if '_arm_' in n.lower() and n.endswith('.appx'))
        with zipfile.ZipFile(io.BytesIO(bundle.read(entry))) as app:
            names = app.namelist()
            native = {}
            for name in names:
                if name.lower().endswith('.dll'):
                    data = app.read(name)
                    pe = struct.unpack_from('<I', data, 0x3c)[0]
                    if struct.unpack_from('<H', data, pe + 4)[0] == 0x1c4:
                        native[name] = data
            return names, native
_, before = payload(266)
names, after = payload(int(sys.argv[1]) if len(sys.argv) > 1 else 267)
assert not any('warp' in name.lower() for name in names), 'WARP files remain in the ARM32 package'
removed = [name for name in before if name.lower().endswith('amugram.warp.dll')]
assert len(removed) == 1
del before[removed[0]]
assert len(after) == 20 and before.keys() == after.keys(), 'Unexpected change to native payload'
assert all(before[name] == after[name] for name in before), 'Remaining native ARM32 DLL changed'
print('PASS: WARP DLL/assets absent; remaining 20 native ARM32 DLLs unchanged, including calls/WebRTC/OpenSSL.')
