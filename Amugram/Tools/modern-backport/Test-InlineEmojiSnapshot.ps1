$ErrorActionPreference = 'Stop'
$s = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/InlineEmojiPlayback.cs')
if ($s -notmatch 'var snapshot = _snapshot \?\? \(_snapshot = Entries.ToArray\(\)\);') { throw 'Snapshot must be reused.' }
if ([regex]::Matches($s, '_snapshot = null;').Count -ne 2) { throw 'Add and remove must invalidate snapshot.' }
if ($s -notmatch 'foreach \(var entry in snapshot\)') { throw 'Scan must use immutable local snapshot.' }
'Inline emoji snapshot contracts passed.'