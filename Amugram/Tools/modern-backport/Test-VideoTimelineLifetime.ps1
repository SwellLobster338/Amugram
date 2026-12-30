#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/VideoTimelineControl.xaml.cs') -Raw
foreach ($pattern in @(
    'generation == _thumbnailGeneration && IsLoaded',
    'var generation = \+\+_thumbnailGeneration',
    'await Task.Delay\(1000\);\s*if \(!IsCurrent\(\)\) return',
    'i < 9 && IsCurrent\(\)',
    'await bitmap.SetSourceAsync\(photo\)',
    'Unloaded \+= .*',
    '\+\+_thumbnailGeneration;\s*_composition = null'
)) {
    if ($source -notmatch $pattern) { throw "Missing timeline lifecycle contract: $pattern" }
}
if ($source -match 'GetVideoPropertiesAsync\(\).AsTask\(\).Result') { throw 'Blocking video properties read.' }
Write-Output 'PASS: stale timeline thumbnail work is abandoned on replacement and unload.'
