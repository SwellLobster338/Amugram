from pathlib import Path
import json, sys
root = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(root / 'output/test-tools'))
import zxingcpp
from PIL import Image, ImageDraw
import xml.etree.ElementTree as ET
folder = root / 'output/tests272/qr'
tokens = json.loads((folder / 'tokens.json').read_text(encoding='utf-8-sig'))
page = ET.parse(root / 'Amugram/Amugram/Views/SignIn/SignInPage.xaml')
logo = next(e for e in page.iter() if e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name') == 'Logo1Panel')
assert logo.get('Visibility') == 'Visible'
logo_ratio = float(logo.get('Width')) / 240
for i, text in enumerate(tokens):
    with Image.open(folder / f'{i}.pgm') as image:
        for side in (image.width, 240, 360):
            rendered = image.resize((side, side), Image.Resampling.BILINEAR)
            for with_logo in (False, True):
                composited = rendered.copy()
                if with_logo:
                    # A fully opaque circle is a conservative occlusion test:
                    # even the white plane cannot accidentally help decoding.
                    r = side * logo_ratio / 2
                    ImageDraw.Draw(composited).ellipse((side/2-r,side/2-r,side/2+r,side/2+r), fill=255)
                decoded = zxingcpp.read_barcode(composited)
                assert decoded is not None and decoded.text == text, (i, side, with_logo, decoded)
print('PASS: independent ZXing decoder recovers all 3 tokens at native/240/360 px, with and without the actual XAML logo footprint.')
