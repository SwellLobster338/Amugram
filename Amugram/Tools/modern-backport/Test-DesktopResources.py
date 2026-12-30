"""Validate Desktop imports before shipping, without a device or paid requests."""
from pathlib import Path
import hashlib
import re
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[2] / 'Amugram'
upstream = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
fallback = {n.attrib['name']: n.findtext('value') for n in ET.parse(root / 'Strings/en/Additional.resw').getroot().findall('data')}
keys = set()
for path in list((root / 'Views/Desktop').glob('*')) + [root / 'Views/SettingsPage.xaml'] + list((root / 'Views/Settings').rglob('*.xaml')) + list((root / 'Controls').glob('Desktop*.xaml')) + list((root / 'Controls').glob('Desktop*.cs')):
    text = path.read_text(encoding='utf-8-sig')
    if path.suffix == '.xaml':
        ET.fromstring(text)
        keys.update(re.findall(r'CustomResource Desktop\.([A-Za-z0-9_]+)', text))
    if path.suffix == '.cs':
        keys.update(re.findall(r'Label\("([A-Za-z0-9_]+)"\)', text))
        keys.update(re.findall(r'GetString\("Desktop\.([A-Za-z0-9_]+)"\)', text))
        for plural in re.findall(r'Locale.Declension\("Desktop\.([A-Za-z0-9_]+)"', text):
            keys.update(plural + '_' + form for form in ['zero', 'one', 'two', 'few', 'many', 'other'])
for key in keys:
    assert fallback.get('Desktop' + key, '').strip(), f'Empty Desktop label: {key}'
assert hashlib.sha256((root / 'Assets/Fonts/DesktopTelegram.ttf').read_bytes()).digest() == hashlib.sha256((upstream / 'Assets/Fonts/Telegram.ttf').read_bytes()).digest(), 'Desktop icon font differs from source'
for name in ['BusinessLocation', 'BusinessHours', 'Passkey', 'BlockedChats']:
    assert (root / f'Assets/Animations/Desktop{name}.tgs').read_bytes() == (upstream / f'Assets/Animations/{name}.tgs').read_bytes(), f'{name} animation differs'
assert (root / 'Assets/DesktopShapes.dat').read_bytes() == (upstream / 'Assets/shapes.dat').read_bytes(), 'Shape recognition templates differ from source'
page = (root / 'Views/ModernFeaturePage.cs').read_text(encoding='utf-8-sig')
assert 'Resources["AppBackgroundBrush"]' in page, 'Feature host can reveal chat wallpaper'
business = (root / 'Views/Popups/BusinessSettingsPopup.cs').read_text(encoding='utf-8-sig')
for view in ['DesktopBusinessView', 'DesktopBusinessLocationView', 'DesktopBusinessHoursView']:
    assert 'new Amugram.Views.Desktop.' + view in business, f'{view} not reachable from navigation'
print(f'PASS: {len(keys)} Desktop labels populated; XAML valid; original icon font and animations unchanged; Business views reachable; opaque theme-aware feature background.')
for path in (root / 'Views/Settings').rglob('*.cs'):
    for key in re.findall(r'PublicLabel\("([A-Za-z0-9_]+)"\)', path.read_text(encoding='utf-8-sig')):
        assert fallback.get('Desktop' + key, '').strip(), f'Missing public profile photo label: {key}'
