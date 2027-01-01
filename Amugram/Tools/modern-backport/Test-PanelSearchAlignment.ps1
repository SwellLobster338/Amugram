$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
foreach ($entry in @(
    @{ File = 'Amugram/Controls/Drawers/EmojiDrawer.xaml'; Style = 'EmojiSearchTextBoxStyle' },
    @{ File = 'Amugram/Views/Chats/ChatSharedMediaView.xaml'; Style = 'SharedMediaSearchStyle' },
    @{ File = 'Amugram/Views/ForumTopicsPage.xaml'; Style = 'ForumSearchInputStyle' }
)) {
    [xml]$page = Get-Content -LiteralPath (Join-Path $project $entry.File) -Raw
    $ns = [System.Xml.XmlNamespaceManager]::new($page.NameTable)
    $ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
    $style = $page.SelectSingleNode("//*[@x:Key='$($entry.Style)']", $ns)
    if (!$style) { throw "Missing search style in $($entry.File)" }
    $scroll = $style.SelectSingleNode(".//*[@x:Name='ContentElement']", $ns)
    $placeholder = $style.SelectSingleNode(".//*[@x:Name='PlaceholderTextContentPresenter']", $ns)
    $center = $style.SelectSingleNode("./*[local-name()='Setter' and @Property='VerticalContentAlignment']")
    if (!$scroll -or !$placeholder -or !$center -or $center.Value -ne 'Center' -or
        $scroll.VerticalContentAlignment -ne '{TemplateBinding VerticalContentAlignment}' -or
        $placeholder.VerticalAlignment -ne 'Center') {
        throw "Search text and placeholder must share centered alignment in $($entry.File)"
    }
}
'PASS: panel search text and placeholders are vertically centered.'
