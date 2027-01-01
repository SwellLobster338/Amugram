$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$main = Get-Content -LiteralPath (Join-Path $root 'Amugram/Views/MainPage.xaml.cs') -Raw
$story = Get-Content -LiteralPath (Join-Path $root 'Amugram/Controls/Messages/Content/StoryContent.cs') -Raw

if (-not $main.Contains('if (_activeStoryPopup?.IsOpen == true || _activeStoryControlsPopup?.IsOpen == true)') -or
    -not $main.Contains('CloseActiveStoryViewer();') -or
    -not $main.Contains('args.Handled = true;')) {
    throw 'System Back must close the active main story viewer and stop root navigation.'
}
if (-not $story.Contains('BootStrapper.BackRequested += StoryViewer_BackRequested') -or
    -not $story.Contains('if (_storyPopup?.IsOpen != true) return;') -or
    -not $story.Contains('BootStrapper.BackRequested -= StoryViewer_BackRequested')) {
    throw 'System Back must close the message story popup and detach its handler.'
}
if ($story.Contains('Content = "←"')) {
    throw 'No new on-screen exit arrow should be added.'
}
if (-not $main.Contains('HorizontalAlignment = HorizontalAlignment.Left,') -or
    -not $main.Contains('Margin = new Thickness(8, 0, 0, 0),') -or
    -not $main.Contains('Margin = new Thickness(0, 0, 8, 0),') -or
    -not $main.Contains('TextAlignment = TextAlignment.Center,')) {
    throw 'Story navigation buttons must stay at the original screen-edge positions, with each arrow centered inside its button.'
}
Write-Output 'PASS: system Back closes either story viewer in-app; story navigation stays at the screen edges with centered arrows; no exit arrow is added.'
