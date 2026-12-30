$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/AudioContent.xaml'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
try { [xml]$xaml = $xamlText }
catch { throw "AudioContent XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$panel = $xaml.SelectSingleNode("//*[@x:Name='DownloadPanel']", $ns)
$button = $xaml.SelectSingleNode("//*[@x:Name='Download']", $ns)
$cover = $xaml.SelectSingleNode("//*[@x:Name='Texture']", $ns)
$play = $xaml.SelectSingleNode("//*[@x:Name='Button']", $ns)
$title = $xaml.SelectSingleNode("//*[@x:Name='Title']", $ns)
$subtitle = $xaml.SelectSingleNode("//*[@x:Name='Subtitle']", $ns)

if ($null -eq $panel -or $panel.GetAttribute('Width') -ne '44' -or $panel.GetAttribute('Height') -ne '44' -or $panel.GetAttribute('Grid.Column') -ne '2') {
    throw 'The Amugram mobile adaptation must keep a distinct 44-DIP download action beside the original row.'
}
if ($null -eq $button -or $button.GetAttribute('MinWidth') -ne '44' -or $button.GetAttribute('MinHeight') -ne '44' -or $button.GetAttribute('Click') -ne 'Download_Click') {
    throw 'The download/cancel action lost its full-size touch target or existing handler.'
}
if ($null -eq $cover -or $cover.GetAttribute('CornerRadius') -ne '24' -or $null -eq $play -or $play.GetAttribute('Click') -ne 'Button_Click') {
    throw 'The original Unigram Mobile circular cover/play affordance must remain intact.'
}
if ($null -eq $title -or $null -eq $subtitle -or $xamlText -match 'TrackProgress|SeekCompleted|Height="3" CornerRadius="2"') {
    throw 'The original mobile track row must keep its title and duration without the rejected custom seek-line design.'
}

Write-Output 'PASS: original Unigram Mobile circular cover/play row is retained with a separate 44-DIP Amugram download target; custom seek-line UI removed.'
