"""Original passkey management surface; Mobile lacks the FIDO creation broker."""
from pathlib import Path
import re
import shutil

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram'
text = (source / 'Views/Settings/SettingsPasskeysPage.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.Views.Settings.SettingsPasskeysPage', 'Amugram.Views.Desktop.DesktopPasskeysPage').replace('using:Telegram.', 'using:Amugram.')
text = text.replace('ShowHeader="False"', '')
text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
text = text.replace('<Grid Background=', '<local:HostedPage.Header><controls:PageHeader Text="{CustomResource Desktop.Passkey}" /></local:HostedPage.Header>\n    <Grid Background=', 1)
text = text.replace('SettingsPageBackground', 'PageBackgroundDarkBrush').replace('SettingsItemBackground', 'ApplicationPageBackgroundThemeBrush').replace('CardStrokeColorDefaultBrush', 'TelegramSeparatorMediumBrush')
text = text.replace('CornerRadius="0,0,4,4"', '').replace('<Grid CornerRadius="8"', '<Grid')
text = text.replace('ChoosingItemContainer="OnChoosingItemContainer"', 'IsItemClickEnabled="True" ItemClick="ListView_ItemClick"')
for name in ['SettingsPanel', 'HeaderedControl', 'SettingsButton']:
    text = text.replace('controls:' + name, 'controls:Desktop' + name)
text = re.sub(r'<controls:AnimatedImage Source=.*?/>', '<controls:LottieView Source="ms-appx:///Assets/Animations/DesktopPasskey.tgs" AutoPlay="True" IsCachingEnabled="False" IsLoopingEnabled="False" Width="140" Height="140" Margin="0,16,0,0" />', text, count=1, flags=re.S)
text = re.sub(r'<controls:StickyHeader x:Name="Header".*?/>', '<TextBlock Text="{CustomResource Desktop.Passkey}" FontSize="24" TextAlignment="Center" Margin="0,0,0,16" />', text, flags=re.S)
text = re.sub(r'\s*<controls:StickyHeaderChrome.*?/>', '', text)
text = text.replace('Margin="12,-16,12,0"', 'Margin="12,0,12,0"')
text = text.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
text = re.sub(r'\s*<controls:AnimatedImage x:Name="Animated".*?/>', '', text, flags=re.S)
text = text.replace('Click="{x:Bind ViewModel.Create}"', 'Click="Create_Click"').replace('Visibility="{x:Bind ViewModel.CanAdd, Mode=OneWay}"', '')
text = text.replace('                    <controls:DesktopHeaderedControl IsFooterLink=', '                    <TextBlock Text="{CustomResource Additional.PasskeyPlatformLimit}" TextWrapping="Wrap" Style="{StaticResource InfoCaptionTextBlockStyle}" Margin="24,0,24,16" />\n                    <TextBlock x:Name="ErrorLabel" TextWrapping="Wrap" Visibility="Collapsed" Margin="24,0,24,16" Foreground="{ThemeResource SystemControlErrorTextForegroundBrush}" />\n                    <controls:DesktopHeaderedControl IsFooterLink=')
text = text.replace('x:Name="ErrorLabel" TextWrapping="Wrap" Visibility="Collapsed"', 'x:Name="ErrorLabel" Text="{x:Bind ViewModel.ErrorText, Mode=OneWay}" TextWrapping="Wrap" Visibility="{x:Bind ViewModel.ErrorText, Mode=OneWay, Converter={StaticResource NullToVisibilityConverter}}"')
(root / 'Views/Desktop/DesktopPasskeysPage.xaml').write_text('<!-- Unigram 2738a528, GPL-3.0. -->\n' + text, encoding='utf-8-sig')
shutil.copyfile(source / 'Assets/Animations/Passkey.tgs', root / 'Assets/Animations/DesktopPasskey.tgs')
project = root / 'Amugram.csproj'
text = project.read_text(encoding='utf-8-sig')
for entry in ['    <Page Include="Views\\Desktop\\DesktopPasskeysPage.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>', '    <Compile Include="Views\\Desktop\\DesktopPasskeysPage.xaml.cs"><DependentUpon>DesktopPasskeysPage.xaml</DependentUpon></Compile>', '    <Content Include="Assets\\Animations\\DesktopPasskey.tgs" />']:
    if entry.split('>')[0] + '>' not in text:
        text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
project.write_text(text, encoding='utf-8-sig')
print('Imported original passkey management layout and animation.')
