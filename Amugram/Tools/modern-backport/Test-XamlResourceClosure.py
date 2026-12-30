"""Resolve literal resource dependencies in the reachable Mobile XAML dictionaries.

Generic.xaml is a control theme dictionary, not a page's global dictionary.
This distinction catches styles that compile but fail during LoadComponent.
SDK/WinUI keys are inventories, not a claim of successful on-device rendering.
"""
from pathlib import Path
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
X = '{http://schemas.microsoft.com/winfx/2006/xaml}'
ref_pattern = re.compile(r'\{(?:StaticResource|ThemeResource)\s+([^},\s]+)')
cache = {}

def enabled(node):
    condition = re.search(r'IsApiContract(NotPresent|Present)\(Windows.Foundation.UniversalApiContract,\s*(\d+)\)', node.tag)
    if condition:
        present = int(condition[2]) <= 4  # Windows 10 Mobile 15063.
        return not present if condition[1] == 'NotPresent' else present
    return True

def nodes(node):
    if not enabled(node):
        return
    yield node
    for child in node:
        yield from nodes(child)

def document(path):
    path = path.resolve()
    if path not in cache:
        cache[path] = ET.parse(path).getroot()
    return cache[path]

def definitions(path):
    return {n.attrib[X+'Key']: n for n in nodes(document(path)) if X+'Key' in n.attrib}

def references(element):
    refs = set()
    for n in nodes(element):
        for value in n.attrib.values():
            refs.update(ref_pattern.findall(value))
        if n.tag.rsplit('}', 1)[-1] in ('StaticResource', 'ThemeResource') and 'ResourceKey' in n.attrib:
            refs.add(n.attrib['ResourceKey'])
    return refs

def source_path(value, owner):
    if value.startswith('ms-appx:///'):
        return root / value[len('ms-appx:///'):]
    if ':' not in value:
        return owner.parent / value
    return None

def merged(path):
    result, seen = [], set()
    def visit(p):
        p = p.resolve()
        if p in seen:
            return
        seen.add(p); result.append(p)
        for n in nodes(document(p)):
            if n.tag.rsplit('}', 1)[-1] == 'ResourceDictionary' and 'Source' in n.attrib:
                target = source_path(n.attrib['Source'], p)
                if target is not None and target.is_file():
                    visit(target)
    visit(path)
    return result

global_files = merged(root / 'App.xaml')
# Instantiated in App.xaml through common:Theme and themes:Messages.
for name in ['Themes/ThemeGreen.xaml', 'Themes/Messages.xaml']:
    global_files.extend(merged(root / name))
global_files = list(dict.fromkeys(global_files))
global_keys = {}
for path in global_files:
    for key, element in definitions(path).items():
        global_keys[key] = (path, element)

theme_code = (root / 'Common/Theme.cs').read_text(encoding='utf-8-sig')
dynamic_keys = set(re.findall(r'this\.Add\("([^"\n]+)"', theme_code))
palette = ET.parse(root / 'Assets/Themes/Palette.xml').getroot()
dynamic_keys.update(n.attrib['k'] for n in palette.iter('r'))

sdk = Path('C:/Program Files (x86)/Windows Kits/10/DesignTime/CommonConfiguration/Neutral/UAP/10.0.18362.0/Generic')
nuget_root = Path(os.environ.get('NUGET_PACKAGES') or (Path(os.environ['USERPROFILE']) / '.nuget' / 'packages'))
winui = nuget_root / 'microsoft.ui.xaml/2.4.2/lib/uap10.0/Microsoft.UI.Xaml/Themes/Generic.xaml'
stock_keys = set()
for path in [sdk / 'generic.xaml', sdk / 'themeresources.xaml', winui]:
    if not path.is_file():
        raise FileNotFoundError('Resource inventory unavailable: ' + str(path))
    stock_keys.update(definitions(path))
global_available = set(global_keys) | dynamic_keys | stock_keys

project = ET.parse(root / 'Amugram.csproj').getroot()
compiled = {n.attrib['Include'].replace('\\', '/') for n in project.iter() if n.tag.endswith('}Page') and 'Include' in n.attrib}
targets = sorted(root / path for path in compiled if path.startswith(('Views/Desktop/', 'Views/Settings/', 'Controls/Desktop')))
targets.append(root / 'Views/SettingsPage.xaml')
missing, checked, checked_defs = [], set(), set()

def inspect_refs(path, element, available, owner):
    for key in references(element):
        if key not in available:
            missing.append(dict(file=path.relative_to(root).as_posix(), resource=key, owner=owner))
        elif key in global_keys and key not in checked_defs:
            checked_defs.add(key)
            p, node = global_keys[key]
            inspect_refs(p, node, global_available | set(definitions(p)), 'resource:' + key)

for path in targets:
    local_files = merged(path)
    local_keys = set().union(*(set(definitions(p)) for p in local_files))
    for p in local_files:
        inspect_refs(p, document(p), global_available | local_keys, path.relative_to(root).as_posix())
        checked.add(p)

# Implicit styles for imported custom controls resolve inside Generic.xaml.
generic = root / 'Themes/Generic.xaml'
own = set(definitions(generic))
for node in nodes(document(generic)):
    if node.tag.rsplit('}', 1)[-1] == 'Style' and 'Desktop' in node.attrib.get('TargetType', ''):
        inspect_refs(generic, node, global_available | own, node.attrib['TargetType'])

unique = sorted({(v['file'], v['resource'], v['owner']) for v in missing})
report = dict(target='Windows 10 Mobile 15063', pages=len(targets), dictionaries=len(checked),
              limitation='Stock inventories are from SDK18362 and packaged WinUI2.4; this test does not validate rendering or all platform API availability.',
              missing=[dict(file=f, resource=r, owner=o) for f, r, o in unique])
(here / 'XAML-RESOURCE-AUDIT.json').write_text(json.dumps(report, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
for f, r, o in unique[:70]:
    print(f'MISSING {r}: {f} ({o})')
if unique:
    print(f'FAIL: {len(unique)} unresolved resource references across {len(targets)} pages. See XAML-RESOURCE-AUDIT.json.')
    sys.exit(1)
print(f'PASS: resource closure for {len(targets)} pages and imported Desktop control styles; page globals are separate from Generic.xaml. Rendering/device validation is still required.')
