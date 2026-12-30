$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$gallery = Get-Content (Join-Path $root 'Controls/Gallery/GalleryView.xaml') -Raw
$template = Get-Content (Join-Path $root 'Themes/Generic.xaml') -Raw
$null = [xml]$gallery
$null = [xml]$template
if ($gallery -notmatch '(?s)IsHitTestVisible="False"\s*Grid.ColumnSpan="3".*?Foreground="White"') { throw 'Counter must be centered across the viewer with contrasting text' }
if ($gallery -notmatch '(?s)x:Name="Caption".*?Foreground="White"') { throw 'Caption needs light foreground on dark background' }
if ($template -notmatch '(?s)Content="\{TemplateBinding Footer\}".*?Grid.Row="0"/>' ) { throw 'Footer must occupy its own row' }
if ($template -notmatch 'x:Name="TimeRemainingElement" TextTrimming="CharacterEllipsis" Grid.Column="1"') { throw 'Time labels must not overlap' }
'PASS: gallery XAML, centered counter, caption contrast and transport layout.'
