#requires -Version 7.2
$ErrorActionPreference='Stop'
$d=Join-Path $PSScriptRoot '../../Amugram/Controls/Messages'
$a=Get-Content "$d/MessageBubble.xaml.cs" -Raw
$b=Get-Content "$d/MessageBubble.Rich.cs" -Raw
if ($a -notmatch '_richMediaSnapshot \?\? \(_richMediaSnapshot = _richMedia.ToArray\(\)\)' -or $a -notmatch '_richMedia.Clear\(\);\s*_richMediaSnapshot = null;') { throw 'Missing update snapshot or invalidation.' }
if ($b -notmatch '_richMedia.Clear\(\); _richMediaSnapshot = null;' -or $b -notmatch '_richMedia.Add\(files\);\s*_richMediaSnapshot = null;') { throw 'Missing rich media invalidation.' }
Write-Output 'PASS: rich media snapshots are reused and invalidated on mutation.'
