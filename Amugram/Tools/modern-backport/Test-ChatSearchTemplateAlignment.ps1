$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$xml = Get-Content (Join-Path $root 'Controls/Chats/ChatSearchBar.xaml') -Raw
$ns = New-Object System.Xml.XmlNamespaceManager($xml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
foreach ($name in @('BorderElement', 'FromElement', 'MemberElement', 'ContentElement', 'PlaceholderTextContentPresenter')) {
    $element = $xml.SelectSingleNode("//*[@x:Name='$name']", $ns)
    if (!$element) { throw "Missing $name" }
    $row = $element.GetAttribute('Grid.Row')
    if ($row -and $row -ne '0') { throw "$name is outside the shared input row" }
}
