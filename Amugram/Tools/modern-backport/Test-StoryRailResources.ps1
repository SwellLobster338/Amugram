$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
[xml]$xaml = [IO.File]::ReadAllText((Resolve-Path $path))
$styles = @($xaml.SelectNodes('//*[local-name()="Page.Resources"]/*[local-name()="Style"]') |
    Where-Object { $_.GetAttribute('Key','http://schemas.microsoft.com/winfx/2006/xaml').StartsWith('AmugramMobileStory') })
if ($styles.Count -ne 3) { throw 'The compact story rail must expose frame, avatar, and label styles.' }

$frame = $styles | Where-Object { $_.GetAttribute('Key','http://schemas.microsoft.com/winfx/2006/xaml') -eq 'AmugramMobileStoryAvatarFrameStyle' }
$avatar = $styles | Where-Object { $_.GetAttribute('Key','http://schemas.microsoft.com/winfx/2006/xaml') -eq 'AmugramMobileStoryAvatarImageStyle' }
$label = $styles | Where-Object { $_.GetAttribute('Key','http://schemas.microsoft.com/winfx/2006/xaml') -eq 'AmugramMobileStoryLabelStyle' }
if (-not $frame -or -not $avatar -or -not $label) { throw 'A required compact story style is missing.' }
if (-not (($frame.SelectNodes('./*[local-name()="Setter"]') | ForEach-Object { $_.GetAttribute('Value') }) -contains '56') -or
    -not (($avatar.SelectNodes('./*[local-name()="Setter"]') | ForEach-Object { $_.GetAttribute('Value') }) -contains '48') -or
    -not (($label.SelectNodes('./*[local-name()="Setter"]') | ForEach-Object { $_.GetAttribute('Property') }) -contains 'TextTrimming') -or
    $avatar.GetAttribute('TargetType') -ne 'controls:ProfilePicture' -or
    -not (($label.SelectNodes('./*[local-name()="Setter"]') | ForEach-Object { $_.GetAttribute('Property') }) -contains 'FontSize')) {
    throw 'Story rail visuals must remain compact, circular, and safe for narrow phone labels.'
}

$genericPath = Join-Path $PSScriptRoot '../../Amugram/Themes/Generic.xaml'
[xml]$generic = [IO.File]::ReadAllText((Resolve-Path $genericPath))
if (@($generic.SelectNodes('//*[local-name()="Style"]') | Where-Object {
    $_.GetAttribute('Key','http://schemas.microsoft.com/winfx/2006/xaml').StartsWith('AmugramMobileStory')
}).Count -ne 0) { throw 'Page-scoped story rail styles must not live in Generic.xaml.' }

Write-Output 'Compact story rail styles are in MainPage resources and XAML parses, preventing first-open resource lookup failure.'
