$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views'
[xml]$doc = Get-Content (Join-Path $root 'SettingsPage.xaml') -Raw
$ns = [Xml.XmlNamespaceManager]::new($doc.NameTable)
$ns.AddNamespace('x','http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p','http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$title = $doc.SelectSingleNode('//*[@x:Name="Title"]',$ns)
$identity = $doc.SelectSingleNode('//*[@x:Name="AccountIdentity"]',$ns)
if ($title.LocalName -ne 'TextBlock' -or $null -eq $identity.SelectSingleNode('p:TextBlock[@x:Name="AccountDetails"]',$ns)) { throw 'Account name and username must use compact text blocks.' }
$source = Get-Content (Join-Path $root 'SettingsPage.xaml.cs') -Raw
if ($source -notmatch 'Title\.Text = _accountHeaderAccountName;' -or $source -notmatch 'UpdateEmojiStatus\(ViewModel\.ProtoService, user, EmojiStatusIcon') { throw 'Account name or separate emoji binding missing.' }
'Account identity layout contracts passed.'