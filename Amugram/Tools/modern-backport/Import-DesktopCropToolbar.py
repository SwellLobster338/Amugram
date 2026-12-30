"""Port the actual crop toolbar and text-button template to the Mobile host."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
xaml = (source / 'Controls/CropToolbar.xaml').read_text(encoding='utf-8-sig')
xaml = xaml.replace('Telegram.Controls.CropToolbar', 'Amugram.Controls.DesktopCropToolbar').replace('using:Telegram.Controls', 'using:Amugram.Controls')
xaml = xaml.replace('controls:CropRotationWheel', 'controls:DesktopCropRotationWheel')
xaml = xaml.replace('BackgroundSizing="InnerBorderEdge"', '')
xaml = xaml.replace('{ThemeResource MenuFlyoutPresenterBackground}', '{ThemeResource AppContentBackgroundBrush}').replace('{ThemeResource MenuFlyoutPresenterBorderBrush}', '{ThemeResource TelegramSeparatorBrush}')
xaml = xaml.replace('{ThemeResource AccentFillColorDefaultBrush}', '{ThemeResource TelegramBackgroundAccentBrush}')
xaml = xaml.replace('{StaticResource AccentTextButtonStyle}', '{StaticResource DesktopAccentTextButtonStyle}')
xaml = xaml.replace('<Button ', '<controls:SimpleButton ').replace('</Button>', '</controls:SimpleButton>')
xaml = re.sub(r'<controls:(GlyphButton|GlyphToggleButton)\b', r'<controls:\1 FontFamily="ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram"', xaml)
xaml = xaml.replace('{CustomResource ', '{CustomResource Desktop.')
(root / 'Controls/DesktopCropToolbar.xaml').write_text(xaml, encoding='utf-8-sig')

code = (source / 'Controls/CropToolbar.xaml.cs').read_text(encoding='utf-8-sig')
code = code.replace('Telegram.', 'Amugram.').replace('CropToolbar', 'DesktopCropToolbar')
code = code.replace('ImageCropper', 'DesktopImageCropper').replace('ImageRotation', 'DesktopImageRotation').replace('ImageFlip', 'DesktopImageFlip')
code = code.replace('        private readonly ThemeShadowEx _shadow;', '')
code = code.replace('            _shadow = new ThemeShadowEx(Card, 16);', '''            Loaded += (s, e) => FitWheel();
            SizeChanged += (s, e) => FitWheel();''')
code = code.replace('        public bool IsRotationVisible', '''        private void FitWheel()
        {
            var width = Math.Min(320, Math.Max(48, Window.Current.Bounds.Width - 256));
            if (Math.Abs(RotationWheel.Width - width) > 0.5) RotationWheel.Width = width;
        }
        public bool IsRotationVisible''')
code = code.replace('flyout.ShowAt(Proportions, FlyoutPlacementMode.Bottom);', 'flyout.ShowAt(Proportions);')
code = code.replace('sender is MenuFlyoutItem { Tag: BitmapProportions proportions }', 'sender is MenuFlyoutItem item && item.Tag is BitmapProportions proportions')
(root / 'Controls/DesktopCropToolbar.xaml.cs').write_text(code, encoding='utf-8-sig')

styles = (source / 'Themes/CommonStyles.xaml').read_text(encoding='utf-8-sig')
start = styles.index('    <Style x:Key="AccentTextButtonStyle"')
end = styles.index('    </Style>', start) + len('    </Style>')
style = styles[start:end].replace('x:Key="AccentTextButtonStyle"', 'x:Key="DesktopAccentTextButtonStyle"')
style = style.replace('TargetType="Button"', 'TargetType="local:SimpleButton"')
style = re.sub(r'\s*<Setter Property="BackgroundSizing"\s+Value="[^"]*"\s*/>', '', style)
style = re.sub(r'\s*BackgroundSizing="[^"]*"', '', style)
style = style.replace('Property="CornerRadius"', 'Property="Radius"').replace('{TemplateBinding CornerRadius}', '{TemplateBinding Radius}')
style = style.replace('{ThemeResource AccentButtonBackground}', '{ThemeResource TelegramBackgroundAccentBrush}')
path = root / 'Themes/Generic.xaml'
target = path.read_text(encoding='utf-8-sig')
marker, close = '<!-- Desktop accent text button 2738a528: begin -->', '<!-- Desktop accent text button 2738a528: end -->'
block = marker + '\n' + style + '\n' + close
if marker in target:
    begin = target.index(marker); end = target.index(close, begin) + len(close)
    target = target[:begin] + block + target[end:]
else:
    target = target.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>\n'
path.write_text(target, encoding='utf-8-sig')
print('Imported original crop toolbar, rotation dial binding and text button; fitted dial for phone width.')
