from pathlib import Path
import xml.etree.ElementTree as ET
from html import escape

project = Path(__file__).resolve().parents[2] / 'Amugram'
upstream = Path(__file__).resolve().parent / 'upstream/unigram-desktop-current'
source = (upstream / 'Telegram/Controls/Cells/StoryCell.xaml').read_text(encoding='utf-8-sig')
body = source[source.index('    <controls:AspectView'):source.index('</UserControl>')]
body = body.replace('{ThemeResource SettingsItemBackground}', '{ThemeResource AppContentBackgroundBrush}')
body = body.replace('{StaticResource SymbolThemeFontFamily}', 'ms-appx:///Assets/Fonts/DesktopTelegram.ttf#Telegram')
# The Mobile tile has one decoded preview. Do not draw it twice; Desktop's
# separate thumbnail layer is only needed while its full image is arriving.
body = body.replace('<ImageBrush x:Name="Texture"', '<ImageBrush x:Name="Texture" ImageSource="{Binding Preview}"')
body = body.replace('<TextBlock x:Name="Glyph"', '<TextBlock x:Name="Glyph" Text="{Binding Icon}"')
body = body.replace('<TextBlock x:Name="Subtitle"', '<TextBlock x:Name="Subtitle" Text="{Binding Badge}"')
body = body.replace('<Border x:Name="Overlay"', '<Border x:Name="Overlay" Visibility="{Binding BadgeVisibility}"')
xaml = '''<!-- Copyright Fela Ameghino 2015-2026. StoryCell.xaml, Unigram 2738a528; GPL-3.0. -->
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:controls="using:Amugram.Controls">
<DataTemplate x:Key="DesktopStoryCell">''' + body + '</DataTemplate></ResourceDictionary>'
(project / 'Views/Desktop/DesktopStoryResources.xaml').write_text(xaml, encoding='utf-8-sig')

path = project / 'Amugram.csproj'
text = path.read_text(encoding='utf-8-sig')
anchor = '    <Page Include="Themes\\ReplaceRevealBrushes.xaml">'
entry = '    <Page Include="Views\\Desktop\\DesktopStoryResources.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>\n'
if entry.strip() not in text:
    text = text.replace(anchor, entry + anchor)
path.write_text(text, encoding='utf-8-sig')

path = project / 'Views/ModernFeaturePage.cs'
text = path.read_text(encoding='utf-8-sig')
text = text.replace('Resources["PageBackgroundDarkBrush"] as Windows.UI.Xaml.Media.Brush', 'Resources["AppBackgroundBrush"] as Windows.UI.Xaml.Media.Brush')
path.write_text(text, encoding='utf-8-sig')

path = project / 'Views/Popups/ProfileMediaGrid.cs'
text = path.read_text(encoding='utf-8-sig')
if 'public string Icon { get; set; }' not in text:
    text = text.replace('        public string Badge { get; set; }', '''        public string Badge { get; set; }
        public string Icon { get; set; }
        public Visibility BadgeVisibility => string.IsNullOrEmpty(Badge) ? Visibility.Collapsed : Visibility.Visible;''')
anchor = '        protected virtual MenuFlyout CreateTileMenu'
if 'protected void UseDesktopStoryTemplate()' not in text:
    text = text.replace(anchor, '''        protected void UseDesktopStoryTemplate()
        {
            var resources = new ResourceDictionary { Source = new Uri("ms-appx:///Views/Desktop/DesktopStoryResources.xaml") };
            _grid.ItemTemplate = (DataTemplate)resources["DesktopStoryCell"];
        }
''' + anchor)
path.write_text(text, encoding='utf-8-sig')

path = project / 'Views/Popups/ProfileStoriesGrid.cs'
text = path.read_text(encoding='utf-8-sig')
text = text.replace('public ProfileStoriesGrid(IProtoService service, long chatId, bool own) : base', 'public ProfileStoriesGrid(IProtoService service, long chatId, bool own, bool archive = false) : base')
text = text.replace('            _chatId = chatId; _own = own;', '''            _chatId = chatId; _own = own; _archive = archive;
            UseDesktopStoryTemplate();
            if (archive) Title = LocaleService.Current.GetString("Desktop.ProfileStoriesArchive");''')
if '                var toggle = Action(Symbol.Clock' in text:
    start = text.index('                var toggle = Action(Symbol.Clock')
    end = text.index('\n            }', start)
    text = text[:start] + '''                if (!archive)
                    {
                        var start = Panel.Children.Count;
                        Action(Symbol.Clock, LocaleService.Current.GetString("Desktop.ProfileStoriesArchive"),
                            async () => await new ProfileStoriesGrid(service, chatId, true, true).ShowQueuedAsync());
                        Section(start, null, LocaleService.Current.GetString("Desktop.ProfileStoriesArchiveHint"));
                    }''' + text[end:]
text = text.replace('Badge = (story.IsPostedToChatPage ? "📌 " : "") + (video == null ? "" : "▶ " + video.Video.Duration + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText250")),', '''Badge = video == null ? string.Empty : TimeSpan.FromSeconds(video.Video.Duration).ToString(@"m\\:ss"),
                    Icon = story.PrivacySettings is StoryPrivacySettingsCloseFriends ? "\\uEA23"
                        : story.PrivacySettings is StoryPrivacySettingsSelectedUsers ? "\\uEA27"
                        : story.PrivacySettings is StoryPrivacySettingsContacts ? "\\uEA26" : string.Empty,''')
path.write_text(text, encoding='utf-8-sig')

values = {entry.get('name'): ''.join(entry.itertext()) for entry in ET.parse(upstream / 'Telegram/Strings/en/Resources.xml').getroot().findall('string')}
path = project / 'Strings/en/Additional.resw'
text = path.read_text(encoding='utf-8-sig')
for key in ['ProfileStoriesArchive', 'ProfileStoriesArchiveHint']:
    if f'name="Desktop{key}"' not in text:
        value = values[key].replace('\\n', '\n')
        text = text.replace('</root>', f'  <data name="Desktop{key}" xml:space="preserve"><value>{escape(value)}</value></data>\n</root>')
path.write_text(text, encoding='utf-8-sig')
print('Imported StoryCell template and archive navigation from the pinned desktop revision.')
