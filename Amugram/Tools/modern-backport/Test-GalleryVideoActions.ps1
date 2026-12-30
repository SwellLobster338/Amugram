$ErrorActionPreference = 'Stop'
$r = Join-Path $PSScriptRoot '../../Amugram'
$x = Get-Content "$r/Controls/Gallery/GalleryView.xaml" -Raw
$c = Get-Content "$r/Controls/Gallery/GalleryView.xaml.cs" -Raw
$d = Get-Content "$r/Controls/Gallery/GalleryTransportControls.cs" -Raw
$t = Get-Content "$r/Themes/Generic.xaml" -Raw
$null = [xml]$x
$null = [xml]$t
if ($x -notmatch '(?s)GalleryTransportControls.VideoActions>.*?Menu_ContextRequested.*?Share_Click') { throw 'Video actions missing' }
if ($d -notmatch 'VideoActionsProperty' -or $t -notmatch '(?s)StackPanel Grid.Column="2" Grid.Row="2".*?Content="\{TemplateBinding VideoActions\}"') { throw 'Actions must share the command row' }
if ($c -notmatch 'FooterActions.Visibility = video \? Visibility.Collapsed' -or $c -notmatch 'VideoActionsPanel.Visibility = video \? Visibility.Visible') { throw 'Photo and video actions must be exclusive' }
if ($t -notmatch '(?s)x:Name="ControlPanelGrid".*?Background="Transparent"') { throw 'No background strip above timeline' }
if ($c -match 'Caption.Visibility = .*Visibility.Collapsed') { throw 'Video captions must follow the caption binding' }
'PASS: video actions, caption visibility and transport background contracts.'
