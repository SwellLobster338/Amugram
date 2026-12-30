$ErrorActionPreference = 'Stop'
$gallery = Join-Path $PSScriptRoot '../../Amugram/Controls/Gallery'
$view = [IO.File]::ReadAllText((Join-Path $gallery 'GalleryView.xaml.cs'))
$transport = [IO.File]::ReadAllText((Join-Path $gallery 'GalleryTransportControls.cs'))
foreach ($required in @('Transport.ShowAndHideAutomatically = false;', 'Transport.ShowAndHideAutomatically = video;', 'if (Transport.IsVisible)', 'Transport.Hide();', 'Transport.Show();')) {
    if (!$view.Contains($required)) { throw "Missing photo viewer contract: $required" }
}
foreach ($required in @('public bool IsVisible { get; private set; }', 'IsVisible = true;', 'IsVisible = false;')) {
    if (!$transport.Contains($required)) { throw "Missing transport state contract: $required" }
}
if ($transport.Contains('GetVisualStateGroups')) { throw 'Photo toggle must not depend on animation state.' }
Write-Output 'PASS: photo transport uses explicit state and restores manual control after video.'
