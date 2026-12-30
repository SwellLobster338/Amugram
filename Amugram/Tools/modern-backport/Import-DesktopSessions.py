"""Pinned Unigram devices layout, native Mobile navigation and static icon adapter."""
from pathlib import Path
import re

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram'
text = (source / 'Views/Settings/SettingsSessionsPage.xaml').read_text(encoding='utf-8-sig')
text = text.replace('using:Telegram.', 'using:Amugram.').replace('Telegram.Views.', 'Amugram.Views.')
text = text.replace('NavigationMode="Root"', '')
text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
text = text.replace('<Grid Background=', '<local:HostedPage.Header><controls:PageHeader Text="{CustomResource Desktop.Devices}" /></local:HostedPage.Header>\n    <Grid Background=', 1)
text = text.replace('SettingsPageBackground', 'PageBackgroundDarkBrush')
for name in ['SettingsPanel', 'HeaderedControl', 'SettingsButton', 'SettingsFooter']:
    text = text.replace('controls:' + name, 'controls:Desktop' + name)
text = text.replace('<controls:DesktopSettingsPanel>', '<controls:DesktopSettingsPanel HasTopPadding="False">')
# Retained Mobile TableListView supplies the 15063 item presenter and virtualization.
text = text.replace('<controls:SettingsComboBox', '<ComboBox MinWidth="112" IsEnabled="{x:Bind ViewModel.IsTtlEnabled, Mode=OneWay}"')
text = text.replace('Click="{x:Bind ViewModel.TerminateOthers}"', 'Command="{x:Bind ViewModel.TerminateOthersCommand}"')
text = text.replace('Click="{x:Bind ViewModel.TerminateCurrent}"', 'Click="Current_Click"')
# Device-name overrides require replacing/restarting TDLib's parameters on Mobile.
# Do not display a nonfunctional rename affordance before that is integrated.
text = re.sub(r'\s*<Run Text="&#x2022;" />\s*<Hyperlink.*?</Hyperlink>', '', text, flags=re.S)
text = text.replace('DangerButtonForeground', 'SystemControlErrorTextForegroundBrush')
text = text.replace('Style="{StaticResource EmptyButtonStyle}"', 'Background="Transparent" BorderThickness="0" Padding="0" HorizontalContentAlignment="Stretch"')
(root / 'Views/Settings/SettingsSessionsPage.xaml').write_text('<!-- Unigram 2738a528, GPL-3.0. -->\n' + text, encoding='utf-8-sig')

text = (source / 'Controls/Cells/SessionCell.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.', 'Amugram.').replace('x:Name="Name"', 'x:Name="NameApp"')
text = text.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
(root / 'Controls/Cells/SessionCell.xaml').write_text(text, encoding='utf-8-sig')
text = (source / 'Controls/Cells/SessionCell.xaml.cs').read_text(encoding='utf-8-sig')
text = text.replace('using Telegram.Converters;', 'using Amugram.Converters;').replace('namespace Telegram.Controls.Cells', 'namespace Amugram.Controls.Cells')
text = text.replace('Name.Text', 'NameApp.Text').replace('Strings.Online', 'Strings.Resources.Online').replace('Formatter.DateExtended', 'BindConvert.Current.DateExtended')
start = text.index('            return session.DeviceType switch')
end = text.index('            };', start) + len('            };')
block = text[start:end]
cases = re.findall(r'SessionDeviceType(\w+) => (.*?),\s*$', block, re.M)
switch = '            switch (session.DeviceType)\n            {\n'
for kind, value in cases:
    switch += '                case SessionDeviceType' + kind + ' _: return ' + value + ';\n'
switch += '                default: return ("\\uE977", Color.FromArgb(0xFF, 0x8E, 0x8E, 0x93), null);\n            }'
text = text[:start] + switch + text[end:]
(root / 'Controls/Cells/SessionCell.xaml.cs').write_text(text, encoding='utf-8-sig')

text = (source / 'Views/Settings/Popups/SettingsSessionPopup.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.Views.Settings.Popups.SettingsSessionPopup', 'Amugram.Views.Desktop.DesktopSessionPopup').replace('using:Telegram.', 'using:Amugram.')
text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
text = text.replace('PrimaryButtonStyle="{StaticResource DangerButtonStyle}"', '')
text = re.sub(r'\s*(Opened="OnOpened"|IsDismissButtonVisible="True"|ButtonsLayout="Vertical")', '', text)
text = text.replace('controls:SettingsButton', 'controls:DesktopSettingsButton')
text = re.sub(r'<controls:AnimatedImage.*?/>', '<TextBlock x:Name="Icon" FontFamily="ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram" FontSize="72" Foreground="White" HorizontalAlignment="Center" VerticalAlignment="Center" />', text, flags=re.S)
(root / 'Views/Desktop/DesktopSessionPopup.xaml').write_text(text, encoding='utf-8-sig')
project = root / 'Amugram.csproj'
text = project.read_text(encoding='utf-8-sig')
for entry in ['    <Page Include="Views\\Desktop\\DesktopSessionPopup.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>', '    <Compile Include="Views\\Desktop\\DesktopSessionPopup.xaml.cs"><DependentUpon>DesktopSessionPopup.xaml</DependentUpon></Compile>']:
    if entry.split('>')[0] + '>' not in text:
        text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
project.write_text(text, encoding='utf-8-sig')

text = (source / 'Views/Settings/SettingsWebSessionsPage.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.', 'Amugram.')
text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
text = text.replace('<Grid Background=', '<local:HostedPage.Header><controls:PageHeader Text="{CustomResource Desktop.WebSessionsTitle}" /></local:HostedPage.Header>\n    <Grid Background=', 1)
text = text.replace('SettingsPageBackground', 'PageBackgroundDarkBrush').replace('DangerButtonForeground', 'SystemControlErrorTextForegroundBrush')
for name in ['SettingsPanel', 'HeaderedControl', 'SettingsButton', 'SettingsFooter']:
    text = text.replace('controls:' + name, 'controls:Desktop' + name)
text = text.replace('IsHeader="True"', 'IsHeader="True" HasTopPadding="False"')
text = text.replace('Click="{x:Bind ViewModel.TerminateOthers}"', 'Command="{x:Bind ViewModel.TerminateOthersCommand}"')
(root / 'Views/Settings/SettingsWebSessionsPage.xaml').write_text('<!-- Unigram 2738a528, GPL-3.0. -->\n' + text, encoding='utf-8-sig')
text = (source / 'Controls/Cells/WebSessionCell.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.', 'Amugram.').replace('Size="36"', 'Width="36" Height="36" IsHitTestVisible="False"')
(root / 'Controls/Cells/WebSessionCell.xaml').write_text(text, encoding='utf-8-sig')
print('Imported source sessions page, device cells and session detail layout.')
