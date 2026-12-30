$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$start = $source.IndexOf('catch (Exception ex)', [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'AnimationView decoder load catch is missing.' }
$end = $source.IndexOf('if (animation == null)', $start, [StringComparison]::Ordinal)
if ($end -lt 0) { throw 'AnimationView decoder load catch boundary is missing.' }
$catchBody = $source.Substring($start, $end - $start)

foreach ($required in @(
    'new FileInfo(source)',
    'sourceInfo.Exists',
    'sourceInfo.Length',
    'source=' + '" + source',
    'exists=' + '" + sourceExists',
    'bytes=' + '" + sourceLength',
    'hresult=' + '" + ex.HResult',
    'message=' + '" + ex.Message'
)) {
    if (-not $catchBody.Contains($required)) {
        throw "Decoder load failure diagnostics are missing: $required"
    }
}

'PASS: decoder load exceptions record the source path, on-device existence/length, HRESULT, and message.'
