"""Source notification settings/tones/mute layouts with 15063 controls."""
from pathlib import Path
import re
here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram'
template = here / 'templates/DesktopChooseSoundPopup.xaml.cs'
if not template.is_file() or 'public SettingsNotificationsScope Scope' not in (root / 'ViewModels/Settings/SettingsNotificationsExceptionsViewModel.cs').read_text(encoding='utf-8-sig'):
    raise RuntimeError('Integrate the tone chooser behavior and scope adapters before importing these layouts.')
(root / 'Views/Desktop/DesktopChooseSoundPopup.xaml.cs').write_text(template.read_text(encoding='utf-8-sig'), encoding='utf-8-sig')

def adapt(text):
    text = text.replace('Telegram.', 'Amugram.')
    text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
    text = text.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
    for name in ['SettingsPanel', 'HeaderedControl', 'SettingsButton']:
        text = text.replace('controls:' + name, 'controls:Desktop' + name)
    text = text.replace('SettingsPageBackground', 'PageBackgroundDarkBrush').replace('DangerButtonForeground', 'SystemControlErrorTextForegroundBrush')
    text = text.replace('Style="{StaticResource SettingsCheckBoxStyle}"', '')
    text = text.replace('<CheckBox', '<controls:DesktopSettingsCheckBox').replace('<controls:FauxCheckBox', '<controls:DesktopSettingsCheckBox')
    return text

text = (source / 'Views/Settings/SettingsNotificationsPage.xaml').read_text(encoding='utf-8-sig')
text = text.replace('NavigationMode="Root"', '')
# The old native push task cannot implement the new global name/text/reply
# privacy scene consistently. Keep server scope preview controls; no inert scene.
start = text.index('                <controls:HeaderedControl>')
end = text.index('                <controls:HeaderedControl ItemsSource=', start)
text = text[:start] + text[end:]
text = re.sub(r'\s*<CheckBox IsChecked="\{x:Bind ViewModel.IncludeMutedChatsInFolderCounters.*?/>', '', text, flags=re.S)
text = adapt(text)
text = text.replace('<Grid Background=', '<local:HostedPage.Header><controls:PageHeader Text="{CustomResource Desktop.NotificationsAndSounds}" /></local:HostedPage.Header>\n    <Grid Background=', 1)
text = text.replace('<controls:DesktopSettingsPanel>', '<controls:DesktopSettingsPanel HasTopPadding="False">\n                <controls:DesktopHeaderedControl Footer="{CustomResource KeepConnectionAliveInBackgroundInfo}"><controls:DesktopSettingsCheckBox Content="{CustomResource KeepConnectionAliveInBackground}" IsChecked="{x:Bind ViewModel.KeepConnectionAliveInBackground, Mode=TwoWay}" /></controls:DesktopHeaderedControl>')
text = text.replace('Click="{x:Bind Exceptions}"', 'Click="{x:Bind ExceptionsExecute}"').replace('CornerRadius="4"', 'Radius="4"')
text = text.replace('Click="{x:Bind ViewModel.Reset}"', 'Command="{x:Bind ViewModel.ResetCommand}"')
at = text.index('                    <controls:DesktopSettingsCheckBox IsChecked="{x:Bind ViewModel.InAppPreview')
text = text[:at] + '''                    <controls:DesktopSettingsCheckBox Content="{CustomResource InAppVibrate}" IsChecked="{x:Bind ViewModel.InAppVibrate, Mode=TwoWay}" Visibility="{x:Bind ViewModel.IsVibrationAvailable, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}}" />
''' + text[at:]
(root / 'Views/Settings/SettingsNotificationsPage.xaml').write_text('<!-- Unigram 2738a528, GPL-3.0. -->\n' + text, encoding='utf-8-sig')

text = (source / 'Views/Settings/SettingsNotificationsExceptionsPage.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Title="{x:Bind ViewModel.Scope.Title}"', '')
text = adapt(text)
text = text.replace('<Grid Background=', '<local:HostedPage.Header><controls:PageHeader Text="{x:Bind ViewModel.Scope.Title, Mode=OneWay}" /></local:HostedPage.Header>\n    <Grid Background=', 1)
text = text.replace('IsHeader="True"', 'IsHeader="True" HasTopPadding="False"')
text = text.replace('x:Name="ScrollingHost"', 'x:Name="List"').replace('                                ChoosingItemContainer="OnChoosingItemContainer"', '')
text = text.replace('Click="{x:Bind ViewModel.Scope.Save}"', 'Click="{x:Bind ViewModel.Scope.SendExecute}"')
text = text.replace('cells:ProfileCell', 'controls:DesktopProfileCell')
(root / 'Views/Settings/SettingsNotificationsExceptionsPage.xaml').write_text(text, encoding='utf-8-sig')

text = (source / 'Views/Popups/ChooseSoundPopup.xaml').read_text(encoding='utf-8-sig')
text = adapt(text).replace('Amugram.Views.Popups.ChooseSoundPopup', 'Amugram.Views.Desktop.DesktopChooseSoundPopup')
text = text.replace('xmlns:viewModels="using:Amugram.ViewModels"', 'xmlns:viewModels="using:Amugram.Views.Desktop"')
text = text.replace('viewModels:NotificationSoundViewModel', 'viewModels:DesktopNotificationSoundItem')
text = text.replace('Click="{x:Bind ViewModel.Upload}"', 'Click="Upload_Click"')
text = text.replace('Visibility="{x:Bind ViewModel.CanUploadMore, Mode=OneWay}"', 'Visibility="{x:Bind ViewModel.CanUploadMore, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}}"')
text = re.sub(r'\s*<controls:ScrollViewerScrim.*?/>', '', text, flags=re.S)
text = text.replace('            <StackPanel>', '            <StackPanel>\n                <TextBlock Text="{x:Bind ViewModel.ErrorText, Mode=OneWay}" TextWrapping="Wrap" Foreground="{ThemeResource SystemControlErrorTextForegroundBrush}" />', 1)
text = text.replace('<ItemsControl ItemsSource=', '<ItemsControl IsEnabled="{x:Bind ViewModel.IsEditorEnabled, Mode=OneWay}" ItemsSource=')
(root / 'Views/Desktop/DesktopChooseSoundPopup.xaml').write_text(text, encoding='utf-8-sig')

text = (source / 'Controls/LoopingPicker.cs').read_text(encoding='utf-8-sig')
text = text.replace('namespace Telegram.Controls', 'namespace Amugram.Controls').replace('LoopingPicker', 'DesktopLoopingPicker').replace('AnimatedTextBlock', 'TextBlock')
text = text.replace('using System;', 'using System;\nusing Windows.System;')
text = text.replace('ValueText?.Text =', 'if (ValueText != null) ValueText.Text =')
text = text.replace('            NextButton = GetTemplateChild', '            if (NextButton != null) NextButton.Click -= NextButton_Click;\n            if (PrevButton != null) PrevButton.Click -= PrevButton_Click;\n            NextButton = GetTemplateChild', 1)
(root / 'Controls/DesktopLoopingPicker.cs').write_text(text, encoding='utf-8-sig')
text = (source / 'Themes/Generic.xaml').read_text(encoding='utf-8-sig')
start = text.index('    <Style TargetType="local:LoopingPicker">')
text = text[start:text.index('    <Style TargetType="local:ZoomBox">', start)]
text = text.replace('local:LoopingPicker', 'local:DesktopLoopingPicker')
text = re.sub(r'\s*<local:AnimatedTextBlock.TextStyle>.*?</local:AnimatedTextBlock.TextStyle>', '', text, flags=re.S)
text = text.replace('local:AnimatedTextBlock', 'TextBlock')
text = text.replace('ControlAltFillColorTertiaryBrush', 'SystemControlBackgroundListLowBrush').replace('TextFillColorSecondaryBrush', 'SystemControlDisabledChromeDisabledLowBrush').replace('TextFillColorPrimaryBrush', 'SystemControlForegroundBaseHighBrush')
text = text.replace('<local:GlyphButton x:Name=', '<local:GlyphButton FontFamily="ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram" x:Name=')
begin, end = '<!-- Desktop LoopingPicker 2738a528: begin -->', '<!-- Desktop LoopingPicker 2738a528: end -->'
path = root / 'Themes/Generic.xaml'
current = path.read_text(encoding='utf-8-sig')
block = begin + '\n' + text + '\n' + end
if begin in current:
    at = current.index(begin); finish = current.index(end, at) + len(end)
    current = current[:at] + block + current[finish:]
else: current = current.rsplit('</ResourceDictionary>', 1)[0] + block + '\n</ResourceDictionary>'
path.write_text(current, encoding='utf-8-sig')

text = adapt((source / 'Views/Popups/ChatMutePopup.xaml').read_text(encoding='utf-8-sig'))
text = text.replace('Amugram.Views.Popups.ChatMutePopup', 'Amugram.Views.Desktop.DesktopChatMutePopup').replace('controls:LoopingPicker', 'controls:DesktopLoopingPicker')
(root / 'Views/Desktop/DesktopChatMutePopup.xaml').write_text(text, encoding='utf-8-sig')
text = (source / 'Views/Popups/ChatMutePopup.xaml.cs').read_text(encoding='utf-8-sig')
text = text.replace('using Telegram.Common;', 'using Amugram.Common;').replace('using Telegram.Controls;', 'using Amugram.Controls;').replace('namespace Telegram.Views.Popups', 'namespace Amugram.Views.Desktop')
text = text.replace('ChatMutePopup', 'DesktopChatMutePopup').replace('LoopingPicker', 'DesktopLoopingPicker')
text = re.sub(r'Strings\.(\w+)', r'Label("\1")', text)
text = text.replace('Locale.Declension(Label("R").Days,', 'Locale.Declension("Days",').replace('Locale.Declension(Label("R").Hours,', 'Locale.Declension("Hours",')
text = text.replace('var duration = TimeSpan.FromSeconds(mutedFor);', 'var duration = TimeSpan.FromSeconds(mutedFor == int.MaxValue ? 0 : Math.Max(0, mutedFor));').replace('DaysPicker.Value = duration.Days;', 'DaysPicker.Value = Math.Min(365, duration.Days);')
text = text.replace('        public int Value { get; set; }', '        private static string Label(string key) => Amugram.Services.LocaleService.Current.GetString("Desktop." + key);\n        public int Value { get; set; }')
(root / 'Views/Desktop/DesktopChatMutePopup.xaml.cs').write_text(text, encoding='utf-8-sig')
path = root / 'Amugram.csproj'
text = path.read_text(encoding='utf-8-sig')
entries = ['    <Compile Include="Controls\\DesktopLoopingPicker.cs" />']
for name in ['DesktopChatMutePopup', 'DesktopChooseSoundPopup']:
    entries += ['    <Page Include="Views\\Desktop\\' + name + '.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>', '    <Compile Include="Views\\Desktop\\' + name + '.xaml.cs"><DependentUpon>' + name + '.xaml</DependentUpon></Compile>']
for entry in entries:
    if entry.split('>')[0] + '>' not in text:
        text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
path.write_text(text, encoding='utf-8-sig')
print('Imported source notification root/scope, tone chooser and duration picker layouts.')
