$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Collections/SearchChatsCollection.cs') -Raw
foreach ($filter in @('SearchMessagesFilterVideoNote','SearchMessagesFilterVoiceAndVideoNote')) {
    if ([regex]::Matches($s, "new SearchChatsFilterContent\(new $filter\(\)\)").Count -ne 2) { throw "$filter is missing from one global search suggestion path" }
}
if ($s -notmatch 'case SearchMessagesFilterVideoNote videoNote:\s*return Strings\.Resources\.AccDescrVideoMessage;' -or
    $s -notmatch 'case SearchMessagesFilterVoiceAndVideoNote voiceAndVideoNote:\s*return LocaleService\.Current\.GetString\("SearchFilterVoiceAndVideoNotes"\);' -or
    $s -notmatch 'new SearchMessages\(_chatList, _query, string\.Empty, 100, content\?\.Filter') { throw 'Video note filter is not labeled or sent to TDLib' }
Write-Output 'PASS: global video note search filters'
