$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs') -Raw
if ($source -notmatch 'ConcurrentDictionary<int, byte> _canceledDownloads' -or $source -notmatch '_canceledDownloads\.TryAdd\(fileId, 0\)' -or $source -notmatch '_canceledDownloads\.ContainsKey\(fileId\)') { throw 'Cancellation tracking contract missing' }
'Cancellation tracking contract passed'
if ($source -notmatch 'ICollection<KeyValuePair<int, long>>\)_avatarRequests\)\.Remove\(entry\)' -or $source -notmatch 'TimeSpan\.FromMinutes\(1\)') { throw 'Avatar request expiry contract missing' }