"""Pinned Desktop language list/search and translation affordance settings."""
from pathlib import Path
import re
here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram'
text = (source / 'Views/Settings/SettingsLanguagePage.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.', 'Amugram.').replace('NavigationMode="Root"', '')
text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
text = text.replace('<Grid Background=', '<local:HostedPage.Header><controls:PageHeader Text="{CustomResource Desktop.Language}" IsLoading="{x:Bind ViewModel.IsLoading, Mode=OneWay}" /></local:HostedPage.Header>\n    <Grid Background=', 1)
text = text.replace('SettingsPageBackground', 'PageBackgroundDarkBrush').replace('CardStrokeColorDefaultBrush', 'TelegramSeparatorMediumBrush')
text = text.replace('x:Name="ScrollingHost"', 'x:Name="List"')
for name in ['SettingsPanel', 'HeaderedControl', 'SettingsButton']:
    text = text.replace('controls:' + name, 'controls:Desktop' + name)
text = text.replace('IsHeader="True"', 'IsHeader="True" HasTopPadding="False"')
text = text.replace('common:ToggleHelper.IsChecked', 'IsChecked')
text = text.replace('<CheckBox', '<controls:DesktopSettingsCheckBox').replace('<controls:FauxCheckBox', '<controls:DesktopSettingsCheckBox')
text = text.replace('Style="{StaticResource SettingsCheckBoxStyle}"', '').replace('IsChevronVisible="{x:Bind ViewModel.IsPremium, Mode=OneWay}"', '')
text = text.replace('Click="{x:Bind ViewModel.ChangeTranslateChat}"', 'Click="ChangeTranslateChat_Click"').replace('CornerRadius="4"', 'Radius="4"')
text = text.replace('Width="280"', 'MaxWidth="280"')
text = text.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
text = text.replace('<controls:GlyphButton Glyph=', '<controls:GlyphButton FontFamily="ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram" Glyph=')
# Excluded-language detection requires the newer native recognizer; do not expose
# an inert filter before the runtime path is available on ARM32.
text = re.sub(r'\s*<controls:DesktopSettingsButton Content="\{CustomResource Desktop.DoNotTranslate\}".*?/>', '', text, flags=re.S)
text = text.replace('TargetType="controls:TableListViewItem"', 'TargetType="ListViewItem"')
text = text.replace('controls:ListRadioButton', 'controls:DesktopSettingsRadioButton')
(root / 'Views/Settings/SettingsLanguagePage.xaml').write_text('<!-- Unigram 2738a528, GPL-3.0. -->\n' + text, encoding='utf-8-sig')
text = (source / 'Views/Settings/SettingsLanguagePage.xaml.cs').read_text(encoding='utf-8-sig')
text = text.replace('using Telegram.Common;', 'using Amugram.Common;').replace('using Telegram.Controls;', 'using Amugram.Controls;').replace('using Telegram.ViewModels.Settings;', 'using Amugram.ViewModels.Settings;').replace('namespace Telegram.Views.Settings', 'namespace Amugram.Views.Settings')
text = text.replace('using Telegram.Controls.Media;', '')
text = text.replace('Title = Strings.Language;', 'DataContext = TLContainer.Current.Resolve<SettingsLanguageViewModel>();')
text = text.replace('sender is RadioButton { Tag: LanguagePackInfo language }', 'sender is RadioButton button && button.Tag is LanguagePackInfo language')
text = text.replace('ViewModel.Change(language);', 'ViewModel.ChangeCommand.Execute(language);').replace('ScrollingHost', 'List')
text = text.replace('info.IsInstalled is false', 'info == null || !info.IsInstalled')
text = text.replace('flyout.CreateFlyoutItem(ViewModel.Delete, info, Strings.Delete, Icons.Delete, destructive: true);', 'flyout.Items.Add(new MenuFlyoutItem { Text = Strings.Resources.Delete, Command = ViewModel.DeleteCommand, CommandParameter = info });')
text = text.replace('flyout.ShowAt(sender, args);', 'args.ShowAt(flyout, sender as FrameworkElement);')
text = text.replace('new TableListViewItem()', 'new ListViewItem()')
text = text.replace('ToggleHelper.SetIsChecked(content, language == ViewModel.SelectedItem);', 'content.IsChecked = language.Id == ViewModel.SelectedItem?.Id;')
text = text.replace('        #region Binding', '        private void ChangeTranslateChat_Click(object sender, RoutedEventArgs e) => ViewModel.ChangeTranslateChat();\n\n        #region Binding')
(root / 'Views/Settings/SettingsLanguagePage.xaml.cs').write_text(text, encoding='utf-8-sig')
project = root / 'Amugram.csproj'
text = project.read_text(encoding='utf-8-sig')
entry = '    <Compile Include="Common\\DesktopTranslationPreferences.cs" />'
if entry not in text:
    text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
project.write_text(text, encoding='utf-8-sig')
print('Imported original language/search/radio layout and translation controls.')
