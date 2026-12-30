"""Source data/storage page and inline category editor, narrow Mobile layout."""
from pathlib import Path
import re

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram'
text = (source / 'Views/Settings/SettingsDataAndStoragePage.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.', 'Amugram.').replace('xmlns:popups="using:Amugram.Views.Settings.Popups"', 'xmlns:popups="using:Amugram.Views.Desktop"')
text = text.replace('NavigationMode="Root"', '')
text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
text = text.replace('<Grid Background=', '<local:HostedPage.Header><controls:PageHeader Text="{CustomResource Desktop.DataSettings}" /></local:HostedPage.Header>\n    <Grid Background=', 1)
text = text.replace('SettingsPageBackground', 'PageBackgroundDarkBrush')
for name in ['SettingsPanel', 'HeaderedControl', 'SettingsButton', 'SettingsExpander']:
    text = text.replace('controls:' + name, 'controls:Desktop' + name)
text = text.replace('<controls:DesktopSettingsPanel>', '<controls:DesktopSettingsPanel HasTopPadding="False">')
text = re.sub(r'<CheckBox (.*?)Style="\{StaticResource SettingsCheckBoxStyle\}"', r'<controls:DesktopSettingsCheckBox \1', text, flags=re.S)
text = text.replace('popups:SettingsDataAutoView', 'popups:DesktopDataAutoView')
at = text.index('                    <controls:DesktopSettingsButton x:Name="ResetAutoDownload"')
text = text[:at] + '''                    <controls:DesktopSettingsExpander Description="{x:Bind ConvertAutoDownload(settings:AutoDownloadType.VoiceMessages, ViewModel.AutoDownload.VoiceMessages, 0), Mode=OneWay}" IsEnabled="{x:Bind ViewModel.AutoDownloadEnabled, Mode=OneWay}" Header="{CustomResource AudioAutodownload}" Glyph="&#xE720;" Background="Transparent" Padding="0">
                        <popups:DesktopDataAutoView DataContext="{x:Bind ViewModel.AutoDownloadVoiceMessages}" />
                    </controls:DesktopSettingsExpander>
''' + text[at:]
text = text.replace('Click="{x:Bind ViewModel.OpenStorage}"', 'Click="Storage_Click"').replace('Click="{x:Bind ViewModel.OpenStats}"', 'Click="Stats_Click"').replace('Click="{x:Bind ViewModel.OpenProxy}"', 'Click="Proxy_Click"')
text = text.replace('Click="{x:Bind ViewModel.ResetAutoDownload}"', 'Command="{x:Bind ViewModel.ResetAutoDownloadCommand}"').replace('Click="{x:Bind ViewModel.ClearDrafts}"', 'Command="{x:Bind ViewModel.ClearDraftsCommand}"')
text = text.replace('x:Load="{x:Bind ConvertResetAutoDownload(ViewModel.AutoDownloadDefault), Mode=OneWay}"', 'Visibility="{x:Bind ConvertResetAutoDownload(ViewModel.AutoDownloadDefault), Mode=OneWay}"')
start = text.index('                <controls:DesktopHeaderedControl x:Name="DownloadFolder"')
end = text.index('                <controls:DesktopHeaderedControl Header="{CustomResource Desktop.Streaming}"', start)
text = text[:start] + '''                <controls:DesktopHeaderedControl Header="{CustomResource Desktop.DownloadPath}" Footer="{CustomResource Desktop.TemporaryFolderHint}">
                    <controls:DesktopSettingsButton Content="{CustomResource Desktop.DownloadPath}" Badge="{x:Bind ConvertFilesDirectory(ViewModel.FilesDirectory), Mode=OneWay}" Command="{x:Bind ViewModel.DownloadLocationCommand}" IsChevronVisible="True" />
                </controls:DesktopHeaderedControl>
''' + text[end:]
text = re.sub(r'\s*<!--<controls:DesktopHeaderedControl.*?</controls:DesktopHeaderedControl>-->', '', text, flags=re.S)
text = text.replace('DangerButtonForeground', 'SystemControlErrorTextForegroundBrush')
at = text.index('                <controls:DesktopHeaderedControl Header="{CustomResource Desktop.Proxy}"')
text = text[:at] + '''                <controls:DesktopHeaderedControl Header="{CustomResource Desktop.Calls}">
                    <controls:DesktopSettingsButton Content="{CustomResource Desktop.VoipUseLessData}" Badge="{x:Bind ConvertUseLessData(ViewModel.UseLessData), Mode=OneWay}" Command="{x:Bind ViewModel.UseLessDataCommand}" />
                </controls:DesktopHeaderedControl>
                <controls:DesktopHeaderedControl Header="{CustomResource Additional.Thumbnails}">
                    <controls:DesktopSettingsCheckBox Content="{CustomResource Additional.SettingsThumbnailsGif}" IsChecked="{x:Bind ViewModel.CreateAndSaveGifThumbnails, Mode=TwoWay}" />
                </controls:DesktopHeaderedControl>
                <controls:DesktopHeaderedControl Header="{CustomResource ChatCamera}">
                    <controls:DesktopSettingsCheckBox Content="{CustomResource SaveToGallery}" IsChecked="{x:Bind ViewModel.SaveCameraMediaInGallery, Mode=TwoWay}" />
                </controls:DesktopHeaderedControl>
''' + text[at:]
text = text.replace('common:ToggleHelper.IsChecked', 'IsChecked')
(root / 'Views/Settings/SettingsDataAndStoragePage.xaml').write_text('<!-- Unigram 2738a528, GPL-3.0; retained Mobile camera/call preferences. -->\n' + text, encoding='utf-8-sig')

text = (source / 'Views/Settings/Popups/SettingsDataAutoView.xaml').read_text(encoding='utf-8-sig')
text = text.replace('Telegram.Views.Settings.Popups.SettingsDataAutoView', 'Amugram.Views.Desktop.DesktopDataAutoView')
text = text.replace('xmlns:mc=', 'xmlns:controls="using:Amugram.Controls"\n             xmlns:mc=', 1)
text = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', text)
text = text.replace('<CheckBox', '<controls:DesktopSettingsCheckBox').replace('</CheckBox>', '</controls:DesktopSettingsCheckBox>')
text = text.replace('Style="{StaticResource SettingsCheckBoxStyle}"', '').replace('CornerRadius="{x:Bind ConvertCornerRadius(ViewModel.IsLimitSupported)}"', 'Radius="{x:Bind ConvertCornerRadius(ViewModel.IsLimitSupported)}"')
text = text.replace('SettingsItemBackground', 'ApplicationPageBackgroundThemeBrush').replace('SettingsItemBorderBrush', 'TelegramSeparatorMediumBrush')
# Source Desktop uses a 208px horizontal slider. Stack only that row on Mobile.
text = text.replace('<ColumnDefinition Width="56" />', '<ColumnDefinition Width="16" />').replace('<ColumnDefinition Width="208" />', '')
text = text.replace('<Grid.ColumnDefinitions>', '<Grid.RowDefinitions><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/></Grid.RowDefinitions>\n                <Grid.ColumnDefinitions>', 1)
text = text.replace('Grid.Column="3"', 'Grid.Column="1" Grid.ColumnSpan="2" Grid.Row="1"')
text = text.replace('Margin="12,6,16,6"', 'Margin="0,6,16,6"')
# Preloading is absent from the retained Mobile download pipeline; no fake toggle.
start = text.index('            <StackPanel Visibility="{x:Bind ViewModel.IsPreloadSupported')
text = text[:start] + text[text.index('            </StackPanel>', start) + len('            </StackPanel>'):]
(root / 'Views/Desktop/DesktopDataAutoView.xaml').write_text(text, encoding='utf-8-sig')
text = (source / 'Views/Settings/Popups/SettingsDataAutoView.xaml.cs').read_text(encoding='utf-8-sig')
text = text.replace('using Telegram.Converters;', 'using Amugram.Converters;').replace('using Telegram.ViewModels.Settings;', 'using Amugram.ViewModels.Settings;')
text = text.replace('namespace Telegram.Views.Settings.Popups', 'namespace Amugram.Views.Desktop').replace('SettingsDataAutoView :', 'DesktopDataAutoView :').replace('public SettingsDataAutoView()', 'public DesktopDataAutoView()')
text = text.replace('SettingsDataAutoViewModel', 'SettingsDataAutoViewModel').replace('InitializeComponent();', 'InitializeComponent();\n            DataContextChanged += (sender, args) => { if (ViewModel != null) Bindings.Update(); };')
text = text.replace('ConvertLimit(long size)', 'ConvertLimit(int size)').replace('ConvertUpTo(long limit)', 'ConvertUpTo(int limit)')
start = text.index('        private string ConvertPreload(')
end = text.index('        #endregion', start)
text = text[:start] + text[end:]
(root / 'Views/Desktop/DesktopDataAutoView.xaml.cs').write_text(text, encoding='utf-8-sig')
project = root / 'Amugram.csproj'
text = project.read_text(encoding='utf-8-sig')
for entry in ['    <Page Include="Views\\Desktop\\DesktopDataAutoView.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>', '    <Compile Include="Views\\Desktop\\DesktopDataAutoView.xaml.cs"><DependentUpon>DesktopDataAutoView.xaml</DependentUpon></Compile>']:
    if entry.split('>')[0] + '>' not in text:
        text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
project.write_text(text, encoding='utf-8-sig')
print('Imported source data/storage page and inline category layout.')
