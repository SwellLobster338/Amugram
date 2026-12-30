$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$page = [IO.File]::ReadAllText((Join-Path $root 'Views/Settings/SettingsProxiesPage.xaml'))
$model = [IO.File]::ReadAllText((Join-Path $root 'ViewModels/Settings/SettingsProxiesViewModel.cs'))
[xml]$xml = $page
$ns = [Xml.XmlNamespaceManager]::new($xml.NameTable)
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$ns.AddNamespace('c', 'using:Amugram.Controls')
if ($xml.SelectNodes('//p:Border[@Style="{StaticResource AmugramMobileSurfaceCardStyle}"]', $ns).Count -lt 4) {
    throw 'Proxy actions, connections and call settings must use themed mobile cards.'
}
if ($page -notmatch 'Background="Transparent" Margin="12,0" MaxWidth="640"' -or
    $page -notmatch 'Command="\{x:Bind ViewModel\.AddCommand\}"' -or
    $page -notmatch 'ItemClick="List_ItemClick"' -or
    $page -notmatch 'x:Name="FieldCalls" IsEnabled="False"' -or
    $page -notmatch 'Additional.UseProxyForCallsUnavailable') {
    throw 'Proxy page must retain add/select actions and the unavailable calls explanation.'
}
if ([regex]::Matches($page, 'x:Bind IsEnabled, Mode=OneWay, Converter=').Count -ne 2 -or
    $model -notmatch '(?s)public virtual bool IsEnabled\s*\{.*?Set\(ref _isEnabled, value\)' -or
    $model -notmatch '(?s)public override bool IsEnabled\s*\{.*?_proxy\.IsEnabled = value;\s*RaisePropertyChanged\(\)') {
    throw 'Both connection templates must update their selected indicator when the proxy changes.'
}
'PASS: proxy settings use themed responsive cards, preserve actions and disabled calls, and notify selection changes.'