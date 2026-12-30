$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageBubble.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))

$alignmentBlock = [regex]::Match($source, 'if \(content is MessageVideoNote\)\s*\{(?<body>[\s\S]*?)\}\s*else\s*\{(?<reset>[\s\S]*?)\}\s*UpdateMediaSpoiler')
if (-not $alignmentBlock.Success) {
    throw 'MessageBubble must apply a video-note-specific alignment before spoiler and footer layout.'
}
if (-not $alignmentBlock.Groups['body'].Value.Contains('message.IsOutgoing') -or
    -not $alignmentBlock.Groups['body'].Value.Contains('HorizontalAlignment.Right') -or
    -not $alignmentBlock.Groups['body'].Value.Contains('HorizontalAlignment.Left')) {
    throw 'Outgoing video notes must align to the trailing edge and incoming notes to the leading edge.'
}
if (-not $alignmentBlock.Groups['reset'].Value.Contains('Media.HorizontalAlignment = HorizontalAlignment.Stretch;')) {
    throw 'Recycled message bubbles must restore stretch alignment for non-video-note content.'
}

Write-Output 'Video-note bubble alignment source contract passed.'
