#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/PollContent.xaml.cs') -Raw
foreach ($pattern in @(
    'static DispatcherTimer _timeoutTimer',
    'static readonly List<PollContent> TimedPolls',
    'if \(!TimedPolls.Contains\(this\)\) TimedPolls.Add\(this\)',
    'for \(int i = TimedPolls.Count - 1; i >= 0; i--\)',
    'TimedPolls.Remove\(this\)',
    'if \(TimedPolls.Count == 0\) _timeoutTimer\?\.Stop\(\)',
    'OnUnloaded\([^)]*\)\s*\{\s*StopTimeoutTimer\(\)',
    'if \(IsLoaded\)\s*\{\s*StartTimeoutTimer\(\)'
)) {
    if ($source -notmatch $pattern) { throw "Missing shared poll timer contract: $pattern" }
}
Write-Output 'PASS: timed polls share a UI timer and unregister on unload or expiry.'
