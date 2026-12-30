from pathlib import Path
import hashlib
import io
import zipfile

root = Path(__file__).resolve().parents[2]
packages = root / 'Amugram/AppPackages'
def payload(version):
    bundle = packages / f'Amugram_26.10.6012.{version}_Debug_Test' / f'Amugram_26.10.6012.{version}_arm_Debug.appxbundle'
    with zipfile.ZipFile(bundle) as outer:
        name = next(n for n in outer.namelist() if '_arm_' in n.lower() and n.endswith('.appx'))
        return zipfile.ZipFile(io.BytesIO(outer.read(name)))

old, new = payload(231), payload(244)
dlls = [n for n in new.namelist() if n.lower().endswith('.dll')]
assert len(dlls) == 150, len(dlls)
for name in dlls:
    assert new.read(name) == old.read(name), name
native = (packages / 'Amugram_26.10.6012.238_Debug_Test/native-sha256.txt').read_text().splitlines()
output = packages / 'Amugram_26.10.6012.244_Debug_Test'
hashes = []
for line in native:
    name, expected = line.split()
    digest = hashlib.sha256(new.read(name)).hexdigest()
    assert digest == expected, name
    hashes.append(f'{name} {digest}')
(output / 'native-sha256.txt').write_text('\n'.join(hashes) + '\n')
(output / 'README-formatting.md').write_bytes((root / 'Tools/modern-backport/README-PHASE24.36.md').read_bytes())
print(f'PASS: .244: {len(dlls)} packaged DLLs unchanged from .231; {len(hashes)} native hashes verified; checklist included.')
