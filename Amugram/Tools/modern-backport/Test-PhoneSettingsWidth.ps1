$ErrorActionPreference = 'Stop'
[xml]$doc = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Settings/Phone/SettingsPhonePage.xaml') -Raw
$ns = [Xml.XmlNamespaceManager]::new($doc.NameTable)
$ns.AddNamespace('x','http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p','http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$panel = $doc.SelectSingleNode('//*[@x:Name="ContentPanel"]',$ns)
$phone = $doc.SelectSingleNode('//*[@x:Name="PrimaryInput"]',$ns)
$country = $doc.SelectSingleNode('//p:ComboBox',$ns)
if ($panel.HorizontalAlignment -ne 'Stretch' -or $phone.HorizontalAlignment -ne 'Stretch' -or $phone.MinWidth -ne '0' -or $country.MinWidth -ne '0') { throw 'Phone controls must fit available width.' }
'Phone settings alignment contracts passed.'