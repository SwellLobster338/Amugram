param()
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views/Chats'
[xml]$doc = Get-Content (Join-Path $root 'ChatSharedMediaView.xaml') -Raw
$ns = [Xml.XmlNamespaceManager]::new($doc.NameTable)
$ns.AddNamespace('x','http://schemas.microsoft.com/winfx/2006/xaml')
$style = $doc.SelectSingleNode('//*[@x:Key="SharedMediaSearchStyle"]',$ns)
$setters = @{}
foreach ($setter in $style.ChildNodes) { if ($setter.LocalName -eq 'Setter') { $setters[$setter.Property] = $setter.Value } }
foreach ($pair in @{Height='48'; VerticalContentAlignment='Center'; HorizontalContentAlignment='Left'; HorizontalAlignment='Stretch'; Padding='0,14,8,14'; Margin='8,8,8,8'}.GetEnumerator()) {
    if ($setters[$pair.Key] -ne $pair.Value) { throw "Search style mismatch: $($pair.Key)" }
}
$code = Get-Content (Join-Path $root 'ChatSharedMediaView.xaml.cs') -Raw
foreach ($field in @('SearchFiles','SearchLinks','SearchMusic','SearchVoice','SearchPolls')) {
    $node = $doc.SelectSingleNode("//*[@x:Name='$field']",$ns)
    if ($node.Style -ne '{StaticResource SharedMediaSearchStyle}' -or -not $code.Contains("InitializeSearch($field,")) { throw "Search field mismatch: $field" }
}
$content = $style.SelectSingleNode('.//*[@x:Name="ContentElement"]',$ns)
$placeholder = $style.SelectSingleNode('.//*[@x:Name="PlaceholderTextContentPresenter"]',$ns)
$glyph = $style.SelectSingleNode('.//*[@x:Name="GlyphElement"]',$ns)
if (!$content -or !$placeholder -or !$glyph -or
    $content.HasAttribute('Height') -or $content.HasAttribute('VerticalAlignment') -or
    $placeholder.HasAttribute('Height') -or $placeholder.HasAttribute('VerticalAlignment') -or
    $content.Margin -ne '{TemplateBinding BorderThickness}' -or $content.Margin -ne $placeholder.Margin -or
    $glyph.VerticalAlignment -ne 'Center' -or
    $content.Padding -ne '{TemplateBinding Padding}' -or $placeholder.Padding -ne '{TemplateBinding Padding}') {
    throw 'Search text, caret and placeholder must share a centered viewport alongside the icon.'
}
'PASS: shared media search text and caret use the same vertical adjustment.'
