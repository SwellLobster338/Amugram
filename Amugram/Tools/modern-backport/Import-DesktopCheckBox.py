"""Use the original settings CheckBox layout/states and its static glyph fallback."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
original = (source / 'Themes/CheckBox_themeresources.xaml').read_text(encoding='utf-8-sig')
begin = original.index('    <Style x:Key="SettingsCheckBoxStyle"')
end = original.index('    </Style>', begin) + len('    </Style>')
style = original[begin:end]
style = style.replace('x:Key="SettingsCheckBoxStyle"\n           TargetType="CheckBox"', 'TargetType="local:DesktopSettingsCheckBox"')
style = style.replace('TargetType="CheckBox"', 'TargetType="local:DesktopSettingsCheckBox"')
style = style.replace('Property="CornerRadius"', 'Property="Radius"').replace('{TemplateBinding CornerRadius}', '{TemplateBinding Radius}')
style = re.sub(r'\s*<Grid.BackgroundTransition>.*?</Grid.BackgroundTransition>', '', style, flags=re.S)
style = re.sub(r'<Setter Target="CheckGlyph\.\(local:AnimatedIcon.State\)"\s+Value="[^"]*"\s*/>', '', style)
begin = style.index('                            <local:AnimatedIcon x:Name="CheckGlyph"')
end = style.index('</local:AnimatedIcon>', begin) + len('</local:AnimatedIcon>')
style = style[:begin] + '''                            <ContentControl x:Name="CheckGlyph" Foreground="Transparent" Margin="0,1,0,-1" IsTabStop="False">
                                <FontIcon x:Name="DownLevelCheckGlyph" FontFamily="ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram"
                                    Glyph="{StaticResource DesktopCheckBoxCheckedGlyph}" FontSize="{StaticResource DesktopCheckBoxGlyphSize}"
                                    Foreground="{Binding Foreground, ElementName=CheckGlyph}"/>
                            </ContentControl>''' + style[end:]
style = re.sub(r'RadiusX="[^"]*"', 'RadiusX="4"', style)
style = re.sub(r'RadiusY="[^"]*"', 'RadiusY="4"', style)
style = style.replace('{StaticResource UseSystemFocusVisuals}', 'True')

def palette(match):
    key = match.group(1)
    if key == 'SettingsItemBackground': mapped = 'AppContentBackgroundBrush'
    elif key in ['CardStrokeColorDefaultBrush', 'SettingsItemBorderBrushPointerOver', 'SettingsItemBorderBrushPressed']: mapped = 'TelegramSeparatorBrush'
    elif key == 'SettingsItemBackgroundPointerOver': mapped = 'SystemControlHighlightListLowBrush'
    elif key == 'SettingsItemBackgroundPressed': mapped = 'SystemControlHighlightListMediumBrush'
    elif key.startswith('CheckBoxForeground'): mapped = 'SystemControlDisabledBaseMediumLowBrush' if 'Disabled' in key else 'SystemControlForegroundBaseHighBrush'
    elif key.startswith('CheckBoxCheckGlyphForeground'):
        mapped = 'SystemControlTransparentBrush' if 'Unchecked' in key else 'SystemControlDisabledBaseMediumLowBrush' if 'Disabled' in key else 'SystemControlForegroundChromeWhiteBrush'
    elif key.startswith('CheckBoxCheckBackgroundFill'):
        mapped = 'SystemControlTransparentBrush' if 'Unchecked' in key else 'SystemControlDisabledBaseMediumLowBrush' if 'Disabled' in key else 'SystemControlHighlightAccentBrush'
    elif key.startswith('CheckBoxCheckBackgroundStroke'):
        mapped = 'SystemControlDisabledBaseMediumLowBrush' if 'Disabled' in key else 'SystemControlForegroundBaseMediumBrush' if 'Unchecked' in key else 'SystemControlHighlightAccentBrush'
    else: return match.group(0)
    return '{ThemeResource ' + mapped + '}'

style = re.sub(r'\{ThemeResource ([A-Za-z0-9_]+)\}', palette, style)
constants = []
for line in original[:original.index('    <Style')].splitlines():
    if 'x:Key="CheckBox' in line:
        constants.append(line.replace('x:Key="CheckBox', 'x:Key="DesktopCheckBox'))
style = re.sub(r'\{StaticResource (CheckBox[A-Za-z]+)\}', r'{StaticResource Desktop\1}', style)
path = root / 'Themes/Generic.xaml'
target = path.read_text(encoding='utf-8-sig')
marker, close = '<!-- Desktop settings CheckBox 2738a528: begin -->', '<!-- Desktop settings CheckBox 2738a528: end -->'
block = marker + '\n' + '\n'.join(constants) + '\n' + style + '\n' + close
if marker in target:
    begin = target.index(marker); end = target.index(close, begin) + len(close)
    target = target[:begin] + block + target[end:]
else:
    target = target.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>\n'
path.write_text(target, encoding='utf-8-sig')
for view in (root / 'Views/Desktop').glob('DesktopBusiness*.xaml'):
    text = view.read_text(encoding='utf-8-sig')
    text = re.sub(r'<CheckBox\b([^>]*?)/>', lambda m: '<controls:DesktopSettingsCheckBox' + m.group(1).replace('Padding="12"', '') + '/>' if 'Padding="12"' in m.group(1) else m.group(0), text, flags=re.S)
    view.write_text(text, encoding='utf-8-sig')
print('Imported original settings checkbox geometry/states with its static fallback; existing global checkbox styles untouched.')
