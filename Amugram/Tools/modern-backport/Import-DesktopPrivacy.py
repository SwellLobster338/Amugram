"""Pinned Desktop privacy layouts, retaining Mobile navigation and TDLib ABI."""
from pathlib import Path
import re

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram/Views/Settings'

def adapt(text):
    text = text.replace('using:Telegram.', 'using:Amugram.')
    text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
    for old, new in [('HeaderedControl', 'DesktopHeaderedControl'), ('SettingsPanel', 'DesktopSettingsPanel'),
                     ('SettingsButton', 'DesktopSettingsButton'), ('PrivacyRadioButton', 'DesktopPrivacyRadioButton'), ('SettingsFooter', 'DesktopSettingsFooter')]:
        text = text.replace('controls:' + old, 'controls:' + new)
    text = text.replace('{ThemeResource SettingsPageBackground}', '{ThemeResource PageBackgroundDarkBrush}')
    text = text.replace(' Style="{StaticResource SettingsRadioButtonStyle}"', '')
    text = text.replace('<controls:DesktopSettingsPanel>', '<controls:DesktopSettingsPanel HasTopPadding="False">')
    for method, command in [('Continue', 'SendCommand'), ('Always', 'AlwaysCommand'), ('Never', 'NeverCommand')]:
        text = text.replace('Click="{x:Bind ViewModel.' + method + '}"', 'Command="{x:Bind ViewModel.' + command + '}"')
    text = re.sub(r'Click="\{x:Bind ViewModel\.(\w+\.)(Always|Never)\}"', r'Command="{x:Bind ViewModel.\1\2Command}"', text)
    return text

entries = []
body = adapt((source / 'Privacy/SettingsPrivacyNewChatPage.xaml').read_text(encoding='utf-8-sig'))
body = body.replace('Telegram.Views.Settings.Privacy.SettingsPrivacyNewChatPage', 'Amugram.Views.Desktop.DesktopPrivacyNewChatPage')
body = re.sub(r'    <local:HostedPage.Action>.*?</local:HostedPage.Action>',
    '    <local:HostedPage.Header><controls:ButtonPageHeader Text="{CustomResource Desktop.PrivacyMessages}" Command="{x:Bind ViewModel.SendCommand}" Glyph="&#xE10B;" /></local:HostedPage.Header>', body, flags=re.S)
body = body.replace('Click="{x:Bind ViewModel.Enable}"', 'Click="Enable_Click"')
body = body.replace('controls:AnimatedTextBlock', 'TextBlock')
body = body.replace('{ThemeResource SettingsItemBackground}', '{ThemeResource AppContentBackgroundBrush}').replace('{ThemeResource SettingsItemBorderBrush}', '{ThemeResource TelegramSeparatorMediumBrush}').replace('{ThemeResource CardStrokeColorDefaultBrush}', '{ThemeResource TelegramSeparatorMediumBrush}')
body = body.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
body = body.replace('                                Grid.Row="1" />', '                                Grid.Row="1" IsEnabled="{x:Bind ViewModel.CanSetNewChatPrivacySettings, Mode=OneWay}" />')
(root / 'Views/Desktop/DesktopPrivacyNewChatPage.xaml').write_text('<!-- Unigram 2738a528, GPL-3.0. -->\n' + body, encoding='utf-8-sig')
entries += ['    <Page Include="Views\\Desktop\\DesktopPrivacyNewChatPage.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>',
            '    <Compile Include="Views\\Desktop\\DesktopPrivacyNewChatPage.xaml.cs"><DependentUpon>DesktopPrivacyNewChatPage.xaml</DependentUpon></Compile>',
            '    <Compile Include="Views\\Desktop\\DesktopPrivacyNewChatViewModel.cs" />']
for modern, new, title, vm, prop in [
    ('SettingsPrivacyAutosaveGiftsPage', 'DesktopPrivacyGiftsPage', 'PrivacyGifts', 'DesktopPrivacyGiftsViewModel', 'AutosaveGiftsRules'),
    ('SettingsPrivacyAllowPrivateVoiceAndVideoNoteMessagesPage', 'DesktopPrivacyVoicePage', 'PrivacyVoiceMessages', 'DesktopPrivacyVoiceViewModel', 'VoiceRules')]:
    body = adapt((source / 'Privacy' / (modern + '.xaml')).read_text(encoding='utf-8-sig'))
    body = body.replace('Telegram.Views.Settings.Privacy.' + modern, 'Amugram.Views.Desktop.' + new)
    body = re.sub(r'    <local:HostedPage.Action>.*?</local:HostedPage.Action>',
        '    <local:HostedPage.Header><controls:ButtonPageHeader Text="{CustomResource Desktop.' + title + '}" Command="{x:Bind ViewModel.SendCommand}" Glyph="&#xE10B;" /></local:HostedPage.Header>', body, flags=re.S)
    body = body.replace('Click="{x:Bind ViewModel.Enable}"', 'Click="Enable_Click"')
    body = re.sub(r'Click="\{x:Bind ViewModel\.(ChangeAllow\w+)\}"', r'Click="\1_Click"', body)
    body = body.replace('controls:FauxCheckBox', 'controls:DesktopSettingsCheckBox')
    body = body.replace('<CheckBox ', '<controls:DesktopSettingsCheckBox ')
    body = body.replace('Style="{StaticResource SettingsCheckBoxStyle}"', '')
    body = body.replace('BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"', 'BorderBrush="{ThemeResource TelegramSeparatorMediumBrush}"')
    body = body.replace('{ThemeResource ControlCornerRadius}', '4')
    body = body.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
    if 'Gifts' in new:
        # The source faux checks use their click actions to preserve one-way
        # bindings and display a Premium explanation instead of changing a bit.
        body = re.sub(r'(<controls:DesktopSettingsCheckBox\b[^>]*?)\s+IsChevronVisible="[^"]+"', r'\1', body, flags=re.S)
        body = body.replace('<ScrollViewer x:Name="ScrollingHost"', '<ScrollViewer x:Name="ScrollingHost" IsEnabled="{x:Bind ViewModel.IsGiftSettingsLoaded, Mode=OneWay}"')
    (root / 'Views/Desktop' / (new + '.xaml')).write_text('<!-- Unigram 2738a528, GPL-3.0. -->\n' + body, encoding='utf-8-sig')
    handlers = '        private void Enable_Click(object sender, RoutedEventArgs e) => ViewModel.Enable();' if 'Voice' in new else '\n'.join('        private void ChangeAllow' + kind + '_Click(object sender, RoutedEventArgs e) => ViewModel.ChangeAllow' + kind + '();' for kind in ['Limited', 'Unlimited', 'Unique', 'FromChannels', 'Premium'])
    body = '''// Unigram 2738a528, GPL-3.0. Mobile navigation adapter.
using Amugram.Common;
using Amugram.ViewModels.Settings;
using Amugram.ViewModels.Settings.Privacy;
using Windows.UI.Xaml;
namespace Amugram.Views.Desktop
{
    public sealed partial class CLASS : HostedPage
    {
        public MODEL ViewModel => DataContext as MODEL;
        public CLASS() { InitializeComponent(); DataContext = TLContainer.Current.Resolve<SettingsPrivacyAndSecurityViewModel>().PROPERTY; }
        private Visibility ConvertAlways(PrivacyValue value) => value != PrivacyValue.AllowAll ? Visibility.Visible : Visibility.Collapsed;
        private Visibility ConvertNever(PrivacyValue value) => value != PrivacyValue.DisallowAll ? Visibility.Visible : Visibility.Collapsed;
HANDLERS
    }
}
'''.replace('CLASS', new).replace('MODEL', vm).replace('PROPERTY', prop).replace('HANDLERS', handlers)
    (root / 'Views/Desktop' / (new + '.xaml.cs')).write_text(body, encoding='utf-8-sig')
    entries += ['    <Page Include="Views\\Desktop\\' + new + '.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>',
                '    <Compile Include="Views\\Desktop\\' + new + '.xaml.cs"><DependentUpon>' + new + '.xaml</DependentUpon></Compile>']
entries += ['    <Compile Include="Views\\Desktop\\DesktopPrivacyViewModels.cs" />']
for suffix, title, prop in [('Bio', 'PrivacyBio', 'ShowBioRules'), ('Birthdate', 'PrivacyBirthday', 'ShowBirthdateRules'), ('ProfileAudio', 'PrivacyMusic', 'ShowProfileAudioRules')]:
    old = 'SettingsPrivacyShow' + suffix + 'Page'
    new = 'DesktopPrivacyShow' + suffix + 'Page'
    text = adapt((source / 'Privacy' / (old + '.xaml')).read_text(encoding='utf-8-sig'))
    text = text.replace('Telegram.Views.Settings.Privacy.' + old, 'Amugram.Views.Desktop.' + new)
    text = re.sub(r'    <local:HostedPage.Action>.*?</local:HostedPage.Action>',
        '    <local:HostedPage.Header><controls:ButtonPageHeader Text="{CustomResource Desktop.' + title + '}" Command="{x:Bind ViewModel.SendCommand}" Glyph="&#xE10B;" /></local:HostedPage.Header>', text, flags=re.S)
    text = text.replace('Click="{x:Bind ViewModel.SetBirthdate}"', 'Click="SetBirthdate_Click"')
    path = root / 'Views/Desktop' / (new + '.xaml')
    path.write_text('<!-- Unigram 2738a528, Fela Ameghino 2015-2026, GPL-3.0. -->\n' + text, encoding='utf-8-sig')
    code = '''// Unigram 2738a528 privacy layout/behavior; GPL-3.0.
using Amugram.Common;
using Amugram.ViewModels.Settings;
using Amugram.ViewModels.Settings.Privacy;
using Amugram.Controls;
using Windows.UI.Xaml;
namespace Amugram.Views.Desktop
{
    public sealed partial class CLASS : HostedPage
    {
        public SettingsPrivacyViewModelBase ViewModel => DataContext as SettingsPrivacyViewModelBase;
        public CLASS()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsPrivacyAndSecurityViewModel>().PROPERTY;
        }
        private Visibility ConvertAlways(PrivacyValue value) => value != PrivacyValue.AllowAll ? Visibility.Visible : Visibility.Collapsed;
        private Visibility ConvertNever(PrivacyValue value) => value != PrivacyValue.DisallowAll ? Visibility.Visible : Visibility.Collapsed;
    }
}
'''.replace('CLASS', new).replace('PROPERTY', prop)
    if suffix == 'Birthdate':
        code = code.replace('SettingsPrivacyViewModelBase', 'DesktopPrivacyBirthdateViewModel')
        code = code.replace('        private Visibility ConvertAlways', '        private void SetBirthdate_Click(object sender, DesktopTextUrlClickEventArgs e) => ViewModel.SetBirthdate();\n        private Visibility ConvertAlways')
    path.with_suffix('.xaml.cs').write_text(code, encoding='utf-8-sig')
    entries += ['    <Page Include="Views\\Desktop\\' + new + '.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>',
                '    <Compile Include="Views\\Desktop\\' + new + '.xaml.cs"><DependentUpon>' + new + '.xaml</DependentUpon></Compile>']

text = adapt((source / 'SettingsPrivacyAndSecurityPage.xaml').read_text(encoding='utf-8-sig'))
text = text.replace('Telegram.Views.Settings.', 'Amugram.Views.Settings.').replace(' NavigationMode="Root"', '')
text = text.replace('    <Grid ', '    <local:HostedPage.Header><controls:PageHeader Text="{CustomResource Desktop.PrivacySettings}" /></local:HostedPage.Header>\n\n    <Grid ', 1)
replacements = {'OpenBlockedUsers':'BlockedUsers_Click', 'Passkeys':'Passkeys_Click', 'OpenShowPhone':'ShowPhone_Click',
    'OpenStatusTimestamp':'StatusTimestamp_Click', 'OpenProfilePhoto':'ProfilePhoto_Click', 'OpenForwards':'Forwards_Click',
    'OpenPhoneCall':'PhoneCall_Click', 'OpenChatInvite':'ChatInvite_Click', 'OpenWebSessions':'WebSessions_Click',
    'OpenBio':'Bio_Click', 'OpenBirthdate':'Birthdate_Click', 'OpenProfileAudio':'ProfileAudio_Click',
    'ArchiveSettings':'Archive_Click', 'OpenAutoDelete':'AutoDelete_Click', 'OpenGifts':'Gifts_Click', 'OpenVoiceMessages':'Voice_Click', 'OpenMessages':'Messages_Click'}
for old, new in replacements.items():
    text = text.replace('Click="{x:Bind ViewModel.' + old + '}"', 'Click="' + new + '"')
for old, command in [('Passcode', 'PasscodeCommand'), ('Password', 'PasswordCommand'), ('ClearPayments', 'ClearPaymentsCommand')]:
    text = text.replace('Click="{x:Bind ViewModel.' + old + '}"', 'Command="{x:Bind ViewModel.' + command + '}"')
for old, new in [('HasPasscode','IsPasscodeEnabled'),('HasPassword','IsPasswordEnabled'),('AccountTtl','AccountTTL')]:
    text = text.replace('ViewModel.' + old, 'ViewModel.' + new)
# These source pages are tracked separately; never display an inert entry.
text = re.sub(r'\s*<controls:DesktopSettingsButton x:Name="ChangeEmail".*?</controls:DesktopSettingsButton>', '', text, flags=re.S)
text = text.replace('x:Load="{x:Bind ViewModel.IsPremiumAvailable, Mode=OneWay}"', '')
text = text.replace('ViewModel.AllowPrivateVoiceAndVideoNoteMessages.Badge', 'ViewModel.VoiceRules.Badge')
text = re.sub(r'\s*<controls:DesktopHeaderedControl x:Name="SensitiveContent".*?</controls:DesktopHeaderedControl>', '', text, flags=re.S)
text = text.replace('Foreground="{ThemeResource DangerButtonForeground}"', 'Foreground="{ThemeResource SystemControlErrorTextForegroundBrush}"')
text = text.replace('<CheckBox ', '<controls:DesktopSettingsCheckBox ').replace('Style="{StaticResource SettingsCheckBoxStyle}"', '')
text = text.replace('Badge="{x:Bind ConvertTtl(ViewModel.DefaultTtl), Mode=OneWay}"', 'Badge="{x:Bind ConvertDefaultTtl(ViewModel.DefaultTtl), Mode=OneWay}"')
start = text.index('                    <controls:DesktopSettingsButton Content="{CustomResource Desktop.DeleteAccountIfAwayFor3}">')
end = text.index('</controls:DesktopSettingsButton>', start) + len('</controls:DesktopSettingsButton>')
text = text[:start] + '''                    <controls:DesktopSettingsButton Content="{CustomResource Desktop.DeleteAccountIfAwayFor3}"
                        Badge="{x:Bind ConvertTtl(ViewModel.AccountTTL), Mode=OneWay}"
                        Command="{x:Bind ViewModel.AccountTTLCommand}" IsChevronVisible="True" />''' + text[end:]
# Mobile contact sync/cloud draft controls remain available; source Desktop
# omits OS contact sync because it cannot use the Mobile contact provider.
start = text.index('                <controls:DesktopHeaderedControl Header="{CustomResource Desktop.Contacts}"')
end = text.index('</controls:DesktopHeaderedControl>', start)
text = text[:end] + '''    <controls:DesktopSettingsCheckBox Content="{CustomResource Desktop.SyncContacts}" IsChecked="{x:Bind ViewModel.IsContactsSyncEnabled, Mode=TwoWay}" />
                    <controls:DesktopSettingsButton Content="{CustomResource Desktop.SyncContactsDelete}" Command="{x:Bind ViewModel.ClearContactsCommand}" />
                ''' + text[end:]
end = text.index('            </controls:DesktopSettingsPanel>')
text = text[:end] + '''                <controls:DesktopHeaderedControl>
                    <controls:DesktopSettingsButton Content="{CustomResource Desktop.PrivacyDeleteCloudDrafts}" Command="{x:Bind ViewModel.ClearDraftsCommand}" />
                </controls:DesktopHeaderedControl>
''' + text[end:]
(root / 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml').write_text('<!-- Unigram 2738a528, GPL-3.0; Mobile navigation/service adapter. -->\n' + text, encoding='utf-8-sig')

entries += ['    <Compile Include="Controls\\DesktopPrivacyRadioButton.cs" />']

# Existing working privacy screens: preserve their view models/navigation,
# import the actual source layout rather than restyling the old rectangles.
for modern, mobile, title in [
    ('SettingsPrivacyPhonePage', 'SettingsPrivacyShowPhonePage', 'PrivacyPhone'),
    ('SettingsPrivacyAllowCallsPage', 'SettingsPrivacyAllowCallsPage', 'Calls'),
    ('SettingsPrivacyAllowP2PCallsPage', 'SettingsPrivacyAllowP2PCallsPage', 'PrivacyP2P2'),
    ('SettingsPrivacyAllowChatInvitesPage', 'SettingsPrivacyAllowChatInvitesPage', 'PrivacyInvites'),
    ('SettingsPrivacyShowForwardedPage', 'SettingsPrivacyShowForwardedPage', 'PrivacyForwards'),
    ('SettingsPrivacyShowPhotoPage', 'SettingsPrivacyShowPhotoPage', 'PrivacyProfilePhoto'),
    ('SettingsPrivacyShowStatusPage', 'SettingsPrivacyShowStatusPage', 'PrivacyLastSeen')]:
    body = adapt((source / 'Privacy' / (modern + '.xaml')).read_text(encoding='utf-8-sig'))
    body = body.replace('Telegram.Views.Settings.Privacy.' + modern, 'Amugram.Views.Settings.Privacy.' + mobile)
    body = re.sub(r'    <local:HostedPage.Action>.*?</local:HostedPage.Action>',
        '    <local:HostedPage.Header><controls:ButtonPageHeader Text="{CustomResource Desktop.' + title + '}" Command="{x:Bind ViewModel.SendCommand}" Glyph="&#xE10B;" /></local:HostedPage.Header>', body, flags=re.S)
    body = body.replace('Click="{x:Bind ViewModel.OpenP2PCall}"', 'Click="P2PCall_Click"')
    if modern == 'SettingsPrivacyShowForwardedPage':
        body = body.replace('chats:ChatBackgroundControl x:Name="BackgroundControl"', 'chats:ChatBackgroundPresenter x:Name="BackgroundPresenter" MotionAllowed="False"')
    if modern == 'SettingsPrivacyShowPhotoPage':
        body = re.sub(r'\s*<MenuFlyoutItem Text="\{CustomResource Desktop.UseEmoji\}".*?</MenuFlyoutItem>', '', body, flags=re.S)
        body = body.replace('Click="{x:Bind ViewModel.SetPhoto}"', 'Click="SetPublicPhoto_Click"')
        body = body.replace('Click="{x:Bind ViewModel.RemovePhoto}"', 'Click="RemovePublicPhoto_Click"')
        body = body.replace('Size="28"', 'Width="28" Height="28" IsHitTestVisible="False"')
        body = body.replace('Style="{StaticResource DefaultFontIconStyle}"', 'FontFamily="ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram" FontSize="20"')
        body = body.replace('{ThemeResource DangerButtonForeground}', '{ThemeResource SystemControlErrorTextForegroundBrush}')
        body = body.replace('x:Name="RemovePhoto"', 'x:Name="RemovePhoto" Visibility="Collapsed"')
    if modern == 'SettingsPrivacyShowStatusPage':
        body = re.sub(r'\s*<controls:DesktopHeaderedControl x:Name="PremiumRoot".*?</controls:DesktopHeaderedControl>', '', body, flags=re.S)
        body = body.replace('<CheckBox Content=', '<controls:DesktopSettingsCheckBox Content=')
        body = body.replace('Style="{StaticResource SettingsCheckBoxStyle}"', 'IsEnabled="{x:Bind ViewModel.IsReadDateLoaded, Mode=OneWay}"')
    (root / 'Views/Settings/Privacy' / (mobile + '.xaml')).write_text('<!-- Unigram 2738a528, GPL-3.0; retained Mobile data/navigation adapters. -->\n' + body, encoding='utf-8-sig')

import shutil
shutil.copyfile(here / 'upstream/unigram-desktop-current/Telegram/Assets/Animations/AutoDelete.tgs', root / 'Assets/Animations/DesktopAutoDelete.tgs')
entries += ['    <Content Include="Assets\\Animations\\DesktopAutoDelete.tgs" />']
for name in ['DesktopAutoDeleteView']:
    entries += ['    <Page Include="Views\\Desktop\\' + name + '.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>',
                '    <Compile Include="Views\\Desktop\\' + name + '.xaml.cs"><DependentUpon>' + name + '.xaml</DependentUpon></Compile>']

text = (source.parent / 'Popups/ChatTtlPopup.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.Views.Popups.ChatTtlPopup', 'Amugram.Views.Desktop.DesktopChatTtlPopup').replace('using:Telegram.', 'using:Amugram.')
text = text.replace('CornerRadius="{TemplateBinding CornerRadius}"', '')
# WinUI's recoloring presenter is absent on 15063. Keep the original native
# snap-point wheel and selection highlight, without its compositor-only mask.
text = re.sub(r'\s*<primitives:MonochromaticOverlayPresenter.*?/>', '', text, flags=re.S)
text = text.replace('Value="{StaticResource UseSystemFocusVisuals}"', 'Value="True"')
(root / 'Views/Desktop/DesktopChatTtlPopup.xaml').write_text(text, encoding='utf-8-sig')
text = (source.parent / 'Popups/ChatTtlPopup.xaml.cs').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.Common', 'Amugram.Common').replace('Telegram.Controls', 'Amugram.Controls').replace('namespace Telegram.Views.Popups', 'namespace Amugram.Views.Desktop')
text = text.replace('ChatTtlPopup', 'DesktopChatTtlPopup').replace('public DesktopChatTtlPopup(ChatTtlType type)', 'public DesktopChatTtlPopup()')
text = re.sub(r'Title = type switch.*?;', 'Title = LocaleService.Current.GetString("Desktop.AutoDeleteAfteTitle");', text, count=1, flags=re.S)
start = text.index('            int[] seconds;')
auto = text.index('                seconds = new int[]', text.index('else if (type == ChatTtlType.Auto)', start))
auto_end = text.index('                };', auto) + len('                };')
end = text.index('            var items =', auto_end)
text = text[:start] + text[auto:auto_end].replace('seconds = new int[]', 'var seconds = new int[]') + '\n\n' + text[end:]
text = re.sub(r'public enum ChatTtlType\s*\{.*?\}', '', text, count=1, flags=re.S)
text = text.replace('Strings.OK', 'Strings.Resources.OK').replace('Strings.Cancel', 'Strings.Resources.Cancel').replace('Strings.ShortMessageLifetimeForever', 'LocaleService.Current.GetString("Desktop.ShortMessageLifetimeForever")')
text = text.replace('SettingsOptionItem<int>', 'TtlOption')
text = text.replace('using Amugram.Controls;', 'using Amugram.Controls;\nusing Amugram.Services;')
text = text.replace('if (args.InRecycleQueue || args.Item is not TtlOption value)', 'if (args.InRecycleQueue || !(args.Item is TtlOption))')
text = text.replace('args.ItemContainer.Content = value.Text;', 'args.ItemContainer.Content = ((TtlOption)args.Item).Text;')
text = text.replace('if (e.IsIntermediate || sender is not ScrollViewer scrollingHost)', 'var scrollingHost = sender as ScrollViewer;\n            if (e.IsIntermediate || scrollingHost == null)')
text = text.replace('scrollingHost?.TryChangeView(', 'scrollingHost?.ChangeView(')
text = text.replace('    public sealed partial class DesktopChatTtlPopup', '''    public sealed class TtlOption
    {
        public int Value { get; }
        public string Text { get; }
        public TtlOption(int value, string text) { Value = value; Text = text; }
    }
    public sealed partial class DesktopChatTtlPopup''')
# Subscribe once per popup; release the native scroll event when unloaded.
text = text.replace('InitializeComponent();', '''InitializeComponent();
            Unloaded += (sender, args) =>
            {
                var scroll = ItemsHost.GetScrollViewer();
                if (scroll != null) scroll.ViewChanged -= ItemsHost_ViewChanged;
            };''', 1)
text = text.replace('scrollingHost.ViewChanged += ItemsHost_ViewChanged;\n            }', 'scrollingHost.ViewChanged -= ItemsHost_ViewChanged;\n                scrollingHost.ViewChanged += ItemsHost_ViewChanged;\n            }', 1)
(root / 'Views/Desktop/DesktopChatTtlPopup.xaml.cs').write_text(text, encoding='utf-8-sig')
entries += ['    <Page Include="Views\\Desktop\\DesktopChatTtlPopup.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>',
            '    <Compile Include="Views\\Desktop\\DesktopChatTtlPopup.xaml.cs"><DependentUpon>DesktopChatTtlPopup.xaml</DependentUpon></Compile>']
text = (source / 'Popups/SettingsArchivePopup.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.Views.Settings.Popups.SettingsArchivePopup', 'Amugram.Views.Desktop.DesktopArchivePopup')
text = text.replace('using:Telegram.', 'using:Amugram.')
text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
text = text.replace('{ThemeResource SettingsItemBorderBrush}', '{ThemeResource TelegramSeparatorMediumBrush}')
text = text.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
text = text.replace('<controls:FauxCheckBox', '<CheckBox').replace('IsFaux="True"', '').replace('Style="{StaticResource DefaultCheckBoxStyle}"', '')
text = text.replace('    <StackPanel>', '    <StackPanel>\n        <TextBlock x:Name="Error" TextWrapping="Wrap" Visibility="Collapsed" Foreground="{ThemeResource SystemControlErrorTextForegroundBrush}" />', 1)
(root / 'Views/Desktop/DesktopArchivePopup.xaml').write_text('<!-- SettingsArchivePopup, Unigram 2738a528, GPL-3.0. -->\n' + text, encoding='utf-8-sig')
for name in ['DesktopArchivePopup']:
    entries += ['    <Page Include="Views\\Desktop\\' + name + '.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>',
                '    <Compile Include="Views\\Desktop\\' + name + '.xaml.cs"><DependentUpon>' + name + '.xaml</DependentUpon></Compile>']
project = root / 'Amugram.csproj'
entries += ['    <Compile Include="Views\\Settings\\Privacy\\SettingsPrivacyShowPhotoPage.Desktop.cs" />']
text = project.read_text(encoding='utf-8-sig')
for entry in entries:
    if entry.split('>')[0] + '>' not in text:
        text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
project.write_text(text, encoding='utf-8-sig')
print('Imported Desktop privacy/security layout and three privacy rule pages.')
