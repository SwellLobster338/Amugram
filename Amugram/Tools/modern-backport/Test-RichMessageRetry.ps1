$ErrorActionPreference = 'Stop'

$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageBubble.Rich.cs')))
function Get-MethodBody([string]$name) {
    $match = [regex]::Match($source, "(?s)private (?:async void|static void) $name\([^)]*\)\s*\{")
    if (-not $match.Success) { throw "Missing method $name." }
    $start = $match.Index + $match.Length
    $depth = 1
    for ($index = $start; $index -lt $source.Length; $index++) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $index - $start) }
        }
    }
    throw "Unclosed method $name."
}

$fetch = Get-MethodBody 'FetchFullRichMessage'
$remove = Get-MethodBody 'RemoveRichRequest'
if ($fetch -notmatch 'var requestKey = content\.Message;' -or
    $fetch -notmatch 'request = RichRequests\.GetValue\(requestKey' -or
    $fetch -notmatch 'catch \(Exception error\)[\s\S]*?RemoveRichRequest\(requestKey, request\)') {
    throw 'A failed full-rich-message request must release its cached task so a later cell update can retry.'
}
if ($fetch -notmatch 'response is Error error[\s\S]*?RemoveRichRequest\(requestKey, request\)' -or
    $fetch -notmatch 'else if \(!full\.IsFull\)[\s\S]*?RemoveRichRequest\(requestKey, request\)' -or
    $fetch -notmatch 'fullUnexpected=[\s\S]*?RemoveRichRequest\(requestKey, request\)') {
    throw 'Error, partial and unexpected protocol responses must release the failed request entry.'
}
if ($remove -notmatch 'RichRequests\.TryGetValue\(key, out var current\)[\s\S]*?ReferenceEquals\(current, request\)[\s\S]*?RichRequests\.Remove\(key\)') {
    throw 'A late failed task must not evict a newer retry for the same RichMessage.'
}

'PASS: transient full-rich-message failures release only their own cached request and can retry.'
