"""Pinned Desktop settings navigation, with retained Mobile frame/account host.

Animated Desktop icons use verified source normal-frame bitmaps on Mobile; the
source row template and order are retained. Wallet/purchase/account-switcher
surfaces remain on the worklist until their original flows are integrated.
"""
from pathlib import Path
import re

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram'
old = (root / 'Views/SettingsPage.xaml').read_text(encoding='utf-8-sig')
camera = re.search(r'<Border VerticalAlignment="Center" Width="40".*?</Border>', old, re.S).group()
verified = re.search(r'<Grid Margin="4,0,0,-2" x:Name="Verified".*?</Grid>', old, re.S).group()
diagnostics = re.search(r'<Grid>\s*<TextBlock\s*x:Name="Diagnostics".*?</Grid>', old, re.S).group()
camera = camera.replace('{CustomResource ', '{CustomResource Legacy__')
diagnostics = diagnostics.replace('{CustomResource ', '{CustomResource Legacy__')
original = (source / 'Views/SettingsPage.xaml').read_text(encoding='utf-8-sig')
start = original.index('                <Grid>', original.index('<StackPanel Padding='))
end = original.index('                <StackPanel x:Name="AccountsRoot">', start)
header = original[start:end]
header = re.sub(r'\s*<controls:CustomEmojiIcon.*?/>', '', header, flags=re.S)
header = re.sub(r'<controls:IdentityIcon.*?/>', lambda m: verified, header, flags=re.S)
header = re.sub(r'<controls:GlyphButton.*?/>', lambda m: camera, header, count=1, flags=re.S)
header = header.replace('Size="48"', 'Width="48" Height="48" IsHitTestVisible="False"')
header = header.replace('<TextBlock x:Name="Title"', '<RichTextBlock x:Name="Title" IsTextSelectionEnabled="False" FontSize="14"')
header = header.replace('                                   Style="{StaticResource BaseTextBlockStyle}"\n', '')

glyphs = {'Profile':'E77B', 'Appearance':'E90E', 'Privacy':'E72E', 'Notifications':'E9A4',
          'Data':'E9D9', 'PowerSaving':'E945', 'Folders':'F12B', 'Devices':'E975', 'Language':'E774',
          'Advanced':'E713', 'Business':'E821', 'AskQ':'E897', 'FAQ':'E9CE', 'Tips':'E8BD', 'PrivacyPolicy':'E916'}
supported = {'Profile', 'Appearance', 'Privacy', 'Notifications', 'Data', 'PowerSaving', 'Folders', 'Devices', 'Language', 'Advanced', 'Business', 'AskQ', 'FAQ', 'Tips', 'PrivacyPolicy'}
groups = [[], [], []]
for item in re.findall(r'<controls:SettingsButton\b[\s\S]*?</controls:SettingsButton>', original):
    icon = re.search(r'<icons:(\w+)', item)
    if icon is None or icon.group(1) not in supported: continue
    name = icon.group(1)
    item = re.sub(r'\s*<controls:SettingsButton.IconSource>.*?</controls:SettingsButton.IconSource>', '', item, flags=re.S)
    item = item.replace('<controls:SettingsButton', '<controls:DesktopSettingsButton IconSource="ms-appx:///Assets/DesktopIcons/' + name + '.png"', 1).replace('</controls:SettingsButton>', '</controls:DesktopSettingsButton>')
    item = item.replace('IconBadgeButtonStyle', 'DesktopRootSettingsButtonStyle')
    item = item.replace('Click="Profile_Click"', 'Click="ModernProfile_Click"').replace('Click="Sessions_Click"', 'Click="Devices_Click"').replace('Click="Business_Click"', 'Click="ModernBusiness_Click"')
    item = item.replace('Click="{x:Bind ViewModel.Ask}"', 'Command="{x:Bind ViewModel.AskCommand}"')
    # Root labels/modern destinations stay source-defined; no duplicate mobile
    # account-edit rows next to the dedicated profile editor.
    if name == 'Business': groups[1].append(item)
    elif name in ['AskQ', 'FAQ', 'Tips', 'PrivacyPolicy']: groups[2].append(item)
    else: groups[0].append(item)
separator = '<Rectangle Fill="{ThemeResource TelegramSeparatorMediumBrush}" Height="1" Margin="12,2" />'
body = '\n'.join([header] + [separator + '\n<StackPanel>\n' + '\n'.join(group) + '\n</StackPanel>' for group in groups] + [diagnostics])
body = re.sub(r'\{CustomResource (?!Desktop\.|Legacy__)(\w+)\}', r'{CustomResource Desktop.\1}', body)
body = body.replace('{CustomResource Legacy__', '{CustomResource ')
body = body.replace('            Style="{StaticResource EmptyHyperlinkButtonStyle}"', '            Style="{StaticResource EmptyHyperlinkButtonStyle}"')
text = '''<!-- SettingsPage navigation/layout, Unigram 2738a528, GPL-3.0. Mobile account/frame adapter. -->
<Page x:Class="Amugram.Views.SettingsPage" xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:controls="using:Amugram.Controls">
 <Grid Background="{ThemeResource PageBackgroundDarkBrush}">
  <ScrollViewer x:Name="ScrollingHost" VerticalScrollBarVisibility="Auto" VerticalScrollMode="Auto">
   <StackPanel Padding="12,0,8,60">
''' + body + '''
   </StackPanel>
  </ScrollViewer>
 </Grid>
</Page>
'''
(root / 'Views/SettingsPage.xaml').write_text(text, encoding='utf-8-sig')

styles = (source / 'Themes/BadgeButton_themeresources.xaml').read_text(encoding='utf-8-sig')
start = styles.index('    <Style x:Key="IconBadgeButtonStyle"')
end = styles.index('    </Style>', start) + len('    </Style>')
style = styles[start:end].replace('IconBadgeButtonStyle', 'DesktopRootSettingsButtonStyle').replace('controls:SettingsButton', 'local:DesktopSettingsButton')
style = re.sub(r'\s*<VisualState.Setters>.*?</VisualState.Setters>', '', style, flags=re.S)
style = re.sub(r'<muxc:AnimatedIcon\b.*?/>', '<Image x:Name="Icon" Source="{TemplateBinding IconSource}" Width="24" Height="24" HorizontalAlignment="Center" VerticalAlignment="Center" AutomationProperties.AccessibilityView="Raw" />', style, flags=re.S)
style = style.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
style = style.replace('<Setter Property="MinHeight"\n                Value="0"', '<Setter Property="MinHeight"\n                Value="44"')
generic = root / 'Themes/Generic.xaml'
text = generic.read_text(encoding='utf-8-sig')
begin, finish = '<!-- Desktop settings root 2738a528: begin -->', '<!-- Desktop settings root 2738a528: end -->'
block = begin + '\n' + style + '\n' + finish
if begin in text:
    a = text.index(begin); b = text.index(finish, a) + len(finish); text = text[:a] + block + text[b:]
else: text = text.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>'
generic.write_text(text, encoding='utf-8-sig')
project = root / 'Amugram.csproj'
text = project.read_text(encoding='utf-8-sig')
for name in supported:
    for suffix in ['png', 'svg']:
        entry = '    <Content Include="Assets\\DesktopIcons\\' + name + '.' + suffix + '" />'
        if entry not in text:
            text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
project.write_text(text, encoding='utf-8-sig')
print('Imported Desktop settings root order/row template; retained Mobile account identity and photo menu.')
