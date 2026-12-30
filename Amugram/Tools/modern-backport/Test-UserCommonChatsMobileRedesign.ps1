$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/Users/UserCommonChatsView.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/Users/UserCommonChatsView.xaml.cs'
$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Users/UserCommonChatsViewModel.cs'
$profilePath = Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.xaml.cs'
$profileViewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/ProfileViewModel.cs'
$profileXamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.xaml'
$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'
$tokensPath = Join-Path $PSScriptRoot '../../Amugram/Themes/AmugramMobileTokens.xaml'
$photoTokensPath = Join-Path $PSScriptRoot '../../Amugram/Themes/Accent.xaml'
$englishResourcesPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.resw'
$russianResourcesPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Resources.resw'
$xaml = [xml][IO.File]::ReadAllText((Resolve-Path $xamlPath))
$profileXaml = [xml][IO.File]::ReadAllText((Resolve-Path $profileXamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$profile = [IO.File]::ReadAllText((Resolve-Path $profilePath))
$profileViewModel = [IO.File]::ReadAllText((Resolve-Path $profileViewModelPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$photoTokens = [IO.File]::ReadAllText((Resolve-Path $photoTokensPath))
$englishResources = [IO.File]::ReadAllText((Resolve-Path $englishResourcesPath))
$russianResources = [IO.File]::ReadAllText((Resolve-Path $russianResourcesPath))
$xNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'

function Get-XamlElementByName([xml]$document, [string]$name) {
    foreach ($node in $document.SelectNodes('//*')) {
        if ($node.GetAttribute('Name', $xNamespace) -eq $name) { return $node }
    }
    throw "Missing XAML element named $name."
}

function Assert-Contains([string]$text, [string]$expected, [string]$message) {
    if (-not $text.Contains($expected)) { throw $message }
}

$root = $xaml.DocumentElement
if ($root.LocalName -ne 'UserControl' -or $root.GetAttribute('Class', $xNamespace) -ne 'Amugram.Views.Users.UserCommonChatsView') {
    throw 'Common-chats view root/class changed; the existing profile tab can no longer instantiate it.'
}

$list = Get-XamlElementByName $xaml 'List'
if ($list.LocalName -ne 'TableListView' -or
    $list.GetAttribute('ItemsSource') -ne '{x:Bind ViewModel.Items}' -or
    $list.GetAttribute('ItemClick') -ne 'ListView_ItemClick' -or
    $list.GetAttribute('IsItemClickEnabled') -ne 'True' -or
    $list.GetAttribute('ChoosingItemContainer') -ne 'OnChoosingItemContainer' -or
    $list.GetAttribute('ContainerContentChanging') -ne 'OnContainerContentChanging' -or
    $list.GetAttribute('SelectionMode') -ne 'None') {
    throw 'Virtualized collection binding, item navigation, or container lifecycle hooks changed.'
}
$profileTabHost = Get-XamlElementByName $profileXaml 'SharedMedia'
if ($profileTabHost.LocalName -ne 'ChatSharedMediaView' -or $profileTabHost.GetAttribute('IsEmbedded') -ne 'True') {
    throw 'The profile page no longer provides the embedded shared-media/common-chat tab host.'
}

$template = $xaml.SelectSingleNode('//*[local-name()="ListView.ItemTemplate"]/*[local-name()="DataTemplate"]/*[local-name()="Grid"]')
if ($template -eq $null) { throw 'Virtualized common-chat row template was not found.' }
if ($template.GetAttribute('MinHeight') -ne '{StaticResource AmugramMobileRowMinimum}' -or
    $template.GetAttribute('Padding') -ne '{StaticResource AmugramMobileListRowPadding}' -or
    $template.GetAttribute('Background') -ne 'Transparent') {
    throw 'Common-chat row no longer uses the shared phone row sizing, inset, and list hit surface.'
}

$directChildren = @($template.SelectNodes('./*[local-name()!="Grid.ColumnDefinitions" and local-name()!="Grid.RowDefinitions"]'))
if ($directChildren.Count -lt 4 -or
    $directChildren[0].LocalName -ne 'ProfilePicture' -or
    $directChildren[1].LocalName -ne 'TextBlock' -or
    $directChildren[2].LocalName -ne 'FontIcon' -or
    $directChildren[3].LocalName -ne 'Rectangle') {
    throw 'Template direct-child order changed; virtualized avatar/title updates depend on indices 0 and 1.'
}
$photo = $directChildren[0]
$title = $directChildren[1]
$arrow = $directChildren[2]
$separator = $directChildren[3]
if ($photo.GetAttribute('Width') -ne '{StaticResource ModernChatPhotoSize}' -or
    $photo.GetAttribute('Height') -ne '{StaticResource ModernChatPhotoSize}' -or
    $photo.GetAttribute('IsHitTestVisible') -ne 'False') {
    throw 'Common-chat avatar size or non-interactive hit behavior changed.'
}
if ($title.GetAttribute('Style') -ne '{StaticResource AmugramMobileBodyTextStyle}' -or
    $title.GetAttribute('FontWeight') -ne 'SemiBold' -or
    $title.GetAttribute('TextWrapping') -ne 'NoWrap' -or
    $title.GetAttribute('TextTrimming') -ne 'CharacterEllipsis') {
    throw 'Common-chat title no longer has a readable mobile hierarchy and long-name handling.'
}
if ($arrow.GetAttribute('IsHitTestVisible') -ne 'False' -or $separator.GetAttribute('IsHitTestVisible') -ne 'False') {
    throw 'Decorative navigation/separator visuals must not block item click or list selection gestures.'
}

Assert-Contains $xaml.OuterXml 'TargetType="ListViewItem"' 'List item container style was removed.'
$containerStyle = $xaml.SelectSingleNode('//*[local-name()="ListView.ItemContainerStyle"]/*[local-name()="Style"]')
$rowHeightSetter = $containerStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="MinHeight"]')
if ($rowHeightSetter -eq $null -or $rowHeightSetter.GetAttribute('Value') -ne '{StaticResource AmugramMobileRowMinimum}') {
    throw 'List item touch row no longer follows the shared minimum height.'
}
Assert-Contains $xaml.OuterXml 'Text="{CustomResource NoGroupsInCommon}"' 'Localized empty-state text binding was removed.'
Assert-Contains $xaml.OuterXml 'Visibility="{x:Bind ViewModel.Items.IsEmpty, Mode=OneWay' 'Empty-state visibility no longer follows the completed incremental collection.'
Assert-Contains $xaml.OuterXml 'x:Name="ListHeader"' 'Embedded-profile header contract was removed.'
Assert-Contains $code 'ListHeader.Height = embedded ? 12 : embedded ? 12 + 16 : 16;' 'Embedded/common-chats header spacing behavior changed.'
Assert-Contains $code 'List.ItemsPanelCornerRadius = new CornerRadius(embedded ? 0 : 8, embedded ? 0 : 8, 8, 8);' 'Embedded-profile list panel corner treatment changed.'

# The code-behind uses child-index lookups instead of named controls, so assert
# that phase updates still hit the title/avatar and skip recycled containers.
Assert-Contains $code 'if (args.InRecycleQueue)' 'Recycled containers are no longer skipped.'
Assert-Contains $code 'var title = content.Children[1] as TextBlock;' 'The title phase no longer uses child index 1.'
Assert-Contains $code 'title.Text = ViewModel.ProtoService.GetTitle(chat);' 'Localized chat titles no longer update in phase 0.'
Assert-Contains $code 'var photo = content.Children[0] as ProfilePicture;' 'The avatar phase no longer uses child index 0.'
Assert-Contains $code 'photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 36);' 'Chat avatar lookup no longer updates in phase 2.'
Assert-Contains $code 'if (args.Phase < 2)' 'The row no longer registers subsequent virtualized update phases.'
Assert-Contains $code 'args.RegisterUpdateCallback(OnContainerContentChanging);' 'Incremental virtualized row updates were removed.'
Assert-Contains $code 'ViewModel.NavigationService.NavigateToChat(chat);' 'Existing common-chat click navigation was removed.'
Assert-Contains $code 'public ListViewBase GetSelector()' 'Profile tab list selector contract was removed.'
Assert-Contains $code 'return List;' 'Profile tab no longer exposes the common-chat list selector.'

# The profile only creates this tab when Telegram reports common groups; the
# view itself remains bound to that profile's common-chat child view-model.
Assert-Contains $profile 'if (fullInfo.GroupInCommonCount > 0)' 'The privacy/count gate for common chats was removed.'
Assert-Contains $profile 'SharedMedia.Tab = new UserCommonChatsView { DataContext = ViewModel.UserCommonChats, IsEmbedded = true, GroupInCommonCount = fullInfo.GroupInCommonCount };' 'Profile tab no longer binds the common-chat view-model.'
Assert-Contains $profile 'SharedMedia.Tab = null;' 'Empty common-chat profile gate no longer clears the tab.'
Assert-Contains $profileViewModel 'Children.Add(userCommonChatsViewModel);' 'Profile view-model no longer owns the common-chat child view-model.'
Assert-Contains $code 'public int Index { get => 5; }' 'Common-chat profile tab ordering changed.'
Assert-Contains $code 'public string Text { get => Strings.Resources.SharedGroupsTab2; }' 'Common-chat tab label no longer uses its localized resource.'
Assert-Contains $viewModel 'ISupportIncrementalLoading' 'Common chats no longer implement incremental loading.'
Assert-Contains $viewModel 'new GetGroupsInCommon(_userId, _nextOffset, PageSize)' 'Common-chat paging API or page size changed.'
Assert-Contains $viewModel 'public bool HasMoreItems => _hasMoreItems && !_loadFailed;' 'Common-chat incremental continuation does not stop at the server page boundary.'
Assert-Contains $viewModel 'if (parameter is long chatId)' 'User profile navigation no longer initializes common chats by direct chat ID.'
Assert-Contains $viewModel 'Items = new ItemsCollection(ProtoService, user.Id)' 'Resolved profile owner no longer scopes the common-chat query.'

foreach ($token in @('AmugramMobileRowMinimum','AmugramMobileListRowPadding','AmugramMobileBodyTextStyle','AmugramMobileSeparatorBrush')) {
    Assert-Contains $tokens ('x:Key="' + $token + '"') "Missing shared mobile token: $token."
}
Assert-Contains $photoTokens 'x:Key="ModernChatPhotoSize"' 'Existing 40px common-chat avatar resource is missing.'
foreach ($resources in @($englishResources,$russianResources)) {
    Assert-Contains $resources 'name="NoGroupsInCommon"' 'Localized common-chat empty state is missing in English or Russian.'
    Assert-Contains $resources 'name="SharedGroupsTab2"' 'Localized common-chat tab caption is missing in English or Russian.'
}

if ($project -notmatch '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') {
    throw 'The project no longer targets the Windows 10 Mobile 15063 minimum API contract.'
}
foreach ($unsupported in @('ItemsRepeater','NavigationView','CornerRadius="{StaticResource','ColumnSpacing=','RowSpacing=')) {
    if ($xaml.OuterXml.Contains($unsupported)) { throw "Common-chat view uses a construct outside its lightweight 15063 XAML surface: $unsupported" }
}

Write-Output 'PASS: common-chat XAML parses; profile/count route, localized empty state, incremental loading, title/avatar child-index and recycled updates, click navigation, shared mobile tokens and API 15063 are retained.'
