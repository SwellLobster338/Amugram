"""Import the inline text editor and original text toolbar from PaintEntityLayer/PaintToolbar."""
from pathlib import Path
import copy
import re
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
P = 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'
X = 'http://schemas.microsoft.com/winfx/2006/xaml'
ET.register_namespace('', P); ET.register_namespace('x', X); ET.register_namespace('controls', 'using:Amugram.Controls')
layer = ET.parse(source / 'Controls/PaintEntityLayer.xaml').getroot()
style = copy.deepcopy(layer.find('{' + P + '}Grid.Resources')[0]); style.set('{' + X + '}Key', 'DesktopPaintTextBoxStyle')
resources = ET.Element('{' + P + '}ResourceDictionary'); resources.append(style); ET.indent(resources)
(root / 'Controls/DesktopPaintResources.xaml').write_text('<!-- Copyright (c) Fela Ameghino 2015-2026. GPL-3.0. PaintEntityLayer, Unigram 2738a528. -->\n' + ET.tostring(resources, encoding='unicode'), encoding='utf-8-sig')
toolbar = ET.parse(root / 'Controls/DesktopDrawToolbar.xaml').getroot()
view = ET.Element('{' + P + '}Grid', {'{' + X + '}Class': 'Amugram.Controls.DesktopTextToolbar'})
panel = ET.SubElement(view, '{' + P + '}Grid', {'Padding': '4,0,4,0', 'HorizontalAlignment': 'Center'})
columns = ET.SubElement(panel, '{' + P + '}Grid.ColumnDefinitions')
for i in range(8): ET.SubElement(columns, '{' + P + '}ColumnDefinition', {'Width': 'Auto'})
parts = {node.get('{' + X + '}Name'): node for node in toolbar.iter() if node.get('{' + X + '}Name')}
card = copy.deepcopy(parts['Card']); card.set('Grid.ColumnSpan', '8'); panel.append(card)
original = ET.parse(source / 'Controls/PaintToolbar.xaml').getroot()
options = copy.deepcopy(next(node for node in original.iter() if node.get('{' + X + '}Name') == 'TextOptions'))
options.set('Visibility', 'Visible'); options.set('Grid.ColumnSpan', '4')
for node in options.iter():
    if node.tag.startswith('{using:Telegram.Controls}'): node.tag = node.tag.replace('{using:Telegram.Controls}', '{using:Amugram.Controls}')
    if node.get('{' + X + '}Name') == 'FontButton': node.set('Width', '40')
    if node.get('{' + X + '}Name') == 'AlignButton': node.set('FontFamily', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
    for key, value in list(node.attrib.items()):
        node.set(key, value.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram'))
panel.append(options)
for column in [4, 6]: ET.SubElement(panel, '{' + P + '}Rectangle', {'Fill': '{ThemeResource SystemControlForegroundBaseMediumLowBrush}', 'Margin': '4,14,4,14', 'Width': '1', 'Grid.Column': str(column)})
for name, column in [('ColorButton', 5), ('ColorSwatchPanel', 5), ('WeightSlider', 7)]:
    part = copy.deepcopy(parts[name]); part.set('Grid.Column', str(column))
    if name == 'WeightSlider': part.set('Width', '80')
    panel.append(part)
for node in view.iter():
    for key, value in list(node.attrib.items()): node.set(key, re.sub(r'CustomResource (?!Desktop\.)([A-Za-z0-9_]+)', r'CustomResource Desktop.\1', value))
ET.indent(view)
(root / 'Controls/DesktopTextToolbar.xaml').write_text('<!-- Copyright (c) Fela Ameghino 2015-2026. GPL-3.0. PaintToolbar, Unigram 2738a528; narrow-screen sizing adapter. -->\n' + ET.tostring(view, encoding='unicode'), encoding='utf-8-sig')
path = root / 'Amugram.csproj'; text = path.read_text(encoding='utf-8-sig')
for entry in ['    <Compile Include="Controls\\DesktopPaintEntityLayer.cs" />', '    <Compile Include="Controls\\DesktopTextToolbar.xaml.cs"><DependentUpon>DesktopTextToolbar.xaml</DependentUpon></Compile>']:
    if entry not in text: text = text.replace('    <Compile Include="Controls\\DesktopImageCropper.cs" />', entry + '\n    <Compile Include="Controls\\DesktopImageCropper.cs" />')
for file in ['DesktopPaintResources', 'DesktopTextToolbar']:
    entry = f'    <Page Include="Controls\\{file}.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>'
    if entry not in text: text = text.replace('    <Page Include="Controls\\DesktopPaintTabs.xaml">', entry + '\n    <Page Include="Controls\\DesktopPaintTabs.xaml">')
path.write_text(text, encoding='utf-8-sig')
print('Imported source inline text template, alignment/frame/font actions, palette and size controls.')
