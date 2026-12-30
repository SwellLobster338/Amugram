"""Import original Desktop radio-card template; do not restyle existing radios."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
original = (source / 'Themes/RadioButton_themeresources.xaml').read_text(encoding='utf-8-sig')
begin = original.index('    <Style x:Key="SettingsRadioButtonStyle"')
end = original.index('    </Style>', begin) + len('    </Style>')
style = original[begin:end]
style = style.replace('x:Key="SettingsRadioButtonStyle"\n           TargetType="controls:SettingsRadioButton"', 'TargetType="local:DesktopSettingsRadioButton"')
style = style.replace('TargetType="controls:SettingsRadioButton"', 'TargetType="local:DesktopSettingsRadioButton"')
style = style.replace('Property="CornerRadius"', 'Property="Radius"').replace('{TemplateBinding CornerRadius}', '{TemplateBinding Radius}')
style = re.sub(r'\s*<Grid.BackgroundTransition>.*?</Grid.BackgroundTransition>', '', style, flags=re.S)
style = style.replace('{StaticResource UseSystemFocusVisuals}', 'True')

def palette(match):
    key = match.group(1)
    if key == 'SettingsItemBackground': mapped = 'AppContentBackgroundBrush'
    elif key in ['CardStrokeColorDefaultBrush', 'SettingsItemBorderBrushPointerOver', 'SettingsItemBorderBrushPressed']: mapped = 'TelegramSeparatorBrush'
    elif key == 'SettingsItemBackgroundPointerOver': mapped = 'SystemControlHighlightListLowBrush'
    elif key == 'SettingsItemBackgroundPressed': mapped = 'SystemControlHighlightListMediumBrush'
    elif key.startswith('RadioButtonForeground'): mapped = 'SystemControlDisabledBaseMediumLowBrush' if 'Disabled' in key else 'SystemControlForegroundBaseHighBrush'
    elif key.startswith('RadioButtonOuterEllipseFill'): mapped = 'SystemControlTransparentBrush'
    elif key.startswith('RadioButtonOuterEllipseStroke'): mapped = 'SystemControlDisabledBaseMediumLowBrush' if 'Disabled' in key else 'SystemControlForegroundBaseMediumBrush'
    elif key.startswith('RadioButtonCheckGlyphFill'): mapped = 'SystemControlDisabledBaseMediumLowBrush' if 'Disabled' in key else 'SystemControlForegroundAccentBrush'
    else: return match.group(0)
    return '{ThemeResource ' + mapped + '}'

style = re.sub(r'\{ThemeResource ([A-Za-z0-9_]+)\}', palette, style)
constants = [line.replace('x:Key="RadioButton', 'x:Key="DesktopRadioButton') for line in original[:original.index('    <Style')].splitlines() if 'x:Key="RadioButton' in line]
style = re.sub(r'\{StaticResource (RadioButton[A-Za-z]+)\}', r'{StaticResource Desktop\1}', style)
path = root / 'Themes/Generic.xaml'
target = path.read_text(encoding='utf-8-sig')
marker, close = '<!-- Desktop radio cards 2738a528: begin -->', '<!-- Desktop radio cards 2738a528: end -->'
block = marker + '\n' + '\n'.join(constants) + '\n' + style + '\n' + close
if marker in target:
    begin = target.index(marker); end = target.index(close, begin) + len(close)
    target = target[:begin] + block + target[end:]
else:
    target = target.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>\n'
path.write_text(target, encoding='utf-8-sig')
for view in (root / 'Views/Desktop').glob('DesktopBusiness*.xaml'):
    text = view.read_text(encoding='utf-8-sig')
    text = re.sub(r'<RadioButton\b([^>]*?)/>', lambda m: '<controls:DesktopSettingsRadioButton' + m.group(1).replace('Padding="12"', '') + '/>' if 'Padding="12"' in m.group(1) else m.group(0), text, flags=re.S)
    view.write_text(text, encoding='utf-8-sig')
print('Imported original Desktop radio-card layout and native selection states.')
