"""Export the existing XAML color dependency graph for the live palette engine."""
from pathlib import Path
import xml.etree.ElementTree as E

app = Path(__file__).resolve().parents[2] / 'Amugram'
ns = {'p': 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
key = '{http://schemas.microsoft.com/winfx/2006/xaml}Key'
out = E.Element('palettes')
app_themes = E.parse(app / 'App.xaml').find('.//p:ResourceDictionary.ThemeDictionaries', ns)
for source in ('ThemeGreen', 'ThemeSystem'):
    themes = E.parse(app / f'Themes/{source}.xaml').find('p:ResourceDictionary.ThemeDictionaries', ns)
    for theme in themes:
        mode = theme.get(key)
        palette = E.SubElement(out, 'palette', source=source, mode=mode)
        entries = {}
        app_theme = next(t for t in app_themes if t.get(key) == ('Default' if mode == 'Dark' else 'Light'))
        accent = E.parse(app / 'Themes/Accent.xaml').getroot()
        accent_themes = accent.find('p:ResourceDictionary.ThemeDictionaries', ns)
        accent_theme = next((t for t in accent_themes if t.get(key) == mode or mode == 'Dark' and t.get(key) == 'Default'), []) if accent_themes is not None else []
        for element in list(theme) + list(app_theme) + list(accent) + list(accent_theme):
            name, tag = element.get(key), element.tag.split('}')[-1]
            if not name or tag not in ('Color', 'SolidColorBrush', 'StaticResource'):
                continue
            value = element.get('ResourceKey') if tag == 'StaticResource' else element.get('Color') if tag == 'SolidColorBrush' else (element.text or '').strip()
            if not value:
                continue
            if value.startswith('{'):
                value = value.split(' ', 1)[1].rstrip('}')
            entries[name] = dict(k=name, t={'Color':'c','SolidColorBrush':'b','StaticResource':'a'}[tag], v=value, o=element.get('Opacity', '1'))
        for attrs in entries.values():
            E.SubElement(palette, 'r', attrs)
E.indent(out)
target = app / 'Assets/Themes/Palette.xml'
target.parent.mkdir(parents=True, exist_ok=True)
E.ElementTree(out).write(target, encoding='utf-8', xml_declaration=True)
print('Exported', sum(len(p) for p in out), 'palette entries from existing XAML.')
