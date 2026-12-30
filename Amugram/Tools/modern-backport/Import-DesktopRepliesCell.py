"""Import the original compact quick-reply layout and its two-line panel."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
text = (source / 'Controls/Cells/Business/BusinessRepliesCell.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.Controls.Cells.Business.BusinessRepliesCell', 'Amugram.Views.Desktop.DesktopBusinessRepliesCell')
text = text.replace('using:Telegram.Controls.Cells.Business', 'using:Amugram.Views.Desktop').replace('using:Telegram.Controls', 'using:Amugram.Controls')
text = text.replace('local:BusinessRepliesPanel', 'local:DesktopBusinessRepliesPanel')
text = text.replace('Size="36"', 'Width="36" Height="36"')
text = text.replace('{ThemeResource SettingsItemBackground}', '{ThemeResource AppContentBackgroundBrush}').replace('{ThemeResource SettingsItemBorderBrush}', '{ThemeResource TelegramSeparatorBrush}')
text = text.replace('Style="{StaticResource InfoBodyRichTextBlockStyle}"', 'FontSize="14"')
text = text.replace('{ThemeResource TextFillColorPrimaryBrush}', '{ThemeResource SystemControlForegroundBaseHighBrush}')
text = text.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
begin = text.index('        <controls:BadgeControl')
end = text.index('/>', begin) + 2
text = text[:begin] + '''        <Border Background="{ThemeResource SystemControlHighlightListLowBrush}" CornerRadius="4" Margin="8,2,0,0" VerticalAlignment="Bottom" Padding="4,0">
            <TextBlock x:Name="More" FontSize="12" Foreground="{ThemeResource SystemControlForegroundBaseMediumBrush}"/>
        </Border>''' + text[end:]
(root / 'Views/Desktop/DesktopBusinessRepliesCell.xaml').write_text(text, encoding='utf-8-sig')
code = (source / 'Controls/Cells/Business/BusinessRepliesCell.xaml.cs').read_text(encoding='utf-8-sig')
begin = code.index('    public partial class BusinessRepliesPanel : Panel')
panel = code[begin:code.rfind('}')].replace('BusinessRepliesPanel', 'DesktopBusinessRepliesPanel')
panel = panel.replace('availableSize.Width - more1.DesiredSize.Width', 'Math.Max(0, availableSize.Width - more1.DesiredSize.Width)')
(root / 'Views/Desktop/DesktopBusinessRepliesPanel.cs').write_text('''// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0. Unigram 2738a528.
using System;
using Windows.Foundation;
using Windows.UI.Xaml.Controls;
namespace Amugram.Views.Desktop {
''' + panel + '\n}\n', encoding='utf-8-sig')
print('Imported original quick-reply cell and two-line layout panel.')
