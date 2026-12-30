$ErrorActionPreference = 'Stop'

$root = Join-Path $PSScriptRoot '../../Amugram'
$headerXaml = [IO.File]::ReadAllText((Join-Path $root 'Controls/PlaybackHeader.xaml'))
$headerCode = [IO.File]::ReadAllText((Join-Path $root 'Controls/PlaybackHeader.xaml.cs'))
$project = [IO.File]::ReadAllText((Join-Path $root 'Amugram.csproj'))
$mainXaml = [IO.File]::ReadAllText((Join-Path $root 'Views/MainPage.xaml'))
$mainCode = [IO.File]::ReadAllText((Join-Path $root 'Views/MainPage.xaml.cs'))

if ($headerXaml -notmatch 'x:Name="ViewButton"' -or
    $headerXaml -notmatch '<FlyoutBase\.AttachedFlyout>' -or
    $headerXaml -notmatch 'controls:PlaybackSlider\s+x:Name="Slider"') {
    throw 'Original Unigram Mobile playback header, flyout and seek control must remain available.'
}
if ($headerCode -notmatch 'private void View_Click\(' -or
    $headerCode -notmatch 'FlyoutBase\.GetAttachedFlyout\(ViewButton\)' -or
    $headerCode -notmatch 'flyout\.ShowAt\(ViewButton\)' -or
    $headerCode -notmatch 'private void Toggle_Click\(' -or
    $headerCode -notmatch 'private void Clear_Click\(') {
    throw 'Playback must use the original header flyout and preserve play/pause and close actions.'
}
if ($headerXaml -match 'CompactPlayer|CompactViewButton' -or
    $headerCode -match 'CompactView_Click|PlaybackPopup|NavigationService_Navigated' -or
    $project -match 'Views\\Popups\\PlaybackPopup\.cs' -or
    (Test-Path -LiteralPath (Join-Path $root 'Views/Popups/PlaybackPopup.cs'))) {
    throw 'The custom standalone full-screen music popup must be removed from the mobile playback path.'
}
if ($mainXaml -notmatch 'PlaybackHeader x:Name="Playback"[\s\S]*?Visibility="Collapsed"' -or
    $mainCode -notmatch 'PropertyChanged \+= OnCurrentItemChanged' -or
    $mainCode -notmatch 'PropertyChanged -= OnCurrentItemChanged') {
    throw 'The original playback banner must remain hidden without active playback and keep its lifecycle subscriptions.'
}

Write-Output 'PASS: original Unigram Mobile playback header/flyout, seek, play/pause and close path retained; custom full-screen popup removed.'
