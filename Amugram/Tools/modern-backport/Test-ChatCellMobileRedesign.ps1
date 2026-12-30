$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$viewPath = Join-Path $app 'Controls/Cells/ChatCell.xaml'
$codePath = Join-Path $app 'Controls/Cells/ChatCell.xaml.cs'
$listPath = Join-Path $app 'Controls/ChatsListView.cs'
$mainPath = Join-Path $app 'Views/MainPage.xaml'
$themePath = Join-Path $app 'Themes/ThemeSystem.xaml'
$projectPath = Join-Path $app 'Amugram.csproj'
$viewText = [IO.File]::ReadAllText((Resolve-Path $viewPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$listText = [IO.File]::ReadAllText((Resolve-Path $listPath))
[xml]$main = Get-Content -LiteralPath $mainPath -Raw
$themeText = [IO.File]::ReadAllText((Resolve-Path $themePath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

try { [xml]$view = $viewText }
catch { throw "ChatCell XAML is invalid: $_" }
try { [xml]$theme = $themeText }
catch { throw "ThemeSystem XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$themeNs = New-Object Xml.XmlNamespaceManager($theme.NameTable)
$themeNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

Require ($view.DocumentElement.LocalName -eq 'ToggleButton') 'ChatCell must remain a ToggleButton so parent list selection/click behavior stays intact.'
Require ($viewText.Contains('Style="{StaticResource ChatListToggleButtonStyle}"') -and
    $viewText.Contains('AllowDrop="True"') -and $viewText.Contains('Click="OnClick"')) `
    'The existing chat row style, click action or drag-and-drop contract changed.'
Require ($null -ne $view.SelectSingleNode("//*[local-name()='Grid' and @MinHeight='56']", $ns)) `
    'The row no longer provides the 56px mobile touch baseline used by the current Lumia layout.'
Require ($view.SelectSingleNode("//*[@x:Name='RowLayout']", $ns).GetAttribute('Margin') -eq '0,7,0,7') `
    'Chat row spacing must be symmetric so the avatar remains centered inside the highlighted row.'
Require ($null -ne $view.SelectSingleNode("//*[@x:Name='PhotoPanel' and @Width='52' and @Height='52']", $ns) -and
    $view.SelectSingleNode("//*[@x:Name='PhotoPanel']", $ns).GetAttribute('HorizontalAlignment') -eq 'Center' -and
    $view.SelectSingleNode("//*[@x:Name='PhotoPanel']", $ns).GetAttribute('Margin') -eq '0' -and
    $null -ne $view.SelectSingleNode("//*[@x:Name='Photo' and @Width='52' and @Height='52']", $ns) -and
    $null -ne $view.SelectSingleNode("//*[local-name()='ColumnDefinition' and @x:Name='PhotoColumn' and @Width='80']", $ns)) `
    'The Android-reference 56px phone avatar and 80px photo column geometry is missing.'
$avatarPanel = $view.SelectSingleNode("//*[@x:Name='PhotoPanel']", $ns)
foreach ($avatarLayer in @('SelectionOutline', 'Photo', 'AvatarFallback')) {
    $layer = $avatarPanel.SelectSingleNode(".//*[@x:Name='$avatarLayer']", $ns)
    Require ($null -ne $layer -and $layer.GetAttribute('HorizontalAlignment') -eq 'Center' -and
        $layer.GetAttribute('VerticalAlignment') -eq 'Center') `
        "The '$avatarLayer' layer must stay centered over the avatar during selection, fallback rendering and row reuse."
}
$threeLines = $view.SelectSingleNode("//*[local-name()='VisualState' and @x:Name='ThreeLines']", $ns)
Require ($null -ne $threeLines -and $null -eq $threeLines.SelectSingleNode(".//*[local-name()='Setter' and @Target='PhotoPanel.Margin']")) `
    'The avatar must keep its centered position in three-line and pressed chat rows.'
$rowDefinitions = $view.SelectNodes("//*[@x:Name='RowLayout']/p:Grid.RowDefinitions/p:RowDefinition", $ns)
Require ($rowDefinitions.Count -eq 2 -and $rowDefinitions[0].GetAttribute('Height') -eq 'Auto' -and
    $rowDefinitions[1].GetAttribute('Height') -eq 'Auto') `
    'Chat title and preview should stack directly with natural row heights instead of leaving a stretch gap between them.'

$requiredNames = @(
    'RowLayout', 'PhotoPanel', 'SelectionOutline', 'Photo', 'OnlineBadge',
    'TitlePanel', 'PeerIdentityPanel', 'TypeIcon', 'TitleLabel', 'EmojiStatusIcon',
    'VerifiedIcon', 'MutedIcon', 'TimeStatePanel', 'StateIcon', 'TimeLabel',
    'MinithumbnailPanel', 'Minithumbnail', 'BriefInfo', 'FromLabel', 'DraftLabel',
    'BriefLabel', 'BriefRichInfo', 'BriefRichSpan', 'BriefEmojiLayer', 'ForumBody',
    'ForumTopicsPanel', 'ForumBriefLabel', 'TypingLabel', 'PinnedIcon',
    'UnreadMentionsBadge', 'UnreadMentionsLabel', 'UnreadBadge', 'UnreadLabel',
    'FailedBadge', 'FailedLabel', 'DropVisual'
)
foreach ($name in $requiredNames) {
    Require ($null -ne $view.SelectSingleNode("//*[@x:Name='$name']", $ns)) "The ChatCell code-behind contract element '$name' is missing."
}

$states = @('Normal', 'Secret', 'Selected', 'Expanded', 'Compact', 'Unmuted', 'Muted', 'Default', 'ThreeLines')
foreach ($state in $states) {
    Require ($null -ne $view.SelectSingleNode("//*[local-name()='VisualState' and @x:Name='$state']", $ns)) "The '$state' visual state was removed."
}
foreach ($stateTarget in @('TypeIcon.Foreground', 'TitleLabel.Foreground', 'UnreadBadge.Background', 'UnreadLabel.Foreground')) {
    Require ($viewText.Contains("Target=`"$stateTarget`"")) "Visual-state target '$stateTarget' was lost."
}

$title = $view.SelectSingleNode("//*[@x:Name='TitlePanel']", $ns)
$previewPanel = $view.SelectSingleNode("//*[@x:Name='PreviewPanel']", $ns)
$previewStatus = $view.SelectSingleNode("//*[@x:Name='PreviewStatusPanel']", $ns)
$peer = $view.SelectSingleNode("//*[@x:Name='PeerIdentityPanel']", $ns)
$timeState = $view.SelectSingleNode("//*[@x:Name='TimeStatePanel']", $ns)
Require ($title.GetAttribute('Grid.Column') -eq '1' -and -not $title.HasAttribute('Grid.ColumnSpan') -and
    $previewPanel.GetAttribute('Grid.Column') -eq '1' -and -not $previewPanel.HasAttribute('Grid.ColumnSpan')) `
    'Title and preview must each lay out inside the same flexible column.'
Require (-not $title.HasAttribute('Width') -and -not $previewPanel.HasAttribute('Width') -and
    $title.GetAttribute('HorizontalAlignment') -eq 'Stretch' -and
    $previewPanel.GetAttribute('HorizontalAlignment') -eq 'Stretch' -and
    $view.SelectSingleNode("//*[@x:Name='RowLayout']", $ns).GetAttribute('Width') -eq '{x:Bind Width, Mode=OneWay}') `
    'Title and preview must stretch inside the already-constrained list row without per-cell computed-width bindings.'
Require ($peer.ParentNode -eq $title -and $timeState.ParentNode -eq $title) `
    'Peer identity and message time/read state are no longer grouped as one header line.'
Require ($null -ne $view.SelectSingleNode("//*[@x:Name='TitleLabel' and @TextTrimming='CharacterEllipsis']", $ns)) `
    'Long peer names are no longer constrained to the flexible identity column.'
Require ($peer.SelectSingleNode('p:Grid.ColumnDefinitions/p:ColumnDefinition[2]', $ns).GetAttribute('Width') -eq 'Auto' -and
    $view.SelectSingleNode("//*[@x:Name='TitleLabel']", $ns).GetAttribute('MaxWidth') -eq '230') `
    'Verification and mute icons must follow the chat title immediately while long names remain bounded before the time rail.'
Require ($view.SelectSingleNode("//*[@x:Name='TitleLabel']", $ns).GetAttribute('FontSize') -eq '17') `
    'Chat names must remain the clear first line of the main-list hierarchy.'
foreach ($name in @('BriefInfo', 'BriefRichInfo', 'ForumBriefLabel', 'TypingLabel')) {
    Require ($view.SelectSingleNode("//*[@x:Name='$name']", $ns).GetAttribute('FontSize') -eq '14') `
        "The '$name' activity line must keep a consistent readable mobile preview size below the title."
}
Require ($timeState.GetAttribute('Orientation') -eq 'Horizontal') 'Message state and time are no longer grouped in the trailing metadata rail.'
Require ($null -ne $view.SelectSingleNode("//*[@x:Name='TimeLabel' and @MaxWidth and @TextTrimming='CharacterEllipsis']", $ns)) `
    'Long localized source labels must not expand the metadata rail.'
Require ($listText.Contains('SizeChanged += OnListSizeChanged;') -and
    $listText.Contains('SetValue(RowWidthProperty, e.NewSize.Width > 0 ? e.NewSize.Width : double.NaN);') -and
    $listText.Contains('content.SetBinding(WidthProperty, new Binding') -and
    $listText.Contains('new PropertyPath(nameof(RowWidth))')) `
    'Recycled chat rows are missing the live list-width constraint.'
$archive = $main.SelectSingleNode("//*[@x:Name='ArchivedChats']", $ns)
Require ($archive.GetAttribute('Width') -eq '{x:Bind HomeChatsList.RowWidth, Mode=OneWay}') `
    'The archive header must use the same width constraint as the chat rows.'
Require ($codeText.Contains('AvatarFallback.Visibility = Visibility.Collapsed;') -and
    $codeText.Contains('DeletedAccountIcon.Visibility = Visibility.Collapsed;') -and
    $codeText.Contains('EmojiStatusIcon.Content = null;') -and
    $codeText.Contains('OnlineBadge.Visibility = Visibility.Collapsed;') -and
    $codeText.Contains('Photo.Source = PlaceholderHelper.GetGlyph(Icons.Archive, 0, 96);')) `
    'A recycled archive row must clear peer-specific avatar/status overlays before showing its archive glyph.'

foreach ($name in @('BriefInfo', 'BriefRichInfo')) {
    $preview = $view.SelectSingleNode("//*[@x:Name='$name']", $ns)
    Require ($preview.ParentNode.ParentNode -eq $previewPanel) "$name is no longer in the preview line."
}
Require ($view.SelectSingleNode("//*[@x:Name='BriefInfo']", $ns).GetAttribute('Grid.Column') -eq '1') `
    'The normal message preview no longer uses the flexible preview track.'
foreach ($name in @('BriefInfo', 'BriefRichInfo', 'ForumBriefLabel')) {
    Require ($view.SelectSingleNode("//*[@x:Name='$name']", $ns).GetAttribute('Foreground') -eq '{ThemeResource PageHeaderDisabledBrush}') `
        "The '$name' preview must use the muted theme brush so it reads below the chat title."
}
Require ($view.SelectSingleNode("//*[@x:Name='TypingLabel']", $ns).GetAttribute('Grid.Column') -eq '1') `
    'Typing status must stay inside the flexible preview text track and leave the trailing status rail clear.'
Require ($view.SelectSingleNode("//*[@x:Name='MinithumbnailPanel']", $ns).GetAttribute('Grid.Column') -eq '0') `
    'The optional minithumbnail no longer has its dedicated preview prefix.'
Require ($view.SelectSingleNode("//*[@x:Name='ForumBody']", $ns).GetAttribute('Grid.ColumnSpan') -eq '2') `
    'Forum previews must use the text tracks without crossing into the badge column.'
Require ($previewStatus.ParentNode -eq $previewPanel -and $previewStatus.GetAttribute('Grid.Column') -eq '1' -and
    $previewPanel.SelectSingleNode('p:Grid.ColumnDefinitions/p:ColumnDefinition[2]', $ns).GetAttribute('Width') -eq 'Auto') `
    'Unread, pinned and failed badges must reserve their own width in the preview row.'
foreach ($name in @('PinnedIcon', 'UnreadMentionsBadge', 'UnreadBadge', 'FailedBadge')) {
    Require ($view.SelectSingleNode("//*[@x:Name='$name']", $ns).ParentNode -eq $previewStatus) `
        "$name no longer appears on the activity/status line."
}

Require ($codeText.Contains('Grid.SetColumn(BriefRichInfo, _isForum ? 0 : 1);') -and
    $codeText.Contains('Grid.SetColumnSpan(BriefRichInfo, _isForum ? 2 : 1);') -and
    $codeText.Contains('BriefRichInfo.Margin = _isForum')) `
    'Forum/custom-emoji preview placement no longer matches the existing code-behind layout contract.'
Require ($codeText.Contains('PhotoPanel.Width - 19') -and
    $codeText.Contains('PhotoPanel.Height - 19') -and
    $codeText.Contains('Photo.Width / 2') -and
    $codeText.Contains('Photo.Height / 2')) `
    'Selection checkmark and avatar scale animations must use the current avatar dimensions so the selection state stays centered after row resizing.'
Require ($codeText.Contains('var host = compact ? RowLayout : PreviewPanel;') -and
    $codeText.Contains('if (PreviewStatusPanel.Parent != host)') -and
    $codeText.Contains('host.Children.Add(PreviewStatusPanel);')) `
    'Compact lists must keep unread badges by the avatar and restore their position when expanded.'
foreach ($method in @('UpdateChat(', 'UpdateChatFast(', 'UpdateChatList(', 'UpdateViewState(', 'UpdateChatActions(', 'UpdateFile(')) {
    Require ($codeText.Contains($method)) "The recycled-row refresh contract '$method' is missing."
}
Require ($null -eq $view.SelectSingleNode("//*[local-name()='UserControl']", $ns) -and
    $codeText.Contains('VisualStateManager.GoToState(this,') -and
    $codeText.Contains('ToolTip_Opened') -and $codeText.Contains('OnDrop')) `
    'The row must avoid per-item UserControl inflation while preserving element visual states, truncated-preview tooltip and chat drag/drop behavior.'
Require ($viewText.Contains('ElementName=BriefRichInfo') -and
    $viewText.Contains('Path=(Grid.Column)') -and $viewText.Contains('Path=(Grid.ColumnSpan)')) `
    'The custom-emoji overlay no longer follows the preview text geometry.'

$themeKeys = @(
    'ChatOnlineBadgeBrush', 'ChatVerifiedBadgeBrush', 'ChatLastMessageStateBrush',
    'ChatFromLabelBrush', 'ChatDraftLabelBrush', 'ChatUnreadBadgeBrush',
    'ChatUnreadBadgeMutedBrush', 'ChatUnreadLabelMutedBrush', 'ChatUnreadLabelBrush',
    'ChatFailedBadgeBrush', 'ChatFailedLabelBrush', 'TelegramSeparatorMediumBrush'
)
foreach ($themeName in @('Dark', 'Light')) {
    $dictionary = $theme.SelectSingleNode("/*[local-name()='ResourceDictionary']/*[local-name()='ResourceDictionary.ThemeDictionaries']/*[local-name()='ResourceDictionary' and @x:Key='$themeName']", $themeNs)
    Require ($null -ne $dictionary) "The '$themeName' app theme dictionary is missing."
    foreach ($key in $themeKeys) {
        Require ($null -ne $dictionary.SelectSingleNode("*[@x:Key='$key']", $themeNs)) `
            "Theme brush '$key' is unavailable in '$themeName'; the redesign must remain theme-aware."
    }
}
Require (-not [regex]::IsMatch($viewText, '(?i)(Foreground|Background|Fill|Stroke)="\s*#[0-9A-F]{6,8}')) `
    'A hard-coded foreground/background color bypasses light/dark theme resources.'
Require ($projectText.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) `
    'The XAML target no longer matches Windows 10 Mobile API 15063.'

Write-Output 'PASS: ChatCell keeps click/drag, recycling, preview, forum/custom-emoji, selection/mute/compact/three-line, status and theme contracts; the phone row keeps its 56px touch baseline with a 52px avatar, 17px title, 14px preview and 14px inter-row gap; XML, theme brushes and API 15063 validated.'
