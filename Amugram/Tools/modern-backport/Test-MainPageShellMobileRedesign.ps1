$ErrorActionPreference = 'Stop'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-MethodBody([string]$source, [string]$signature, [string]$label) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    Require ($start -ge 0) "Missing $label method signature."

    $open = $source.IndexOf('{', $start)
    Require ($open -ge 0) "Missing opening brace for $label."
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($open, $i - $open + 1) }
        }
    }
    throw "Unclosed method body for $label."
}

$cursor = (Get-Item -LiteralPath $PSScriptRoot).FullName
$appRoot = $null
for ($depth = 0; $depth -lt 8 -and $null -eq $appRoot; $depth++) {
    if (Test-Path -LiteralPath (Join-Path $cursor 'Amugram.csproj')) { $appRoot = $cursor }
    elseif (Test-Path -LiteralPath (Join-Path $cursor 'Amugram/Amugram.csproj')) { $appRoot = Join-Path $cursor 'Amugram' }
    else {
        $parent = Split-Path -Parent $cursor
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
        $cursor = $parent
    }
}
Require ($null -ne $appRoot) 'Could not find the Amugram app project from this test directory.'

$xamlPath = Join-Path $appRoot 'Views/MainPage.xaml'
$codePath = Join-Path $appRoot 'Views/MainPage.xaml.cs'
$appPath = Join-Path $appRoot 'App.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
foreach ($path in @($xamlPath, $codePath, $appPath, $projectPath)) {
    Require (Test-Path -LiteralPath $path) "Missing MainPage shell source: $path"
}

$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$appText = [IO.File]::ReadAllText((Resolve-Path $appPath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))
try { [xml]$xaml = $xamlText } catch { throw "MainPage XAML is invalid: $_" }
try { [xml]$app = $appText } catch { throw "App XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$appNs = New-Object Xml.XmlNamespaceManager($app.NameTable)
$appNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Get-NamedNode([string]$name) {
    $node = $xaml.SelectSingleNode("//*[@x:Name='$name']", $ns)
    Require ($null -ne $node) "MainPage shell control '$name' is missing."
    return $node
}

# The old search target was 42px inside a 48px phone header. Keep the 48px
# header rhythm and use a 44px centered pill/hit target with a matching outline.
$appBarHeight = $app.SelectSingleNode("//*[@x:Key='AppBarThemeCompactHeight']", $appNs)
Require ($null -ne $appBarHeight -and $appBarHeight.InnerText.Trim() -eq '48') 'The app compact header baseline is no longer 48px.'
$search = Get-NamedNode 'ChatTabsSearch'
$searchGrid = $search.ParentNode
$searchBorder = $searchGrid.SelectSingleNode("./*[local-name()='Border']")
Require ($searchGrid.LocalName -eq 'Grid' -and
    $searchGrid.GetAttribute('Height') -eq '{ThemeResource AppBarThemeCompactHeight}' -and
    $searchGrid.GetAttribute('VerticalAlignment') -eq 'Center') 'The search control no longer follows the full compact-header height.'
Require ($search.GetAttribute('Height') -eq '44' -and
    $search.GetAttribute('Click') -eq 'Search_Click' -and
    $search.GetAttribute('AutomationProperties.LandmarkType') -eq 'Search' -and
    $search.GetAttribute('Content') -eq '{CustomResource Search}') 'The 44px localized, accessible search target or its action changed.'
Require ($null -ne $searchBorder -and $searchBorder.GetAttribute('Height') -eq '44' -and
    $searchBorder.GetAttribute('VerticalAlignment') -eq 'Center' -and
    $searchBorder.GetAttribute('IsHitTestVisible') -eq 'False' -and
    $searchBorder.GetAttribute('Margin') -eq '{Binding ElementName=ChatTabsSearch, Path=Margin}' -and
    $searchBorder.GetAttribute('Visibility') -eq '{Binding ElementName=ChatTabsSearch, Path=Visibility}') `
    'The search pill outline no longer tracks its visible/touch region or stories-peek inset.'
Require ($searchBorder.GetAttribute('Background') -eq '{ThemeResource SystemControlBackgroundChromeMediumLowBrush}' -and
    $searchBorder.GetAttribute('BorderBrush') -eq '{ThemeResource TelegramSeparatorMediumBrush}' -and
    $search.GetAttribute('Foreground') -eq '{ThemeResource TextControlPlaceholderForeground}') `
    'Search pill contrast no longer uses theme-aware light/dark resources.'

# Preserve the header and its existing destinations, menus, search field and back behavior.
foreach ($name in @('PageHeader', 'Header', 'MainHeader', 'StoriesStripHost', 'SettingsOptions', 'ContactsOptions', 'ChatsOptions', 'BackButton', 'ManagePanel', 'SearchField', 'rpMasterTitlebar', 'TabChats', 'Calls', 'ChatTabs', 'ChatFilters', 'FolderPager', 'HomeChatsList', 'SettingsHost')) {
    [void](Get-NamedNode $name)
}
Require ((Get-NamedNode 'BackButton').GetAttribute('Click') -eq 'BackButton_Click') 'The shell back action changed.'
Require ((Get-NamedNode 'BackButton').GetAttribute('Width') -eq '48' -and (Get-NamedNode 'BackButton').GetAttribute('MinWidth') -eq '48' -and (Get-NamedNode 'BackButton').GetAttribute('Height') -eq '{ThemeResource AppBarThemeCompactHeight}') 'The mobile back action no longer has a full 48px compact-header hit target.'
$searchField = Get-NamedNode 'SearchField'
Require ($searchField.GetAttribute('TextChanged') -eq 'Search_TextChanged' -and
    $searchField.GetAttribute('KeyDown') -eq 'Search_KeyDown' -and
    $searchField.GetAttribute('PlaceholderText') -eq '{CustomResource Search}') 'Search keyboard/input handlers or localized placeholder changed.'
$stories = Get-NamedNode 'StoriesStripHost'
Require ($stories.GetAttribute('ManipulationCompleted') -eq 'StoriesStripHost_ManipulationCompleted') 'The current Stories strip manipulation route changed.'

$pager = Get-NamedNode 'FolderPager'
Require ($pager.LocalName -eq 'Pivot' -and
    $pager.GetAttribute('Style') -eq '{StaticResource HeaderlessPivotStyle}' -and
    $pager.GetAttribute('SelectionChanged') -eq 'FolderPager_SelectionChanged' -and
    $pager.SelectSingleNode("./*[local-name()='PivotItem']", $ns)) 'The native folder pager or its selection handler changed.'
$filters = Get-NamedNode 'ChatFilters'
Require ($filters.GetAttribute('ItemsSource') -eq '{x:Bind ViewModel.Filters}' -and
    $filters.GetAttribute('SelectionChanged') -eq 'ChatFilter_SelectionChanged' -and
    $filters.GetAttribute('ItemClick') -eq 'ChatFilter_ItemClick' -and
    $filters.GetAttribute('ItemContextRequested') -eq 'ChatFilter_ContextRequested' -and
    $filters.GetAttribute('DragItemsStarting') -eq 'ChatFilters_DragItemsStarting' -and
    $filters.GetAttribute('DragItemsCompleted') -eq 'ChatFilters_DragItemsCompleted') 'Folder destinations lost their binding, input or reorder handlers.'

$contactsTab = $xaml.SelectSingleNode("//*[local-name()='PivotItem' and @Header='{CustomResource Contacts}']", $ns)
$callsTab = $xaml.SelectSingleNode("//*[local-name()='PivotItem' and @Header='{CustomResource Calls}']", $ns)
$settingsTab = $xaml.SelectSingleNode("//*[local-name()='PivotItem' and @Header='{CustomResource Settings}']", $ns)
Require ($null -ne $contactsTab -and $null -ne $callsTab -and $null -ne $settingsTab) 'Contacts, Calls or Settings root destination is missing.'
foreach ($signature in @(
    'private void Pivot_SelectionChanged(object sender, SelectionChangedEventArgs e)',
    'private void FolderPager_SelectionChanged(object sender, SelectionChangedEventArgs e)',
    'private void Search_Click(object sender, RoutedEventArgs e)',
    'private async void Search_TextChanged(object sender, TextChangedEventArgs e)',
    'private async void Search_KeyDown(object sender, KeyRoutedEventArgs e)',
    'private void BackButton_Click(object sender, RoutedEventArgs e)')) {
    Require ($codeText.Contains($signature)) "MainPage route/input handler is missing: $signature"
}
$rootRoute = Get-MethodBody $codeText 'public async void NavigationView_ItemClick(RootDestination destination)' 'root destination route'
foreach ($destination in @('Contacts', 'Calls', 'Settings')) {
    Require ($rootRoute.Contains("destination == RootDestination.$destination")) "Root $destination destination dispatch changed."
}
$setFolder = Get-MethodBody $codeText 'private void SetFolder(ChatList chatList)' 'folder route'
Require ($setFolder.Contains('_isArchiveView = chatList is ChatListArchive;')) 'Entering/leaving Archive no longer updates the header context state.'
$headerRoute = Get-MethodBody $codeText 'private void UpdateHeader()' 'root header route'
Require ($headerRoute.Contains('SelectedRootTab == 0 && _isArchiveView') -and $headerRoute.Contains('Strings.Resources.ArchivedChats')) 'The archive header no longer shows its localized destination title.'
$pivotRoute = Get-MethodBody $codeText 'private void Pivot_SelectionChanged(object sender, SelectionChangedEventArgs e)' 'root pivot route'
foreach ($destination in @('Contacts', 'Calls', 'Settings')) {
    Require ($pivotRoute.Contains("RootDestination.$destination")) "Direct root pivot selection no longer routes to $destination."
}

Require ($projectText.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>') -or
    $projectText.Contains('<TargetPlatformMinVersion>10.0.15063</TargetPlatformMinVersion>')) 'The API 15063 compatibility floor changed.'
Write-Output 'PASS: phone shell search target is 44px within the 48px header; shell names, search/back/folder handlers, Chats/Contacts/Calls/Settings routes and API 15063 source contracts validated. Source-only; no build/install/account changes.'
