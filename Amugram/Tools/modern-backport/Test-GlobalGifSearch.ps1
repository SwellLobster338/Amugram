$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Collections/SearchChatsCollection.cs') -Raw
if ([regex]::Matches($s, 'new SearchChatsFilterContent\(new SearchMessagesFilterAnimation\(\)\)').Count -ne 2) { throw 'GIF filter missing from search suggestions' }
if ($s -notmatch 'case SearchMessagesFilterAnimation animation:\s*return Strings.Resources.SharedGIFsTab2;' -or
    $s -notmatch 'case SearchMessagesFilterAnimation animation:\s*return Icons.Animation;' -or
    $s -notmatch 'new SearchMessages\(_chatList, _query, string.Empty, 100, content\?\.Filter') { throw 'GIF filter not wired to search' }
Write-Output 'PASS: global GIF search filter'
