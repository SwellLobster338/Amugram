$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/StoryContent.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))

if ($source -notmatch 'private Image _storyPlaceholder;') {
    throw 'The message story viewer does not retain its poster placeholder.'
}
if ($source -notmatch 'Visibility = Visibility\.Collapsed\s*\};\s*_storySoftwareViewer\.FirstFrameRendered \+= StorySoftwareViewer_FirstFrameRendered') {
    throw 'The software decoder must start collapsed and wait for first-frame notification.'
}
if ($source -notmatch 'Source = _image\.Source,[\s\S]*?Visibility = _image\.Source == null \? Visibility\.Collapsed : Visibility\.Visible') {
    throw 'The full-screen fallback must retain the loaded story poster until a decoder frame arrives.'
}
if ($source -notmatch 'surface\.Children\.Add\(_storySoftwareViewer\);[\s\S]*?_storyPlaceholder = new Image[\s\S]*?surface\.Children\.Add\(_storyPlaceholder\);') {
    throw 'The poster must be layered above the software surface before playback starts.'
}
$start = $source.IndexOf('private async System.Threading.Tasks.Task TryStartSoftwareStoryDecoderAsync(')
if ($start -lt 0) { throw 'Message story software fallback start method is missing.' }
$open = $source.IndexOf('{', $start)
$depth = 1
for ($i = $open + 1; $i -lt $source.Length -and $depth -gt 0; $i++) {
    if ($source[$i] -eq '{') { $depth++ }
    elseif ($source[$i] -eq '}') { $depth-- }
}
$method = $source.Substring($start, $i - $start)
if ($method -notmatch 'softwarePlayer\.Visibility = Visibility\.Visible;\s*softwarePlayer\.Source = new Uri') {
    throw 'The software CanvasControl must be visible before assigning its source.'
}
if ($source -notmatch 'StorySoftwareViewer_FirstFrameRendered[\s\S]*?_storyPlaceholder\.Visibility = Visibility\.Collapsed') {
    throw 'The poster must be removed only after the first software-decoded frame.'
}
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }

'PASS: message story software CanvasControl is activated before source assignment; its thumbnail poster remains until FirstFrameRendered.'
