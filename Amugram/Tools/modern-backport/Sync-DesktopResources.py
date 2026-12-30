"""Export exact pinned Desktop English fallback strings used by Mobile views.

Translations first resolve through Telegram's active language pack; these are
fallbacks, not a second independently maintained translation catalogue.
"""
from pathlib import Path
import re
import shutil
import xml.etree.ElementTree as ET
from html import escape

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
strings = {s.attrib['name']: ''.join(s.itertext()) for s in ET.parse(source / 'Strings/en/Resources.xml').getroot().findall('string')}
keys = {'FilterExistingChats', 'FilterNewChats', 'FilterContacts', 'FilterNonContacts', 'AccDescrMoreOptions', 'TextPlaceholder'}
keys.update({'NotificationsPrivateChats', 'NotificationsGroups', 'NotificationsChannels', 'NoSound'})
for view in list((root / 'Views/Desktop').glob('*.xaml')) + list((root / 'Controls').glob('Desktop*.xaml')):
    body = view.read_text(encoding='utf-8-sig')
    body = body.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
    view.write_text(body, encoding='utf-8-sig')
    keys.update(re.findall(r'CustomResource Desktop\.([A-Za-z0-9_]+)', body))
for view in list((root / 'Views/Desktop').glob('*.cs')) + list((root / 'Controls').glob('Desktop*.cs')):
    body = view.read_text(encoding='utf-8-sig')
    keys.update(re.findall(r'Label\("([A-Za-z0-9_]+)"\)', body))
    keys.update(re.findall(r'GetString\("Desktop\.([A-Za-z0-9_]+)"\)', body))
    keys.update(key for key in re.findall(r'"(Business[A-Za-z0-9_]+)"', body) if key in strings)
    for plural in re.findall(r'Locale.Declension\("Desktop\.([A-Za-z0-9_]+)"', body):
        keys.update(plural + '_' + form for form in ['zero', 'one', 'two', 'few', 'many', 'other'] if plural + '_' + form in strings)
for view in list((root / 'Views/Settings').rglob('*.xaml')) + [root / 'Views/SettingsPage.xaml']:
    keys.update(re.findall(r'CustomResource Desktop\.([A-Za-z0-9_]+)', view.read_text(encoding='utf-8-sig')))
for view in (root / 'Views/Settings').rglob('*.cs'):
    keys.update(re.findall(r'PublicLabel\("([A-Za-z0-9_]+)"\)', view.read_text(encoding='utf-8-sig')))
missing = keys - strings.keys()
if missing:
    raise RuntimeError('Missing upstream strings: ' + ', '.join(sorted(missing)))
path = root / 'Strings/en/Additional.resw'
text = path.read_text(encoding='utf-8-sig')
for key in sorted(keys):
    name = 'Desktop' + key
    if re.search(r'<data\s+name="' + name + '"', text):
        continue
    value = strings[key].replace(r'\n', '\n').replace(r"\'", "'").replace(r'\"', '"')
    text = text.replace('</root>', f'  <data name="{name}" xml:space="preserve"><value>{escape(value)}</value></data>\n</root>')
path.write_text(text, encoding='utf-8-sig')
shutil.copyfile(source / 'Assets/Animations/BusinessLocation.tgs', root / 'Assets/Animations/DesktopBusinessLocation.tgs')
shutil.copyfile(source / 'Assets/Animations/BusinessHours.tgs', root / 'Assets/Animations/DesktopBusinessHours.tgs')
for name in ['BusinessGreet', 'BusinessAway', 'BusinessChatLinks', 'BusinessBots', 'BusinessReplies']:
    shutil.copyfile(source / f'Assets/Animations/{name}.tgs', root / f'Assets/Animations/Desktop{name}.tgs')
print(f'Validated {len(keys)} Desktop fallback strings; copied original Business animations.')
