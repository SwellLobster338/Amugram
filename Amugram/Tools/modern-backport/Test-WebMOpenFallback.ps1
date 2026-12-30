$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs')
$open = $source.Substring($source.IndexOf('private Task LoadAnimationAsync'), $source.IndexOf('var animationTransferred') - $source.IndexOf('private Task LoadAnimationAsync'))
if ([regex]::Matches($open, 'RequestManagedOpenFallback\(source\)').Count -ne 2) { throw 'Both native open failure paths must request fallback.' }
$start = $source.IndexOf('private void RequestManagedOpenFallback')
$end = $source.IndexOf('private async Task LoadManagedDecoderAsync', $start)
$gate = $source.Substring($start, $end - $start)
foreach ($pattern in @('Path\.GetExtension\(source\)', '_canvas == null', 'string\.Equals\(source, _source', 'Interlocked\.Exchange\(ref _fallbackRequested', 'Subscribe\(false\)', 'LoadManagedDecoderAsync\(source\)')) {
    if ($gate -notmatch $pattern) { throw "Missing fallback guard $pattern" }
}
if ($open -match 'source=" \+ source|message=" \+ ex\.Message') { throw 'Native open must not log source or exception message.' }
if ($source -notmatch 'animation == null && _managedDecoder == null') { throw 'Explicit play must support managed decoder.' }
'WebM open fallback contracts passed.'
