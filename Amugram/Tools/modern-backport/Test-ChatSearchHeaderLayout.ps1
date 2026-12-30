$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
[xml]$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$search = $xaml.SelectSingleNode("//*[local-name()='TextBox'][@x:Name='SearchField']", $ns)
$back = $xaml.SelectSingleNode("//*[local-name()='GlyphButton'][@x:Name='BackButton']", $ns)
$header = $xaml.SelectSingleNode("//*[local-name()='Grid'][@Loaded='SearchMessagesGroupHeader_Loaded']", $ns)
$filterButton = $header.SelectSingleNode("./*[local-name()='Button'][@Click='SearchMessagesTypeFilterButton_Click']", $ns)
$rootSearchStyle = $xaml.SelectSingleNode("//*[local-name()='Style'][@x:Key='RootSearchTextBoxStyle']", $ns)
$resultsList = $xaml.SelectSingleNode("//*[local-name()='ListView'][@x:Name='DialogsSearchListView']", $ns)
if (-not $resultsList -or $resultsList.GetAttribute('ScrollViewer.HorizontalScrollMode') -ne 'Disabled' -or
    $resultsList.GetAttribute('HorizontalContentAlignment') -ne 'Stretch' -or
    $header.GetAttribute('HorizontalAlignment') -ne 'Stretch') {
    throw 'Search group headers must stretch within the viewport without horizontal scrolling.'
}
if (-not $search -or -not $back) { throw 'Phone search header or back action is missing.' }
if (-not $header -or -not $filterButton -or $filterButton.GetAttribute('Grid.Column') -ne '1' -or
    -not $header.SelectSingleNode("./*[local-name()='TextBlock'][@Text='{Binding Key}']", $ns)) {
    throw 'The message type filter must be in the same header row as the Messages label.'
}
if ($xaml.SelectSingleNode("//*[local-name()='Canvas'][@x:Name='SearchMessagesFilterOverlay']", $ns)) {
    throw 'The message type filter must not float above the results in a Canvas.'
}
if ($search.ParentNode.LocalName -ne 'Grid' -or
    -not $search.ParentNode.SelectSingleNode("./*[local-name()='GlyphButton'][@x:Name='BackButton']", $ns) -or
    -not $search.ParentNode.SelectSingleNode("./*[local-name()='Grid'][@x:Name='MainHeader']", $ns) -or
    $search.GetAttribute('Grid.Column') -ne '1' -or
    $back.GetAttribute('Grid.Column') -ne '0') {
    throw 'Back and search must occupy separate columns of the phone app bar.'
}
if ([string]::IsNullOrWhiteSpace($search.GetAttribute('PlaceholderText')) -or
    $search.GetAttribute('Style') -ne '{StaticResource RootSearchTextBoxStyle}' -or
    $rootSearchStyle -eq $null -or
    -not $rootSearchStyle.OuterXml.Contains('SystemControlBackgroundChromeMediumLowBrush') -or
    $search.GetAttribute('Visibility') -ne 'Collapsed' -or
    $search.GetAttribute('PreventKeyboardDisplayOnProgrammaticFocus') -eq 'True') {
    throw 'Search must be visibly styled when opened and allow the soft keyboard on user activation.'
}
if ($search.GetAttribute('TextChanged') -ne 'Search_TextChanged' -or
    $search.GetAttribute('KeyDown') -ne 'Search_KeyDown' -or
    -not $search.SelectSingleNode("./*[local-name()='TextBox.Header']/*[local-name()='ItemsControl']")) {
    throw 'The existing query handlers or filter chip state were detached from the search field.'
}
if ($code -notmatch 'private void Search_Click\(object sender, RoutedEventArgs e\)[\s\S]*?SearchField\.Visibility = Visibility\.Visible;[\s\S]*?SearchField\.Focus\(FocusState\.Keyboard\)') {
    throw 'Opening search must show and focus the same header field.'
}
$filterStart = $code.IndexOf('private void SearchMessagesTypeFilterButton_Click(')
$filterEnd = $code.IndexOf('private async void SearchMessagesTypeMenuItem_Click(', $filterStart)
if ($filterStart -lt 0 -or $filterEnd -le $filterStart) { throw 'Global-search chat-type popup handlers are missing.' }
$filterCode = $code.Substring($filterStart, $filterEnd - $filterStart)
if ($filterCode -notmatch 'IsLightDismissEnabled\s*=\s*true' -or
    $filterCode -notmatch 'Width\s*=\s*164' -or
    $filterCode -notmatch 'CornerRadius\s*=\s*new CornerRadius\(10\)' -or
    $filterCode -notmatch 'button\.TransformToVisual\(root\)' -or
    ([regex]::Matches($filterCode, 'AddSearchMessagesTypeMenuItem\(options, SearchMessagesChatType\.').Count -ne 4) -or
    $code -notmatch 'ReloadMessagesAsync\(type\)') {
    throw 'Global-search filter must stay compact, rounded, anchored to its header button, dismissible, and preserve all four choices and reload behavior.'
}
$positionMethodStart = $code.IndexOf('private void UpdateSearchMessagesTypeFilterButton()')
$positionMethodEnd = $code.IndexOf('private string GetSearchMessagesTypeLabel(', $positionMethodStart)
$positionMethod = $code.Substring($positionMethodStart, $positionMethodEnd - $positionMethodStart)
if ($positionMethod -notmatch 'GetSearchMessagesTypeLabel[\s\S]*?button\.Visibility = Visibility\.Visible' -or
    $positionMethod -match 'TransformToVisual|Canvas\.Set') {
    throw 'The inline filter must update in place without overlay coordinate calculations.'
}
'PASS: phone Back/search layout, visible keyboard focus, and inline global-search type filter with all four choices.'
