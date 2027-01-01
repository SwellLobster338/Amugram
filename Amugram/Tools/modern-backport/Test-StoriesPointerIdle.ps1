$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs')))

function Get-Method([string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing $signature" }
    $open = $source.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unbalanced $signature"
}

$coreMove = Get-Method 'private void StoriesList_PointerMoved(CoreWindow sender, PointerEventArgs e)'
$routedMove = Get-Method 'private void StoriesList_RoutedPointerMoved(object sender, PointerRoutedEventArgs e)'
$release = Get-Method 'private void HandleStoriesPointerReleased(Windows.Foundation.Point current, uint pointerId)'
if ($coreMove -notmatch 'if \(!_storiesPointerPressed\) return;\s+Windows.Foundation.Point' -or
    $routedMove -notmatch 'if \(!_storiesPointerPressed\) return;\s+var point' -or
    $release -notmatch 'if \(!_storiesPointerPressed \|\| pointerId != _storiesPointerId\) return;' -or
    $release -notmatch '(?s)_storiesPointerPressed = false;\s+StopStoriesPointerSampler\(\);\s+if \(\(DateTime.UtcNow' ) {
    throw 'Idle pointer events must skip coordinate work and long releases must stop polling.'
}
Write-Output 'PASS: idle pointer moves skip transforms; matching releases stop the sampler before timeout checks.'
