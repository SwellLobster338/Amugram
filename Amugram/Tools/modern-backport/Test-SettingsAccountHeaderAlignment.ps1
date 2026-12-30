$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
[xml]$doc = Get-Content (Join-Path $root 'Amugram/Views/SettingsPage.xaml') -Raw
$ns = New-Object System.Xml.XmlNamespaceManager($doc.NameTable)
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
foreach ($name in @('EmojiStatusButton', 'ProfileAccentColorButton', 'AccountExpandButton')) {
    $button = $doc.SelectSingleNode("//*[@x:Name='$name']", $ns)
    if (!$button -or $button.GetAttribute('VerticalContentAlignment') -ne 'Center' -or $button.GetAttribute('Padding') -ne '0') {
        throw "$name must center its glyph without top padding"
    }
}
Write-Output 'Settings account header alignment passed'
