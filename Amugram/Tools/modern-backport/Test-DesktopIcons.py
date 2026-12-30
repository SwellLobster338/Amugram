"""Check generated source geometry provenance and phone bitmap transparency."""
from pathlib import Path
import hashlib
import json
import struct
import subprocess
import sys
import zlib

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current'
asset = root / 'Assets/DesktopIcons'

def alpha_bounds(path):
    data = path.read_bytes()
    assert data[:8] == b'\x89PNG\r\n\x1a\n', path
    width, height, depth, color, _, _, interlace = struct.unpack_from('>IIBBBBB', data, 16)
    assert (width, height, depth, color, interlace) == (96, 96, 8, 6, 0), (path, 'Expected transparent 96px RGBA8 PNG')
    position = 8
    compressed = bytearray()
    while position < len(data):
        size = struct.unpack_from('>I', data, position)[0]
        kind = data[position+4:position+8]
        if kind == b'IDAT': compressed += data[position+8:position+8+size]
        position += size + 12
    raw = zlib.decompress(compressed)
    previous = bytearray(width * 4)
    points = []
    def paeth(a, b, c):
        p = a + b - c
        d = [abs(p-a), abs(p-b), abs(p-c)]
        return [a, b, c][d.index(min(d))]
    for y in range(height):
        offset = y * (width * 4 + 1)
        kind = raw[offset]
        row = bytearray(raw[offset+1:offset+1+width*4])
        for i in range(width * 4):
            left = row[i-4] if i >= 4 else 0
            above = previous[i]
            corner = previous[i-4] if i >= 4 else 0
            correction = [0, left, above, (left+above)//2, paeth(left, above, corner)][kind]
            row[i] = (row[i] + correction) & 255
        points += [(x, y) for x in range(width) if row[x*4+3] > 8]
        previous = row
    assert points, (path, 'Icon is transparent/empty')
    bounds = [min(x for x,y in points), min(y for x,y in points), max(x for x,y in points), max(y for x,y in points)]
    assert bounds[0] > 0 and bounds[1] > 0 and bounds[2] < 95 and bounds[3] < 95, (path, 'Icon touches/crosses the capture edge', bounds)
    assert len(points) < 96 * 96 * .8, (path, 'Opaque background captured')
    return bounds

names = ['Profile','Appearance','Privacy','Notifications','Data','PowerSaving','Folders','Devices','Language','Advanced','Business','AskQ','FAQ','Tips','PrivacyPolicy']
rows = []
for name in names:
    files = [source / f'Telegram/Assets/Icons/{name}.cs', asset / f'{name}.svg', asset / f'{name}.png']
    bounds = alpha_bounds(files[-1])
    rows.append(dict(name=name, source_sha256=hashlib.sha256(files[0].read_bytes()).hexdigest(), svg_sha256=hashlib.sha256(files[1].read_bytes()).hexdigest(), png_sha256=hashlib.sha256(files[2].read_bytes()).hexdigest(), alpha_bounds=bounds))
manifest = here / 'DESKTOP-ICON-SNAPSHOTS.json'
snapshot = dict(source_commit=subprocess.check_output(['git', '-C', str(source), 'rev-parse', 'HEAD'], text=True).strip(), frame='Normal at progress 0', pixels=96, icons=rows)
if '--record' in sys.argv:
    manifest.write_text(json.dumps(snapshot, indent=2) + '\n', encoding='utf-8')
else:
    assert json.loads(manifest.read_text(encoding='utf-8')) == snapshot, 'Source/geometry/bitmap changed; re-export and inspect before recording a new icon snapshot'
print('PASS: 15 original source icon snapshots, provenance hashes, 96px RGBA transparency, nonempty geometry and unclipped capture bounds.')
