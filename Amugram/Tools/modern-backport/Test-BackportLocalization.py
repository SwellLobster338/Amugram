from pathlib import Path
import re, json, xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[2]
inventory = json.loads((Path(__file__).parent / 'localization-inventory.json').read_text(encoding='utf-8'))
languages = {}
for lang in ['en', 'ru']:
    nodes = ET.parse(root / f'Amugram/Strings/{lang}/Additional.resw').getroot().findall('data')
    keys = [n.get('name') for n in nodes]
    assert len(keys) == len(set(keys)), ('Duplicate resource', lang)
    languages[lang] = {n.get('name'): n.findtext('value') or '' for n in nodes}
count = 0
for i, value in enumerate(inventory):
    if value in {'перед', 'фронт', 'зад', 'основ'}: continue
    key = f'BackportText{i:03}'
    assert key in languages['en'] and key in languages['ru'], key
    assert languages['en'][key] and not re.search('[А-Яа-яЁё]', languages['en'][key]), key
    assert languages['ru'][key] == value.replace('\\n', '\n').replace('\\"', '"').replace('\\t', '\t'), key
    count += 1
for paths in inventory.values():
    for name in paths:
        text = Path(name).read_text(encoding='utf-8-sig')
        for key in re.findall(r'Additional\.(BackportText\d+)', text):
            assert key in languages['en'], (name, key)
for name in ['Views/MainPage.xaml', 'Views/ChatView.xaml', 'Views/VoIPPage.xaml']:
    text = (root / 'Amugram' / name).read_text(encoding='utf-8')
    for key in re.findall(r'Additional\.(\w+)', text):
        assert key in languages['en'] and key in languages['ru'], (name, key)
for name in ['Controls/FormattedTextBox.cs', 'Controls/Messages/MessageBubble.Rich.cs', 'Common/RichMessageText.cs']:
    text = (root / 'Amugram' / name).read_text(encoding='utf-8-sig')
    for key in re.findall(r'Additional\.(\w+)', text):
        assert key in languages['en'] and key in languages['ru'], (name, key)
        assert not re.search('[А-Яа-яЁё]', languages['en'][key]), (name, key)
print('PASS:', count, 'English/Russian literals; unique keys, Russian preservation, English fallback and XAML references.')
