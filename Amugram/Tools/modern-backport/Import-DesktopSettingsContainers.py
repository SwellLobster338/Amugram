"""Port actual Desktop settings containers without replacing working old controls."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
names = ['HeaderedControl', 'SettingsFooter', 'SettingsPanel']
for name in names:
    text = (source / f'Controls/{name}.cs').read_text(encoding='utf-8-sig')
    text = text.replace('namespace Telegram.Controls', 'namespace Amugram.Controls')
    for old in ['HeaderedControl', 'SettingsFooter', 'SettingsPanel', 'TextUrlClickEventArgs']:
        text = text.replace(old, 'Desktop' + old)
    if name == 'HeaderedControl':
        text = text.replace('Thickness _cardBorder = new(1)', 'Thickness _cardBorder = new Thickness(1)').replace('CornerRadius _cardCorner = new(4)', 'CornerRadius _cardCorner = new CornerRadius(4)')
        text = text.replace('                    control.CornerRadius = _cardCorner;', '''                    // Native Control.CornerRadius is unavailable on 15063.
                    if (control is SimpleButton button) button.Radius = _cardCorner;
                    else if (control is DesktopSettingsExpander expander) expander.Radius = _cardCorner;
                    else if (control is DesktopSettingsCheckBox check) check.Radius = _cardCorner;
                    else if (control is DesktopSettingsRadioButton radio) radio.Radius = _cardCorner;''')
        text = text.replace('        private Grid ContentRoot;', '''        public CornerRadius Radius { get => (CornerRadius)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
        public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(nameof(Radius), typeof(CornerRadius), typeof(DesktopHeaderedControl), new PropertyMetadata(default(CornerRadius)));
        private Grid ContentRoot;''')
        text = text.replace('var child = VisualTreeHelper.GetChild(this, 0);', 'var child = VisualTreeHelper.GetChildrenCount(this) > 0 ? VisualTreeHelper.GetChild(this, 0) : null;')
    (root / f'Controls/Desktop{name}.cs').write_text(text, encoding='utf-8-sig')

original = (source / 'Themes/Generic.xaml').read_text(encoding='utf-8-sig')
styles = []
for name in ['HeaderedControl', 'SettingsFooter']:
    start = original.index('    <Style TargetType="local:' + name + '">')
    end = original.index('    </Style>', start) + len('    </Style>')
    style = original[start:end]
    for old in ['HeaderedControl', 'SettingsFooter']:
        style = style.replace('local:' + old, 'local:Desktop' + old)
    style = style.replace('{TemplateBinding CornerRadius}', '{TemplateBinding Radius}')
    style = style.replace('EmojiThemeFontFamilyWithSymbols', 'EmojiThemeFontFamily')
    style = re.sub(r'common:TextBlockHelper.FormattedText="[^"]*"', '', style)
    styles.append(style)
path = root / 'Themes/Generic.xaml'
target = path.read_text(encoding='utf-8-sig')
marker, close = '<!-- Desktop settings containers 2738a528: begin -->', '<!-- Desktop settings containers 2738a528: end -->'
block = marker + '\n' + '\n'.join(styles) + '\n' + close
if marker in target:
    begin = target.index(marker); finish = target.index(close, begin) + len(close)
    target = target[:begin] + block + target[finish:]
else:
    target = target.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>\n'
path.write_text(target, encoding='utf-8-sig')
for view in (root / 'Views/Desktop').glob('*.xaml'):
    text = view.read_text(encoding='utf-8-sig')
    text = text.replace('controls:HeaderedControl', 'controls:DesktopHeaderedControl')
    view.write_text(text, encoding='utf-8-sig')
print('Imported Desktop settings/footer/card layout; retained old profile controls and 15063-safe native properties.')
