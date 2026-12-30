"""Shared source ProfileCell template, blocked list and exception row adapters."""
from pathlib import Path
import re
import shutil
here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram'
text = (source / 'Controls/Cells/ProfileCell.xaml').read_text(encoding='utf-8-sig')
text = text[text.index('    <Style '):text.rindex('</ResourceDictionary>')]
text = text.replace('local:ProfileCell', 'local:DesktopProfileCell')
text = text.replace('CornerRadius="{TemplateBinding CornerRadius}"', '')
text = text.replace('AccentFillColorDefaultBrush', 'TelegramForegroundAccentBrush')
text = re.sub(r'<controls:ActiveStoriesSegments.*?>\s*(<controls:ProfilePicture.*?/>)\s*</controls:ActiveStoriesSegments>', r'\1', text, flags=re.S)
text = text.replace('controls:ProfilePicture', 'local:ProfilePicture').replace('Size="36"', 'Width="36" Height="36" Margin="0,6,10,6" Grid.RowSpan="2" IsHitTestVisible="False"')
text = re.sub(r'\s*<Border x:Name="RestrictsNewChats".*?</Border>\s*</Border>', '', text, flags=re.S)
text = re.sub(r'\s*<controls:(CustomEmojiIcon|IdentityIcon).*?/>', '', text, flags=re.S)
text = text.replace('<TextBlock x:Name="TitleLabel"', '<RichTextBlock x:Name="TitleLabel" IsTextSelectionEnabled="False"')
text = text.replace('StrokeThickness="2"', 'StrokeThickness="2" RadiusX="18" RadiusY="18"')
begin, end = '<!-- Desktop ProfileCell 2738a528: begin -->', '<!-- Desktop ProfileCell 2738a528: end -->'
block = begin + '\n' + text + '\n' + end
path = root / 'Themes/Generic.xaml'
current = path.read_text(encoding='utf-8-sig')
if begin in current:
    start = current.index(begin); finish = current.index(end, start) + len(end)
    current = current[:start] + block + current[finish:]
else:
    current = current.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>'
path.write_text(current, encoding='utf-8-sig')

text = (source / 'Views/Settings/SettingsBlockedChatsPage.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.', 'Amugram.').replace('ShowHeader="False"', '')
text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
text = text.replace('<Grid Background=', '<local:HostedPage.Header><controls:PageHeader Text="{CustomResource Desktop.BlockedUsers}" /></local:HostedPage.Header>\n    <Grid Background=', 1)
text = text.replace('SettingsPageBackground', 'PageBackgroundDarkBrush').replace('DangerButtonForeground', 'SystemControlErrorTextForegroundBrush')
text = text.replace('CornerRadius="0,0,4,4"', '')
for name in ['SettingsPanel', 'HeaderedControl', 'SettingsButton', 'SettingsFooter']:
    text = text.replace('controls:' + name, 'controls:Desktop' + name)
text = re.sub(r'<controls:AnimatedImage.*?/>', '<controls:LottieView Source="ms-appx:///Assets/Animations/DesktopBlockedChats.tgs" AutoPlay="True" IsCachingEnabled="False" IsLoopingEnabled="False" Width="140" Height="140" Margin="0,16,0,0" />', text, flags=re.S)
text = re.sub(r'<controls:StickyHeader x:Name="Header".*?/>', '<TextBlock Text="{CustomResource Desktop.BlockedUsers}" FontSize="24" TextAlignment="Center" Margin="0,0,0,16" />', text, flags=re.S)
text = re.sub(r'\s*<controls:StickyHeaderChrome.*?/>', '', text)
text = text.replace('Margin="12,-16,12,0"', 'Margin="12,0,12,0"')
text = text.replace('Click="{x:Bind ViewModel.Block}"', 'Command="{x:Bind ViewModel.BlockCommand}"').replace('cells:ProfileCell', 'controls:DesktopProfileCell')
(root / 'Views/Settings/SettingsBlockedChatsPage.xaml').write_text('<!-- Unigram 2738a528, GPL-3.0. -->\n' + text, encoding='utf-8-sig')
shutil.copyfile(source / 'Assets/Animations/BlockedChats.tgs', root / 'Assets/Animations/DesktopBlockedChats.tgs')
path = root / 'Views/Settings/SettingsNotificationsExceptionsPage.xaml'
text = path.read_text(encoding='utf-8-sig')
text = re.sub(r'<ListView.ItemTemplate>.*?</ListView.ItemTemplate>', '<ListView.ItemTemplate><DataTemplate><controls:DesktopProfileCell /></DataTemplate></ListView.ItemTemplate>', text, flags=re.S)
path.write_text(text, encoding='utf-8-sig')

def replace_method(text, signature, replacement):
    start = text.index(signature)
    opened = text.index('{', start)
    depth, finish = 1, opened + 1
    while depth:
        if text[finish] == '{': depth += 1
        if text[finish] == '}': depth -= 1
        finish += 1
    return text[:start] + replacement + text[finish:]

path = root / 'Views/Settings/SettingsBlockedChatsPage.xaml.cs'
text = path.read_text(encoding='utf-8-sig')
text = replace_method(text, 'private void OnContainerContentChanging(', '''private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            var cell = args.ItemContainer.ContentTemplateRoot as DesktopProfileCell;
            if (cell == null) return;
            cell.UpdateMessageSender(ViewModel.ProtoService, args.InRecycleQueue ? null : args.Item as MessageSender);
            args.Handled = true;
        }''')
text = replace_method(text, 'public void UpdateFile(', '''public void UpdateFile(Telegram.Td.Api.File file)
        {
            foreach (MessageSender sender in ScrollingHost.Items)
            {
                User user; Chat chat;
                var changed = ViewModel.CacheService.TryGetUser(sender, out user) && user.UpdateFile(file);
                changed |= ViewModel.CacheService.TryGetChat(sender, out chat) && chat.UpdateFile(file);
                if (!changed) continue;
                var container = ScrollingHost.ContainerFromItem(sender) as SelectorItem;
                (container?.ContentTemplateRoot as DesktopProfileCell)?.UpdateMessageSender(ViewModel.ProtoService, sender);
            }
        }''')
path.write_text(text, encoding='utf-8-sig')
path = root / 'Views/Settings/SettingsNotificationsExceptionsPage.xaml.cs'
text = path.read_text(encoding='utf-8-sig')
text = replace_method(text, 'private void OnContainerContentChanging(', '''private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            var cell = args.ItemContainer.ContentTemplateRoot as DesktopProfileCell;
            if (cell == null) return;
            cell.UpdateNotificationException(ViewModel.ProtoService, args.InRecycleQueue ? null : args.Item as Chat);
            args.Handled = true;
        }''')
text = replace_method(text, 'public void Handle(UpdateFile update)', '''public void Handle(UpdateFile update)
        {
            this.BeginOnUIThread(() =>
            {
                if (ViewModel.Items == null) return;
                foreach (var chat in ViewModel.Items)
                {
                    if (!chat.UpdateFile(update.File)) continue;
                    var container = List.ContainerFromItem(chat) as ListViewItem;
                    (container?.ContentTemplateRoot as DesktopProfileCell)?.UpdateNotificationException(ViewModel.ProtoService, chat);
                }
            });
        }''')
path.write_text(text, encoding='utf-8-sig')
path = root / 'Amugram.csproj'
text = path.read_text(encoding='utf-8-sig')
for entry in ['    <Compile Include="Controls\\DesktopProfileCell.cs" />', '    <Content Include="Assets\\Animations\\DesktopBlockedChats.tgs" />']:
    if entry not in text:
        text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
path.write_text(text, encoding='utf-8-sig')
print('Imported original ProfileCell geometry and blocked-list layout.')
