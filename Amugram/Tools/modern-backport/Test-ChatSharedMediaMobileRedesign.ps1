$ErrorActionPreference = 'Stop'

$viewPath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml'
$viewCodePath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml.cs'
$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSharedMediaViewModel.cs'
$profilePath = Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.xaml'
$profileCodePath = Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.xaml.cs'
$pagePath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaPage.xaml'
$pageCodePath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaPage.xaml.cs'
$chatCodePath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'
$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'
$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml'
$tokensPath = Join-Path $PSScriptRoot '../../Amugram/Themes/AmugramMobileTokens.xaml'

$xaml = [xml][IO.File]::ReadAllText((Resolve-Path $viewPath))
$code = [IO.File]::ReadAllText((Resolve-Path $viewCodePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$profile = [IO.File]::ReadAllText((Resolve-Path $profilePath))
$profileCode = [IO.File]::ReadAllText((Resolve-Path $profileCodePath))
$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$pageCode = [IO.File]::ReadAllText((Resolve-Path $pageCodePath))
$chatCode = [IO.File]::ReadAllText((Resolve-Path $chatCodePath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$app = [IO.File]::ReadAllText((Resolve-Path $appPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$xNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'

function Assert-Contains([string]$text, [string]$expected, [string]$message) {
    if (-not $text.Contains($expected)) { throw $message }
}

function Get-XamlElementByName([xml]$document, [string]$name) {
    foreach ($node in $document.SelectNodes('//*')) {
        if ($node.GetAttribute('Name', $xNamespace) -eq $name) { return $node }
    }
    throw "Missing XAML element named $name."
}

function Assert-ParentGridRow([xml]$document, [string]$name, [string]$row) {
    $element = Get-XamlElementByName $document $name
    if ($element.GetAttribute('Grid.Row') -ne $row) { throw "$name is not arranged in phone row $row." }
    if ($element.ParentNode.LocalName -ne 'Grid') { throw "$name must remain a direct child of its tab layout grid." }
}

$root = $xaml.DocumentElement
if ($root.LocalName -ne 'UserControl' -or $root.GetAttribute('Class', $xNamespace) -ne 'Amugram.Views.Chats.ChatSharedMediaView') {
    throw 'Shared-media view root/class changed; the existing chat and profile hosts can no longer instantiate it.'
}

$requiredNames = @(
    'HeaderPanel','HeaderAnimator','HeaderPage','Header','MediaBody','ModernHost','ScrollingHost',
    'ScrollingMedia','HeaderMedia','ScrollingFiles','HeaderFiles','SearchFiles',
    'ScrollingLinks','HeaderLinks','SearchLinks','ScrollingMusic','HeaderMusic','SearchMusic',
    'ScrollingVoice','HeaderVoice','SearchVoice','ManagePanel'
)
foreach ($name in $requiredNames) { [void](Get-XamlElementByName $xaml $name) }
$definedNames = @($xaml.SelectNodes('//*') | ForEach-Object { $_.GetAttribute('Name', $xNamespace) } | Where-Object { $_ })
if (($definedNames | Sort-Object -Unique).Count -ne $definedNames.Count) { throw 'Shared-media XAML names must remain unique for generated fields and event wiring.' }

$header = Get-XamlElementByName $xaml 'Header'
if ($header.LocalName -ne 'TopNavView' -or $header.GetAttribute('SelectionChanged') -ne 'Header_SelectionChanged') {
    throw 'The dynamic shared-media tab strip or its selection route changed.'
}
$navStyle = $xaml.SelectSingleNode('//*[local-name()="TopNavView.ItemContainerStyle"]/*[local-name()="Style"]')
if ($navStyle -eq $null -or
    $navStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="MinHeight"]/@Value').Value -ne '{StaticResource AmugramMobileTouchPreferred}' -or
    $navStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="UseSystemFocusVisuals"]/@Value').Value -ne 'True') {
    throw 'Shared-media tabs lost the 44-pixel phone touch target or platform focus visuals.'
}

$pivot = Get-XamlElementByName $xaml 'ScrollingHost'
if ($pivot.LocalName -ne 'Pivot' -or $pivot.GetAttribute('IsLocked') -ne 'False' -or
    $pivot.GetAttribute('SelectedIndex') -ne '{x:Bind ViewModel.SelectedIndex, Mode=TwoWay}' -or
    $pivot.GetAttribute('SelectionChanged') -ne 'ScrollingHost_SelectionChanged' -or
    $pivot.GetAttribute('SizeChanged') -ne 'ScrollingHost_SizeChanged') {
    throw 'The locked, swipe-synchronized shared-media tab host or selected-index binding changed.'
}

$lists = @(
    @{ Name = 'ScrollingMedia'; Source = '{x:Bind ViewModel.Media, Mode=OneWay}'; Type = 'SelectGridView'; Header = 'HeaderMedia' },
    @{ Name = 'ScrollingFiles'; Source = '{x:Bind ViewModel.Files, Mode=OneWay}'; Type = 'SelectListView'; Header = 'HeaderFiles' },
    @{ Name = 'ScrollingLinks'; Source = '{x:Bind ViewModel.Links, Mode=OneWay}'; Type = 'SelectListView'; Header = 'HeaderLinks' },
    @{ Name = 'ScrollingMusic'; Source = '{x:Bind ViewModel.Music, Mode=OneWay}'; Type = 'SelectListView'; Header = 'HeaderMusic' },
    @{ Name = 'ScrollingVoice'; Source = '{x:Bind ViewModel.Voice, Mode=OneWay}'; Type = 'SelectListView'; Header = 'HeaderVoice' }
)
foreach ($entry in $lists) {
    $list = Get-XamlElementByName $xaml $entry.Name
    if ($list.LocalName -ne $entry.Type -or $list.GetAttribute('ItemsSource') -ne $entry.Source -or
        $list.GetAttribute('SelectionMode') -ne '{x:Bind ViewModel.SelectionMode, Mode=TwoWay}' -or
        $list.GetAttribute('SelectionChanged') -ne 'List_SelectionChanged' -or
        $list.GetAttribute('ChoosingItemContainer') -ne 'OnChoosingItemContainer' -or
        $list.GetAttribute('ContainerContentChanging') -ne 'OnContainerContentChanging' -or
        $list.GetAttribute('Loaded') -ne 'Scrolling_Loaded') {
        throw "$($entry.Name) lost its collection, selection, container-reuse, or scroll-lifecycle contract."
    }

    $selector = $list.SelectSingleNode('./*[local-name()="GridView.ItemTemplateSelector" or local-name()="ListView.ItemTemplateSelector"]/*[local-name()="MessageContentTemplateSelector"]')
    if ($selector -eq $null -or $selector.SelectSingleNode('./*[local-name()="MessageContentTemplateSelector.HeaderDateTemplate"]') -eq $null) {
        throw "$($entry.Name) lost its date-group template selector."
    }
    $panel = $list.SelectSingleNode('./*[local-name()="GridView.ItemsPanel" or local-name()="ListView.ItemsPanel"]//*[local-name()="ItemsWrapGrid" or local-name()="ItemsStackPanel"]')
    if ($panel -eq $null) { throw "$($entry.Name) lost its virtualizing items panel." }
}

if ((Get-XamlElementByName $xaml 'ScrollingMedia').SelectSingleNode('./*[local-name()="GridView.ItemsPanel"]//*[local-name()="ItemsWrapGrid"]') -eq $null) {
    throw 'Media masonry/grid rendering was removed.'
}
if ($code -notmatch 'ReferenceEquals\(sender, ScrollingMedia\).*?message\.Content is MessageHeaderDate[\s\S]*?args\.ItemContainer\.Width = Math\.Max\(0, width - 24\);[\s\S]*?args\.ItemContainer\.Height = 32;[\s\S]*?args\.ItemContainer\.Margin = new Thickness\(0\);') {
    throw 'Month headers must span the media grid as a compact group row instead of occupying a thumbnail cell.'
}
if ($code -notmatch 'else if \(ReferenceEquals\(sender, ScrollingMedia\)\)[\s\S]*?args\.ItemContainer\.Width = double\.NaN;[\s\S]*?args\.ItemContainer\.Height = double\.NaN;[\s\S]*?args\.ItemContainer\.Margin = new Thickness\(4\);') {
    throw 'Recycled month-header containers must reset to normal media-tile geometry.'
}
if ($xaml.SelectSingleNode('//*[local-name()="MessageContentTemplateSelector.HeaderDateTemplate"]//*[local-name()="Border" and @MinHeight="36"]') -eq $null) {
    throw 'The month group header must use a compact full-width visual instead of the media thumbnail template.'
}
if ($xaml.SelectSingleNode('//*[local-name()="FluidGridView.Triggers"]/*[local-name()="FluidGridViewTrigger"]') -eq $null) {
    throw 'Responsive media masonry thresholds were removed.'
}
foreach ($resource in @('NoMedia','NoSharedFiles','NoSharedLinks','NoSharedAudio','NoSharedVoice')) {
    Assert-Contains $xaml.OuterXml ('{CustomResource ' + $resource + '}') "Localized empty-state text $resource was removed."
}
foreach ($name in @('ScrollingFiles','ScrollingLinks','ScrollingMusic','ScrollingVoice')) {
    $list = Get-XamlElementByName $xaml $name
    if ($list.SelectSingleNode('./*[local-name()="ListView.Header"]') -ne $null) { throw "$name search must remain pinned above the scrolling list." }
}
foreach ($pair in @(
    @{ Header = 'HeaderFiles'; Search = 'SearchFiles'; List = 'ScrollingFiles' },
    @{ Header = 'HeaderLinks'; Search = 'SearchLinks'; List = 'ScrollingLinks' },
    @{ Header = 'HeaderMusic'; Search = 'SearchMusic'; List = 'ScrollingMusic' },
    @{ Header = 'HeaderVoice'; Search = 'SearchVoice'; List = 'ScrollingVoice' }
)) {
    $headerElement = Get-XamlElementByName $xaml $pair.Header
    $search = Get-XamlElementByName $xaml $pair.Search
    $list = Get-XamlElementByName $xaml $pair.List
    if ($headerElement.ParentNode.LocalName -ne 'Grid' -or $list.ParentNode -ne $headerElement.ParentNode -or
        $search.ParentNode -ne $headerElement -or $search.GetAttribute('InputScope') -ne 'Search' -or
        $search.GetAttribute('Style') -ne '{StaticResource SharedMediaSearchStyle}') {
        throw "$($pair.Search) must stay in the pinned, accessible touch-sized search row beside $($pair.List)."
    }
    if ($list.GetAttribute('Grid.Row') -ne '1') { throw "$($pair.List) must scroll below its persistent search row." }
}

if ($xaml.SelectSingleNode('//*[@*[local-name()="Name" and .="LoadMedia"]]') -ne $null -or
    $xaml.OuterXml -match 'Load all media|Загрузить все медиа') {
    throw 'The user-requested automatic media loading must not expose the removed load-all action.'
}
if ((Get-XamlElementByName $xaml 'ScrollingMedia').GetAttribute('Grid.Row') -ne '1') {
    throw 'The virtualized gallery must remain in the content row below its header.'
}

$expectedHandlers = @(
    'Header_SelectionChanged','ScrollingHost_SizeChanged','ScrollingHost_SelectionChanged',
    'List_SelectionChanged','OnChoosingItemContainer','OnContainerContentChanging','Scrolling_Loaded',
    'Photo_Click','Manage_Click'
)
foreach ($handler in $expectedHandlers) {
    if ($code -notmatch ('\b' + [regex]::Escape($handler) + '\s*\(')) { throw "XAML event target $handler has no code-behind method." }
}
foreach ($attribute in $xaml.SelectNodes('//@*')) {
    if ($attribute.LocalName -in @('Click','SelectionChanged','SizeChanged','Loaded','ChoosingItemContainer','ContainerContentChanging')) {
        $handler = $attribute.Value
        if ($code -notmatch ('\b' + [regex]::Escape($handler) + '\s*\(')) { throw "XAML event target $handler has no code-behind method." }
    }
}
Assert-Contains $code 'MediaBody.AddHandler(PointerPressedEvent' 'Touch-swipe gesture subscription was removed.'
Assert-Contains $code 'MediaBody.AddHandler(PointerMovedEvent' 'Nested-scroll resilient horizontal gesture tracking was removed.'
Assert-Contains $code 'MediaBody.AddHandler(PointerReleasedEvent' 'Touch-swipe release subscription was removed.'
Assert-Contains $code 'MediaBody.AddHandler(PointerCanceledEvent' 'Touch-cancel recycling cleanup was removed.'
Assert-Contains $code 'CollectGestureScrollViewers(activeContent, next);' 'The current tab visual tree is no longer searched for touch-capturing scrollers.'
Assert-Contains $code 'scrollViewer.AddHandler(PointerMovedEvent, new PointerEventHandler(MediaBody_PointerMoved), true)' 'Captured child-scroller motion no longer reaches tab gesture recognition.'
Assert-Contains $code '_gestureScrollViewers.ToArray()' 'Replaced content scrollers can retain gesture handlers.'
Assert-Contains $code 'args.ItemContainer.ContextRequested += Message_ContextRequested;' 'Recycled message rows lost their context-menu handler.'
Assert-Contains $code 'if (args.InRecycleQueue)' 'Container recycling guard was removed.'
Assert-Contains $code 'args.ItemContainer.Tag = args.Item;' 'Recycled list item data context tag update was removed.'
Assert-Contains $code 'InitializeSearch(SearchFiles' 'Document search route was removed.'
Assert-Contains $code 'InitializeSearch(SearchLinks' 'Link/hashtag search route was removed.'
Assert-Contains $code 'InitializeSearch(SearchMusic' 'Music search route was removed.'
Assert-Contains $code 'InitializeSearch(SearchVoice' 'Voice search route was removed.'
Assert-Contains $code 'StopSearchSubscriptions();' 'Search handlers no longer detach across navigation/unload.'
Assert-Contains $code 'ViewModel.SelectionMode != ListViewSelectionMode.None' 'Tab swipe must remain disabled while selecting messages.'
Assert-Contains $code 'SelectHeaderIndex(target);' 'Horizontal intent no longer selects the corresponding profile tab.'
Assert-Contains $code 'nested ScrollViewer can capture the touch' 'The pointer-capture regression rationale was removed.'
Assert-Contains $code 'ViewModel.SelectedItems = selected.ToList();' 'Multi-selection list synchronization was removed.'

Assert-Contains $profile 'x:Name="SharedMedia"' 'Profile page no longer hosts shared media.'
Assert-Contains $profile 'IsEmbedded="True"' 'Profile shared-media mode contract was removed.'
Assert-Contains $profileCode 'SharedMedia.DataContext = ViewModel.ChatSharedMedia;' 'Profile page no longer supplies the shared-media view model.'
Assert-Contains $profileCode 'SharedMedia.ViewModel.Delegate = SharedMedia;' 'Profile page no longer routes downloaded-file updates to the view.'
Assert-Contains $profileCode 'SharedMedia.UpdateSharedCount(chat);' 'The shared-media count query must run after the profile VM supplies a valid chat.'
Assert-Contains $code 'if (chat == null || ViewModel?.ProtoService == null)' 'A cold profile cache must not dereference a missing chat while initializing media counts.'
Assert-Contains $page '<local:ChatSharedMediaView' 'Saved-messages shared-media page host changed.'
Assert-Contains $page 'x:Name="View"' 'Saved-messages shared-media view name changed.'
Assert-Contains $page 'AutomationProperties.Name="{CustomResource SharedMedia}"' 'Saved-messages shared-media page lost its localized accessible name.'
Assert-Contains $pageCode 'View.DataContext = TLContainer.Current.Resolve<ChatSharedMediaViewModel, IFileDelegate>(View);' 'Dedicated shared-media page no longer resolves the view model and file delegate.'
Assert-Contains $chatCode 'Navigate(typeof(ChatSharedMediaPage)' 'Saved Messages profile route no longer opens shared media.'
Assert-Contains $chatCode 'Navigate(typeof(ProfilePage)' 'Other chat profiles no longer open their profile host.'
Assert-Contains $viewModel 'public void OpenHashtag(string hashtag)' 'Shared-media hashtag routing entry point was removed.'
Assert-Contains $viewModel 'dialog.OpenHashtag(hashtag);' 'Hashtags no longer resume their original chat-scoped search route.'
Assert-Contains $viewModel 'SearchHashtagWhenReadyAsync' 'Hashtag route no longer waits for the correct chat page.'

if ($project -notmatch '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') { throw 'The UWP minimum API target is no longer Windows 10 version 15063.' }
Assert-Contains $app 'Themes/AmugramMobileTokens.xaml' 'Shared mobile design tokens are not globally registered.'
foreach ($token in @('AmugramMobileCanvasBrush','AmugramMobileSurfaceBrush','AmugramMobileSeparatorBrush')) {
    Assert-Contains $tokens ('x:Key="' + $token + '"') "Missing theme-aware mobile token: $token."
    Assert-Contains $xaml.OuterXml ('{StaticResource ' + $token + '}') "Shared-media surface does not use mobile token $token."
}
if ($xaml.OuterXml -match '#[0-9A-Fa-f]{6}') { throw 'Shared-media redesign introduced a fixed color that bypasses user themes.' }

Write-Output 'PASS: shared-media tabs, persistent search/action rows, date groups, grid/list virtualization, navigation, gestures, selection and API 15063 contracts are intact.'
