"""Verify final ARM payload, retained native binaries and new transport ABI."""
from pathlib import Path
import hashlib
import io
import re
import struct
import zipfile
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[2]
def package(version):
    folder = root / f'Amugram/AppPackages/Amugram_26.10.6012.{version}_Debug_Test'
    bundle = zipfile.ZipFile(next(folder.glob('*.appxbundle')))
    payload = next(n for n in bundle.namelist() if n.lower().endswith('_arm_debug.appx'))
    return zipfile.ZipFile(io.BytesIO(bundle.read(payload)))
old, new = package(251), package(252)
kept = []
for name in old.namelist():
    if not name.lower().endswith('.dll'):
        continue
    data = old.read(name)
    if data[:2] != b'MZ':
        continue
    offset = struct.unpack_from('<I', data, 0x3c)[0]
    if struct.unpack_from('<H', data, offset+4)[0] == 0x1c4:
        assert data == new.read(name), ('Retained native binary changed', name)
        kept.append(name)
data = new.read('Amugram.Warp.dll')
assert data == (root/'Libraries/Warp/bin/arm/Amugram.Warp.dll').read_bytes(), 'Packaged WARP DLL is stale'
offset = struct.unpack_from('<I', data, 0x3c)[0]
assert struct.unpack_from('<H', data, offset+4)[0] == 0x1c4
assert b'VCRUNTIME140_APP.dll' in data and b'VCRUNTIME140.dll' not in data
assert b'warp_test_echo' not in data, 'Test server leaked into phone DLL'
source=(root/'Amugram/Services/WarpProxyService.cs').read_text(encoding='utf-8')
for symbol in re.findall(r'extern (?:int|void) (warp_\w+)\(', source):
    assert symbol.encode()+b'\0' in data, ('Missing P/Invoke export', symbol)
manifest=ET.fromstring(new.read('AppxManifest.xml'))
ns={'a':'http://schemas.microsoft.com/appx/manifest/foundation/windows10'}
identity=manifest.find('a:Identity',ns)
assert identity.get('Version')=='26.10.6012.252'
assert identity.get('ProcessorArchitecture')=='arm'
assert 'Amugram' in identity.get('Name')
print('PASS: .252 ARM32 package; all',len(kept),'existing ARM DLLs unchanged; WARP DLL matches source build and P/Invoke ABI; UWP CRT; test server excluded.')
print('Bundle SHA256:',hashlib.sha256(next((root/'Amugram/AppPackages/Amugram_26.10.6012.252_Debug_Test').glob('*.appxbundle')).read_bytes()).hexdigest())
