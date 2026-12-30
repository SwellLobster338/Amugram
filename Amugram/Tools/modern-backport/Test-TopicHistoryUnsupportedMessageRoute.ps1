$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

$start = $source.IndexOf('private async Task OpenMessageAsync(Message message)')
if ($start -lt 0) { throw 'Topic history message activation method is missing.' }
$open = $source.IndexOf('{', $start)
$depth = 0
for ($i = $open; $i -lt $source.Length; $i++) {
    if ($source[$i] -eq '{') { $depth++ }
    elseif ($source[$i] -eq '}') { $depth--; if ($depth -eq 0) { $method = $source.Substring($start, $i - $start + 1); break } }
}
if (-not $method) { throw 'OpenMessageAsync has unbalanced braces.' }

foreach ($required in @(
    'message.Content is MessagePhoto || message.Content is MessageVideo || message.Content is MessageAnimation',
    'message.Content is MessageDocument document',
    'message.Content is MessageStory story',
    '_openMessage != null) _openMessage(message.ChatId, message.Id)'
)) {
    if (-not $method.Contains($required)) { throw "Existing media activation or unsupported-message route is missing: $required" }
}
if ($method -match 'GetMessage\s*\(') { throw 'Opening an unsupported history row must reuse its message id without an extra TDLib fetch.' }
if ($source -match '\bis not\b|\?\?=|\busing\s+var\b') { throw 'The change uses syntax newer than C# 7.3.' }

'PASS: unsupported Topic History message types route to their existing chat/message; gallery, document and story actions remain intact without another TDLib fetch.'
