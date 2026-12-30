"""Import BusinessBotsPage permission groups, with the Mobile profile/search host."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2] / 'Amugram'
source = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current/Telegram'
original = (source / 'Views/Business/BusinessBotsPage.xaml').read_text(encoding='utf-8-sig')
start = original.index('                    <controls:HeaderedControl Header="{CustomResource BusinessBotPermissions}"')
end = original.index('</controls:HeaderedControl>', start) + len('</controls:HeaderedControl>')
rights = original[start:end].replace('controls:SettingsExpander', 'controls:DesktopSettingsExpander')
rights = rights.replace('Style="{StaticResource SettingsCheckBoxStyle}"', 'Padding="12"')
rights = rights.replace('CornerRadius="0"', '')
rights = re.sub(r'IsChecked="\{x:Bind ViewModel\.([A-Za-z]+), Mode=TwoWay\}"', r'x:Name="\1" Click="Rights_Click"', rights)
rights = re.sub(r'Text="\{x:Bind ViewModel\.([A-Za-z]+), Mode=OneWay\}"', r'x:Name="\1"', rights)
rights = rights.replace('{CustomResource ', '{CustomResource Desktop.')
rights = rights.replace('{ThemeResource SettingsItemBackground}', '{ThemeResource AppContentBackgroundBrush}')

view = '''<!-- Copyright (c) Fela Ameghino 2015-2026. GPL-3.0. BusinessBotsPage, Unigram 2738a528. -->
<UserControl x:Class="Amugram.Views.Desktop.DesktopBusinessBotsView"
 xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
 xmlns:controls="using:Amugram.Controls">
 <Grid Background="{ThemeResource AppBackgroundBrush}">
  <Grid.RowDefinitions><RowDefinition Height="Auto"/><RowDefinition/></Grid.RowDefinitions>
  <Button x:Name="Done" Click="Done_Click" Content="{CustomResource Desktop.Done}" Style="{StaticResource AccentButtonStyle}" HorizontalAlignment="Right" Margin="12,8" IsEnabled="False"/>
  <ScrollViewer Grid.Row="1" VerticalScrollBarVisibility="Auto">
   <StackPanel Spacing="16" MaxWidth="1048" Padding="0,0,0,32">
    <controls:LottieView x:Name="Animation" Source="ms-appx:///Assets/Animations/DesktopBusinessBots.tgs" AutoPlay="True" IsCachingEnabled="False" IsLoopingEnabled="False" Width="140" Height="140" Margin="0,16,0,0"/>
    <TextBlock Text="{CustomResource Desktop.BusinessBots}" FontSize="24" TextAlignment="Center"/>
    <TextBlock x:Name="Info" TextWrapping="Wrap" TextAlignment="Center" Margin="12,-16,12,0" MaxWidth="480"/>
    <controls:HeaderedControl>
     <AutoSuggestBox x:Name="UsernameField" TextChanged="Username_Changed" PlaceholderText="{CustomResource Desktop.BusinessBotLink}" QueryIcon="Find"/>
     <controls:DesktopSettingsButton x:Name="SelectedBot" Click="Clear_Click" Badge="×" Visibility="Collapsed"/>
     <ListView x:Name="Results" IsItemClickEnabled="True" ItemClick="Result_Click" SelectionMode="None" MaxHeight="240">
      <ListView.ItemTemplate><DataTemplate><TextBlock Text="{Binding Title}" Margin="12" TextWrapping="Wrap"/></DataTemplate></ListView.ItemTemplate>
     </ListView>
    </controls:HeaderedControl>
    <TextBlock Text="{CustomResource Desktop.BusinessBotLinkInfo}" TextWrapping="Wrap" FontSize="12" Margin="24,-12,24,0"/>
    <controls:HeaderedControl Header="{CustomResource Desktop.BusinessBotChats}">
     <RadioButton x:Name="Exclude" Click="RecipientsMode_Click" Content="{CustomResource Desktop.BusinessChatsAllPrivateExcept}" GroupName="BotRecipients" Padding="12"/>
     <RadioButton x:Name="Include" Click="RecipientsMode_Click" Content="{CustomResource Desktop.BusinessChatsOnlySelected}" GroupName="BotRecipients" Padding="12"/>
    </controls:HeaderedControl>
    <controls:HeaderedControl x:Name="IncludedRoot" Header="{CustomResource Desktop.BusinessChatsIncluded}">
     <controls:DesktopSettingsButton Click="AddIncluded_Click" Content="{CustomResource Desktop.BusinessChatsIncludedAdd}" Glyph="&#xEA08;"/>
     <StackPanel x:Name="Included"/>
    </controls:HeaderedControl>
    <controls:HeaderedControl Header="{CustomResource Desktop.BusinessChatsExcluded}">
     <controls:DesktopSettingsButton Click="AddExcluded_Click" Content="{CustomResource Desktop.BusinessChatsExcludedAdd}" Glyph="&#xEA08;"/>
     <StackPanel x:Name="Excluded"/>
    </controls:HeaderedControl>
    <TextBlock Text="{CustomResource Desktop.BusinessBotChatsInfo}" TextWrapping="Wrap" FontSize="12" Margin="24,-12,24,0"/>
RIGHTS
   </StackPanel>
  </ScrollViewer>
 </Grid>
</UserControl>
'''.replace('RIGHTS', rights)
(root / 'Views/Desktop/DesktopBusinessBotsView.xaml').write_text(view, encoding='utf-8-sig')
print('Imported original Business bot permission groups and labels.')
