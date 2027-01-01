$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views'
[xml]$xaml = Get-Content (Join-Path $root 'MainPage.xaml') -Raw
$code = Get-Content (Join-Path $root 'MainPage.xaml.cs') -Raw
$ns = [System.Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$rail = $xaml.SelectSingleNode('//*[@x:Name="StoriesStripHost"]', $ns)
if (!$rail -or $rail.GetAttribute('Load', $ns.LookupNamespace('x')) -ne 'False' -or
    $rail.GetAttribute('Visibility') -ne 'Collapsed') { throw 'Stories rail must be deferred and initially collapsed' }
$strip = $rail.SelectSingleNode('.//*[@x:Name="StoriesStrip"]', $ns)
if (!$strip -or $strip.GetAttribute('ItemsSource') -notmatch 'ActiveStories' -or
    $strip.GetAttribute('ContainerContentChanging') -ne 'StoriesStrip_ContainerContentChanging') {
    throw 'Deferred Stories list binding or event is missing'
}
$expand = [regex]::Match($code, '(?s)private void SetStoriesExpanded\(bool expanded\)(.*?)private void CollapseStoriesForNonChatTab').Groups[1].Value
if ($expand -notmatch '(?s)if \(StoriesStripHost == null\).*?if \(!expanded\) return;.*?FindName\(nameof\(StoriesStripHost\)\).*?if \(StoriesStripHost == null\) return;.*?StoriesStripHost.Visibility = Visibility.Visible') {
    throw 'First expansion must realize the rail before showing it'
}
if ($code -notmatch 'if \(StoriesStrip != null\) StoriesStrip.ItemsSource = null;' -or
    $code -notmatch 'if \(StoriesStrip != null\) StoriesStrip.ItemsSource = ActiveStories;') {
    throw 'Mini App suspension must handle the deferred Stories list'
}
Write-Output 'Deferred Stories rail guards verified.'
