$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/PollResultsPopup.xaml.cs')
$catch = [regex]::Match($source, '(?s)catch \(System\.Exception\)\s*\{(.*?)\}\s*finally')
if (-not $catch.Success) { throw 'Voter loading must handle transport exceptions.' }
foreach ($fragment in @('_hasLoadError = true', '_remaining = System.Math.Max(1,', 'LoadMoreVisibility', 'LoadErrorVisibility')) {
    if (-not $catch.Groups[1].Value.Contains($fragment)) { throw "Missing retry state: $fragment" }
}
Write-Output 'Poll voter retry checks passed.'
