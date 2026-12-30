$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

$signature = 'private async void ShowStoryVideoFallbackIfNoFramesAsync('
$start = $source.IndexOf($signature, [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'Story video fallback method is missing.' }
$open = $source.IndexOf('{', $start)
$depth = 1
$index = $open + 1
while ($index -lt $source.Length -and $depth -gt 0) {
    if ($source[$index] -eq '{') { $depth++ }
    elseif ($source[$index] -eq '}') { $depth-- }
    $index++
}
if ($depth -ne 0) { throw 'Story video fallback method has unbalanced braces.' }
$method = $source.Substring($start, $index - $start)

$frameHandler = $method.IndexOf('softwarePlayer.FirstFrameRendered +=', [StringComparison]::Ordinal)
$firstFrameTrace = $method.IndexOf('stories.viewer.decoder.first-frame', [StringComparison]::Ordinal)
$thumbnailHide = $method.IndexOf('thumbnail.Visibility = Visibility.Collapsed', [StringComparison]::Ordinal)
if ($frameHandler -lt 0 -or $firstFrameTrace -lt $frameHandler -or $thumbnailHide -lt $frameHandler) {
    throw 'The viewer must keep its poster until the software decoder renders an actual first frame.'
}

$handlerEnd = $method.IndexOf('};', $frameHandler, [StringComparison]::Ordinal)
if ($handlerEnd -lt 0) { throw 'The FirstFrameRendered handler has no end.' }
$handler = $method.Substring($frameHandler, $handlerEnd - $frameHandler)
foreach ($required in @(
    'sessionVersion != _activeStorySessionVersion',
    '!ReferenceEquals(_activeStoryPlayer, player)',
    '!ReferenceEquals(sender, softwarePlayer)',
    'if (thumbnail != null) thumbnail.Visibility = Visibility.Collapsed;',
    'stories.viewer.decoder.first-frame'
)) {
    if (-not $handler.Contains($required)) { throw "First-frame validation is missing: $required" }
}

if ($method -match 'stories\.viewer\.decoder\.first-frame' -and $method.IndexOf('stories.viewer.decoder.first-frame', [StringComparison]::Ordinal) -ne $firstFrameTrace) {
    throw 'Unexpected first-frame success logging was found.'
}

'PASS: Stories only hide the poster and log decoder success after a current session emits FirstFrameRendered.'
