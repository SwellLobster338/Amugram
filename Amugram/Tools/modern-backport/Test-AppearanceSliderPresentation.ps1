$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
[xml]$doc = Get-Content (Join-Path $root 'Amugram/Views/Settings/SettingsAppearancePage.xaml') -Raw
$ns = New-Object System.Xml.XmlNamespaceManager($doc.NameTable)
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
foreach ($slider in $doc.SelectNodes('//p:Slider', $ns)) {
    if ($slider.GetAttribute('TickPlacement') -ne 'None' -or $slider.GetAttribute('StepFrequency') -ne '1') {
        throw 'Appearance sliders must hide tick marks and retain integer steps'
    }
}
Write-Output 'Appearance slider presentation passed'
