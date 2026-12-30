"""Compare preserved native binaries and resolve their CRT imports for both packages."""
import io
from pathlib import Path
import sys
import zipfile

tools = Path(__file__).resolve().parent
scope = {}
exec((tools / 'Test-TdLibRetail.py').read_text().split('root = Path(__file__)')[0], scope)
PE = scope['PE']
root = tools.parents[1] / 'Amugram/AppPackages'
version = sys.argv[1] if len(sys.argv) > 1 else '279'
release = len(sys.argv) > 2 and sys.argv[2].lower() == 'release'
suffix = '' if release else '_Debug'

def core(version, suffix):
    folder = root / f'Amugram_26.10.6012.{version}{suffix}_Test'
    with zipfile.ZipFile(folder / f'Amugram_26.10.6012.{version}_arm{suffix}.appxbundle') as bundle:
        name = next(n for n in bundle.namelist() if '_arm' in n.lower() and n.endswith('.appx'))
        return folder, zipfile.ZipFile(io.BytesIO(bundle.read(name)))

_, before = core('277', '_Debug')
folder, app = core(version, suffix)
assert not any('warp' in name.lower() for name in app.namelist()), 'Removed tunnel reintroduced'
preserved = []
for name in before.namelist():
    if not name.endswith('.dll'):
        continue
    try:
        PE(before.read(name))
    except AssertionError:
        continue
    if release and name.lower() == 'clrcompression.dll':
        continue  # .NET Native supplies its own managed-runtime compression library.
    assert name in app.namelist(), ('Missing retained native binary', name)
    assert app.read(name) == before.read(name), ('Retained native binary changed', name)
    preserved.append(name)
assert len(preserved) == (19 if release else 20), preserved
assert 'Telegram.Native.Calls.dll' in preserved
assert 'Unigram.Native.dll' in preserved and 'Unigram.Native.Media.dll' in preserved

available = {n.lower(): app.read(n) for n in app.namelist() if n.endswith('.dll')}
for dependency in (folder / 'Dependencies/ARM').glob('*.appx'):
    with zipfile.ZipFile(dependency) as framework:
        for name in framework.namelist():
            if name.endswith('.dll'):
                available.setdefault(Path(name).name.lower(), framework.read(name))
checked = 0
for name in preserved:
    for dependency, symbols in PE(app.read(name)).imports().items():
        if dependency in available:
            assert symbols <= PE(available[dependency]).exports(), (name, dependency, symbols - PE(available[dependency]).exports())
            checked += 1
        elif '140d' in dependency or dependency == 'ucrtbased.dll':
            raise AssertionError((name, 'Missing native runtime', dependency))
print(f'PASS: {len(preserved)} retained ARM32 binaries unchanged; {checked} local/framework import tables resolved; calls/WebRTC preserved.')
