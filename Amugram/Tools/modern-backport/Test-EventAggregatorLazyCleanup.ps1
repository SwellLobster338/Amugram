$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Services/EventAggregator.cs')
if ($source -notmatch 'HashSet<Handler> dead = null;') { throw 'Cleanup set must be lazy.' }
if ($source -notmatch 'if \(dead != null && dead.Count > 0\)') { throw 'Cleanup must handle no dead subscribers.' }
if ($source -notmatch 'if \(lastError != null && lastError.StartsWith') { throw 'Error formatting must be conditional.' }
'Event aggregator lazy cleanup contracts passed.'
if ($source -notmatch 'var toNotify = _snapshot;') { throw 'Publish must reuse the snapshot.' }
if ([regex]::Matches($source, '_snapshot = handlers.ToArray\(\);').Count -ne 3) { throw 'All subscription mutations must refresh the snapshot.' }