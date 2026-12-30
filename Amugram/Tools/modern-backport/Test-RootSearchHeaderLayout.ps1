$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$xml = Get-Content (Join-Path $root 'Views/MainPage.xaml') -Raw
$ns = New-Object System.Xml.XmlNamespaceManager($xml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$field = $xml.SelectSingleNode("//*[@x:Name='SearchField']", $ns)
$style = $xml.SelectSingleNode("//*[@x:Key='RootSearchTextBoxStyle']", $ns)
if (!$field -or !$style -or $field.Style -ne '{StaticResource RootSearchTextBoxStyle}') { throw 'Missing search style' }
if (!$style.SelectSingleNode(".//*[@x:Name='ContentElement']", $ns)) { throw 'Missing native text content host' }
if (!$style.SelectSingleNode(".//*[@x:Name='BorderElement' and @CornerRadius]", $ns)) { throw 'Missing rounded border' }
$code = Get-Content (Join-Path $root 'Views/MainPage.xaml.cs') -Raw
if ($code -notmatch 'ClientLogo.Visibility = Visibility.Collapsed;\s*SearchField.Visibility = Visibility.Visible;') { throw 'Wave visible during search' }
if ($code -notmatch 'ClientLogo.Visibility = Visibility.Visible;\s*SearchField.Visibility = Visibility.Collapsed;') { throw 'Wave not restored' }
