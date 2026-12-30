$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoContent.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoContent.xaml.cs'
$xaml = Get-Content -LiteralPath $xamlPath -Raw
$code = Get-Content -LiteralPath $codePath -Raw
[xml]$xaml | Out-Null

if ($xaml -notmatch 'x:Name="Overlay"[\s\S]*?VerticalAlignment="Bottom"[\s\S]*?MinWidth="0"[\s\S]*?MinHeight="36"[\s\S]*?Radius="8"') {
    throw 'Video duration/download hit surface must stay compact and rounded.'
}
if ($xaml -notmatch '<Border Background="\{ThemeResource MessageOverlayBackgroundBrush\}"[\s\S]*?CornerRadius="8"[\s\S]*?Padding="10,4,10,4"[\s\S]*?x:Name="Subtitle"') {
    throw 'Video duration must use a rounded rectangle, not a fully pill-shaped badge.'
}
if ($xaml -notmatch 'x:Name="Subtitle"[\s\S]*?TextWrapping="NoWrap"') {
    throw 'Video duration text must remain a single compact line.'
}
if ($code -match 'Subtitle\.Text\s*=\s*video\.GetDuration\(\)\s*\+\s*Environment\.NewLine') {
    throw 'Video duration overlay must not append a second line of file size/progress metadata.'
}
if (-not $code.Contains('Overlay.ProgressVisibility = Visibility.Visible;') -or
    -not $code.Contains('Overlay.SetGlyph(file.Id, MessageContentState.Download);')) {
    throw 'Download and progress affordances must remain available after simplifying the overlay label.'
}

Write-Output 'PASS: video preview keeps playback/download controls and presents duration in a single compact overlay.'
