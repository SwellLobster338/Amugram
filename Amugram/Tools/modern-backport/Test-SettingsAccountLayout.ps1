$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$page = Get-Content -Raw (Join-Path $root 'Views/SettingsPage.xaml')
$code = Get-Content -Raw (Join-Path $root 'Views/SettingsPage.xaml.cs')
$ns = [Xml.XmlNamespaceManager]::new($page.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
function Find-NamedElement([string]$name) {
    $element = $page.SelectSingleNode("//*[@x:Name='$name']", $ns)
    if (-not $element) { throw "Missing $name" }
    return $element
}
$grid = Find-NamedElement 'AccountHeaderTitleGrid'
$identity = Find-NamedElement 'AccountIdentity'
if ($identity.ParentNode -ne $grid -or $identity.GetAttribute('Grid.Column') -ne '0') { throw 'Identity must occupy the first title column.' }
$column = $grid.SelectSingleNode('p:Grid.ColumnDefinitions/p:ColumnDefinition', $ns)
if ($column.GetAttribute('Width') -ne '*') { throw 'Identity column must take remaining width.' }
foreach ($name in @('Title','AccountDetails','Subtitle')) {
    if ((Find-NamedElement $name).ParentNode -ne $identity) { throw "$name must share the identity stack." }
}
foreach ($name in @('EmojiStatusButton','ProfileAccentColorButton','AccountExpandButton')) {
    $button = Find-NamedElement $name
    if ($button.ParentNode -ne $grid -or [int]$button.GetAttribute('Grid.Column') -le 0) { throw "$name overlaps identity." }
}
if ($grid.HasAttribute('SizeChanged') -or $code -match 'UpdateAccountHeaderTitleWidth') { throw 'Manual width subtraction conflicts with Grid measurement.' }
Write-Output 'Settings account header layout checks passed.'
