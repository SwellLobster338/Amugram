$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Extract-Method([string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production method has no body: $signature" }
    $depth = 1
    $index = $open + 1
    while ($index -lt $source.Length -and $depth -gt 0) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    return $source.Substring($start, $index - $start)
}

$method = Extract-Method 'private async void ShowStoryVideoFallbackIfNoFramesAsync('
$firstFrame = $method.IndexOf('softwarePlayer.FirstFrameRendered +=', [StringComparison]::Ordinal)
$activate = $method.IndexOf('softwarePlayer.Visibility = Visibility.Visible;', [StringComparison]::Ordinal)
$assignSource = $method.IndexOf('softwarePlayer.Source = UriEx.GetLocal(videoPath);', [StringComparison]::Ordinal)
$hidePoster = $method.IndexOf('thumbnail.Visibility = Visibility.Collapsed;', [StringComparison]::Ordinal)

if (-not $method.Contains('Grid videoHost')) { throw 'Fallback does not own the story video host needed to preserve poster layering.' }
if ($activate -lt 0 -or $firstFrame -lt 0 -or $assignSource -lt 0 -or $hidePoster -lt 0) {
    throw 'Fallback activation, source assignment, or first-frame reveal is missing.'
}
if (-not ($activate -lt $firstFrame -and $firstFrame -lt $assignSource -and $firstFrame -lt $hidePoster)) {
    throw 'The fallback CanvasControl must be made visible before source loading, while the poster stays until the first frame.'
}
if (-not $method.Contains('videoHost.Children.Remove(thumbnail);') -or
    -not $method.Contains('videoHost.Children.Add(thumbnail);')) {
    throw 'The poster is not layered above the active software decoder while it initializes.'
}
if (-not $source.Contains('                            media as Grid,')) {
    throw 'The fallback call site does not pass its video host.'
}

'PASS: software story fallback is activated before loading; poster remains on top until the first decoded frame.'
