$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
[xml]$doc = Get-Content (Join-Path $root 'Amugram/Views/Settings/SettingsSessionsPage.xaml') -Raw
$ns = New-Object System.Xml.XmlNamespaceManager($doc.NameTable)
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$footer = $doc.SelectSingleNode('//p:ListView.Footer/p:StackPanel', $ns)
if (!$footer -or $footer.GetAttribute('HorizontalAlignment') -ne 'Stretch' -or $footer.GetAttribute('MaxWidth') -ne '640') {
    throw 'Session settings footer must stretch within its maximum width'
}
Write-Output 'Session settings footer width passed'
