$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs')))
function Get-MethodBody([string]$Signature) {
    $start = $source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $Signature" }
    $open = $source.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($open, $i - $open + 1) }
        }
    }
    throw "Unterminated method: $Signature"
}
$hide = Get-MethodBody 'private void HidePreviewWhileTyping()'
foreach ($surface in @('BriefInfo', 'BriefRichInfo', 'BriefEmojiLayer', 'ForumBody', 'MinithumbnailPanel', 'Minithumbnail')) {
    if (-not $hide.Contains("$surface.Visibility = Visibility.Collapsed")) { throw "Typing must hide $surface." }
}
foreach ($signature in @('private void UpdateCustomEmojiBrief(', 'public void UpdateChatLastMessage(', 'private void ClearCustomEmojiBrief()')) {
    if (-not (Get-MethodBody $signature).Contains('HidePreviewWhileTyping()')) {
        throw "Preview refresh must preserve typing visibility: $signature"
    }
}
$actions = Get-MethodBody 'public void UpdateChatActions('
if (-not $actions.Contains('TypingLabel.Visibility = Visibility.Collapsed') -or
    -not $actions.Contains('UpdateCustomEmojiBrief(') -or -not $actions.Contains('UpdateMinithumbnail(')) {
    throw 'Ending typing must restore the latest preview and thumbnail.'
}
'PASS: typing hides all preview surfaces during refresh and restores them when typing ends.'
