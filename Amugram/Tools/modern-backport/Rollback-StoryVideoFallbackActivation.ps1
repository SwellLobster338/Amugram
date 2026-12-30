$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$resolvedPath = (Resolve-Path $sourcePath).Path
$source = [IO.File]::ReadAllText($resolvedPath)

$replacements = @(
    @{
        Name = 'fallback invocation parameter'
        Old = "                            _activeStoryPlayer,`r`n                            media as Grid,`r`n                            storyPlayerView,"
        New = "                            _activeStoryPlayer,`r`n                            storyPlayerView,"
    },
    @{
        Name = 'fallback method parameter'
        Old = "            MediaPlayer player,`r`n            Grid videoHost,`r`n            MediaPlayerView playerView,"
        New = "            MediaPlayer player,`r`n            MediaPlayerView playerView,"
    },
    @{
        Name = 'visible fallback activation'
        Old = "                softwarePlayer.Visibility = Visibility.Visible;`r`n                StartupDiagnostics.Trace(`"stories.viewer.decoder.activate story=`" + storyId);`r`n"
        New = ''
    },
    @{
        Name = 'poster layering'
        Old = "                // Keep the poster above the now-visible fallback until it draws.`r`n                // A collapsed CanvasControl may not create its Win2D device, so`r`n                // waiting for FirstFrameRendered before revealing it deadlocks startup.`r`n                videoHost.Children.Remove(thumbnail);`r`n                videoHost.Children.Add(thumbnail);`r`n"
        New = ''
    }
)

foreach ($replacement in $replacements) {
    $count = ([regex]::Matches($source, [regex]::Escape($replacement.Old))).Count
    if ($count -ne 1) { throw "Expected one exact match for $($replacement.Name); found $count. No file was written." }
    $source = $source.Replace($replacement.Old, $replacement.New)
}

[IO.File]::WriteAllText($resolvedPath, $source, [Text.UTF8Encoding]::new($false))
Write-Output 'Rolled back Story video fallback activation change.'
