$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views/Chats'
[xml]$doc = Get-Content (Join-Path $root 'ChatSharedMediaView.xaml') -Raw
$headers = $doc.SelectNodes("//*[local-name()='MessageContentTemplateSelector.HeaderDateTemplate']")
if ($headers.Count -lt 1) { throw 'Date templates missing.' }
foreach ($header in $headers) {
    $text = $header.SelectSingleNode(".//*[local-name()='TextBlock']")
    if ($null -eq $text -or $text.ParentNode.LocalName -ne 'DataTemplate' -or $text.Style -ne '{StaticResource AmugramMobileSectionTextStyle}') { throw 'Date must be a plain text header.' }
}
$code = Get-Content (Join-Path $root 'ChatSharedMediaView.xaml.cs') -Raw
if ($code -notmatch 'MessageHeaderDate && args\.ItemContainer\.ContentTemplateRoot is TextBlock header' -or $code -notmatch 'header\.Text = BindConvert\.MonthGrouping') { throw 'Date header binding missing.' }
'Shared media date header contracts passed.'