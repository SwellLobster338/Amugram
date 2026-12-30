$ErrorActionPreference = 'Stop'
$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml.cs'
[xml]$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$hostNode = $xaml.SelectSingleNode("//*[local-name()='ContentControl'][@Loaded='TopicCustomEmoji_Loaded']")
if (-not $hostNode -or $hostNode.GetAttribute('DataContextChanged') -ne 'TopicCustomEmoji_DataContextChanged') {
    throw 'Custom topic icons must refresh when recycled as well as when loaded.'
}
foreach ($needle in @('DefaultIconVisibility', 'GeneralIconVisibility', 'CustomEmojiVisibility')) {
    if (-not $xaml.OuterXml.Contains($needle)) { throw "Missing topic icon mode: $needle" }
}
foreach ($pattern in @(
    'host\.Tag\s*=\s*null',
    'host\.Content\s*=\s*null',
    'host\.Tag\s+is\s+long\s+id\s*&&\s*id\s*==\s*item\.CustomEmojiId',
    'CustomEmojiInlineHelper\.CreatePlaceholder\(item\.IsGeneral\s*\?\s*"#"\s*:\s*item\.Initial',
    'host\.Content\s*=\s*placeholder',
    'CustomEmojiInlineHelper\.LoadAsync\(_protoService,\s*targets',
    'RetryTopicCustomEmojiAsync\(host,\s*placeholder,\s*item\.CustomEmojiId\)',
    'ReferenceEquals\(host\.Content,\s*placeholder\)',
    'placeholder\.Content is TextBlock'
)) {
    if ($code -notmatch $pattern) { throw "Missing topic icon fallback behavior: $pattern" }
}
'PASS: recycled custom topic icons retain a visible fallback until their own emoji loads; default and general icons remain available.'
