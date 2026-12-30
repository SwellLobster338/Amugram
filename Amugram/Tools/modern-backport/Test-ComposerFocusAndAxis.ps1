$ErrorActionPreference = 'Stop'
[xml]$doc = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml') -Raw
$ns = [Xml.XmlNamespaceManager]::new($doc.NameTable)
$ns.AddNamespace('x','http://schemas.microsoft.com/winfx/2006/xaml')
$field = $doc.SelectSingleNode('//*[@x:Name="TextField"]',$ns)
$record = $doc.SelectSingleNode('//*[@x:Name="btnVoiceMessage"]',$ns)
if ($field.BorderThickness -ne '0' -or $field.BorderBrush -ne 'Transparent' -or $field.UseSystemFocusVisuals -ne 'False' -or $field.VerticalContentAlignment -ne 'Center') { throw 'Composer focus surface or alignment changed.' }
if ($record.MinHeight -ne '{StaticResource TelegramToolBarHeight}' -or $record.MinWidth -ne '{StaticResource TelegramToolBarHeight}') { throw 'Record target must match toolbar size.' }
'Composer alignment contracts passed.'