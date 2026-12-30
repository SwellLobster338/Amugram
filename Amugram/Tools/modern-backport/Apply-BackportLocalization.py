"""Move inventoried UI literals to local resources, without querying Telegram's language pack."""
from pathlib import Path
import json, re, html

root = Path(__file__).resolve().parents[2]
inventory = json.loads((Path(__file__).parent / 'localization-inventory.json').read_text(encoding='utf-8'))
english = (Path(__file__).parent / 'backport-english.txt').read_text(encoding='utf-8').splitlines()
assert len(english) == len(inventory), (len(english), len(inventory))
excluded = {'перед', 'фронт', 'зад', 'основ'}  # Camera-name matching, not displayed UI.
mapping = {text: (f'BackportText{i:03}', en) for i, (text, en) in enumerate(zip(inventory, english)) if text not in excluded}
files = {p for paths in inventory.values() for p in paths}
literal = re.compile(r'(?<![$@])"(?:[^"\\]|\\.)*"')
for name in files:
    path = Path(name)
    data = path.read_bytes()
    text = data.decode('utf-8-sig')
    def replace(match):
        value = match.group()[1:-1]
        if value not in mapping: return match.group()
        key, _ = mapping[value]
        return f'Amugram.Services.LocaleService.Current.GetString("Additional.{key}")'
    updated = '\n'.join(line if line.lstrip().startswith('//') else literal.sub(replace, line) for line in text.split('\n'))
    if updated != text:
        path.write_bytes((b'\xef\xbb\xbf' if data.startswith(b'\xef\xbb\xbf') else b'') + updated.encode('utf-8'))
for language in ['en', 'ru']:
    path = root / f'Amugram/Strings/{language}/Additional.resw'
    text = path.read_text(encoding='utf-8-sig')
    entries = []
    for value, (key, en) in mapping.items():
        if f'name="{key}"' in text: continue
        localized = value if language == 'ru' else en
        localized = localized.replace('\\n', '\n').replace('\\"', '"').replace('\\t', '\t')
        entries.append(f'  <data name="{key}" xml:space="preserve"><value>{html.escape(localized)}</value></data>')
    text = text.replace('</root>', '\n'.join(entries) + '\n</root>')
    path.write_text(text, encoding='utf-8')
print(f'Localized {len(mapping)} UI literals in {len(files)} source files, English/Russian resources.')
