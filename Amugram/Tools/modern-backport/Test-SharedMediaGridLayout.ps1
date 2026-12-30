$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views/Chats'
[xml]$doc = Get-Content (Join-Path $root 'ChatSharedMediaView.xaml') -Raw
$ns = [Xml.XmlNamespaceManager]::new($doc.NameTable)
$ns.AddNamespace('x','http://schemas.microsoft.com/winfx/2006/xaml')
$media = $doc.SelectSingleNode('//*[@x:Name="ScrollingMedia"]',$ns)
$panel = $media.SelectSingleNode(".//*[local-name()='ItemsWrapGrid']")
$header = $media.SelectSingleNode(".//*[local-name()='GroupStyle.HeaderTemplate']//*[local-name()='TextBlock']")
if ($panel.MaximumRowsOrColumns -ne '4' -or $panel.SizeChanged -ne 'MediaItemsPanel_SizeChanged') { throw 'Four-column panel missing.' }
if ($header.Style -ne '{StaticResource AmugramMobileSectionTextStyle}' -or $header.Margin -ne '0,8,0,4') { throw 'Plain aligned month header missing.' }
$code = Get-Content (Join-Path $root 'ChatSharedMediaView.xaml.cs') -Raw
if ($code -notmatch 'Math\.Floor\(e\.NewSize\.Width / 4\)' -or $code -match 'ScrollingMedia\.GetScrollViewer\(\)\.ChangeView\(null, 12') { throw 'Media sizing or initial offset regression.' }
'Media grid layout contracts passed.'