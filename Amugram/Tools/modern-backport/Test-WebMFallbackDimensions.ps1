$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs') -Raw
$start = $s.IndexOf('private async Task LoadManagedDecoderAsync')
if ($start -lt 0) { throw 'Fallback loader missing' }
$end = $s.IndexOf('private void BeginManagedFallbackDiagnostics', $start)
if ($end -lt 0) { throw 'Fallback loader boundary missing' }
$loader = $s.Substring($start, $end - $start)
if ($loader -notmatch '(?s)DetachNativeAnimation\(\);\s*Volatile.Write\(ref _animationPixelWidth, 200\);\s*Volatile.Write\(ref _animationPixelHeight, 200\);') {
    throw 'Fallback dimensions must be set after native detach resets them'
}
if ($s -notmatch '(?s)private void OnDraw\(.*?pixelWidth <= 0 \|\| pixelHeight <= 0') { throw 'Draw dimensions guard changed' }
'PASS: fallback dimensions survive native detach and reach canvas draw.'
