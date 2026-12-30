$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Common/ManagedWebMDecoder.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 1; $index = $open + 1
    while ($index -lt $text.Length -and $depth -gt 0) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Production method has unbalanced braces: $signature" }
    $text.Substring($start, $index - $start)
}

$constructor = Extract-Method $source 'public ManagedWebMDecoder(string path, int width, int height, CancellationToken cancellationToken = default(CancellationToken))'
$next = Extract-Method $source 'public byte[] Next(bool loop, CancellationToken cancellationToken = default(CancellationToken))'
foreach ($required in @('_scaleOutput = new IntPtr[4];', '_scaleLines = new[] { width * 4, 0, 0, 0 };', '_scaleOutput[0] = _pixels;')) {
    if (-not $constructor.Contains($required)) { throw "Reusable VP9 scale buffer is not initialized once: $required" }
}
if (-not $next.Contains('_scaleOutput, _scaleLines')) { throw 'VP9 frame conversion does not reuse its pinned scale arrays' }
if ($next.Contains('new[]')) { throw 'VP9 Next allocates managed scale arrays per frame' }
if (-not $next.Contains('sws_scale(') -or -not $next.Contains('Marshal.Copy(_pixels, _output, 0, _output.Length)')) {
    throw 'Frame conversion or output copy behavior changed unexpectedly'
}

'PASS: VP9 scale plane/stride arrays are allocated once per decoder and reused for every frame; pixel conversion/output copy semantics remain.'
