"""Profile/account source layouts with native 15063 navigation/scroll adapters."""
from pathlib import Path
import re

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram'
entries = []

# Original picker row geometry/spacing; use the retained Mobile photo and
# inline-emoji hosts instead of Desktop-only identity/composition controls.
body = (source / 'Controls/Cells/ChatShareCell.xaml').read_text(encoding='utf-8-sig')
body = body[body.index('    <Style '):body.rindex('</ResourceDictionary>')]
body = body.replace('local:ChatShareCell', 'local:DesktopChatShareCell').replace('controls:ProfilePicture', 'local:ProfilePicture')
body = body.replace('CornerRadius="{TemplateBinding CornerRadius}"', '')
body = body.replace('Size="36"', 'Width="36" Height="36" IsHitTestVisible="False"')
body = body.replace('EmojiThemeFontFamilyWithSymbols', 'EmojiThemeFontFamily')
body = re.sub(r'\s*<controls:CustomEmojiIcon.*?/>', '', body, flags=re.S)
body = re.sub(r'\s*<controls:IdentityIcon.*?/>', '', body, flags=re.S)
body = body.replace('<TextBlock x:Name="TitleLabel"', '<RichTextBlock x:Name="TitleLabel" IsTextSelectionEnabled="False"')
body = body.replace('StrokeThickness="2"', 'StrokeThickness="2" RadiusX="18" RadiusY="18" Visibility="Collapsed"')
at = body.index('                            <Border x:Name="OnlineBadge"')
body = body[:at] + '''                            <TextBlock x:Name="GlyphLabel" Visibility="Collapsed" FontSize="24" TextAlignment="Center" VerticalAlignment="Center" FontFamily="ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram" />
                            <Border x:Name="SelectionBadge" Visibility="Collapsed" Width="16" Height="16" CornerRadius="8" HorizontalAlignment="Right" VerticalAlignment="Bottom" Background="{TemplateBinding Stroke}" BorderBrush="{TemplateBinding SelectionStroke}" BorderThickness="2">
                                <TextBlock Text="&#xE001;" FontSize="10" Foreground="{ThemeResource SystemControlForegroundAltHighBrush}" HorizontalAlignment="Center" VerticalAlignment="Center" FontFamily="ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram" />
                            </Border>
''' + body[at:]
generic = root / 'Themes/Generic.xaml'
text = generic.read_text(encoding='utf-8-sig')
begin, end = '<!-- Desktop ChatShareCell 2738a528: begin -->', '<!-- Desktop ChatShareCell 2738a528: end -->'
block = begin + '\n' + body + '\n' + end
if begin in text:
    start = text.index(begin); finish = text.index(end, start) + len(end)
    text = text[:start] + block + text[finish:]
else:
    text = text.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>'
generic.write_text(text, encoding='utf-8-sig')
entries += ['    <Compile Include="Controls\\DesktopChatShareCell.cs" />']

def register(name):
    entries.extend(['    <Page Include="Views\\Desktop\\' + name + '.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>',
                    '    <Compile Include="Views\\Desktop\\' + name + '.xaml.cs"><DependentUpon>' + name + '.xaml</DependentUpon></Compile>'])

body = (source / 'Views/Settings/Popups/SettingsBirthdatePopup.xaml').read_text(encoding='utf-8-sig')
body = body.replace('Telegram.Views.Settings.Popups.SettingsBirthdatePopup', 'Amugram.Views.Desktop.DesktopBirthdatePopup').replace('using:Telegram.', 'using:Amugram.')
body = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', body)
body = body.replace('CornerRadius="{TemplateBinding CornerRadius}"', '')
body = body.replace('Value="{StaticResource UseSystemFocusVisuals}"', 'Value="True"')
body = body.replace('Style="{StaticResource AccentTextButtonStyle}"', 'Style="{StaticResource AccentButtonStyle}"')
body = body.replace('controls:SettingsFooter', 'controls:DesktopSettingsFooter')
body = re.sub(r'\s*<primitives:MonochromaticOverlayPresenter.*?/>', '', body, flags=re.S)
body = body.replace('<Setter Property="MinWidth"', '<Setter Property="Height" Value="40" />\n                        <Setter Property="MinWidth"', 1)
(root / 'Views/Desktop/DesktopBirthdatePopup.xaml').write_text(body, encoding='utf-8-sig')
body = (source / 'Views/Settings/Popups/SettingsBirthdatePopup.xaml.cs').read_text(encoding='utf-8-sig')
body = body.replace('namespace Telegram.Views.Settings.Popups', 'namespace Amugram.Views.Desktop')
for name in ['Common', 'Controls', 'Services']:
    body = body.replace('using Telegram.' + name, 'using Amugram.' + name)
body = body.replace('SettingsBirthdatePopup', 'DesktopBirthdatePopup')
body = body.replace('new();', 'new ObservableCollection<int>();')
body = re.sub(r'Strings\.([A-Za-z0-9_]+)', r'Label("\1")', body)
body = body.replace('LocaleService.Current.CurrentCulture', 'System.Globalization.CultureInfo.CurrentCulture')
body = body.replace('LocaleService.Current.GetDatePositions(', 'GetDatePositions(')
body = re.sub(r'\s*Grid.SetColumn\((Day|Month|Year)Overlay,.*?;', '', body)
body = re.sub(r'\s*ButtonsLayout = .*?;', '', body)
body = re.sub(r'\s*IsDismissButtonVisible = .*?;', '', body)
body = body.replace('TextUrlClickEventArgs e', 'DesktopTextUrlClickEventArgs e')
body = body.replace('if (e.IsIntermediate || sender is not ScrollViewer scrollingHost)', 'var scrollingHost = sender as ScrollViewer;\n            if (e.IsIntermediate || scrollingHost == null)')
body = body.replace('if (args.InRecycleQueue || args.Item is not int value)', 'if (args.InRecycleQueue || !(args.Item is int))')
body = body.replace('            args.ItemContainer.Content =', '            var value = (int)args.Item;\n            args.ItemContainer.Content =')
body = body.replace('MonthHost.ItemsSource ??= _months;', 'if (MonthHost.ItemsSource == null) MonthHost.ItemsSource = _months;').replace('DayHost.ItemsSource ??= _days;', 'if (DayHost.ItemsSource == null) DayHost.ItemsSource = _days;')
body = body.replace('?.TryChangeView(', '?.ChangeView(')
body = body.replace('value == 0 ? "\\u2014" : value', 'value == 0 ? "\\u2014" : value.ToString()')
body = body.replace('        private readonly ObservableCollection<int> _days', '''        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        private static void GetDatePositions(out int day, out int month, out int year)
        {
            var pattern = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;
            var positions = new[] { pattern.IndexOf('d'), pattern.IndexOf('M'), pattern.IndexOf('y') };
            day = month = year = 0;
            for (int i = 0; i < 3; i++)
            {
                if (positions[i] < positions[0]) day++;
                if (positions[i] < positions[1]) month++;
                if (positions[i] < positions[2]) year++;
            }
        }
        private readonly ObservableCollection<int> _days''')
body = body.replace('            InitializeComponent();', '''            InitializeComponent();
            Unloaded += (sender, args) =>
            {
                var day = DayHost.GetScrollViewer(); if (day != null) day.ViewChanged -= DayHost_ViewChanged;
                var month = MonthHost.GetScrollViewer(); if (month != null) month.ViewChanged -= MonthHost_ViewChanged;
                var year = YearHost.GetScrollViewer(); if (year != null) year.ViewChanged -= YearHost_ViewChanged;
            };''', 1)
for part in ['Day', 'Month', 'Year']:
    body = body.replace('scrollingHost.ViewChanged += ' + part + 'Host_ViewChanged;\n            }', 'scrollingHost.ViewChanged -= ' + part + 'Host_ViewChanged;\n                scrollingHost.ViewChanged += ' + part + 'Host_ViewChanged;\n            }', 1)
(root / 'Views/Desktop/DesktopBirthdatePopup.xaml.cs').write_text(body, encoding='utf-8-sig')
register('DesktopBirthdatePopup')

body = (source / 'Views/Settings/SettingsProfilePage.xaml').read_text(encoding='utf-8-sig')
body = body.replace('Telegram.Views.Settings.SettingsProfilePage', 'Amugram.Views.Desktop.DesktopSettingsProfilePage').replace('using:Telegram.', 'using:Amugram.')
body = body.replace(' NavigationMode="Root"', '')
body = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', body)
for old, new in [('HeaderedControl', 'DesktopHeaderedControl'), ('SettingsPanel', 'DesktopSettingsPanel'), ('SettingsButton', 'DesktopSettingsButton')]:
    body = body.replace('controls:' + old, 'controls:' + new)
body = body.replace('{ThemeResource SettingsPageBackground}', '{ThemeResource PageBackgroundDarkBrush}').replace('{ThemeResource SettingsItemBackground}', '{ThemeResource AppContentBackgroundBrush}').replace('{ThemeResource SettingsItemBorderBrush}', '{ThemeResource TelegramSeparatorMediumBrush}')
body = body.replace('{ThemeResource DangerButtonForeground}', '{ThemeResource SystemControlErrorTextForegroundBrush}')
body = body.replace('<controls:DesktopSettingsPanel>', '<controls:DesktopSettingsPanel HasTopPadding="False">')
body = body.replace('Size="96"', 'Width="96" Height="96" IsHitTestVisible="False"')
body = body.replace('{StaticResource UserFirstNameMaxLength}', '64').replace('{StaticResource UserLastNameMaxLength}', '64')
body = re.sub(r'    <local:HostedPage.Action>.*?</local:HostedPage.Action>',
    '    <local:HostedPage.Header><controls:ButtonPageHeader Text="{CustomResource Desktop.EditProfile}" Command="{x:Bind ViewModel.SendCommand}" Glyph="&#xE10B;" /></local:HostedPage.Header>', body, flags=re.S)
for name in ['SetPhoto', 'ChangePhoneNumber', 'ChangeUsername', 'ChangeBirthdate', 'RemoveBirthdate', 'ChangePersonalChannel', 'ChangeHours', 'ChangeLocation', 'ChangeAutomation']:
    body = body.replace('Click="{x:Bind ViewModel.' + name + '}"', 'Click="' + name + '_Click"')
body = re.sub(r'\s*<MenuFlyoutItem Text="\{CustomResource Desktop.UseEmoji\}".*?</MenuFlyoutItem>', '', body, flags=re.S)
body = re.sub(r'\s*<MenuFlyoutItem\b(?=[^>]*Click="\{x:Bind ViewModel.CreatePhoto\}")[\s\S]*?</MenuFlyoutItem>', '', body)
body = body.replace('<ScrollViewer x:Name="ScrollingHost"', '<ScrollViewer x:Name="ScrollingHost" IsEnabled="{x:Bind ViewModel.IsEditorEnabled, Mode=OneWay}"')
body = re.sub(r'\s*<controls:DesktopSettingsButton x:Name="NameColor".*?</controls:DesktopSettingsButton>', '', body, flags=re.S)
body = body.replace('Style="{StaticResource DefaultFontIconStyle}"', 'FontFamily="ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram" FontSize="20"')
(root / 'Views/Desktop/DesktopSettingsProfilePage.xaml').write_text('<!-- SettingsProfilePage, Unigram 2738a528, GPL-3.0. -->\n' + body, encoding='utf-8-sig')
register('DesktopSettingsProfilePage')
entries += ['    <Compile Include="Views\\Desktop\\DesktopSettingsProfileViewModel.cs" />',
            '    <Compile Include="Services\\DesktopProfilePhotoService.cs" />']

body = (source / 'Views/Settings/Popups/SettingsPersonalChatPopup.xaml').read_text(encoding='utf-8-sig')
body = body.replace('Telegram.Views.Settings.Popups.SettingsPersonalChatPopup', 'Amugram.Views.Desktop.DesktopPersonalChatPopup').replace('using:Telegram.', 'using:Amugram.')
body = body.replace('using:Amugram.Td.Api', 'using:Telegram.Td.Api')
body = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', body)
body = body.replace('cells:ChatShareCell', 'controls:DesktopChatShareCell').replace('Style="{StaticResource ListEmptyButtonStyle}"', 'Style="{StaticResource EmptyButtonStyle}"')
body = body.replace('CornerRadius="4"', '')
body = body.replace('{ThemeResource ContentDialogTopOverlaySolid}', '{ThemeResource AppContentBackgroundBrush}')
body = re.sub(r'\s*<controls:ScrollViewerScrim.*?/>', '', body, flags=re.S)
body = body.replace('ChoosingItemContainer="OnChoosingItemContainer"', '')
body = body.replace('            <ListView.Header>', '            <ListView.Header>')
body = body.replace('                <StackPanel>\n                    <StackPanel>', '                <StackPanel>\n                    <TextBlock x:Name="Error" Visibility="Collapsed" TextWrapping="Wrap" Foreground="{ThemeResource SystemControlErrorTextForegroundBrush}" Margin="12,0,12,8"/>\n                    <StackPanel>', 1)
(root / 'Views/Desktop/DesktopPersonalChatPopup.xaml').write_text(body, encoding='utf-8-sig')
register('DesktopPersonalChatPopup')

project = root / 'Amugram.csproj'
text = project.read_text(encoding='utf-8-sig')
for entry in entries:
    if entry.split('>')[0] + '>' not in text:
        text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
project.write_text(text, encoding='utf-8-sig')
print('Imported Desktop birthdate wheel and its Gregorian date validation.')
