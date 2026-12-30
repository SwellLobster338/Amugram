$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$mainXaml = Get-Content (Join-Path $root 'Amugram\Views\MainPage.xaml') -Raw
try { [xml]$view = $mainXaml }
catch { throw "MainPage XAML is invalid: $_" }
$ns = New-Object Xml.XmlNamespaceManager($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

$header = [regex]::Match($mainXaml, '<Grid x:Name="Header">([\s\S]*?)</Grid>\s*</controls:ContentPageHeader>').Groups[1].Value
if ([string]::IsNullOrWhiteSpace($header)) {
    throw 'The MainPage master header layout was not found.'
}
if ($header -notmatch '<Grid\.ColumnDefinitions>\s*<ColumnDefinition Width="Auto"\s*/>\s*<ColumnDefinition\s*/>') {
    throw 'The pane/back affordance column must measure to its actual content instead of using a fixed width.'
}
if ($header -notmatch '<Grid x:Name="MainHeader"[^>]*Grid\.Column="1"' -or
    $header -match '<Grid x:Name="MainHeader"[^>]*Grid\.ColumnSpan=') {
    throw 'MainHeader must begin after the measured pane/back affordance column.'
}
$backButton = [regex]::Match($header, '<controls:GlyphButton\s+x:Name="BackButton"[\s\S]*?/>').Value
if ($backButton -notmatch 'Grid\.Column="0"' -or $backButton -notmatch 'Width="40"') {
    throw 'The MainPage back affordance must occupy the measured first header column.'
}
if ($header -notmatch '<TextBox\s+x:Name="SearchField"[\s\S]*?Grid\.Column="1"') {
    throw 'The expanded search field must start after the first header column as well.'
}
$rootSearch = $view.SelectSingleNode("//*[@x:Name='RootSearchIcon' and local-name()='FontIcon']", $ns)
$chatTabsSearch = $view.SelectSingleNode("//*[@x:Name='ChatTabsSearch' and local-name()='Button']", $ns)
$chatSearchPanel = $view.SelectSingleNode("//*[@x:Name='ChatSearchPanel' and local-name()='Grid']", $ns)
if ($null -eq $rootSearch -or $null -eq $chatTabsSearch -or $null -eq $chatSearchPanel -or
    -not [object]::ReferenceEquals($rootSearch.ParentNode, $chatTabsSearch.ParentNode) -or
    -not [object]::ReferenceEquals($rootSearch.ParentNode.ParentNode, $chatSearchPanel)) {
    throw 'The root search icon must stay beside its touchable search action in the live Chats search panel.'
}
if ($chatTabsSearch.GetAttribute('Click') -ne 'Search_Click' -or
    $chatTabsSearch.GetAttribute('Height') -ne '44' -or
    $rootSearch.GetAttribute('IsHitTestVisible') -ne 'False') {
    throw 'The Chats search action must retain its 44-DIP route and non-interactive icon.'
}

'MainPage phone header inset source contract passed.'
