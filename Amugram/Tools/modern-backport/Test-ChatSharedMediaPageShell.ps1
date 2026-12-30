$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Chats/ChatSharedMediaPage.xaml'
$codePath = Join-Path $appRoot 'Views/Chats/ChatSharedMediaPage.xaml.cs'
$viewPath = Join-Path $appRoot 'Views/Chats/ChatSharedMediaView.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

$page = [xml][IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($codePath)
$view = [IO.File]::ReadAllText($viewPath)
$project = [IO.File]::ReadAllText($projectPath)
$ns = [System.Xml.XmlNamespaceManager]::new($page.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$ns.AddNamespace('local', 'using:Amugram.Views.Chats')

$viewNode = $page.SelectSingleNode('//p:Grid/local:ChatSharedMediaView', $ns)
if (-not $viewNode) { throw 'FAIL: Shared media view must be hosted in the phone page root grid.' }
if ($viewNode.GetAttribute('HorizontalAlignment') -ne 'Stretch' -or $viewNode.GetAttribute('VerticalAlignment') -ne 'Stretch') {
    throw 'FAIL: Shared media content must fill the narrow phone viewport.'
}
if ($viewNode.GetAttribute('AutomationProperties.Name') -ne '{CustomResource SharedMedia}') {
    throw 'FAIL: Shared media page surface must expose a localized accessible name.'
}
$root = $page.SelectSingleNode('/p:Page/p:Grid', $ns)
if (-not $root -or $root.GetAttribute('Background') -ne '{ThemeResource ApplicationPageBackgroundThemeBrush}') {
    throw 'FAIL: Page shell must provide a theme-aware backdrop while content is measured or transitions.'
}
if ($project -notmatch '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') {
    throw 'FAIL: Project minimum version no longer matches Lumia 640.'
}
foreach ($required in @('View.OnNavigatedTo(e)', 'View.OnNavigatedFrom(e)', 'View.OnBackRequested(args)', 'View.UpdateFile(file)')) {
    if ($code.IndexOf($required, [StringComparison]::Ordinal) -lt 0) { throw "FAIL: Existing page delegate route missing: $required" }
}
foreach ($required in @('SelectedIndex="{x:Bind ViewModel.SelectedIndex, Mode=TwoWay}"', 'Header_SelectionChanged', 'Loaded="Scrolling_Loaded"', 'ContainerContentChanging="OnContainerContentChanging"')) {
    if ($view.IndexOf($required, [StringComparison]::Ordinal) -lt 0) { throw "FAIL: Existing tab, paging or recycling contract missing: $required" }
}
if ($page.OuterXml -match 'Microsoft\.UI\.Xaml|muxc:|NavigationView|ItemsRepeater|TeachingTip|CornerRadius=') {
    throw 'FAIL: Lumia shell introduced a post-15063 XAML dependency.'
}

Write-Output 'PASS: Shared media page fills the mobile viewport, has a theme-aware shell and localized accessibility name, and keeps navigation, paging, recycling and API 15063 contracts.'
