"""Verify bundle/app block hashes and identity without installing or launching it."""
from pathlib import Path
import base64, hashlib, io, sys, zipfile
import xml.etree.ElementTree as ET

app_root = Path(__file__).resolve().parents[2] / 'Amugram'
version = sys.argv[1] if len(sys.argv) > 1 else '272'
release = len(sys.argv) > 2 and sys.argv[2].lower() == 'release'
local_identity = len(sys.argv) > 3 and sys.argv[3].lower() == 'local'
suffix = '' if release else '_Debug'
folder = app_root / f'AppPackages/Amugram_26.12.6229.{version}{suffix}_Test'
path = folder / f'Amugram_26.12.6229.{version}_arm{suffix}.appxbundle'
ns = '{http://schemas.microsoft.com/appx/2010/blockmap}'

def check_blocks(archive):
    names = {name.replace('\\', '/'): name for name in archive.namelist()}
    blockmap = ET.fromstring(archive.read(names['AppxBlockMap.xml']))
    count = 0
    for file in blockmap.findall(ns + 'File'):
        data = archive.read(names[file.get('Name').replace('\\', '/')])
        assert len(data) == int(file.get('Size')), file.get('Name')
        blocks = file.findall(ns + 'Block')
        assert len(blocks) == (len(data) + 65535) // 65536 or len(data) == 0
        for i, block in enumerate(blocks):
            assert hashlib.sha256(data[i*65536:(i+1)*65536]).digest() == base64.b64decode(block.get('Hash')), file.get('Name')
        count += 1
    return count

with zipfile.ZipFile(path) as bundle:
    bundles = check_blocks(bundle)
    core_name = next(name for name in bundle.namelist() if '_arm' in name.lower() and name.endswith('.appx'))
    with zipfile.ZipFile(io.BytesIO(bundle.read(core_name))) as core:
        files = check_blocks(core)
        names = {name.replace('\\', '/') for name in core.namelist()}
        assert 'Common/Qr/LICENSE' in names, 'QR license missing'
        assert not any(name.lower().endswith('.pfx') for name in names), 'Private signing key packaged'
        manifest = ET.fromstring(core.read('AppxManifest.xml'))
        if int(version) >= 74:
            assert core.read('Assets/Themes/Palette.xml') == (app_root / 'Assets/Themes/Palette.xml').read_bytes(), 'Stale/missing live palette asset'
        identity = next(item for item in manifest if item.tag.endswith('}Identity'))
        assert identity.get('Version') == f'26.12.6229.{version}'
        assert identity.get('Name') == 'SwellLobster338.Amugram'
        expected_publisher = ('CN=SwellLobster338' if local_identity else
                              'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02')
        assert identity.get('Publisher') == expected_publisher
        assert identity.get('ProcessorArchitecture') == 'arm'
        families = [item for item in manifest.iter() if item.tag.endswith('}TargetDeviceFamily')]
        for family in families:
            assert tuple(map(int, family.get('MinVersion').split('.'))) <= (10, 0, 15063, 0), family.attrib
        print('PASS: SHA256 block maps for', bundles, 'bundle files and', files, 'ARM app files; identity/version/publisher/ARM32, Mobile 15063 minimum, QR license and signing-key exclusion.')
        print('Target families:', [family.attrib for family in families])
print('Bundle SHA256:', hashlib.sha256(path.read_bytes()).hexdigest())
