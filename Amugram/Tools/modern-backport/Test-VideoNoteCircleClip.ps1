$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoNoteContent.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoNoteContent.xaml.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
[xml]$xaml = $xamlText
$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

if ($xamlText -match 'contract7NotPresent:Canvas|GeometryGroup FillRule="EvenOdd"') {
    throw 'Video-note corners must be clipped, not painted with a square theme-colored mask.'
}
if ($code -notmatch 'OldSDK\.Background = null' -or
    $code -match 'EllipseGeometry|\.Clip\s*=' -or
    $xamlText -notmatch 'Presenter" CornerRadius="100"') {
    throw 'Video-note host should remain transparent and must not use unsupported geometry clipping on Mobile 15063.'
}
foreach ($name in @('Holder', 'Texture', 'Button', 'Presenter', 'Progress', 'MutedIcon', 'Overlay', 'Subtitle')) {
    if ($null -eq $xaml.SelectSingleNode("//*[@x:Name='$name']", $ns)) { throw "Video-note visual/control '$name' was removed." }
}

Write-Output 'PASS: transparent video-note host and round presenter styling remain; unsupported EllipseGeometry/Clip assignments are absent; controls remain present.'
