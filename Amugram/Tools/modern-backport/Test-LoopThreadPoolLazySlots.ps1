$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Common/LoopThreadPool.cs')
if ($source -notmatch 'private readonly TimeSpan _interval;') { throw 'Pool interval must be retained.' }
if ($source -notmatch 'return _pool\[_lastUsed\] \?\? \(_pool\[_lastUsed\] = new LoopThread\(_interval\)\);') { throw 'Pool slots must be created on demand.' }
if ($source -match 'for\s*\([^)]*\)[^{]*\{\s*_pool\[i\] = new LoopThread') { throw 'Pool must not initialize unused timers.' }
'Lazy playback pool contracts passed.'
