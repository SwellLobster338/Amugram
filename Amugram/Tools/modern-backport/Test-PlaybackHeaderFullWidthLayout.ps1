$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$headerPath = Join-Path $app 'Controls/PlaybackHeader.xaml'
$headerText = [IO.File]::ReadAllText((Resolve-Path $headerPath))
try { [xml]$header = $headerText }
catch { throw "PlaybackHeader XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($header.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$panel = $header.SelectSingleNode("//*[@x:Name='InlinePlaybackPanel']", $ns)
$view = $header.SelectSingleNode("//*[@x:Name='ViewButton']", $ns)
$tracks = $header.SelectSingleNode("//*[@x:Name='Items']", $ns)
$seek = $header.SelectSingleNode("//*[@x:Name='Slider']", $ns)
if ($null -eq $panel -or $panel.GetAttribute('Height') -ne '44' -or $panel.GetAttribute('HorizontalAlignment') -ne 'Stretch' -or $panel.GetAttribute('VerticalAlignment') -ne 'Top') {
    throw 'The playback row must be a shallow, full-width inline panel at the top of its host.'
}
if ($null -eq $view -or $view.GetAttribute('Grid.ColumnSpan') -ne '7' -or $null -eq $seek -or
    $null -eq $tracks -or $tracks.GetAttribute('HorizontalAlignment') -ne 'Stretch' -or
    $headerText -notmatch 'Setter Property="MaxWidth" Value="720"') {
    throw 'The track/title hit area and seek affordance must extend across the available player width.'
}
if ($headerText -match 'CompactPlayer|CompactViewButton|PlaybackPopup|Width="[1-3][0-9][0-9]"') {
    throw 'A narrow floating or popup player remains in the mobile playback header.'
}

$main = [IO.File]::ReadAllText((Join-Path $app 'Views/MainPage.xaml'))
if ($main -notmatch '<controls:MasterDetailView\.Banner>[\s\S]*?<controls:PlaybackHeader x:Name="Playback"[\s\S]*?</controls:MasterDetailView\.Banner>') {
    throw 'The wide playback panel must stay in the master/detail banner slot, not a floating overlay over message content.'
}
$panelCode = [IO.File]::ReadAllText((Join-Path $app 'Controls/MasterDetailPanel.cs'))
if ($panelCode -notmatch 'availableSize\.Height\s*-\s*banner\.DesiredSize\.Height' -or
    $panelCode -notmatch 'ArrangeChild\(detail, new Rect\(result, banner\.DesiredSize\.Height') {
    throw 'The banner height must be reserved before chat content is arranged so the player does not cover messages.'
}
$playerCode = [IO.File]::ReadAllText((Join-Path $app 'Controls/PlaybackHeader.xaml.cs'))
if ($playerCode -notmatch 'var width = Math\.Max\(0, Window\.Current\.Bounds\.Width - 16\);\s*Items\.Width = width;\s*Items\.MaxWidth = width;') {
    throw 'The opened song-list flyout must expand to the available phone width with a small edge-gesture inset.'
}

Write-Output 'PASS: playback uses a full-width 44-DIP inline header, and the opened song-list popup expands to the phone width with an 8-DIP edge inset.'
