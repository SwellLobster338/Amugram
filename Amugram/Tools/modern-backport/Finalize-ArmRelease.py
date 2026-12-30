"""Prepare a .NET Native Release bundle with the verified existing ARM binaries.

The build uses Debug VCLibs for existing media DLLs. Some SDK cache combinations
also select Debug TDLib redistributables; explicitly retain the verified payload.
Packing/signing is deliberately separate, using the installed Windows SDK tools.
"""
from pathlib import Path
import io
import sys
import zipfile

tools = Path(__file__).resolve().parent
root = tools.parents[1]
version = sys.argv[1] if len(sys.argv) > 1 else '279'
packages = root / 'Amugram/AppPackages'
baseline = packages / 'Amugram_26.10.6012.277_Debug_Test/Amugram_26.10.6012.277_arm_Debug.appxbundle'
release = packages / f'Amugram_26.10.6012.{version}_Test/Amugram_26.10.6012.{version}_arm.appxbundle'
work = root / f'_chat_archives/release{version}-verified-native'
work.mkdir(exist_ok=False)
bundle_dir = work / 'bundle'
core_dir = work / 'core'
bundle_dir.mkdir()
core_dir.mkdir()
scope = {}
exec((tools / 'Test-TdLibRetail.py').read_text().split('root = Path(__file__)')[0], scope)
PE = scope['PE']

with zipfile.ZipFile(release) as bundle:
    app_names = [name for name in bundle.namelist() if name.endswith('.appx')]
    core_name = next(name for name in app_names if '_arm' in name.lower())
    for name in app_names:
        assert Path(name).name == name, name
        (bundle_dir / name).write_bytes(bundle.read(name))
    with zipfile.ZipFile(io.BytesIO(bundle.read(core_name))) as app:
        for name in app.namelist():
            if name in ('AppxSignature.p7x', 'AppxBlockMap.xml', '[Content_Types].xml', 'AppxMetadata/CodeIntegrity.cat'):
                continue
            target = core_dir / name
            assert target.resolve().is_relative_to(core_dir.resolve()), name
            if not name.endswith('/'):
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(app.read(name))
with zipfile.ZipFile(baseline) as bundle:
    name = next(name for name in bundle.namelist() if '_arm' in name.lower() and name.endswith('.appx'))
    with zipfile.ZipFile(io.BytesIO(bundle.read(name))) as app:
        count = 0
        for name in app.namelist():
            if not name.endswith('.dll') or name.lower() == 'clrcompression.dll':
                continue
            try:
                PE(app.read(name))
            except AssertionError:
                continue
            assert Path(name).name == name, name
            (core_dir / name).write_bytes(app.read(name))
            count += 1
        assert count == 19, count
print('Prepared', work, 'with', count, 'retained native libraries; core entry:', core_name)
