"""Import the pinned default SettingsButton template, preserving its layout.

Only compatibility substitutions are made. Do not write shared framework
resource dictionaries at runtime: theme brushes resolve through the existing
app-owned palette.
"""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram/Themes/Generic.xaml'
text = source.read_text(encoding='utf-8-sig')
start = text.index('    <Style TargetType="local:SettingsButton">')
end = text.index('    </Style>', start) + len('    </Style>')
style = text[start:end].replace('local:SettingsButton', 'local:DesktopSettingsButton')
style = re.sub(r'\s*<Grid.BackgroundTransition>.*?</Grid.BackgroundTransition>', '', style, flags=re.S)
style = style.replace('{TemplateBinding CornerRadius}', '{TemplateBinding Radius}')
aliases = {
    'SettingsItemBackground': 'AppContentBackgroundBrush',
    'CardStrokeColorDefaultBrush': 'TelegramSeparatorBrush',
    'SettingsItemBackgroundPointerOver': 'SystemControlHighlightListLowBrush',
    'SettingsItemBackgroundPressed': 'SystemControlHighlightListMediumBrush',
    'SettingsItemBorderBrushPointerOver': 'TelegramSeparatorBrush',
    'SettingsItemBorderBrushPressed': 'TelegramSeparatorBrush',
    'PremiumObliqueGradientBrush': 'TelegramBackgroundAccentBrush',
}
for old, new in aliases.items():
    style = style.replace('{ThemeResource ' + old + '}', '{ThemeResource ' + new + '}')
style = style.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
path = root / 'Themes/Generic.xaml'
target = path.read_text(encoding='utf-8-sig')
marker = '<!-- Desktop SettingsButton 2738a528: begin -->'
close = '<!-- Desktop SettingsButton 2738a528: end -->'
block = marker + '\n' + style + '\n' + close
if marker in target:
    begin = target.index(marker)
    finish = target.index(close, begin) + len(close)
    target = target[:begin] + block + target[finish:]
else:
    target = target.replace('</ResourceDictionary>', block + '\n</ResourceDictionary>')
path.write_text(target, encoding='utf-8-sig')
print('Imported original SettingsButton template with Mobile compatibility aliases.')
