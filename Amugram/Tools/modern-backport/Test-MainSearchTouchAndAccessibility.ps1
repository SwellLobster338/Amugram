$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
try { [xml]$xaml = $source }
catch { throw "MainPage XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$search = $xaml.SelectSingleNode("//*[@x:Name='SearchField' and local-name()='TextBox']", $ns)
if ($null -eq $search) { throw 'The shared root search TextBox is missing.' }
if ($search.GetAttribute('Height') -ne '44') {
    throw 'The shared root search field must stay within the 48-DIP header with a 44-DIP input surface.'
}
if ($search.GetAttribute('PlaceholderText') -ne '{CustomResource Search}' -or
    $search.GetAttribute('AutomationProperties.Name') -ne '{CustomResource Search}') {
    throw 'The search purpose must remain localized and be exposed to accessibility.'
}
if ($search.GetAttribute('TextChanged') -ne 'Search_TextChanged' -or
    $search.GetAttribute('KeyDown') -ne 'Search_KeyDown' -or
    $search.GetAttribute('Visibility') -ne 'Collapsed') {
    throw 'Search input, keyboard, or collapsed root-state behavior changed.'
}
$style = [regex]::Match($source, '<Style x:Key="RootSearchTextBoxStyle"[\s\S]*?</Style>').Value
if (-not $style -or $style -notmatch 'SystemControlBackgroundChromeMediumLowBrush' -or
    $style -notmatch '<Setter Property="BorderThickness" Value="0"') {
    throw 'The root search must use a shared theme surface without a separator outline.'
}
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$searchClick = [regex]::Match($code, 'private void Search_Click[\s\S]*?(?=private void Search_LostFocus)').Value
if (-not $searchClick -or
    $searchClick -notmatch 'SearchField\.Visibility\s*=\s*Visibility\.Visible' -or
    $searchClick -notmatch 'Dispatcher\.RunAsync\(CoreDispatcherPriority\.Normal' -or
    $searchClick -notmatch 'if\s*\(SearchField\.Visibility\s*==\s*Visibility\.Visible\)[\s\S]*?SearchField\.Focus\(FocusState\.Keyboard\)') {
    throw 'The revealed search input must request keyboard focus after visibility is applied.'
}

'PASS: the shared root search is 44 DIP, has a localized accessible name, and keeps its existing text, keyboard, and visibility behavior.'
