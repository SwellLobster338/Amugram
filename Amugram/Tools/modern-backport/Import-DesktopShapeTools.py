"""Import source shape palette host and color/weight controls."""
from pathlib import Path
import copy
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
code = (source / 'Controls/MenuFlyoutContent.cs').read_text(encoding='utf-8-sig')
def member(signature):
    start = code.index(signature); opening = code.index('{', start); end = opening + 1; depth = 1
    while depth:
        if code[end] == '{': depth += 1
        if code[end] == '}': depth -= 1
        end += 1
    return code[start:end]
body = member('    public partial class MenuFlyoutContent :') + '\n' + member('    public partial class MenuFlyoutContentAutomationPeer :')
body = body.replace('MenuFlyoutContent', 'DesktopMenuFlyoutContent')
body = body.replace('return Automation.GetNameCore(_owner) ?? base.GetNameCore();', 'return (_owner.Content as ContentControl)?.Content?.ToString() ?? base.GetNameCore();')
header = code[:code.index('using Telegram.Common;')]
body = header + '''using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Markup;
namespace Amugram.Controls {
[ContentProperty(Name = nameof(Content))]
''' + body + '\n}\n'
(root / 'Controls/DesktopMenuFlyoutContent.cs').write_text(body, encoding='utf-8-sig')
generic = (source / 'Themes/Generic.xaml').read_text(encoding='utf-8-sig')
start = generic.index('    <Style TargetType="local:MenuFlyoutContent">'); end = generic.index('    </Style>', start) + len('    </Style>')
style = generic[start:end].replace('local:MenuFlyoutContent', 'local:DesktopMenuFlyoutContent')
path = root / 'Themes/Generic.xaml'; text = path.read_text(encoding='utf-8-sig')
begin, close = '<!-- Desktop flyout content 2738a528: begin -->', '<!-- Desktop flyout content 2738a528: end -->'
block = begin + '\n' + style + '\n' + close
if begin in text:
    a = text.index(begin); b = text.index(close, a) + len(close); text = text[:a] + block + text[b:]
else: text = text.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>\n'
path.write_text(text, encoding='utf-8-sig')
P = 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'; X = 'http://schemas.microsoft.com/winfx/2006/xaml'
ET.register_namespace('', P); ET.register_namespace('x', X); ET.register_namespace('controls', 'using:Amugram.Controls')
draw = ET.parse(root / 'Controls/DesktopDrawToolbar.xaml').getroot()
parts = {node.get('{' + X + '}Name'): node for node in draw.iter() if node.get('{' + X + '}Name')}
view = ET.Element('{' + P + '}Grid', {'{' + X + '}Class': 'Amugram.Controls.DesktopShapeToolbar'})
panel = ET.SubElement(view, '{' + P + '}Grid', {'Padding': '4,0,4,0', 'HorizontalAlignment': 'Center'})
columns = ET.SubElement(panel, '{' + P + '}Grid.ColumnDefinitions')
for i in range(3): ET.SubElement(columns, '{' + P + '}ColumnDefinition', {'Width': 'Auto'})
card = copy.deepcopy(parts['Card']); card.set('Grid.ColumnSpan', '3'); panel.append(card)
for name, column in [('ColorButton', 0), ('ColorSwatchPanel', 0), ('WeightSlider', 2)]:
    part = copy.deepcopy(parts[name]); part.set('Grid.Column', str(column))
    if name == 'WeightSlider': part.set('Width', '160')
    panel.append(part)
ET.SubElement(panel, '{' + P + '}Rectangle', {'Fill': '{ThemeResource SystemControlForegroundBaseMediumLowBrush}', 'Margin': '4,14,4,14', 'Width': '1', 'Grid.Column': '1'})
ET.indent(view)
(root / 'Controls/DesktopShapeToolbar.xaml').write_text('<!-- Copyright (c) Fela Ameghino 2015-2026. GPL-3.0. PaintToolbar, Unigram 2738a528. -->\n' + ET.tostring(view, encoding='unicode'), encoding='utf-8-sig')
path = root / 'Amugram.csproj'; text = path.read_text(encoding='utf-8-sig')
for entry in ['    <Compile Include="Controls\\DesktopMenuFlyoutContent.cs" />', '    <Compile Include="Controls\\DesktopShapeToolbar.xaml.cs"><DependentUpon>DesktopShapeToolbar.xaml</DependentUpon></Compile>']:
    if entry not in text: text = text.replace('    <Compile Include="Controls\\DesktopImageCropper.cs" />', entry + '\n    <Compile Include="Controls\\DesktopImageCropper.cs" />')
entry = '    <Page Include="Controls\\DesktopShapeToolbar.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>'
if entry not in text: text = text.replace('    <Page Include="Controls\\DesktopPaintTabs.xaml">', entry + '\n    <Page Include="Controls\\DesktopPaintTabs.xaml">')
path.write_text(text, encoding='utf-8-sig')
print('Imported original embedded-menu host and shape color/weight controls.')
