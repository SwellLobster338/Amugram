"""Import the supported media tabs from the pinned Desktop editor.

The media-surface adapter supports Crop/Draw/Text/Shapes. Stickers are added
together with their entity loader, not as a button without an action.
"""
from pathlib import Path
import re
import copy
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram/Controls/PaintTabs.xaml'
text = source.read_text(encoding='utf-8-sig')
style = text[text.index('        <Style x:Key="EditorTabStyle"'):text.index('    </Grid.Resources>')]
style = style.replace('Property="CornerRadius"', 'Property="Radius"')
style = style.replace('TemplateBinding CornerRadius', 'TemplateBinding Radius')
style = style.replace('Spacing="8"', '')
style = style.replace('<ContentPresenter Content=', '<ContentPresenter Margin="8,0,0,0" Content=')
for original, compatible in {
    'TextFillColorSecondaryBrush': 'SystemControlForegroundBaseMediumBrush',
    'TextFillColorPrimaryBrush': 'SystemControlForegroundBaseHighBrush',
    'NavigationViewItemBackgroundPointerOver': 'SystemControlHighlightListLowBrush',
    'NavigationViewItemBackgroundPressed': 'SystemControlHighlightListMediumBrush',
}.items():
    style = style.replace(original, compatible)
style = style.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
# Source labels remain on wide windows; phones keep the same icon tabs and tooltips.
count = 0
def label(match):
    global count
    count += 1
    return '<ContentPresenter x:Name="TabLabel' + str(count) + '" Visibility="Collapsed" Margin="8,0,0,0" Content='
style = re.sub(r'<ContentPresenter Margin="8,0,0,0" Content=', label, style)
labels = '''<VisualStateGroup x:Name="LabelStates"><VisualState x:Name="WideLabels">
 <VisualState.StateTriggers><AdaptiveTrigger MinWindowWidth="520"/></VisualState.StateTriggers>
 <VisualState.Setters><Setter Target="TabLabel1.Visibility" Value="Visible"/><Setter Target="TabLabel2.Visibility" Value="Visible"/></VisualState.Setters>
</VisualState></VisualStateGroup>'''
style = style.replace('</VisualStateManager.VisualStateGroups>', labels + '</VisualStateManager.VisualStateGroups>')
tabs = text[text.index('    <StackPanel x:Name="TabsPanel"'):text.index('        <controls:GlyphToggleButton x:Name="StickerTab"')]
shapes = text[text.index('        <controls:GlyphToggleButton x:Name="ShapesTab"'):text.index('    </StackPanel>', text.index('        <controls:GlyphToggleButton x:Name="ShapesTab"'))]
shapes = shapes.replace('controls:MenuFlyoutContent', 'controls:DesktopMenuFlyoutContent')
# Keep the source picker shell; adapt its drawer classes to retained Mobile controls.
P = 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'; X = 'http://schemas.microsoft.com/winfx/2006/xaml'
ET.register_namespace('', P); ET.register_namespace('x', X); ET.register_namespace('controls', 'using:Amugram.Controls'); ET.register_namespace('drawers', 'using:Amugram.Controls.Drawers')
parsed = ET.fromstring(text)
sticker = copy.deepcopy(next(node for node in parsed.iter() if node.get('{' + X + '}Name') == 'StickerTab'))
for parent in sticker.iter():
    for child in list(parent):
        if child.tag.endswith('StickerDrawer.Header'): parent.remove(child)
for node in sticker.iter():
    node.tag = node.tag.replace('{using:Telegram.Controls}', '{using:Amugram.Controls}').replace('{using:Telegram.Controls.Drawers}', '{using:Amugram.Controls.Drawers}').replace('ChatPhotoEmojiDrawer', 'EmojiDrawer')
    if node.get('{' + X + '}Name') in ['StickerPicker', 'GifPicker']: node.attrib.pop('ItemClick', None)
    if node.tag.endswith('Flyout'): node.attrib.pop('ShowMode', None)
    if node.tag.endswith('Style'): node.attrib.pop('BasedOn', None)
    if node.get('{' + X + '}Name') == 'StickerFlyout': node.set('Closed', 'StickerFlyout_Closed')
    if node.tag == '{' + P + '}Grid' and node.get('Width') == '320' and node.get('Height') == '400': node.set('{' + X + '}Name', 'PickerRoot')
    for key, value in list(node.attrib.items()): node.set(key, value.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram'))
tabs += ET.tostring(sticker, encoding='unicode') + '\n'
tabs += shapes
tabs = tabs.replace('<StackPanel', '<controls:MobileStackPanel').replace('Spacing="4"', 'ItemSpacing="4"')
for tab in ['Crop', 'Draw', 'Text']:
    tabs = tabs.replace(f'Click="{tab}Tab_Click"', 'Click="Tab_Click"')
body = '''<!-- Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
     PaintTabs template and indicator, Unigram 2738a528. Mobile media adapter. -->
<Grid x:Class="Amugram.Controls.DesktopPaintTabs"
 xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
 xmlns:controls="using:Amugram.Controls" xmlns:drawers="using:Amugram.Controls.Drawers">
 <Grid.Resources>
''' + style + ' </Grid.Resources>\n' + tabs + '''    </controls:MobileStackPanel>
 <Border x:Name="Indicator" Background="{ThemeResource SystemControlHighlightAccentBrush}" Width="16" Height="3" CornerRadius="1.5"
 HorizontalAlignment="Left" VerticalAlignment="Bottom" IsHitTestVisible="False"/>
</Grid>'''
body = body.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
body = re.sub(r'CustomResource ([A-Za-z]+)', r'CustomResource Desktop.\1', body)
(root / 'Controls/DesktopPaintTabs.xaml').write_text(body, encoding='utf-8-sig')
print('Imported original all five source editor tabs, sticker picker shell, shape menu and narrow-screen labels.')
