$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views/Host'
[xml]$doc = Get-Content (Join-Path $root 'RootPage.xaml') -Raw
$ns = [Xml.XmlNamespaceManager]::new($doc.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$navigation = $doc.SelectSingleNode('//*[@x:Name="RootNavigationStyle"]', $ns)
$items = $doc.SelectSingleNode('//*[@x:Name="RootNavigationItemStyle"]', $ns)
if (!$navigation -or !$items) { throw 'Scoped drawer styles missing.' }
foreach ($part in @('RootSplitView', 'TogglePaneButton', 'PaneContentGrid', 'PaneBodyBackground')) {
    if (!$navigation.SelectSingleNode(".//*[@x:Name='$part']", $ns)) { throw "Navigation template part missing: $part" }
}
foreach ($part in @('ItemSurface', 'CheckedSurface', 'SelectionIndicator', 'IconBox', 'ContentPresenter')) {
    if (!$items.SelectSingleNode(".//*[@x:Name='$part']", $ns)) { throw "Drawer item part missing: $part" }
}
if ($navigation.OuterXml -match 'SystemControlBackgroundAccentBrush') { throw 'Old accent header returned.' }
$accounts = $doc.SelectSingleNode('//*[@x:Name="Accounts"]', $ns)
if (!$accounts.SelectSingleNode('.//p:Viewbox/p:Canvas/p:Path', $ns)) { throw 'Account header waves missing.' }
if (!$items.SelectSingleNode('.//p:VisualState[@x:Name="Checked"]//p:Setter[@Target="CheckedSurface.Opacity"]', $ns)) { throw 'Selected item surface missing.' }
$source = Get-Content (Join-Path $root 'RootPage.xaml.cs') -Raw
if ($source -notmatch 'Style = \(Style\)Resources\["RootNavigationItemStyle"\]') { throw 'Drawer items do not use the scoped style.' }
'Continuum navigation style contracts passed.'
