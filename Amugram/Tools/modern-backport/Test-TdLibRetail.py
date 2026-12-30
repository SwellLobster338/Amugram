"""Check native compatibility and actual packaged SDK selection, without ARM execution."""
from pathlib import Path
import io
import sys
import struct
import zipfile
import xml.etree.ElementTree as ET


class PE:
    def __init__(self, data):
        self.data = data
        header = self.u32(0x3c)
        assert data[header:header + 4] == b'PE\0\0'
        assert self.u16(header + 4) == 0x1c4, 'Expected ARM32'
        count, optional_size = self.u16(header + 6), self.u16(header + 20)
        optional = header + 24
        assert self.u16(optional) == 0x10b
        self.directories = optional + 96
        self.sections = []
        for i in range(count):
            at = optional + optional_size + i * 40
            size, rva, raw_size, raw = struct.unpack_from('<4I', data, at + 8)
            self.sections.append((rva, max(size, raw_size), raw))

    def u16(self, at):
        return struct.unpack_from('<H', self.data, at)[0]

    def u32(self, at):
        return struct.unpack_from('<I', self.data, at)[0]

    def offset(self, rva):
        for start, size, raw in self.sections:
            if start <= rva < start + size:
                return raw + rva - start
        raise AssertionError(('Unmapped RVA', rva))

    def string(self, rva):
        at = self.offset(rva)
        return self.data[at:self.data.index(b'\0', at)].decode('ascii')

    def exports(self):
        rva = self.u32(self.directories)
        if not rva:
            return set()
        table = self.offset(rva)
        count = self.u32(table + 24)
        names = self.offset(self.u32(table + 32))
        return {self.string(self.u32(names + 4 * i)) for i in range(count)}

    def imports(self):
        rva = self.u32(self.directories + 8)
        result = {}
        if not rva:
            return result
        descriptor = self.offset(rva)
        while self.u32(descriptor + 12):
            name = self.string(self.u32(descriptor + 12)).lower()
            thunk = self.offset(self.u32(descriptor) or self.u32(descriptor + 16))
            symbols = set()
            while self.u32(thunk):
                value = self.u32(thunk)
                symbols.add('#' + str(value & 0xffff) if value & 0x80000000 else self.string(value + 2))
                thunk += 4
            result[name] = symbols
            descriptor += 20
        return result


root = Path(__file__).resolve().parents[2]
sdk = Path.home() / 'AppData/Local/Microsoft SDKs/UAP/v0.8.0.0/ExtensionSDKs/Telegram.Td.UWP/1.0'
version = ET.parse(root / 'Amugram/Package.appxmanifest').getroot().find(
    '{http://schemas.microsoft.com/appx/manifest/foundation/windows10}Identity').get('Version')
release = len(sys.argv) > 1 and sys.argv[1].lower() == 'release'
suffix = '' if release else '_Debug'
package_folder = root / f'Amugram/AppPackages/Amugram_{version}{suffix}_Test'
bundle_path = package_folder / f'Amugram_{version}_arm{suffix}.appxbundle'
bundle = zipfile.ZipFile(bundle_path)
app = zipfile.ZipFile(io.BytesIO(bundle.read(next(n for n in bundle.namelist()
    if '_arm' in n.lower() and n.endswith('.appx')))))
native = ('Telegram.Td.dll', 'libcrypto-1_1-arm.dll', 'libssl-1_1-arm.dll', 'zlib1.dll')
for name in native:
    assert app.read(name) == (sdk / 'Redist/Retail/ARM' / name).read_bytes(), name
    PE(app.read(name))
assert app.read('Telegram.Td.winmd') == (sdk / 'References/CommonConfiguration/ARM/Telegram.Td.winmd').read_bytes()

for name in native[:-1]:
    old_imports = PE((sdk / 'Redist/Debug/ARM' / name).read_bytes()).imports()
    for dependency, symbols in PE(app.read(name)).imports().items():
        if dependency.startswith('api-ms-win-core-') or dependency in ('ws2_32.dll', 'crypt32.dll', 'normaliz.dll'):
            assert symbols <= old_imports.get(dependency, set()), (name, dependency, 'additional Windows API')

# RLottie and TDLib must resolve every imported zlib export after replacing zlib.
zlib_exports = PE(app.read('zlib1.dll')).exports()
zlib_users = []
for name in app.namelist():
    if name.lower().endswith('.dll'):
        data = app.read(name)
        header = struct.unpack_from('<I', data, 0x3c)[0]
        if struct.unpack_from('<H', data, header + 4)[0] != 0x1c4:
            continue  # managed AnyCPU dependencies
        required = PE(data).imports().get('zlib1.dll', set())
        if required:
            assert required <= zlib_exports, (name, required - zlib_exports)
            zlib_users.append(name)
assert any('rlottie' in n.lower() for n in zlib_users), zlib_users
assert 'Telegram.Td.dll' in zlib_users

# The retained Debug VCLibs framework includes both retail and debug runtime DLLs.
dependency_path = package_folder / 'Dependencies/ARM/Microsoft.VCLibs.ARM.Debug.14.00.appx'
runtime = zipfile.ZipFile(dependency_path)
runtime_files = {n.lower(): n for n in runtime.namelist()}
for name in native:
    for dependency, symbols in PE(app.read(name)).imports().items():
        if dependency in runtime_files:
            assert symbols <= PE(runtime.read(runtime_files[dependency])).exports(), (name, dependency)
        elif dependency in (n.lower() for n in native):
            actual = next(n for n in native if n.lower() == dependency)
            assert symbols <= PE(app.read(actual)).exports(), (name, dependency)
print('PASS:', version, 'Retail ARM32 TDLib/OpenSSL/zlib; shared WinMD; all zlib and CRT imports resolve.')
print('zlib users:', ', '.join(zlib_users))
