"""Backport the original settings expander using Composition APIs in 15063."""
from pathlib import Path

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
text = (source / 'Controls/SettingsExpander.cs').read_text(encoding='utf-8-sig')
text = text.replace('using Telegram.Controls.Media;', '').replace('namespace Telegram.Controls', 'namespace Amugram.Controls')
text = text.replace('SettingsExpander', 'DesktopSettingsExpander').replace('SettingsButtonGlyphVisibility', 'DesktopSettingsGlyphVisibility').replace('SettingsButton', 'DesktopSettingsButton')
text = text.replace('Icons.ChevronUp16', '"\\uEAF3"').replace('Icons.ChevronDown16', '"\\uEA16"')
text = text.replace('ActionButton.CornerRadius', 'ActionButton.Radius').replace('CornerRadius.', 'Radius.')
text = text.replace('            ElementCompositionPreview.SetIsTranslationEnabled(PopupRoot, true);', '')
text = text.replace('ElementComposition.GetElementVisual', 'ElementCompositionPreview.GetElementVisual').replace('"Translation.Y"', '"Offset.Y"')
text = text.replace('Constants.FastAnimation', 'TimeSpan.FromMilliseconds(120)')
text = text.replace('            ActionButton = GetTemplateChild', '            if (ActionButton != null) ActionButton.Click -= OnClick;\n            ActionButton = GetTemplateChild')
text = text.replace('        public event EventHandler ExpandedChanged;', '''        // Control.CornerRadius/Translation are newer than Mobile 15063.
        public CornerRadius Radius { get => (CornerRadius)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
        public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(nameof(Radius), typeof(CornerRadius), typeof(DesktopSettingsExpander), new PropertyMetadata(default(CornerRadius)));
        public event EventHandler ExpandedChanged;''')
text = text.replace('            var visual = ElementCompositionPreview.GetElementVisual(PopupRoot);', '''            if (newValue == oldValue)
            {
                PopupRoot.Visibility = newValue ? Visibility.Visible : Visibility.Collapsed;
                return;
            }
            var visual = ElementCompositionPreview.GetElementVisual(PopupRoot);''')
(root / 'Controls/DesktopSettingsExpander.cs').write_text(text, encoding='utf-8-sig')

original = (source / 'Themes/Generic.xaml').read_text(encoding='utf-8-sig')
start = original.index('    <Style TargetType="local:SettingsExpander">')
end = original.index('    </Style>', start) + len('    </Style>')
style = original[start:end].replace('local:SettingsExpander', 'local:DesktopSettingsExpander').replace('local:SettingsButton', 'local:DesktopSettingsButton')
style = style.replace('{TemplateBinding CornerRadius}', '{TemplateBinding Radius}').replace('{ThemeResource SettingsItemBackground}', '{ThemeResource AppContentBackgroundBrush}').replace('{ThemeResource CardStrokeColorDefaultBrush}', '{ThemeResource TelegramSeparatorBrush}')
style = style.replace('<ContentPresenter x:Name="PopupRoot" />', '<ContentPresenter x:Name="PopupRoot" Content="{TemplateBinding Content}" />')
path = root / 'Themes/Generic.xaml'
target = path.read_text(encoding='utf-8-sig')
marker, close = '<!-- Desktop SettingsExpander 2738a528: begin -->', '<!-- Desktop SettingsExpander 2738a528: end -->'
block = marker + '\n' + style + '\n' + close
if marker in target:
    begin = target.index(marker); finish = target.index(close, begin) + len(close)
    target = target[:begin] + block + target[finish:]
else:
    target = target.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>\n'
path.write_text(target, encoding='utf-8-sig')
print('Imported settings expander and original template; 15063 Offset animation, no initial layout animation.')
