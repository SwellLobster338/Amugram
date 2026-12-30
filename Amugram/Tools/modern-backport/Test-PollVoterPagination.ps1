$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/PollResultsPopup.xaml.cs') -Raw
foreach ($pattern in @(
    'voters\.Voters == null',
    'voters\.Voters\.Count == 0 && voters\.TotalCount > _offset',
    'else\s*\{\s*throw new System\.InvalidOperationException',
    'catch \(System\.Exception\)[\s\S]*?_hasLoadError = true',
    'finally\s*\{\s*_loading = false'
)) {
    if ($source -notmatch $pattern) { throw "Missing poll pagination guard: $pattern" }
}
Write-Output 'PASS: invalid poll voter pages remain retryable'
