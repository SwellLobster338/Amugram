$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views/Settings'
[xml]$sessions = Get-Content (Join-Path $root 'SettingsSessionsPage.xaml') -Raw
$errorLabel = $sessions.SelectSingleNode('//*[contains(@Text,"SessionsLoadError")]')
if (!$errorLabel -or $errorLabel.ParentNode.LocalName -ne 'StackPanel' -or
    $errorLabel.ParentNode.Orientation -eq 'Horizontal' -or $errorLabel.TextWrapping -ne 'Wrap') {
    throw 'Session errors must wrap within the available page width.'
}
[xml]$storage = Get-Content (Join-Path $root 'SettingsStorageOptimizationPage.xaml') -Raw
$ns = [Xml.XmlNamespaceManager]::new($storage.NameTable)
$ns.AddNamespace('x','http://schemas.microsoft.com/winfx/2006/xaml')
$unit = $storage.SelectSingleNode('//*[@x:Name="UnitLabel"]', $ns)
if (!$unit -or $unit.ParentNode.LocalName -ne 'Grid' -or $unit.TextWrapping -ne 'Wrap') {
    throw 'Storage size units must wrap within the remaining column.'
}
'PASS: settings errors and storage units use bounded wrapping layouts.'
