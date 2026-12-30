$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/LocationContent.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/LocationContent.xaml.cs'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

if ($xaml -notmatch 'x:Name="MapFallback"[\s\S]{0,800}x:Name="Coordinates"' -or
    $xaml -notmatch 'Text="\{CustomResource AttachLocation\}"' -or
    $xaml -notmatch 'x:Name="Texture" Click="Button_Click" ImageOpened="Map_ImageOpened" ImageFailed="Map_ImageFailed"') {
    throw 'Map preview must include a localized fallback, coordinate text and image success/failure hooks.'
}
if ($code -notmatch 'Coordinates\.Text\s*=\s*latitude\s*\+\s*", "\s*\+\s*longitude' -or
    $code -notmatch 'MapFallback\.Visibility\s*=\s*Visibility\.Visible;[\s\S]{0,120}Texture\.Source\s*=\s*new BitmapImage') {
    throw 'Coordinates must be rendered before remote map tiles are requested.'
}
if ($code -notmatch 'private void Map_ImageOpened\([\s\S]{0,250}MapFallback\.Visibility\s*=\s*Visibility\.Collapsed[\s\S]{0,150}PinMarker\.Visibility\s*=\s*Visibility\.Visible' -or
    $code -notmatch 'private void Map_ImageFailed\([\s\S]{0,350}MapFallback\.Visibility\s*=\s*Visibility\.Visible[\s\S]{0,150}PinMarker\.Visibility\s*=\s*Visibility\.Collapsed') {
    throw 'A successful map must reveal its pin; a failed map must retain a clear tappable coordinate card.'
}
if ($code -notmatch 'private void Button_Click\([\s\S]{0,900}_message\.Delegate\.OpenLocation\(location\.Location') {
    throw 'The fallback location card must retain the existing tap-to-open location behavior.'
}

Write-Output 'PASS: offline/failed map preview keeps a localized location card, coordinates and tap-to-open behavior.'
